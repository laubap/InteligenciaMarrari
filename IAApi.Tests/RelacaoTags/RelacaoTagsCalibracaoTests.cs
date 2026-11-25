using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IAApi.Configuration.RelacaoTags;
using IAApi.Services.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static IAApi.Tests.RelacaoTags.SeriesSinteticas;
using S = RelacaoTagsCalibracaoService;

namespace IAApi.Tests.RelacaoTags;

// BACKLOG 45.3: calibração e prévia da relação entre tags. Offline: SQLite
// em memória e histórico falso; nada de Bridge nem banco real.
public sealed class RelacaoTagsCalibracaoTests
{
    private static readonly DateTime Inicio = new(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified);
    private const int Minutos = 1440;
    private static readonly DateTime Fim = Inicio.AddMinutes(Minutos);
    private static readonly DateTime Agora = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Unspecified);

    // ------------------------------------------------------------------
    // Prévia com dados sintéticos
    // ------------------------------------------------------------------

    [Fact]
    public async Task Simular_DadosSinteticos_RecuperaOsCoeficientes_EDevolveAPrevia()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.False(r.Gravado);
        var c = r.Candidato!;
        Assert.Equal(Prevista, c.TagPrevista);
        Assert.Equal([EntradaA, EntradaB], c.Coeficientes.Select(x => x.Tag));
        Assert.InRange(c.Coeficientes[0].Coeficiente, BA - 0.02, BA + 0.02);
        Assert.InRange(c.Coeficientes[1].Coeficiente, BB - 0.05, BB + 0.05);
        Assert.InRange(c.R2!.Value, 0.99, 1);
        Assert.Equal(1440, c.Pontos);
        Assert.Equal(1431, c.JanelasAvaliaveis);
        Assert.Equal(6.0, c.Multiplicador);
        Assert.Equal(10, c.JanelaMinutos);
        Assert.Equal(3, c.PersistenciaMinutos);
        Assert.Equal(6.0 * c.SigmaJanela, c.ToleranciaDesvio);
        Assert.Null(c.CondicaoEstado);
        Assert.Equal(Inicio, c.PeriodoInicio);
        Assert.Equal(Fim, c.PeriodoFim);
        Assert.Equal(
            $"{EntradaA}={c.Coeficientes[0].Coeficiente.ToString("R", CultureInfo.InvariantCulture)};" +
            $"{EntradaB}={c.Coeficientes[1].Coeficiente.ToString("R", CultureInfo.InvariantCulture)}",
            c.Entradas);

        Assert.Equal(1440, r.MinutosPeriodo);
        Assert.Equal(1431 * 100.0 / 1440, r.Aplicabilidade);
        Assert.Equal(1440, r.Serie.Count);
        Assert.All(r.Serie.Take(9), p => Assert.Null(p.Desvio));
        Assert.All(r.Serie.Skip(9), p => Assert.NotNull(p.Desvio));
        Assert.All(r.Serie, p =>
        {
            Assert.True(p.NaCondicao);
            Assert.Equal(p.Real!.Value - p.Previsto!.Value, p.Residuo!.Value, 12);
        });
        var maior = r.Serie.Where(p => p.Desvio.HasValue).Max(p => Math.Abs(p.Desvio!.Value));
        Assert.Equal(maior / c.ToleranciaDesvio, r.FolgaPeriodo!.Value, 12);

        // A média da janela que termina no 10º minuto é a dos 10 resíduos.
        Assert.Equal(r.Serie.Take(10).Average(p => p.Residuo!.Value), r.Serie[9].Desvio!.Value, 10);

        Assert.Empty(r.Avisos);
        Assert.Empty(r.EstadosObservados);
        Assert.Equal(S.CarimboSemRelacao, r.CarimboAtual);
        Assert.Null(r.Atual);
    }

    [Fact]
    public async Task Simular_BuscaCadaTagUmaVez_PeloCaminhoNormalDeHistorico()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        amb.Historico.Definir(Estado1, Inicio, Enumerable.Range(0, Minutos).Select(_ => (double?)2).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Fim, condicao: [(Estado1, 2)]), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.Equal([Prevista, EntradaA, EntradaB, Estado1], amb.Historico.Buscas);
    }

    [Fact]
    public async Task Simular_RecortaInicioInclusivoFimExclusivo()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        // Um minuto a mais no fim: o histórico falso devolve o ponto do fim
        // (como o Bridge), e o recorte [inicio, fim) o descarta.
        Preencher(amb.Historico, Inicio, Minutos + 1);

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        Assert.Equal(1440, r.Candidato!.Pontos);
        Assert.Equal(Fim.AddMinutes(-1), r.Serie[^1].DataHora);
    }

    [Fact]
    public async Task Simular_OPontoNoInstanteDoFim_FicaDeFora_MesmoComFimNoMeioDoMinuto()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos + 1);
        var fim = Fim.AddSeconds(30);
        var y = amb.Historico.BuscarHistoricoPorPeriodo("", Prevista, Inicio, Fim);
        // No último minuto (o do Fim), um ponto às :00 e outro exatamente no fim (:30).
        amb.Historico.Definir(Prevista, y.Append(new LeituraBruta { DataHora = fim, Valor = 9999f }));

        var r = amb.Servico.Simular(Pedido(Inicio, fim), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.Equal(1441, r.MinutosPeriodo);
        Assert.Equal(Fim, r.Serie[^1].DataHora);
        Assert.Equal(y[^1].Valor, r.Serie[^1].Real);
    }

    [Fact]
    public async Task Simular_ComCondicao_UsaSoOsMinutosNaCondicao_EMostraOsEstados()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        // Blocos de 120 min alternando 2 e 0.
        amb.Historico.Definir(Estado1, Inicio,
            Enumerable.Range(0, Minutos).Select(i => (double?)(i / 120 % 2 == 0 ? 2 : 0)).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Fim, condicao: [(Estado1, 2)]), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.Equal(720, r.Candidato!.Pontos);
        Assert.Equal(6 * 111, r.Candidato.JanelasAvaliaveis);
        Assert.Equal(6 * 111 * 100.0 / 1440, r.Aplicabilidade);
        Assert.Equal($"{Estado1}=2", r.Candidato.CondicaoEstado);
        Assert.Equal(720, r.Serie.Count(p => p.NaCondicao));
        Assert.All(r.Serie.Where(p => !p.NaCondicao), p => Assert.Null(p.Desvio));

        Assert.Equal(2, r.EstadosObservados.Count);
        Assert.All(r.EstadosObservados, e =>
        {
            Assert.Equal(720, e.Minutos);
            Assert.Equal(50.0, e.Percentual);
            Assert.Equal(Estado1, Assert.Single(e.Valores).Tag);
        });
        Assert.Equal([0.0, 2.0], r.EstadosObservados.Select(e => e.Valores[0].Valor).OrderBy(v => v));

        var info = Assert.Single(r.Informacoes);
        Assert.Equal(S.InformacaoMinutosNaCondicao, info.Codigo);
        Assert.Equal(50.0, info.Valor);
        // A tag da condição fica constante por horas: não é valor congelado.
        Assert.DoesNotContain(r.Avisos, a => a.Codigo == S.AvisoValorCongelado);
    }

    [Fact]
    public async Task Simular_NuncaGrava()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        var existente = await CriarRelacaoAsync(amb, Prevista, "relação de teste");
        var antes = await LerTabelasAsync(amb.Contexto);

        var nova = amb.Servico.Simular(Pedido(Inicio, Fim, nome: "outra"), Agora);
        var recalibrada = amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: existente.Id), Agora);

        Assert.Empty(nova.Bloqueios);
        Assert.Empty(recalibrada.Bloqueios);
        Assert.Empty(amb.Contexto.ChangeTracker.Entries());
        Assert.Equal(antes, await LerTabelasAsync(amb.Contexto));
    }

    [Fact]
    public async Task Simular_ComRelacaoId_DevolveAAtual_EOCarimboDela()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        var existente = await CriarRelacaoAsync(amb, Prevista, "Relação de Teste");

        var r = amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: existente.Id), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.Equal(existente.Id, r.Atual!.Id);
        Assert.Equal(existente.Entradas, r.Atual.Entradas);
        var doBanco = await amb.Contexto.TagsRelacoesIa.AsNoTracking().SingleAsync();
        Assert.Equal(S.CalcularCarimbo(doBanco), r.CarimboAtual);
        Assert.NotEqual(S.CarimboSemRelacao, r.CarimboAtual);

        var guardada = amb.Store.Obter(Guid.Parse(r.SimulacaoId!), Agora)!;
        Assert.Equal(existente.Id, guardada.RelacaoId);
        Assert.Equal(r.CarimboAtual, guardada.CarimboAtual);
    }

    // ------------------------------------------------------------------
    // Bloqueios antes da busca (o Bridge não é chamado)
    // ------------------------------------------------------------------

    [Fact]
    public Task Bloqueio_PeriodoInvertido() =>
        AssertBloqueioSemBuscaAsync(Pedido(Inicio, Inicio), S.BloqueioPeriodoInvertido);

    [Fact]
    public Task Bloqueio_PeriodoNoFuturo() =>
        AssertBloqueioSemBuscaAsync(Pedido(Agora.AddHours(-1), Agora.AddMinutes(1)), S.BloqueioPeriodoNoFuturo);

    [Fact]
    public Task Bloqueio_PeriodoAcimaDe7Dias() =>
        AssertBloqueioSemBuscaAsync(Pedido(Agora.AddDays(-7).AddMinutes(-2), Agora.AddMinutes(-1)), S.BloqueioPeriodoLongo);

    [Fact]
    public Task Bloqueio_PrevistaNasEntradas() =>
        AssertBloqueioSemBuscaAsync(Pedido(Inicio, Fim, entradas: [EntradaA, Prevista]), S.BloqueioPrevistaNasEntradas);

    [Fact]
    public Task Bloqueio_EntradaRepetida_SemDiferenciarCaixa() =>
        AssertBloqueioSemBuscaAsync(
            Pedido(Inicio, Fim, entradas: [EntradaA, EntradaA.ToLowerInvariant()]), S.BloqueioTagRepetida);

    [Fact]
    public Task Bloqueio_TagRepetidaNaCondicao() =>
        AssertBloqueioSemBuscaAsync(
            Pedido(Inicio, Fim, condicao: [(Estado1, 2), (Estado1, 0)]), S.BloqueioTagRepetida);

    [Fact]
    public Task Bloqueio_PrevistaNaCondicao() =>
        AssertBloqueioSemBuscaAsync(Pedido(Inicio, Fim, condicao: [(Prevista, 1)]), S.BloqueioTagRepetida);

    [Fact]
    public Task Bloqueio_TagNaCondicaoENasEntradas() =>
        AssertBloqueioSemBuscaAsync(Pedido(Inicio, Fim, condicao: [(EntradaB, 1)]), S.BloqueioTagRepetida);

    [Fact]
    public Task Bloqueio_EntradasAcimaDoMaximo() =>
        AssertBloqueioSemBuscaAsync(
            Pedido(Inicio, Fim, entradas: ["E1", "E2", "E3", "E4", "E5"]), S.BloqueioEntradasDemais);

    [Fact]
    public Task Bloqueio_QuatroEntradas_Passa_DaPrevia() =>
        AssertSemBloqueioAntesDaBuscaAsync(Pedido(Inicio, Fim, entradas: ["E1", "E2", "E3", "E4"]));

    [Theory]
    [InlineData("prevista")]
    [InlineData("entrada")]
    [InlineData("condicao")]
    public async Task Bloqueio_TagProibida_NaPrevistaNasEntradasENaCondicao(string onde)
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        amb.Proibidas.TagsProibidasPorCliente[" cli-teste "] = ["ROTULO"];
        var pedido = onde switch
        {
            "prevista" => Pedido(Inicio, Fim),
            "entrada" => Pedido(Inicio, Fim, entradas: [EntradaA, "rotulo"]),
            _ => Pedido(Inicio, Fim, condicao: [("ROTULO", 1)])
        };
        if (onde == "prevista")
            pedido.TagPrevista = "ROTULO";

        var r = amb.Servico.Simular(pedido, Agora);

        Assert.Contains(r.Bloqueios, b => b.Codigo == S.BloqueioTagProibida);
        Assert.Equal(0, amb.Historico.Chamadas);
        Assert.Equal(0, amb.Store.Quantidade);
    }

    [Fact]
    public async Task Bloqueio_LimitesPorCliente_SobrescrevemCampoACampo()
    {
        var opcoes = new RelacaoTagsCalibracaoOptions();
        opcoes.LimitesPorCliente[" cli-TESTE "] = new RelacaoTagsCalibracaoLimitesCliente { EntradasMaximas = 1 };
        await using var amb = await RelacaoTagsAmbiente.CriarAsync(opcoes);

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var b = Assert.Single(r.Bloqueios);
        Assert.Equal(S.BloqueioEntradasDemais, b.Codigo);
        Assert.Equal(2, b.Valor);
        Assert.Equal(1, b.Limite);
        Assert.Equal(0, amb.Historico.Chamadas);
        // Os outros campos continuam com o padrão global.
        Assert.Equal(300, opcoes.LimitesDoCliente("cli-teste").MinutosMinimos);
        Assert.Equal(4, opcoes.LimitesDoCliente("outro").EntradasMaximas);
    }

    [Fact]
    public Task Bloqueio_NomeLongo_ViraCadastroInvalido() =>
        AssertBloqueioSemBuscaAsync(Pedido(Inicio, Fim, nome: new string('x', 101)), S.BloqueioCadastroInvalido);

    [Fact]
    public async Task Bloqueio_RelacaoInexistente_DeOutraTag_ENomeRepetido()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        var outraTag = await CriarRelacaoAsync(amb, "OUTRA", "x");
        var mesmaTag = await CriarRelacaoAsync(amb, Prevista, "Relação De Teste");

        Assert.Equal(S.BloqueioRelacaoInexistente,
            Assert.Single(amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: 999), Agora).Bloqueios).Codigo);
        Assert.Equal(S.BloqueioRelacaoDeOutraTag,
            Assert.Single(amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: outraTag.Id), Agora).Bloqueios).Codigo);
        Assert.Equal(S.BloqueioNomeRepetido,
            Assert.Single(amb.Servico.Simular(Pedido(Inicio, Fim, nome: " relação de teste "), Agora).Bloqueios).Codigo);
        Assert.Equal(0, amb.Historico.Chamadas);

        // Recalibrar a própria relação com o mesmo nome não é repetição.
        Preencher(amb.Historico, Inicio, Minutos);
        Assert.Empty(amb.Servico.Simular(Pedido(Inicio, Fim, relacaoId: mesmaTag.Id), Agora).Bloqueios);
    }

    [Fact]
    public async Task Bloqueio_VariosDeUmaVez()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();

        var r = amb.Servico.Simular(
            Pedido(Inicio, Inicio, entradas: [Prevista, EntradaA, EntradaA, "E3", "E4"]), Agora);

        Assert.Equal(
            [S.BloqueioPeriodoInvertido, S.BloqueioPrevistaNasEntradas, S.BloqueioEntradasDemais, S.BloqueioTagRepetida],
            r.Bloqueios.Select(b => b.Codigo));
        Assert.Equal(0, amb.Historico.Chamadas);
    }

    [Fact]
    public async Task SemATabelaT45_Lanca_ComAMigration_ENadaMuda()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        await amb.Contexto.Database.ExecuteSqlRawAsync("DROP TABLE TagsRelacoesVersoesIa; DROP TABLE TagsRelacoesIa;");

        var ex = Assert.Throws<InvalidOperationException>(() => amb.Servico.Simular(Pedido(Inicio, Fim), Agora));

        Assert.Contains(S.MigrationRelacao, ex.Message);
        Assert.Equal(0, amb.Historico.Chamadas);
        Assert.Equal(0, amb.Store.Quantidade);
    }

    // ------------------------------------------------------------------
    // Bloqueios depois da busca
    // ------------------------------------------------------------------

    [Fact]
    public async Task Bloqueio_BridgeSemPontos_ComODetalheDoBridge_EParaDeBuscar()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        amb.Historico.Definir(EntradaA, []);

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var b = Assert.Single(r.Bloqueios);
        Assert.Equal(S.BloqueioBridgeSemPontos, b.Codigo);
        Assert.Contains(EntradaA, b.Mensagem);
        Assert.Contains("Nenhuma leitura", r.DetalheBridge);
        Assert.Equal([Prevista, EntradaA], amb.Historico.Buscas);
        AssertSoBloqueios(r, amb);
    }

    [Theory]
    [InlineData(299, true)]
    [InlineData(300, false)]
    public async Task Bloqueio_MinutosInsuficientes_NoLimiteDe300(int minutosNaCondicao, bool bloqueia)
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        amb.Historico.Definir(Estado1, Inicio,
            Enumerable.Range(0, Minutos).Select(i => (double?)(i < minutosNaCondicao ? 2 : 0)).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Fim, condicao: [(Estado1, 2)]), Agora);

        if (!bloqueia)
        {
            Assert.Empty(r.Bloqueios);
            Assert.Equal(300, r.Candidato!.Pontos);
            return;
        }

        var b = Assert.Single(r.Bloqueios);
        Assert.Equal(S.BloqueioMinutosInsuficientes, b.Codigo);
        Assert.Equal(299, b.Valor);
        Assert.Equal(300, b.Limite);
        AssertSoBloqueios(r, amb);
    }

    [Fact]
    public async Task Bloqueio_MinutosMinimosDoCliente()
    {
        var opcoes = new RelacaoTagsCalibracaoOptions();
        opcoes.LimitesPorCliente[RelacaoTagsAmbiente.Cliente] = new RelacaoTagsCalibracaoLimitesCliente { MinutosMinimos = 1441 };
        await using var amb = await RelacaoTagsAmbiente.CriarAsync(opcoes);
        Preencher(amb.Historico, Inicio, Minutos);

        var b = Assert.Single(amb.Servico.Simular(Pedido(Inicio, Fim), Agora).Bloqueios);

        Assert.Equal(S.BloqueioMinutosInsuficientes, b.Codigo);
        Assert.Equal(1440, b.Valor);
    }

    [Theory]
    [InlineData("combinacao")]
    [InlineData("constante")]
    public async Task Bloqueio_EntradasRedundantes(string caso)
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        amb.Historico.Definir(EntradaB, Inicio, Enumerable.Range(0, Minutos)
            .Select(i => (double?)(caso == "constante" ? 401 : 2 * (double)(float)A(i) + 1)).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        Assert.Equal(S.BloqueioEntradasRedundantes, Assert.Single(r.Bloqueios).Codigo);
        AssertSoBloqueios(r, amb);
    }

    [Fact]
    public async Task Bloqueio_SemJanelaAvaliavel_QuandoACondicaoTrocaAntesDaJanela()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        // 5 min em 2, 5 min em 0: 720 minutos válidos, nenhuma janela de 10.
        amb.Historico.Definir(Estado1, Inicio,
            Enumerable.Range(0, Minutos).Select(i => (double?)(i / 5 % 2 == 0 ? 2 : 0)).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Fim, condicao: [(Estado1, 2)]), Agora);

        Assert.Equal(S.BloqueioSemJanelaAvaliavel, Assert.Single(r.Bloqueios).Codigo);
        AssertSoBloqueios(r, amb);
    }

    [Fact]
    public async Task Bloqueio_VariacaoNula_QuandoORelacaoEExata()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        var a = Enumerable.Range(0, Minutos).Select(i => (double)(i % 13 + 3 * (i % 5))).ToList();
        var b = Enumerable.Range(0, Minutos).Select(i => (double)(i * 7 % 17)).ToList();
        amb.Historico.Definir(EntradaA, Inicio, a.Select(x => (double?)x).ToList());
        amb.Historico.Definir(EntradaB, Inicio, b.Select(x => (double?)x).ToList());
        amb.Historico.Definir(Prevista, Inicio, a.Select((x, i) => (double?)(3 + 2 * x - 0.5 * b[i])).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        Assert.Equal(S.BloqueioVariacaoNula, Assert.Single(r.Bloqueios).Codigo);
        AssertSoBloqueios(r, amb);
    }

    // ------------------------------------------------------------------
    // Avisos e informações
    // ------------------------------------------------------------------

    [Fact]
    public async Task Aviso_R2Baixo()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos, amplitudeRuido: 200);

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var aviso = Assert.Single(r.Avisos, a => a.Codigo == S.AvisoR2Baixo);
        Assert.Equal(r.Candidato!.R2, aviso.Valor);
        Assert.Equal(0.9, aviso.Limite);
        Assert.NotNull(r.SimulacaoId);
    }

    [Fact]
    public async Task Aviso_PoucoAplicavel()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        const int minutos = 1800;
        Preencher(amb.Historico, Inicio, minutos);
        amb.Historico.Definir(Estado1, Inicio,
            Enumerable.Range(0, minutos).Select(i => (double?)(i < 330 ? 2 : 0)).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Inicio.AddMinutes(minutos), condicao: [(Estado1, 2)]), Agora);

        var aviso = Assert.Single(r.Avisos, a => a.Codigo == S.AvisoPoucoAplicavel);
        Assert.Equal(321 * 100.0 / 1800, aviso.Valor);
        Assert.Equal(20, aviso.Limite);
    }

    [Fact]
    public async Task Aviso_FolgaBaixa_QuandoOPeriodoTemUmDesvioGrande()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        var y = amb.Historico.BuscarHistoricoPorPeriodo("", Prevista, Inicio, Fim);
        amb.Historico.Definir(Prevista, y.Select((l, i) =>
            new LeituraBruta { DataHora = l.DataHora, Valor = i is >= 700 and < 710 ? l.Valor + 4 : l.Valor }));
        amb.Historico.Buscas.Clear();

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var aviso = Assert.Single(r.Avisos, a => a.Codigo == S.AvisoFolgaBaixa);
        Assert.Equal(r.FolgaPeriodo, aviso.Valor);
        Assert.True(aviso.Valor > 0.8);
        Assert.Equal(0.8, aviso.Limite);
    }

    [Fact]
    public async Task Aviso_BuracoEValorCongelado_PorTag()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        var a = amb.Historico.BuscarHistoricoPorPeriodo("", EntradaA, Inicio, Fim);
        amb.Historico.Definir(EntradaA, a.Where((_, i) => i is < 500 or >= 520));
        var b = amb.Historico.BuscarHistoricoPorPeriodo("", EntradaB, Inicio, Fim);
        amb.Historico.Definir(EntradaB, b.Select((l, i) =>
            new LeituraBruta { DataHora = l.DataHora, Valor = i is >= 800 and < 820 ? 401f : l.Valor }));

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var buraco = Assert.Single(r.Avisos, x => x.Codigo == S.AvisoBuraco);
        Assert.StartsWith(EntradaA + ":", buraco.Mensagem);
        Assert.Equal(20, buraco.Valor);
        Assert.Equal(15, buraco.Limite);
        var congelado = Assert.Single(r.Avisos, x => x.Codigo == S.AvisoValorCongelado);
        Assert.StartsWith(EntradaB + ":", congelado.Mensagem);
        Assert.Equal(20, congelado.Valor);
        Assert.Equal(1420, r.Candidato!.Pontos);
    }

    [Fact]
    public async Task Aviso_AnomaliasNoPeriodo_NaPrevistaENasEntradas()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        amb.Contexto.AnomaliasDetectadas.AddRange(
            Anomalia(EntradaA, Inicio.AddMinutes(100), true),
            Anomalia(Prevista, Inicio.AddMinutes(200), true),
            Anomalia(Prevista, Inicio.AddMinutes(300), false),
            Anomalia(Prevista, Fim, true),
            Anomalia("OUTRA", Inicio.AddMinutes(10), true),
            Anomalia(Prevista, Inicio.AddMinutes(10), true, cliente: "OUTRO"));
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.ChangeTracker.Clear();

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var aviso = Assert.Single(r.Avisos, a => a.Codigo == S.AvisoAnomaliasNoPeriodo);
        Assert.Equal(2, aviso.Valor);
        Assert.Contains($"{EntradaA}: 1", aviso.Mensagem);
        Assert.Contains($"{Prevista}: 1", aviso.Mensagem);
    }

    [Fact]
    public async Task Aviso_EstadosMisturados_SemCondicao_ComAsTagsDeEstadoDoCliente()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        amb.Historico.Definir(Estado1, Inicio,
            Enumerable.Range(0, Minutos).Select(i => (double?)(i < 1000 ? 2 : 0)).ToList());
        await CriarEstadoEquipamentoAsync(amb, Estado1, ativo: true);
        await CriarEstadoEquipamentoAsync(amb, Estado2, ativo: false);

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var aviso = Assert.Single(r.Avisos, a => a.Codigo == S.AvisoEstadosMisturados);
        Assert.Equal(2, aviso.Valor);
        Assert.Contains(Estado1, aviso.Mensagem);
        Assert.Equal([1000, 440], r.EstadosObservados.Select(e => e.Minutos));
        Assert.DoesNotContain(Estado2, amb.Historico.Buscas);
    }

    [Fact]
    public async Task Aviso_EstadosMisturados_NaoAparece_ComCondicao_NemComUmEstadoSo()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        amb.Historico.Definir(Estado1, Inicio, Enumerable.Range(0, Minutos).Select(_ => (double?)2).ToList());
        await CriarEstadoEquipamentoAsync(amb, Estado1, ativo: true);

        var semCondicao = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);
        var comCondicao = amb.Servico.Simular(Pedido(Inicio, Fim, nome: "outra", condicao: [(Estado1, 2)]), Agora);

        Assert.Empty(semCondicao.Avisos);
        Assert.Equal(1440, Assert.Single(semCondicao.EstadosObservados).Minutos);
        Assert.Empty(comCondicao.Avisos);
    }

    [Fact]
    public async Task Informacao_EstadosNaoConferidos_QuandoATagDeEstadoNaoTemPontos()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        await CriarEstadoEquipamentoAsync(amb, Estado1, ativo: true);

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.NotNull(r.SimulacaoId);
        Assert.Equal(S.InformacaoEstadosNaoConferidos, Assert.Single(r.Informacoes).Codigo);
    }

    // ------------------------------------------------------------------
    // simulacaoId (15 min)
    // ------------------------------------------------------------------

    [Fact]
    public async Task SimulacaoId_Vale15Minutos_ComOCandidatoGuardado()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var id = Guid.Parse(r.SimulacaoId!);
        Assert.Equal(Agora.AddMinutes(15), r.ValidaAte);
        Assert.Equal(1, amb.Store.Quantidade);
        var guardada = amb.Store.Obter(id, Agora.AddMinutes(15))!;
        Assert.Same(r.Candidato, guardada.Candidato);
        Assert.Equal(RelacaoTagsAmbiente.Cliente, guardada.ClienteId);
        Assert.Null(guardada.RelacaoId);
        Assert.Equal(S.CarimboSemRelacao, guardada.CarimboAtual);
        Assert.Equal(Agora, guardada.CriadaEm);
        Assert.Null(amb.Store.Obter(id, Agora.AddMinutes(15).AddTicks(1)));
        Assert.Equal(0, amb.Store.Quantidade);
    }

    [Fact]
    public async Task SimulacaoId_ValidadeLidaDaConfiguracao()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync(
            new RelacaoTagsCalibracaoOptions { SimulacaoValidadeMinutos = 3 });
        Preencher(amb.Historico, Inicio, Minutos);

        Assert.Equal(Agora.AddMinutes(3), amb.Servico.Simular(Pedido(Inicio, Fim), Agora).ValidaAte);
    }

    [Fact]
    public void Store_UsoUnico_EVencidasRemovidasAoRegistrar()
    {
        var store = new SimulacaoRelacaoStore();
        var candidato = new CandidatoRelacao { TagPrevista = Prevista, Nome = "x" };
        var velha = store.Registrar("C", null, S.CarimboSemRelacao, candidato, Agora, TimeSpan.FromMinutes(15));
        var nova = store.Registrar("C", 7, "carimbo", candidato, Agora.AddMinutes(16), TimeSpan.FromMinutes(15));

        Assert.Equal(1, store.Quantidade);
        Assert.Null(store.Obter(velha.Id, Agora));
        Assert.True(store.Consumir(nova.Id));
        Assert.False(store.Consumir(nova.Id));
        Assert.Null(store.Obter(nova.Id, Agora.AddMinutes(16)));
    }

    [Fact]
    public async Task Store_DoPerfilEDaRelacao_SaoIndependentes_ComLocksProprios()
    {
        var perfil = new SimulacaoPerfilStore();
        var relacao = new SimulacaoRelacaoStore();
        var dentroDoPerfil = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var gravandoPerfil = Task.Run(() => perfil.Sincronizar(() =>
        {
            dentroDoPerfil.SetResult();
            liberar.Task.Wait();
            return 0;
        }));
        await dentroDoPerfil.Task;

        // Com o lock do perfil tomado, a relação grava sem esperar.
        var gravouRelacao = await Task.Run(() => relacao.Sincronizar(() => true))
            .WaitAsync(TimeSpan.FromSeconds(5));
        liberar.SetResult();
        await gravandoPerfil;

        Assert.True(gravouRelacao);
        Assert.IsAssignableFrom<SimulacaoStore<SimulacaoPerfilGuardada>>(perfil);
        Assert.IsAssignableFrom<SimulacaoStore<SimulacaoRelacaoGuardada>>(relacao);
    }

    // ------------------------------------------------------------------
    // Carimbo
    // ------------------------------------------------------------------

    [Fact]
    public void CarimboDoPerfil_IgualAoCalculoAnteriorA453()
    {
        var perfil = new TagPerfilIa { ClienteId = "C", TagName = "T", JustificativaDeadbandSugerido = "ação, ç" };
        var numero = 1.0;
        foreach (var p in typeof(TagPerfilIa).GetProperties())
        {
            if (p.PropertyType == typeof(double)) p.SetValue(perfil, (numero += 0.1) / 3);
            if (p.PropertyType == typeof(int)) p.SetValue(perfil, (int)(numero += 1));
            if (p.PropertyType == typeof(bool)) p.SetValue(perfil, true);
            if (p.PropertyType == typeof(DateTime)) p.SetValue(perfil, new DateTime(2026, 11, 25, 10, 11, 12, 13));
        }

        Assert.Equal(CarimboAnterior(perfil), PerfilTagService.CalcularCarimbo(perfil));
        Assert.Equal(CarimboAnterior(new TagPerfilIa()), PerfilTagService.CalcularCarimbo(new TagPerfilIa()));
        Assert.Equal(PerfilTagService.CarimboSemPerfil, PerfilTagService.CalcularCarimbo(null));
    }

    [Fact]
    public void CarimboDaRelacao_IgnoraANavegacao_EMudaComQualquerColuna()
    {
        var relacao = new TagRelacaoIa { ClienteId = "C", TagName = "T", Nome = "n", Entradas = "A=1", Intercepto = 1 };
        var semEquipamento = S.CalcularCarimbo(relacao);

        relacao.EquipamentoIa = new EquipamentoIa { Nome = "eq" };
        Assert.Equal(semEquipamento, S.CalcularCarimbo(relacao));

        relacao.Intercepto = 1.0000000001;
        Assert.NotEqual(semEquipamento, S.CalcularCarimbo(relacao));
        Assert.Equal(S.CarimboSemRelacao, S.CalcularCarimbo(null));
    }

    // ------------------------------------------------------------------
    // Estados observados (rota estados)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Estados_CombinacoesComMinutosEPercentual()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        var fim = Inicio.AddMinutes(100);
        amb.Historico.Definir(Estado1, Inicio, Enumerable.Range(0, 100).Select(i => (double?)(i < 60 ? 2 : 0)).ToList());
        amb.Historico.Definir(Estado2, Inicio,
            Enumerable.Range(0, 100).Select(i => i is >= 90 ? null : (double?)(i < 30 ? 0 : 2)).ToList());

        var r = amb.Servico.ConsultarEstados(RelacaoTagsAmbiente.Cliente, [Estado1, " est_2 ", Estado1], Inicio, fim, Agora);

        Assert.Empty(r.Bloqueios);
        Assert.Equal([Estado1, "est_2"], r.Tags);
        Assert.Equal(100, r.MinutosPeriodo);
        Assert.Equal(10, r.MinutosSemLeitura);
        Assert.Equal(
            // Empate em minutos: ordem pelos valores.
            ["0;2:30", "2;0:30", "2;2:30"],
            r.Combinacoes.Select(c => string.Join(";", c.Valores.Select(v => v.Valor)) + ":" + c.Minutos));
        Assert.All(r.Combinacoes, c => Assert.Equal(30.0, c.Percentual));
    }

    [Fact]
    public async Task Estados_Bloqueios_SemBuscar()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        amb.Proibidas.TagsProibidasPorCliente[RelacaoTagsAmbiente.Cliente] = [Estado2];

        Assert.Equal(S.BloqueioSemTags,
            Assert.Single(amb.Servico.ConsultarEstados(RelacaoTagsAmbiente.Cliente, [" "], Inicio, Fim, Agora).Bloqueios).Codigo);
        Assert.Equal(S.BloqueioTagProibida,
            Assert.Single(amb.Servico.ConsultarEstados(RelacaoTagsAmbiente.Cliente, [Estado2], Inicio, Fim, Agora).Bloqueios).Codigo);
        Assert.Equal(S.BloqueioPeriodoInvertido,
            Assert.Single(amb.Servico.ConsultarEstados(RelacaoTagsAmbiente.Cliente, [Estado1], Fim, Inicio, Agora).Bloqueios).Codigo);
        Assert.Equal(0, amb.Historico.Chamadas);

        var semPontos = amb.Servico.ConsultarEstados(RelacaoTagsAmbiente.Cliente, [Estado1], Inicio, Fim, Agora);
        Assert.Equal(S.BloqueioBridgeSemPontos, Assert.Single(semPontos.Bloqueios).Codigo);
        Assert.NotNull(semPontos.DetalheBridge);
        Assert.Empty(semPontos.Combinacoes);
    }

    // ------------------------------------------------------------------
    // Controller e DI
    // ------------------------------------------------------------------

    [Fact]
    public async Task Controller_Simular_400ComErro_400ComBloqueios_E200()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        var controller = new RelacoesTagsController(amb.Servico, amb.Gravacao);

        Assert.IsType<BadRequestObjectResult>(controller.Simular(null));
        var semNome = Pedido(Inicio, Fim);
        semNome.Nome = " ";
        Assert.IsType<BadRequestObjectResult>(controller.Simular(semNome));
        var semEntradas = Pedido(Inicio, Fim, entradas: []);
        Assert.IsType<BadRequestObjectResult>(controller.Simular(semEntradas));
        var semFim = Pedido(Inicio, Fim);
        semFim.Fim = null;
        Assert.IsType<BadRequestObjectResult>(controller.Simular(semFim));
        Assert.Equal(0, amb.Historico.Chamadas);

        var bloqueado = Assert.IsType<BadRequestObjectResult>(controller.Simular(Pedido(Inicio, Inicio)));
        var corpo = Assert.IsType<SimulacaoRelacaoResultado>(bloqueado.Value);
        Assert.Equal(S.BloqueioPeriodoInvertido, Assert.Single(corpo.Bloqueios).Codigo);

        Preencher(amb.Historico, Inicio, Minutos);
        var ok = Assert.IsType<OkObjectResult>(controller.Simular(Pedido(Inicio, Fim)));
        Assert.NotNull(Assert.IsType<SimulacaoRelacaoResultado>(ok.Value).SimulacaoId);

        // O corpo serializa (o JSON padrão não aceita NaN nem infinito).
        Assert.Contains("\"simulacaoId\"", JsonSerializer.Serialize(ok.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    [Fact]
    public async Task Controller_Estados_AceitaTagsSeparadasPorVirgulaOuRepetidas()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        amb.Historico.Definir(Estado1, Inicio, Enumerable.Range(0, 60).Select(_ => (double?)2).ToList());
        amb.Historico.Definir(Estado2, Inicio, Enumerable.Range(0, 60).Select(_ => (double?)0).ToList());
        var controller = new RelacoesTagsController(amb.Servico, amb.Gravacao);

        var ok = Assert.IsType<OkObjectResult>(controller.Estados(
            RelacaoTagsAmbiente.Cliente, [$"{Estado1},{Estado2}", Estado1], Inicio, Inicio.AddMinutes(60)));

        var corpo = Assert.IsType<EstadosObservadosResultado>(ok.Value);
        Assert.Equal([Estado1, Estado2], corpo.Tags);
        Assert.Equal(60, Assert.Single(corpo.Combinacoes).Minutos);
        Assert.IsType<BadRequestObjectResult>(controller.Estados(RelacaoTagsAmbiente.Cliente, [Estado1], Inicio, null));
    }

    [Fact]
    public void DI_RegistraServicoScoped_StoreSingleton_EASecaoDeConfiguracao()
    {
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RelacaoTags:Calibracao:Limites:MinutosMinimos"] = "500",
                ["RelacaoTags:Calibracao:LimitesPorCliente:PKX:FolgaMaxima"] = "0.7"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddIAApiApplicationServices(configuracao, useBenchmarkMultivariateGroups: false);

        Assert.Equal(ServiceLifetime.Scoped,
            Assert.Single(services, s => s.ServiceType == typeof(RelacaoTagsCalibracaoService)).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton,
            Assert.Single(services, s => s.ServiceType == typeof(SimulacaoRelacaoStore)).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton,
            Assert.Single(services, s => s.ServiceType == typeof(SimulacaoPerfilStore)).Lifetime);

        using var provider = services.BuildServiceProvider();
        var opcoes = provider.GetRequiredService<IOptions<RelacaoTagsCalibracaoOptions>>().Value;
        Assert.Equal(500, opcoes.Limites.MinutosMinimos);
        Assert.Equal(0.7, opcoes.LimitesDoCliente("pkx").FolgaMaxima);
        Assert.Equal(6, opcoes.LimitesDoCliente("pkx").Multiplicador);
    }

    [Fact]
    public void LimitesCliente_TemOsMesmosCamposDosLimites_Anulaveis()
    {
        var limites = typeof(RelacaoTagsCalibracaoLimites).GetProperties().Select(p => p.Name).OrderBy(n => n);
        var cliente = typeof(RelacaoTagsCalibracaoLimitesCliente).GetProperties();

        Assert.Equal(limites, cliente.Select(p => p.Name).OrderBy(n => n));
        Assert.All(cliente, p => Assert.NotNull(Nullable.GetUnderlyingType(p.PropertyType)));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static async Task AssertBloqueioSemBuscaAsync(SimularRelacaoRequest pedido, string codigo)
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);

        var r = amb.Servico.Simular(pedido, Agora);

        Assert.Contains(r.Bloqueios, b => b.Codigo == codigo);
        Assert.Equal(0, amb.Historico.Chamadas);
        AssertSoBloqueios(r, amb);
    }

    private static async Task AssertSemBloqueioAntesDaBuscaAsync(SimularRelacaoRequest pedido)
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();

        var r = amb.Servico.Simular(pedido, Agora);

        // Sem histórico, o primeiro bloqueio é o do Bridge: passou dos de antes.
        Assert.Equal(S.BloqueioBridgeSemPontos, Assert.Single(r.Bloqueios).Codigo);
    }

    private static void AssertSoBloqueios(SimulacaoRelacaoResultado r, RelacaoTagsAmbiente amb)
    {
        Assert.NotEmpty(r.Bloqueios);
        Assert.Null(r.Candidato);
        Assert.Null(r.SimulacaoId);
        Assert.Null(r.ValidaAte);
        Assert.Null(r.CarimboAtual);
        Assert.Empty(r.Serie);
        Assert.Empty(r.Avisos);
        Assert.Empty(r.Informacoes);
        Assert.Empty(r.EstadosObservados);
        Assert.Equal(0, amb.Store.Quantidade);
    }

    private static async Task<TagRelacaoIa> CriarRelacaoAsync(RelacaoTagsAmbiente amb, string tag, string nome)
    {
        var relacao = new TagRelacaoIa
        {
            ClienteId = RelacaoTagsAmbiente.Cliente,
            TagName = tag,
            Nome = nome,
            Entradas = $"{EntradaA}=1.5",
            Intercepto = 2,
            Sigma1Minuto = 1,
            ToleranciaDesvio = 6,
            Multiplicador = 6,
            DataCriacao = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)
        };
        amb.Contexto.TagsRelacoesIa.Add(relacao);
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.ChangeTracker.Clear();
        return relacao;
    }

    private static async Task CriarEstadoEquipamentoAsync(RelacaoTagsAmbiente amb, string tag, bool ativo)
    {
        var equipamento = new EquipamentoIa { ClienteId = RelacaoTagsAmbiente.Cliente, Nome = "Equipamento " + tag };
        amb.Contexto.EquipamentosIa.Add(equipamento);
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
        {
            ClienteId = RelacaoTagsAmbiente.Cliente,
            TagName = tag,
            Ativo = ativo,
            EquipamentoIaId = equipamento.Id,
            EstadosAnomalos = "4=Falha"
        });
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.ChangeTracker.Clear();
    }

    private static AnomaliaDetectada Anomalia(string tag, DateTime quando, bool ehAnomalia, string? cliente = null) =>
        new()
        {
            ClienteId = cliente ?? RelacaoTagsAmbiente.Cliente,
            TagName = tag,
            EhAnomalia = ehAnomalia,
            DataDeteccao = quando
        };

    private static async Task<string> LerTabelasAsync(AppDbContext contexto) =>
        JsonSerializer.Serialize(new
        {
            relacoes = await contexto.TagsRelacoesIa.AsNoTracking().OrderBy(r => r.Id).ToListAsync(),
            versoes = await contexto.TagsRelacoesVersoesIa.AsNoTracking().OrderBy(r => r.Id).ToListAsync(),
            perfis = await contexto.PerfisIa.AsNoTracking().CountAsync(),
            anomalias = await contexto.AnomaliasDetectadas.AsNoTracking().CountAsync()
        });

    /// <summary>Cópia do <c>PerfilTagService.CalcularCarimbo</c> de antes da 45.3 (referência congelada).</summary>
    private static string CarimboAnterior(TagPerfilIa perfil)
    {
        var texto = new StringBuilder();
        foreach (var propriedade in typeof(TagPerfilIa)
                     .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            var valor = propriedade.GetValue(perfil);
            var formatado = valor switch
            {
                null => "<nulo>",
                string s => $"{s.Length}:{s}",
                double d => d.ToString("R", CultureInfo.InvariantCulture),
                DateTime data => data.Ticks.ToString(CultureInfo.InvariantCulture),
                IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                _ => valor.ToString() ?? ""
            };
            texto.Append(propriedade.Name).Append('=').Append(formatado).Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString()))).ToLowerInvariant();
    }
}
