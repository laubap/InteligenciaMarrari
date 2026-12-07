using System.Reflection;
using System.Text.Json;
using IAApi.Configuration.RelacaoTags;
using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using static IAApi.Tests.RelacaoTags.SeriesSinteticas;
using S = RelacaoTagsCalibracaoService;

namespace IAApi.Tests.RelacaoTags;

// BACKLOG 45.4: aplicar, versões, voltar, ativar e desativar da relação entre
// tags, no padrão dos testes do D2b-1/D3a/D3b do perfil. Offline: SQLite em
// memória (e um arquivo temporário no teste de ponta a ponta) e histórico
// falso; nada de Bridge nem banco real. Nomes de tag fictícios.
public sealed class RelacaoTagsGravacaoTests
{
    private const string Cliente = RelacaoTagsAmbiente.Cliente;
    private static readonly DateTime Inicio = new(2026, 11, 20, 0, 0, 0);
    private const int Minutos = 1440;
    private static readonly DateTime Fim = Inicio.AddMinutes(Minutos);
    private static readonly DateTime Agora = new(2026, 11, 25, 12, 0, 0);

    // ------------------------------------------------------------------
    // Aplicar
    // ------------------------------------------------------------------

    [Fact]
    public async Task Aplicar_RelacaoNova_GravaExatamenteOCandidato_Ativa_SemVersao_SemNovaBusca()
    {
        await using var amb = await AmbienteComDadosAsync();
        var previa = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);
        var buscas = amb.Historico.Chamadas;

        var r = amb.Gravacao.Aplicar(Cliente, Guid.Parse(previa.SimulacaoId!), Agora.AddMinutes(5));

        Assert.Equal(GravacaoRelacaoStatus.Gravado, r.Status);
        Assert.True(r.Alterado);
        Assert.Equal(buscas, amb.Historico.Chamadas);
        var gravada = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();
        var esperada = previa.Candidato!.ParaLinha(Cliente, previa.SimulacaoId);
        esperada.Id = gravada.Id;
        esperada.DataCriacao = Agora.AddMinutes(5);
        AssertMesmasColunas(esperada, gravada);
        Assert.True(gravada.Ativo);
        Assert.Null(gravada.DataAtualizacao);
        Assert.Equal(0, await amb.Contexto.TagsRelacoesVersoesIa.CountAsync());
        Assert.Equal(S.CalcularCarimbo(gravada), r.Consulta!.Carimbo);
        Assert.Null(r.Consulta.VersaoAnterior);
        Assert.Equal(0, amb.Store.Quantidade);
    }

    [Fact]
    public async Task Aplicar_Recalibracao_GuardaALinhaAnteriorComoVersao_EAtiva()
    {
        await using var amb = await AmbienteComDadosAsync();
        var original = await CriarRelacaoAsync(amb, ativo: false, observacao: "origem: teste", equipamento: true);
        var antes = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();
        var previa = amb.Servico.Simular(Pedido(Inicio, Fim, nome: "novo nome", relacaoId: original.Id), Agora);

        var r = amb.Gravacao.Aplicar(Cliente, Guid.Parse(previa.SimulacaoId!), Agora);

        Assert.Equal(GravacaoRelacaoStatus.Gravado, r.Status);
        var versao = await amb.Contexto.TagsRelacoesVersoesIa.AsNoTracking().SingleAsync();
        Assert.Equal(OrigemVersaoRelacao.Calibracao, versao.Origem);
        Assert.Equal(Agora, versao.DataVersao);
        Assert.Equal(original.Id, versao.RelacaoIaId);
        AssertMesmasColunas(antes, versao.ParaRelacao());

        var depois = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();
        var c = previa.Candidato!;
        Assert.Equal(original.Id, depois.Id);
        Assert.Equal("novo nome", depois.Nome);
        Assert.Equal(c.Entradas, depois.Entradas);
        Assert.Equal(c.Intercepto, depois.Intercepto);
        Assert.Equal(c.ToleranciaDesvio, depois.ToleranciaDesvio);
        Assert.Equal(c.Sigma1Minuto, depois.Sigma1Minuto);
        Assert.Equal(c.JanelaMinutos, depois.JanelaMinutos);
        Assert.Equal(c.Pontos, depois.Pontos);
        Assert.Equal(c.R2, depois.R2);
        Assert.Equal(previa.SimulacaoId, depois.SimulacaoId);
        Assert.True(depois.Ativo); // decisão 1: aplicar já ativa.
        Assert.Equal(Agora, depois.DataAtualizacao);
        // Ficam: equipamento, observação e data de criação.
        Assert.Equal(antes.EquipamentoIaId, depois.EquipamentoIaId);
        Assert.Equal("origem: teste", depois.Observacao);
        Assert.Equal(antes.DataCriacao, depois.DataCriacao);
        Assert.Equal(versao.Id, r.Consulta!.VersaoAnterior!.Id);
    }

    [Fact]
    public async Task Aplicar_UsoUnico_ASegundaVez409()
    {
        await using var amb = await AmbienteComDadosAsync();
        var id = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim), Agora).SimulacaoId!);

        Assert.Equal(GravacaoRelacaoStatus.Gravado, amb.Gravacao.Aplicar(Cliente, id, Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.SimulacaoDesconhecidaOuVencida, amb.Gravacao.Aplicar(Cliente, id, Agora).Status);
        Assert.Equal(1, await amb.Contexto.TagsRelacoesIa.CountAsync());
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Aplicar_Vale15Minutos(long ticksDepoisDos15, bool grava)
    {
        await using var amb = await AmbienteComDadosAsync();
        var id = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim), Agora).SimulacaoId!);

        var r = amb.Gravacao.Aplicar(Cliente, id, Agora.AddMinutes(15).AddTicks(ticksDepoisDos15));

        Assert.Equal(grava ? GravacaoRelacaoStatus.Gravado : GravacaoRelacaoStatus.SimulacaoDesconhecidaOuVencida, r.Status);
        Assert.Equal(grava ? 1 : 0, await amb.Contexto.TagsRelacoesIa.CountAsync());
    }

    [Fact]
    public async Task Aplicar_IdDesconhecido_OuPerdidoNoReinicio_409()
    {
        await using var amb = await AmbienteComDadosAsync();
        var id = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim), Agora).SimulacaoId!);
        // Um store novo imita a IAApi reiniciada.
        var reiniciada = new RelacaoTagsGravacaoService(amb.Contexto, new SimulacaoRelacaoStore());

        Assert.Equal(GravacaoRelacaoStatus.SimulacaoDesconhecidaOuVencida, reiniciada.Aplicar(Cliente, id, Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.SimulacaoDesconhecidaOuVencida, amb.Gravacao.Aplicar(Cliente, Guid.NewGuid(), Agora).Status);
        Assert.Equal(0, await amb.Contexto.TagsRelacoesIa.CountAsync());
    }

    [Fact]
    public async Task Aplicar_OutroCliente_Recusa_SemConsumirOId()
    {
        await using var amb = await AmbienteComDadosAsync();
        var id = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim), Agora).SimulacaoId!);

        Assert.Equal(GravacaoRelacaoStatus.SimulacaoDeOutroCliente, amb.Gravacao.Aplicar("OUTRO", id, Agora).Status);
        Assert.Equal(1, amb.Store.Quantidade);
        Assert.Equal(GravacaoRelacaoStatus.Gravado, amb.Gravacao.Aplicar(Cliente, id, Agora).Status);
    }

    [Fact]
    public async Task Aplicar_RelacaoMudouDepoisDaPrevia_409_ConsomeOId_NadaMuda()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var id = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: relacao.Id), Agora).SimulacaoId!);
        var carimbo = amb.Gravacao.Consultar(Cliente, relacao.Id)!.Carimbo;
        Assert.Equal(GravacaoRelacaoStatus.Gravado, amb.Gravacao.Desativar(Cliente, relacao.Id, carimbo, Agora).Status);
        var depoisDoDesativar = Carimbo(amb, relacao.Id);

        var r = amb.Gravacao.Aplicar(Cliente, id, Agora);

        Assert.Equal(GravacaoRelacaoStatus.RelacaoMudou, r.Status);
        Assert.Equal(0, amb.Store.Quantidade);
        Assert.Equal(depoisDoDesativar, Carimbo(amb, relacao.Id));
        Assert.Equal([OrigemVersaoRelacao.Desativacao],
            await amb.Contexto.TagsRelacoesVersoesIa.Select(v => v.Origem).ToListAsync());
    }

    [Fact]
    public async Task Aplicar_NomeUsadoPorOutraRelacaoDesdeAPrevia_409()
    {
        await using var amb = await AmbienteComDadosAsync();
        var primeira = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim, nome: "Mesmo"), Agora).SimulacaoId!);
        var segunda = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim, nome: " mesmo "), Agora).SimulacaoId!);

        Assert.Equal(GravacaoRelacaoStatus.Gravado, amb.Gravacao.Aplicar(Cliente, primeira, Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.RelacaoMudou, amb.Gravacao.Aplicar(Cliente, segunda, Agora).Status);
        Assert.Equal(1, await amb.Contexto.TagsRelacoesIa.CountAsync());
    }

    [Fact]
    public async Task Aplicar_RelacaoApagadaDepoisDaPrevia_409()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var id = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: relacao.Id), Agora).SimulacaoId!);
        await amb.Contexto.TagsRelacoesIa.Where(r => r.Id == relacao.Id).ExecuteDeleteAsync();

        Assert.Equal(GravacaoRelacaoStatus.RelacaoMudou, amb.Gravacao.Aplicar(Cliente, id, Agora).Status);
        Assert.Equal(0, await amb.Contexto.TagsRelacoesIa.CountAsync());
    }

    [Fact]
    public async Task SemTabelaDeVersoes_Aplicar_Lanca_NadaMuda_ELogDizT45()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var id = Guid.Parse(amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: relacao.Id), Agora).SimulacaoId!);
        var antes = Carimbo(amb, relacao.Id);
        await amb.Contexto.Database.ExecuteSqlRawAsync("DROP TABLE TagsRelacoesVersoesIa;");

        var ex = Assert.Throws<InvalidOperationException>(() => amb.Gravacao.Aplicar(Cliente, id, Agora));

        Assert.Contains(S.MigrationRelacao, ex.Message);
        Assert.Contains(S.MigrationRelacao, Assert.Single(amb.Logger.Erros));
        amb.Contexto.ChangeTracker.Clear();
        // A relação não foi gravada sem a versão (mesma transação).
        Assert.Equal(antes, Carimbo(amb, relacao.Id));
        Assert.Empty(amb.Contexto.ChangeTracker.Entries());
    }

    [Fact]
    public async Task SemAsTabelasT45_ListarEConsultar_Lancam_ComOLogDaMigration()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await amb.Contexto.Database.ExecuteSqlRawAsync("DROP TABLE TagsRelacoesVersoesIa; DROP TABLE TagsRelacoesIa;");

        Assert.Contains(S.MigrationRelacao, Assert.Throws<InvalidOperationException>(() => amb.Gravacao.Listar(Cliente)).Message);
        Assert.Contains(S.MigrationRelacao, Assert.Throws<InvalidOperationException>(() => amb.Gravacao.Consultar(Cliente, 1)).Message);
        Assert.Equal(2, amb.Logger.Erros.Count);
    }

    // ------------------------------------------------------------------
    // Voltar ao anterior
    // ------------------------------------------------------------------

    [Fact]
    public async Task Voltar_RelacaoFicaIgualAVersao_EAEmUsoViraVersaoRestauracao()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var original = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();
        var aplicada = Aplicar(amb, relacao.Id);
        var calibrada = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();

        var r = amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id, aplicada.Consulta!.Carimbo, Agora.AddMinutes(1));

        Assert.Equal(GravacaoRelacaoStatus.Gravado, r.Status);
        AssertMesmasColunas(original, await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync());
        var versoes = await amb.Contexto.TagsRelacoesVersoesIa.AsNoTracking().OrderBy(v => v.Id).ToListAsync();
        Assert.Equal([OrigemVersaoRelacao.Calibracao, OrigemVersaoRelacao.Restauracao], versoes.Select(v => v.Origem));
        AssertMesmasColunas(calibrada, versoes[1].ParaRelacao());
        Assert.Equal(Agora.AddMinutes(1), versoes[1].DataVersao);
        Assert.Equal(versoes[1].Id, r.Consulta!.VersaoAnterior!.Id);
        Assert.Equal(S.CalcularCarimbo(original), r.Consulta.Carimbo);
    }

    [Fact]
    public async Task Voltar_DuasVezes_VoltaAoEstadoDeAntesDoPrimeiroVoltar()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var aplicada = Aplicar(amb, relacao.Id);
        var calibrada = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();

        var primeiro = amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id, aplicada.Consulta!.Carimbo, Agora);
        var segundo = amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id, primeiro.Consulta!.Carimbo, Agora);

        Assert.Equal(GravacaoRelacaoStatus.Gravado, segundo.Status);
        AssertMesmasColunas(calibrada, await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync());
        Assert.Equal(aplicada.Consulta.Carimbo, segundo.Consulta!.Carimbo);
        Assert.Equal(3, await amb.Contexto.TagsRelacoesVersoesIa.CountAsync());
    }

    [Fact]
    public async Task Voltar_DepoisDeDesativar_ReativaARelacao()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var desativada = amb.Gravacao.Desativar(Cliente, relacao.Id, Carimbo(amb, relacao.Id), Agora);

        var r = amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id, desativada.Consulta!.Carimbo, Agora);

        Assert.True(r.Consulta!.Relacao.Ativo);
        Assert.Equal(OrigemVersaoRelacao.Restauracao, r.Consulta.VersaoAnterior!.Origem);
        Assert.False(r.Consulta.VersaoAnterior.Ativo);
    }

    [Fact]
    public async Task Voltar_Recusas_NadaMuda()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var carimbo = Carimbo(amb, relacao.Id);

        Assert.Equal(GravacaoRelacaoStatus.SemVersaoAnterior,
            amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id, carimbo, Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.RelacaoInexistente,
            amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id + 1, carimbo, Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.RelacaoInexistente,
            amb.Gravacao.RestaurarAnterior("OUTRO", relacao.Id, carimbo, Agora).Status);

        Aplicar(amb, relacao.Id);
        var calibrada = Carimbo(amb, relacao.Id);
        Assert.Equal(GravacaoRelacaoStatus.RelacaoMudou,
            amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id, carimbo, Agora).Status);
        Assert.Equal(calibrada, Carimbo(amb, relacao.Id));
        Assert.Equal(1, await amb.Contexto.TagsRelacoesVersoesIa.CountAsync());
        Assert.Throws<ArgumentException>(() => amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id, " ", Agora));
    }

    // ------------------------------------------------------------------
    // Ativar e desativar
    // ------------------------------------------------------------------

    [Fact]
    public async Task DesativarEAtivar_GuardamVersao_EMudamOCarimbo()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var ativa = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();

        var desativada = amb.Gravacao.Desativar(Cliente, relacao.Id, S.CalcularCarimbo(ativa), Agora);
        var ativada = amb.Gravacao.Ativar(Cliente, relacao.Id, desativada.Consulta!.Carimbo, Agora.AddMinutes(1));

        Assert.True(desativada.Alterado);
        Assert.False(desativada.Consulta.Relacao.Ativo);
        Assert.Equal(Agora, desativada.Consulta.Relacao.DataAtualizacao);
        Assert.True(ativada.Alterado);
        Assert.True(ativada.Consulta!.Relacao.Ativo);
        Assert.NotEqual(S.CalcularCarimbo(ativa), desativada.Consulta.Carimbo);
        var versoes = await amb.Contexto.TagsRelacoesVersoesIa.AsNoTracking().OrderBy(v => v.Id).ToListAsync();
        Assert.Equal([OrigemVersaoRelacao.Desativacao, OrigemVersaoRelacao.Ativacao], versoes.Select(v => v.Origem));
        AssertMesmasColunas(ativa, versoes[0].ParaRelacao());
        Assert.False(versoes[1].Ativo);
    }

    [Fact]
    public async Task Ativar_JaAtiva_200SemAlterar_SemVersao()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var carimbo = Carimbo(amb, relacao.Id);

        var r = amb.Gravacao.Ativar(Cliente, relacao.Id, carimbo, Agora);

        Assert.Equal(GravacaoRelacaoStatus.Gravado, r.Status);
        Assert.False(r.Alterado);
        Assert.Equal(carimbo, r.Consulta!.Carimbo);
        Assert.Equal(0, await amb.Contexto.TagsRelacoesVersoesIa.CountAsync());
    }

    [Fact]
    public async Task Desativar_CarimboErrado409_Inexistente404_NadaMuda()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var carimbo = Carimbo(amb, relacao.Id);

        Assert.Equal(GravacaoRelacaoStatus.RelacaoMudou, amb.Gravacao.Desativar(Cliente, relacao.Id, "velho", Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.RelacaoInexistente, amb.Gravacao.Desativar(Cliente, 999, carimbo, Agora).Status);
        Assert.Equal(carimbo, Carimbo(amb, relacao.Id));
        Assert.Equal(0, await amb.Contexto.TagsRelacoesVersoesIa.CountAsync());
    }

    // ------------------------------------------------------------------
    // Consultas
    // ------------------------------------------------------------------

    [Fact]
    public async Task Listar_SoDoCliente_PorTagENome_ComAtivaEDataDaCalibracao()
    {
        await using var amb = await AmbienteComDadosAsync();
        await CriarRelacaoAsync(amb, nome: "b", tag: "T2");
        var a = await CriarRelacaoAsync(amb, nome: "a", tag: "T2", ativo: false);
        await CriarRelacaoAsync(amb, nome: "z", tag: "T1");
        await CriarRelacaoAsync(amb, nome: "x", tag: "T1", cliente: "OUTRO");
        amb.Gravacao.Ativar(Cliente, a.Id, Carimbo(amb, a.Id), Agora);

        var lista = amb.Gravacao.Listar(Cliente);

        Assert.Equal(["T1/z", "T2/a", "T2/b"], lista.Select(r => $"{r.TagPrevista}/{r.Nome}"));
        Assert.All(lista, r => Assert.True(r.Ativo));
        Assert.Equal(Agora, lista[1].DataCalibracao);
        Assert.Equal(new DateTime(2026, 11, 1), lista[0].DataCalibracao);
        Assert.Empty(amb.Gravacao.Listar("NINGUEM"));
    }

    [Fact]
    public async Task Consultar_TodasAsColunas_CarimboEVersaoAnterior()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);

        var semVersao = amb.Gravacao.Consultar(Cliente, relacao.Id)!;
        Assert.Null(semVersao.VersaoAnterior);
        AssertMesmasColunas(await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync(), semVersao.Relacao);
        Assert.Null(amb.Gravacao.Consultar("OUTRO", relacao.Id));
        Assert.Null(amb.Gravacao.Consultar(Cliente, relacao.Id + 1));

        var aplicada = Aplicar(amb, relacao.Id);
        var comVersao = amb.Gravacao.Consultar(Cliente, relacao.Id)!;
        Assert.Equal(aplicada.Consulta!.Carimbo, comVersao.Carimbo);
        Assert.Equal(OrigemVersaoRelacao.Calibracao, comVersao.VersaoAnterior!.Origem);
        Assert.Equal($"{EntradaA}=1.5", comVersao.VersaoAnterior.Entradas);
    }

    // ------------------------------------------------------------------
    // Limite da rota estados
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(8, false)]
    [InlineData(9, true)]
    public async Task Estados_LimitePadrao_EntradasMaximasMais4(int tags, bool bloqueia)
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        var lista = Enumerable.Range(1, tags).Select(i => $"E{i}").ToList();
        foreach (var tag in lista)
            amb.Historico.Definir(tag, Inicio, Enumerable.Range(0, 60).Select(_ => (double?)1).ToList());

        var r = amb.Servico.ConsultarEstados(Cliente, lista, Inicio, Inicio.AddMinutes(60), Agora);

        if (!bloqueia)
        {
            Assert.Empty(r.Bloqueios);
            return;
        }

        var b = Assert.Single(r.Bloqueios);
        Assert.Equal(S.BloqueioTagsDemais, b.Codigo);
        Assert.Equal(9, b.Valor);
        Assert.Equal(8, b.Limite);
        Assert.Equal(0, amb.Historico.Chamadas);
    }

    [Fact]
    public async Task Estados_Limite_Configuravel_EAcompanhaAsEntradasDoCliente()
    {
        var opcoes = new RelacaoTagsCalibracaoOptions();
        opcoes.Limites.TagsEstadosMaximas = 2;
        opcoes.LimitesPorCliente["C6"] = new RelacaoTagsCalibracaoLimitesCliente { EntradasMaximas = 6, TagsEstadosMaximas = null };
        opcoes.LimitesPorCliente["C9"] = new RelacaoTagsCalibracaoLimitesCliente { TagsEstadosMaximas = 9 };
        await using var amb = await RelacaoTagsAmbiente.CriarAsync(opcoes);

        Assert.Equal(2, opcoes.LimitesDoCliente(Cliente).MaximoTagsEstados());
        Assert.Equal(2, opcoes.LimitesDoCliente("C6").MaximoTagsEstados()); // o global vale campo a campo
        Assert.Equal(9, opcoes.LimitesDoCliente("C9").MaximoTagsEstados());
        Assert.Equal(10, new RelacaoTagsCalibracaoLimites { EntradasMaximas = 6 }.MaximoTagsEstados());

        var r = amb.Servico.ConsultarEstados(Cliente, ["A", "B", "C"], Inicio, Fim, Agora);
        Assert.Equal(S.BloqueioTagsDemais, Assert.Single(r.Bloqueios).Codigo);
        Assert.Equal(0, amb.Historico.Chamadas);

        var controller = new RelacoesTagsController(amb.Servico, amb.Gravacao);
        Assert.IsType<BadRequestObjectResult>(controller.Estados(Cliente, ["A,B,C"], Inicio, Fim));
    }

    // ------------------------------------------------------------------
    // Apagar (BACKLOG 48)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Apagar_Inativa_GuardaALinhaInteira_SomeDaLista_ELiberaONome()
    {
        await using var amb = await AmbienteComDadosAsync();
        var outra = await CriarRelacaoAsync(amb, nome: "outra");
        var relacao = await CriarRelacaoAsync(amb, ativo: false, observacao: "origem: teste", equipamento: true);
        var original = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync(r => r.Id == relacao.Id);

        // Antes: o nome está em uso, mesmo com a relação inativa.
        Assert.Contains(amb.Servico.Simular(Pedido(Inicio, Fim), Agora).Bloqueios, b => b.Codigo == S.BloqueioNomeRepetido);

        var r = amb.Gravacao.Apagar(Cliente, relacao.Id, S.CalcularCarimbo(original), Agora);

        Assert.Equal(GravacaoRelacaoStatus.Gravado, r.Status);
        Assert.Equal((Cliente, relacao.Id, Prevista, "relação de teste"), (r.ClienteId, r.Id, r.TagName, r.Nome));
        Assert.Null(await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleOrDefaultAsync(x => x.Id == relacao.Id));
        var versao = await amb.Contexto.TagsRelacoesVersoesIa.AsNoTracking().SingleAsync();
        Assert.Equal((r.VersaoId, relacao.Id, OrigemVersaoRelacao.Apagada, Agora), (versao.Id, versao.RelacaoIaId, versao.Origem, versao.DataVersao));
        AssertMesmasColunas(original, versao.ParaRelacao());
        Assert.True(OrigemVersaoRelacao.EhValida(versao.Origem));

        // Some da lista; a outra relação não muda.
        Assert.Equal([outra.Id], amb.Gravacao.Listar(Cliente).Select(x => x.Id));
        Assert.True((await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync(x => x.Id == outra.Id)).Ativo);

        // O nome fica livre para uma relação nova.
        Assert.DoesNotContain(amb.Servico.Simular(Pedido(Inicio, Fim), Agora).Bloqueios, b => b.Codigo == S.BloqueioNomeRepetido);
    }

    [Fact]
    public async Task Apagar_Ativa_409_NadaMuda()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb);
        var antes = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();

        var r = amb.Gravacao.Apagar(Cliente, relacao.Id, S.CalcularCarimbo(antes), Agora);

        Assert.Equal(GravacaoRelacaoStatus.RelacaoAtiva, r.Status);
        AssertMesmasColunas(antes, await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync());
        Assert.Empty(await amb.Contexto.TagsRelacoesVersoesIa.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Apagar_CarimboVelho_OutroCliente_JaApagada_EDepoisNaoAtivaNemRestauraNemRecalibra()
    {
        await using var amb = await AmbienteComDadosAsync();
        var relacao = await CriarRelacaoAsync(amb, ativo: false);
        var carimbo = Carimbo(amb, relacao.Id);

        Assert.Equal(GravacaoRelacaoStatus.RelacaoMudou, amb.Gravacao.Apagar(Cliente, relacao.Id, "velho", Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.RelacaoInexistente, amb.Gravacao.Apagar("OUTRO", relacao.Id, carimbo, Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.Gravado, amb.Gravacao.Apagar(Cliente, relacao.Id, carimbo, Agora).Status);

        Assert.Equal(GravacaoRelacaoStatus.RelacaoInexistente, amb.Gravacao.Apagar(Cliente, relacao.Id, carimbo, Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.RelacaoInexistente, amb.Gravacao.Ativar(Cliente, relacao.Id, carimbo, Agora).Status);
        Assert.Equal(GravacaoRelacaoStatus.RelacaoInexistente, amb.Gravacao.RestaurarAnterior(Cliente, relacao.Id, carimbo, Agora).Status);
        Assert.Contains(
            amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: relacao.Id), Agora).Bloqueios,
            b => b.Codigo == S.BloqueioRelacaoInexistente);
        Assert.Single(await amb.Contexto.TagsRelacoesVersoesIa.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Controller_Apagar_CodigosDeResposta()
    {
        await using var amb = await AmbienteComDadosAsync();
        var c = new RelacoesTagsController(amb.Servico, amb.Gravacao);
        var ativa = await CriarRelacaoAsync(amb, nome: "ativa");
        var inativa = await CriarRelacaoAsync(amb, nome: "inativa", ativo: false);

        Assert.IsType<BadRequestObjectResult>(c.Apagar(Cliente, inativa.Id, null));
        Assert.Equal("relacao_ativa", Motivo(Assert.IsType<ConflictObjectResult>(c.Apagar(Cliente, ativa.Id, Carimbo(amb, ativa.Id)))));
        Assert.Equal("relacao_mudou", Motivo(Assert.IsType<ConflictObjectResult>(c.Apagar(Cliente, inativa.Id, "velho"))));

        var carimbo = Carimbo(amb, inativa.Id);
        var ok = Assert.IsType<OkObjectResult>(c.Apagar(Cliente, inativa.Id, carimbo));
        Assert.Equal("apagado", Valor(ok.Value, "acao").GetString());
        Assert.Equal(inativa.Id, Valor(ok.Value, "id").GetInt32());
        Assert.Equal("inativa", Valor(ok.Value, "nome").GetString());
        Assert.True(Valor(ok.Value, "versaoId").GetInt32() > 0);

        Assert.Equal("relacao_inexistente", Motivo(Assert.IsType<NotFoundObjectResult>(c.Apagar(Cliente, inativa.Id, carimbo))));
        Assert.Equal("relacao_inexistente", Motivo(Assert.IsType<NotFoundObjectResult>(c.Obter(Cliente, inativa.Id))));
    }

    // ------------------------------------------------------------------
    // Controller e rotas
    // ------------------------------------------------------------------

    [Fact]
    public async Task Controller_CodigosDeResposta()
    {
        await using var amb = await AmbienteComDadosAsync();
        var c = new RelacoesTagsController(amb.Servico, amb.Gravacao);
        var relacao = await CriarRelacaoAsync(amb);
        var carimbo = Carimbo(amb, relacao.Id);

        Assert.IsType<OkObjectResult>(c.Listar(Cliente));
        Assert.Equal("relacao_inexistente", Motivo(Assert.IsType<NotFoundObjectResult>(c.Obter(Cliente, 999))));
        Assert.Equal(carimbo, Assert.IsType<RelacaoTagConsulta>(Assert.IsType<OkObjectResult>(c.Obter(Cliente, relacao.Id)).Value).Carimbo);

        Assert.IsType<BadRequestObjectResult>(c.Aplicar(null));
        Assert.IsType<BadRequestObjectResult>(c.Aplicar(new AplicarRelacaoRequest { ClienteId = Cliente, SimulacaoId = "x" }));
        Assert.Equal("simulacao_desconhecida_ou_vencida", Motivo(Assert.IsType<ConflictObjectResult>(
            c.Aplicar(new AplicarRelacaoRequest { ClienteId = Cliente, SimulacaoId = Guid.NewGuid().ToString() }))));

        // O controller usa o relógio do PC: a prévia também, para o id valer.
        var previa = amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: relacao.Id), DateTime.Now);
        Assert.IsType<BadRequestObjectResult>(c.Aplicar(new AplicarRelacaoRequest { ClienteId = "OUTRO", SimulacaoId = previa.SimulacaoId }));
        var aplicado = Assert.IsType<OkObjectResult>(c.Aplicar(new AplicarRelacaoRequest { ClienteId = Cliente, SimulacaoId = previa.SimulacaoId }));
        var novoCarimbo = Valor(aplicado.Value, "carimbo").GetString()!;
        Assert.Equal("aplicado", Valor(aplicado.Value, "acao").GetString());
        Assert.Equal(Carimbo(amb, relacao.Id), novoCarimbo);

        Assert.IsType<BadRequestObjectResult>(c.RestaurarAnterior(Cliente, relacao.Id, new CarimboRelacaoRequest()));
        Assert.Equal("relacao_mudou", Motivo(Assert.IsType<ConflictObjectResult>(
            c.Desativar(Cliente, relacao.Id, new CarimboRelacaoRequest { CarimboAtual = carimbo }))));
        Assert.Equal("relacao_inexistente", Motivo(Assert.IsType<NotFoundObjectResult>(
            c.Ativar(Cliente, 999, new CarimboRelacaoRequest { CarimboAtual = carimbo }))));
        var desativado = Assert.IsType<OkObjectResult>(c.Desativar(Cliente, relacao.Id, new CarimboRelacaoRequest { CarimboAtual = novoCarimbo }));
        Assert.True(Valor(desativado.Value, "alterado").GetBoolean());
        var voltou = Assert.IsType<OkObjectResult>(c.RestaurarAnterior(Cliente, relacao.Id,
            new CarimboRelacaoRequest { CarimboAtual = Valor(desativado.Value, "carimbo").GetString() }));
        Assert.True(Valor(Valor(voltou.Value, "relacao"), "Ativo").GetBoolean());

        var semVersao = await CriarRelacaoAsync(amb, nome: "sem versão");
        Assert.Equal("sem_versao_anterior", Motivo(Assert.IsType<NotFoundObjectResult>(c.RestaurarAnterior(
            Cliente, semVersao.Id, new CarimboRelacaoRequest { CarimboAtual = Carimbo(amb, semVersao.Id) }))));
    }

    [Theory]
    [InlineData("GET", "api/relacoes-tags/PKX", nameof(RelacoesTagsController.Listar))]
    [InlineData("GET", "api/relacoes-tags/PKX/7", nameof(RelacoesTagsController.Obter))]
    [InlineData("GET", "api/relacoes-tags/PKX/tags-estado", nameof(RelacoesTagsController.TagsEstado))]
    [InlineData("GET", "api/relacoes-tags/PKX/estados", nameof(RelacoesTagsController.Estados))]
    [InlineData("POST", "api/relacoes-tags/simular", nameof(RelacoesTagsController.Simular))]
    [InlineData("POST", "api/relacoes-tags/aplicar", nameof(RelacoesTagsController.Aplicar))]
    [InlineData("POST", "api/relacoes-tags/PKX/7/restaurar-anterior", nameof(RelacoesTagsController.RestaurarAnterior))]
    [InlineData("PATCH", "api/relacoes-tags/PKX/7/ativar", nameof(RelacoesTagsController.Ativar))]
    [InlineData("PATCH", "api/relacoes-tags/PKX/7/desativar", nameof(RelacoesTagsController.Desativar))]
    [InlineData("DELETE", "api/relacoes-tags/PKX/7", nameof(RelacoesTagsController.Apagar))]
    public void Rotas_CadaCaminhoCaiEmUmaUnicaAcao(string metodo, string caminho, string acao)
    {
        var rota = Assert.Single(RotasDaApi(), r => r.Metodos.Contains(metodo) && Casa(r.Template, caminho));
        Assert.Equal(typeof(RelacoesTagsController), rota.Controller);
        Assert.Equal(acao, rota.Acao);
    }

    // ------------------------------------------------------------------
    // Ponta a ponta: SQLite temporário, simular → aplicar → detector
    // ------------------------------------------------------------------

    [Fact]
    public async Task PontaAPonta_SqliteTemporario_SimularAplicar_ODetectorPassaAUsarARelacaoNova()
    {
        var arquivo = Path.Combine(Path.GetTempPath(), $"iaapi_t454_{Guid.NewGuid():N}.db");
        var conexao = $"Data Source={arquivo};Pooling=False";
        AppDbContext Contexto() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexao).Options);

        try
        {
            using (var db = Contexto())
                db.Database.Migrate();

            // Treino em [Inicio, Fim); depois, 60 min com a prevista 5 acima
            // do que as entradas preveem entre Fim+20 e Fim+40.
            var historico = new HistoricoPorTag();
            Preencher(historico, Inicio, Minutos + 60);
            var y = historico.BuscarHistoricoPorPeriodo("", Prevista, Inicio, Fim.AddMinutes(60));
            historico.Definir(Prevista, y.Select((l, i) => new LeituraBruta
            {
                DataHora = l.DataHora,
                Valor = i is >= Minutos + 20 and < Minutos + 40 ? l.Valor + 5 : l.Valor
            }));

            var chave = new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [Cliente] };
            var chaves = new RegrasTagChaves(relacaoTags: chave);
            var store = new SimulacaoRelacaoStore();

            // Antes: sem relação, o detector não tem regra.
            Assert.False(Detectar(Contexto, chaves, historico, chave, Fim.AddMinutes(35)).Aplicavel);

            // Simular (uma requisição) e aplicar (outra), com o mesmo store.
            SimulacaoRelacaoResultado previa;
            using (var db = Contexto())
                previa = new S(historico, db, chaves, store).Simular(Pedido(Inicio, Fim), Agora);
            Assert.Empty(previa.Bloqueios);
            using (var db = Contexto())
            {
                Assert.Equal(GravacaoRelacaoStatus.Gravado,
                    new RelacaoTagsGravacaoService(db, store).Aplicar(Cliente, Guid.Parse(previa.SimulacaoId!), Agora).Status);
            }

            // O loader lê a relação aplicada, com os valores do candidato.
            using (var db = Contexto())
            {
                var regra = Assert.Single(new PredictionContextLoader(db, new ProcessoAnaliseService(db), chaves)
                    .CarregarRegras(Cliente, Prevista)!.Relacoes);
                Assert.Equal(previa.Candidato!.Entradas, regra.Entradas.Formatar());
                Assert.Equal(previa.Candidato.ToleranciaDesvio, regra.ToleranciaDesvio);
                Assert.Equal(previa.Candidato.Intercepto, regra.Intercepto);
                Assert.Equal(10, regra.JanelaMinutos);
            }

            // Normal: aplicável, sem anomalia. Com a relação quebrada: confirma.
            var normal = Detectar(Contexto, chaves, historico, chave, Fim.AddMinutes(10));
            Assert.True(normal.Aplicavel);
            Assert.False(normal.EhAnomalia);
            var quebrada = Detectar(Contexto, chaves, historico, chave, Fim.AddMinutes(35));
            Assert.True(quebrada.Aplicavel);
            Assert.True(quebrada.EhAnomalia);
            Assert.Contains("relação de teste", quebrada.Explicacao);

            // Desativar (o rollback de uma relação nova): o detector volta a não ter regra.
            using (var db = Contexto())
            {
                var gravacao = new RelacaoTagsGravacaoService(db, store);
                var relacao = Assert.Single(gravacao.Listar(Cliente));
                Assert.Equal(GravacaoRelacaoStatus.Gravado,
                    gravacao.Desativar(Cliente, relacao.Id, gravacao.Consultar(Cliente, relacao.Id)!.Carimbo, Agora).Status);
            }

            Assert.False(Detectar(Contexto, chaves, historico, chave, Fim.AddMinutes(35)).Aplicavel);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var sufixo in new[] { "", "-wal", "-shm", "-journal" })
                File.Delete(arquivo + sufixo);
        }
    }

    private static DetectorResult Detectar(
        Func<AppDbContext> contexto,
        RegrasTagChaves chaves,
        HistoricoPorTag historico,
        RelacaoTagsOptions chave,
        DateTime agora)
    {
        using var db = contexto();
        var regras = new PredictionContextLoader(db, new ProcessoAnaliseService(db), chaves).CarregarRegras(Cliente, Prevista);
        regras = new SeriesRegrasService(historico, chaves).Completar(regras, Cliente, Prevista, agora);
        var prevista = historico.BuscarHistoricoPorPeriodo("", Prevista, agora.AddMinutes(-30), agora);
        return new RelacaoTagsDetector(chave).Detectar(new DetectorInput
        {
            ClienteId = Cliente,
            TagName = Prevista,
            DataHoraAtual = agora,
            ValorAtual = prevista.Single(p => p.DataHora == agora).Valor,
            Historico = prevista
                .Where(p => p.DataHora < agora)
                .Select(p => new HistoricoDetectorPoint { DataHora = p.DataHora, Valor = p.Valor })
                .ToList(),
            Regras = regras
        });
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static async Task<RelacaoTagsAmbiente> AmbienteComDadosAsync()
    {
        var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        return amb;
    }

    private static GravacaoRelacaoResultado Aplicar(RelacaoTagsAmbiente amb, int relacaoId)
    {
        var previa = amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: relacaoId), Agora);
        Assert.Empty(previa.Bloqueios);
        var r = amb.Gravacao.Aplicar(Cliente, Guid.Parse(previa.SimulacaoId!), Agora);
        Assert.Equal(GravacaoRelacaoStatus.Gravado, r.Status);
        return r;
    }

    private static async Task<TagRelacaoIa> CriarRelacaoAsync(
        RelacaoTagsAmbiente amb,
        string nome = "relação de teste",
        string tag = Prevista,
        string cliente = Cliente,
        bool ativo = true,
        string? observacao = null,
        bool equipamento = false)
    {
        int? equipamentoId = null;
        if (equipamento)
        {
            var e = new EquipamentoIa { ClienteId = cliente, Nome = "Equipamento" };
            amb.Contexto.EquipamentosIa.Add(e);
            await amb.Contexto.SaveChangesAsync();
            equipamentoId = e.Id;
        }

        var relacao = new TagRelacaoIa
        {
            ClienteId = cliente,
            TagName = tag,
            Nome = nome,
            Ativo = ativo,
            Entradas = $"{EntradaA}=1.5",
            Intercepto = 2,
            Sigma1Minuto = 1,
            ToleranciaDesvio = 6,
            Multiplicador = 6,
            Observacao = observacao,
            EquipamentoIaId = equipamentoId,
            DataCriacao = new DateTime(2026, 11, 1)
        };
        amb.Contexto.TagsRelacoesIa.Add(relacao);
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.ChangeTracker.Clear();
        return relacao;
    }

    private static string Carimbo(RelacaoTagsAmbiente amb, int id) =>
        S.CalcularCarimbo(amb.Contexto.TagsRelacoesIa.AsNoTracking().Single(r => r.Id == id));

    /// <summary>Todas as colunas de <see cref="TagRelacaoIa"/> (sem a navegação), uma a uma.</summary>
    private static void AssertMesmasColunas(TagRelacaoIa esperada, TagRelacaoIa atual)
    {
        foreach (var p in typeof(TagRelacaoIa).GetProperties().Where(CarimboLinha.ColunaSimples))
            Assert.True(Equals(p.GetValue(esperada), p.GetValue(atual)), $"{p.Name}: {p.GetValue(esperada)} ≠ {p.GetValue(atual)}");
    }

    private static string? Motivo(ObjectResult resultado) =>
        Valor(resultado.Value, "motivo").GetString();

    private static JsonElement Valor(object? objeto, string chave) =>
        objeto is JsonElement e ? e.GetProperty(chave) : JsonSerializer.SerializeToElement(objeto).GetProperty(chave);

    private sealed record Rota(Type Controller, string Acao, string Template, IReadOnlyList<string> Metodos);

    private static List<Rota> RotasDaApi() =>
        typeof(RelacoesTagsController).Assembly
            .GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t =>
            {
                var prefixos = t.GetCustomAttributes<RouteAttribute>(inherit: true).Select(r => r.Template).DefaultIfEmpty("");
                return t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .SelectMany(m => m.GetCustomAttributes<HttpMethodAttribute>()
                        .SelectMany(h => prefixos.Select(p => new Rota(t, m.Name, Combinar(p, h.Template), h.HttpMethods.ToList()))));
            })
            .ToList();

    private static string Combinar(string prefixo, string? template) =>
        template switch
        {
            null or "" => prefixo,
            _ when template.StartsWith('/') || template.StartsWith("~/", StringComparison.Ordinal) => template.TrimStart('~', '/'),
            _ => $"{prefixo.TrimEnd('/')}/{template}"
        };

    private static bool Casa(string template, string caminho)
    {
        // Restrições de rota ({id:int}) conferidas à parte: o TemplateMatcher não as aplica.
        var valores = new RouteValueDictionary();
        var parsed = TemplateParser.Parse(template);
        if (!new TemplateMatcher(parsed, new RouteValueDictionary()).TryMatch(new PathString("/" + caminho), valores))
            return false;
        return parsed.Parameters
            .Where(p => p.InlineConstraints.Any(c => c.Constraint == "int"))
            .All(p => int.TryParse(valores[p.Name!]?.ToString(), out _));
    }
}
