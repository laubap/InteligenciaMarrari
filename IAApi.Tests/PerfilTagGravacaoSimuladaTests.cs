using System.Text.Json;
using IAApi.Configuration.TreinoPerfil;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ambiente = IAApi.Tests.PerfilTagSimulacaoPorPeriodoTests.Ambiente;
using HistoricoFalso = IAApi.Tests.PerfilTagSimulacaoPorPeriodoTests.HistoricoFalso;

namespace IAApi.Tests;

// BACKLOG 37, D2b-1 (27.3a): simulacaoId com validade, gravação do
// candidato guardado, 409 e erro do Bridge sem pontos na simulação.
// Tudo offline: SQLite em memória e o histórico falso do D2a. Não toca o
// Bridge nem o banco real.
public sealed class PerfilTagGravacaoSimuladaTests
{
    private const string Cliente = "PK2";
    private const string Tag = "TAG24";

    private static readonly DateTime Inicio =
        new(2026, 11, 12, 15, 0, 0, DateTimeKind.Unspecified);

    private static readonly DateTime Fim =
        Inicio.AddHours(24);

    private static readonly DateTime Agora =
        new(2026, 11, 17, 12, 0, 0, DateTimeKind.Unspecified);

    // ---------------------------------------------------------------
    // Simulação: id, validade e carimbo
    // ---------------------------------------------------------------

    [Fact]
    public async Task Simular_DevolveId_Validade15Min_ECarimboSemPerfil()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var simulacao = Simular(ambiente.Servico);

        Assert.Empty(simulacao.Bloqueios);
        Assert.True(Guid.TryParse(simulacao.SimulacaoId, out _));
        Assert.Equal(Agora.AddMinutes(15), simulacao.ValidaAte);
        Assert.Equal(PerfilTagService.CarimboSemPerfil, simulacao.CarimboPerfilAtual);
        Assert.Null(simulacao.DetalheBridge);
        Assert.False(simulacao.Gravado);
        Assert.Equal(0, await ambiente.Contexto.PerfisIa.CountAsync());
    }

    [Fact]
    public async Task Simular_ComPerfilAtual_CarimboIgualAoDoPerfilDoBanco()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        await GravarPerfilExistenteAsync(ambiente);

        var simulacao = Simular(ambiente.Servico);

        var doBanco =
            await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync();

        Assert.Equal(
            PerfilTagService.CalcularCarimbo(doBanco),
            simulacao.CarimboPerfilAtual);

        Assert.NotEqual(
            PerfilTagService.CarimboSemPerfil,
            simulacao.CarimboPerfilAtual);
    }

    [Fact]
    public async Task Simular_ComBloqueio_NaoGeraId_ENadaFicaGuardado()
    {
        var store = new SimulacaoPerfilStore();
        await using var ambiente = await Ambiente.CriarAsync(simulacoes: store);

        // 719 pontos: abaixo do mínimo de 720.
        ambiente.Historico.AdicionarSerie(
            Inicio, Inicio.AddMinutes(719), incluirFim: false);

        var simulacao = Simular(ambiente.Servico);

        Assert.Single(simulacao.Bloqueios);
        Assert.Null(simulacao.SimulacaoId);
        Assert.Null(simulacao.ValidaAte);
        Assert.Null(simulacao.CarimboPerfilAtual);
        Assert.Equal(0, store.Quantidade);
    }

    [Fact]
    public async Task Simular_ValidadeLidaDaConfiguracao()
    {
        await using var ambiente =
            await Ambiente.CriarAsync(simulacaoValidadeMinutos: 3);

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        Assert.Equal(Agora.AddMinutes(3), Simular(ambiente.Servico).ValidaAte);
    }

    // ---------------------------------------------------------------
    // Erro do Bridge sem pontos (só no caminho da simulação)
    // ---------------------------------------------------------------

    [Fact]
    public async Task Simular_BridgeSemPontos_ViraBloqueio_ComODetalheDoBridge()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        // Nenhuma série: o histórico falso lança a mesma exceção do Bridge.
        var simulacao = Simular(ambiente.Servico);

        Assert.Equal(1, ambiente.Historico.Chamadas);
        Assert.Equal(
            new[] { "O Bridge não devolveu leituras válidas da tag no período." },
            simulacao.Bloqueios);
        Assert.Equal("Nenhuma leitura foi encontrada.", simulacao.DetalheBridge);
        Assert.Null(simulacao.PontosRecebidos);
        Assert.Null(simulacao.Candidato);
        Assert.Null(simulacao.SimulacaoId);
    }

    [Fact]
    public async Task TreinoDeSempre_SemPontos_ContinuaLancando()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        // O caminho sem período não ganhou tratamento novo (decisão 3 do D2a).
        Assert.Throws<InvalidOperationException>(
            () => ambiente.Servico.TreinarPerfil(Cliente, Tag));
    }

    // ---------------------------------------------------------------
    // Gravação
    // ---------------------------------------------------------------

    [Fact]
    public async Task Gravar_GravaOCandidatoCampoACampo_SemBuscarNoBridge()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        await GravarPerfilExistenteAsync(ambiente);

        var simulacao = Simular(ambiente.Servico);
        var chamadasAntes = ambiente.Historico.Chamadas;
        var horaGravacao = Agora.AddMinutes(5);

        var gravacao =
            ambiente.Servico.GravarPerfilSimulado(
                Cliente, Tag, Guid.Parse(simulacao.SimulacaoId!), horaGravacao);

        Assert.Equal(GravacaoPerfilSimuladoStatus.Gravado, gravacao.Status);
        Assert.Equal(chamadasAntes, ambiente.Historico.Chamadas);
        Assert.Equal(0, ambiente.Historico.ChamadasBuscarHistorico);

        ambiente.Contexto.ChangeTracker.Clear();
        var gravado =
            await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync();

        AssertIgualAoCandidato(simulacao.Candidato!, gravado);
        Assert.Equal(horaGravacao, gravado.DataTreinamento);
        Assert.Equal(Inicio, gravacao.Inicio);
        Assert.Equal(Fim, gravacao.Fim);
        Assert.Equal(
            PerfilTagService.CalcularCarimbo(gravado),
            gravacao.CarimboPerfilAtual);
    }

    [Fact]
    public async Task Gravar_SemPerfilAtual_CriaALinha()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var simulacao = Simular(ambiente.Servico);

        var gravacao =
            ambiente.Servico.GravarPerfilSimulado(
                Cliente, Tag, Guid.Parse(simulacao.SimulacaoId!), Agora);

        Assert.Equal(GravacaoPerfilSimuladoStatus.Gravado, gravacao.Status);

        ambiente.Contexto.ChangeTracker.Clear();
        var gravado =
            await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync();

        Assert.Equal(Cliente, gravado.ClienteId);
        Assert.Equal(Tag, gravado.TagName);
        AssertIgualAoCandidato(simulacao.Candidato!, gravado);
    }

    [Theory]
    [InlineData(0, true)]   // 15 min exatos: ainda vale
    [InlineData(1, false)]  // 15 min e 1 s: venceu
    public async Task Gravar_Validade15Min_LimiteExato(
        int segundosAlemDe15Min,
        bool grava)
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var simulacao = Simular(ambiente.Servico);

        var gravacao =
            ambiente.Servico.GravarPerfilSimulado(
                Cliente,
                Tag,
                Guid.Parse(simulacao.SimulacaoId!),
                Agora.AddMinutes(15).AddSeconds(segundosAlemDe15Min));

        Assert.Equal(
            grava
                ? GravacaoPerfilSimuladoStatus.Gravado
                : GravacaoPerfilSimuladoStatus.SimulacaoDesconhecidaOuVencida,
            gravacao.Status);

        Assert.Equal(
            grava ? 1 : 0,
            await ambiente.Contexto.PerfisIa.CountAsync());
    }

    [Fact]
    public async Task Gravar_IdDesconhecido_Recusa_ENadaGrava()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        var gravacao =
            ambiente.Servico.GravarPerfilSimulado(
                Cliente, Tag, Guid.NewGuid(), Agora);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.SimulacaoDesconhecidaOuVencida,
            gravacao.Status);
        Assert.Null(gravacao.Perfil);
        Assert.Equal(0, await ambiente.Contexto.PerfisIa.CountAsync());
    }

    [Fact]
    public async Task Gravar_MesmoIdDuasVezes_ASegundaERecusada()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.Gravado,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.SimulacaoDesconhecidaOuVencida,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);
    }

    [Fact]
    public async Task Gravar_DepoisDeReiniciar_StoreNovo_Recusa()
    {
        await using var ambiente =
            await Ambiente.CriarAsync(simulacoes: new SimulacaoPerfilStore());

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        // Mesma base, store novo: é o que acontece quando a IAApi reinicia.
        var depoisDoReinicio =
            ambiente.NovoServico(new SimulacaoPerfilStore());

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.SimulacaoDesconhecidaOuVencida,
            depoisDoReinicio.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);
        Assert.Equal(0, await ambiente.Contexto.PerfisIa.CountAsync());
    }

    [Fact]
    public async Task Gravar_StoreCompartilhado_GravaPorOutroServico()
    {
        // Na IAApi, simulação e gravação chegam em escopos diferentes, com o
        // mesmo store Singleton.
        var store = new SimulacaoPerfilStore();
        await using var ambiente = await Ambiente.CriarAsync(simulacoes: store);
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.Gravado,
            ambiente.NovoServico(store)
                .GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);
    }

    [Fact]
    public async Task Gravar_PerfilMudouPeloTreinoDeSempre_Recusa_ENaoSobrescreve()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        await GravarPerfilExistenteAsync(ambiente);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        // Alguém grava pelo caminho de sempre entre a simulação e a gravação.
        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();
        var antes = await LerPerfisAsync(ambiente.Contexto);

        var gravacao =
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora);

        Assert.Equal(GravacaoPerfilSimuladoStatus.PerfilAtualMudou, gravacao.Status);
        ambiente.Contexto.ChangeTracker.Clear();
        Assert.Equal(antes, await LerPerfisAsync(ambiente.Contexto));

        // A prévia ficou velha: o id foi consumido.
        Assert.Equal(
            GravacaoPerfilSimuladoStatus.SimulacaoDesconhecidaOuVencida,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);
    }

    [Fact]
    public async Task Gravar_DuasSimulacoesDaMesmaTag_ASegundaERecusada()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        await GravarPerfilExistenteAsync(ambiente);

        var primeira = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);
        var segunda = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        Assert.NotEqual(primeira, segunda);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.Gravado,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, primeira, Agora).Status);

        // A segunda prévia foi feita sobre o perfil que acabou de ser trocado.
        Assert.Equal(
            GravacaoPerfilSimuladoStatus.PerfilAtualMudou,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, segunda, Agora).Status);
    }

    [Fact]
    public async Task Gravar_SemPerfil_OutraGravacaoCriouALinhaAntes_Recusa()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        // A prévia viu "sem perfil"; agora existe um.
        await GravarPerfilExistenteAsync(ambiente);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.PerfilAtualMudou,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);
        Assert.Equal(1, await ambiente.Contexto.PerfisIa.CountAsync());
    }

    [Theory]
    [InlineData("PK2", "TAG25")]
    [InlineData("PK7", "TAG24")]
    [InlineData("pk2", "TAG24")]
    public async Task Gravar_IdDeOutraTagOuCliente_Recusa_SemConsumirOId(
        string clienteId,
        string tagName)
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.SimulacaoDeOutraTag,
            ambiente.Servico.GravarPerfilSimulado(clienteId, tagName, id, Agora).Status);
        Assert.Equal(0, await ambiente.Contexto.PerfisIa.CountAsync());

        // O id continua valendo para a tag certa.
        Assert.Equal(
            GravacaoPerfilSimuladoStatus.Gravado,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);
    }

    // ---------------------------------------------------------------
    // Carimbo
    // ---------------------------------------------------------------

    [Fact]
    public void Carimbo_TodaColunaDoPerfilMudaOCarimbo()
    {
        var baseCarimbo =
            PerfilTagService.CalcularCarimbo(
                PerfilTagSimulacaoPorPeriodoTests.PerfilExistente());

        Assert.Equal(64, baseCarimbo.Length);

        // Uma coluna nova em TagPerfilIa entra aqui sozinha: se o carimbo não
        // a considerar, este teste falha.
        foreach (var propriedade in typeof(TagPerfilIa).GetProperties())
        {
            var perfil = PerfilTagSimulacaoPorPeriodoTests.PerfilExistente();
            propriedade.SetValue(perfil, OutroValor(propriedade.GetValue(perfil), propriedade.PropertyType));

            Assert.True(
                baseCarimbo != PerfilTagService.CalcularCarimbo(perfil),
                $"O carimbo não mudou ao alterar {propriedade.Name}.");
        }
    }

    [Fact]
    public void Carimbo_MesmosValores_MesmoCarimbo_ENuloESemPerfil()
    {
        Assert.Equal(
            PerfilTagService.CalcularCarimbo(PerfilTagSimulacaoPorPeriodoTests.PerfilExistente()),
            PerfilTagService.CalcularCarimbo(PerfilTagSimulacaoPorPeriodoTests.PerfilExistente()));

        Assert.Equal(
            PerfilTagService.CarimboSemPerfil,
            PerfilTagService.CalcularCarimbo(null));

        // O Kind da data não entra (muda entre a memória e o banco).
        var local = PerfilTagSimulacaoPorPeriodoTests.PerfilExistente();
        local.DataTreinamento = DateTime.SpecifyKind(local.DataTreinamento, DateTimeKind.Local);

        Assert.Equal(
            PerfilTagService.CalcularCarimbo(PerfilTagSimulacaoPorPeriodoTests.PerfilExistente()),
            PerfilTagService.CalcularCarimbo(local));
    }

    // ---------------------------------------------------------------
    // Controller
    // ---------------------------------------------------------------

    [Fact]
    public async Task Controller_SimularEGravar_200_ComPerfilECarimbo()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var simulacao =
            Assert.IsType<SimulacaoPerfilResultado>(
                Assert.IsType<OkObjectResult>(
                    controller.TreinarPerfil(new TreinarPerfilRequest
                    {
                        ClienteId = Cliente,
                        TagName = Tag,
                        Inicio = Inicio,
                        Fim = Fim
                    })).Value);

        var resposta =
            Assert.IsType<OkObjectResult>(
                controller.TreinarPerfil(new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag,
                    SimulacaoId = simulacao.SimulacaoId,
                    Gravar = true
                }));

        var corpo = JsonSerializer.SerializeToElement(resposta.Value);

        Assert.True(corpo.GetProperty("gravado").GetBoolean());
        Assert.Equal(simulacao.SimulacaoId, corpo.GetProperty("simulacaoId").GetString());
        Assert.Equal(
            simulacao.Candidato!.Media,
            corpo.GetProperty("perfil").GetProperty("Media").GetDouble());
        Assert.Equal(64, corpo.GetProperty("carimboPerfilAtual").GetString()!.Length);
        Assert.Equal(1, await ambiente.Contexto.PerfisIa.CountAsync());
        Assert.Equal(1, ambiente.Historico.Chamadas);
    }

    [Fact]
    public async Task Controller_IdDesconhecido_409_ComMotivo()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta =
            Assert.IsType<ConflictObjectResult>(
                controller.TreinarPerfil(new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag,
                    SimulacaoId = Guid.NewGuid().ToString(),
                    Gravar = true
                }));

        Assert.Equal(
            "simulacao_desconhecida_ou_vencida",
            JsonSerializer.SerializeToElement(resposta.Value)
                .GetProperty("motivo").GetString());
    }

    [Fact]
    public async Task Controller_PerfilMudou_409_ComMotivo()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var simulacao =
            Assert.IsType<SimulacaoPerfilResultado>(
                Assert.IsType<OkObjectResult>(
                    controller.TreinarPerfil(new TreinarPerfilRequest
                    {
                        ClienteId = Cliente,
                        TagName = Tag,
                        Inicio = Inicio,
                        Fim = Fim
                    })).Value);

        await GravarPerfilExistenteAsync(ambiente);

        var resposta =
            Assert.IsType<ConflictObjectResult>(
                controller.TreinarPerfil(new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag,
                    SimulacaoId = simulacao.SimulacaoId,
                    Gravar = true
                }));

        Assert.Equal(
            "perfil_atual_mudou",
            JsonSerializer.SerializeToElement(resposta.Value)
                .GetProperty("motivo").GetString());
    }

    [Theory]
    [InlineData("periodo-com-id")]
    [InlineData("gravar-com-periodo-sem-id")]
    [InlineData("id-sem-gravar")]
    [InlineData("id-gravar-false")]
    [InlineData("id-invalido")]
    [InlineData("id-vazio")]
    [InlineData("id-de-outra-tag")]
    [InlineData("tag-vazia")]
    public async Task Controller_PedidosMalFormados_400_SemBuscarESemGravar(string caso)
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        // Um id válido, de TAG24, para os casos que precisam de um. Criado
        // com a hora real (sem "agora"), porque o controller usa a hora real:
        // com o relógio fixo do teste, o id já estaria vencido (409).
        var idValido =
            ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim)
                .SimulacaoId!;
        var chamadasAntes = ambiente.Historico.Chamadas;

        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var request = caso switch
        {
            "periodo-com-id" => new TreinarPerfilRequest
            {
                ClienteId = Cliente, TagName = Tag, SimulacaoId = idValido,
                Gravar = true, Inicio = Inicio, Fim = Fim
            },
            "gravar-com-periodo-sem-id" => new TreinarPerfilRequest
            {
                ClienteId = Cliente, TagName = Tag, Gravar = true,
                Inicio = Inicio, Fim = Fim
            },
            "id-sem-gravar" => new TreinarPerfilRequest
            {
                ClienteId = Cliente, TagName = Tag, SimulacaoId = idValido
            },
            "id-gravar-false" => new TreinarPerfilRequest
            {
                ClienteId = Cliente, TagName = Tag, SimulacaoId = idValido,
                Gravar = false
            },
            "id-invalido" => new TreinarPerfilRequest
            {
                ClienteId = Cliente, TagName = Tag, SimulacaoId = "abc",
                Gravar = true
            },
            "id-vazio" => new TreinarPerfilRequest
            {
                ClienteId = Cliente, TagName = Tag, SimulacaoId = "",
                Gravar = true
            },
            "id-de-outra-tag" => new TreinarPerfilRequest
            {
                ClienteId = Cliente, TagName = "TAG25", SimulacaoId = idValido,
                Gravar = true
            },
            _ => new TreinarPerfilRequest
            {
                ClienteId = Cliente, TagName = " ", SimulacaoId = idValido,
                Gravar = true
            }
        };

        Assert.IsType<BadRequestObjectResult>(controller.TreinarPerfil(request));

        Assert.Equal(chamadasAntes, ambiente.Historico.Chamadas);
        Assert.Equal(0, ambiente.Historico.ChamadasBuscarHistorico);
        Assert.Equal(0, await ambiente.Contexto.PerfisIa.CountAsync());
    }

    [Fact]
    public async Task Controller_SemPeriodo_ComGravarTrue_SegueOCaminhoDeSempre()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta =
            Assert.IsType<OkObjectResult>(
                controller.TreinarPerfil(new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag,
                    Gravar = true
                }));

        // Mesmas chaves de antes do D2a; Gravar é ignorado ali.
        Assert.Equal(
            new[]
            {
                "mensagem", "ClienteId", "TagName", "Media",
                "DesvioPadrao", "Minimo", "Maximo", "Amplitude",
                "PercentualZeros", "VariacaoMedia", "QuantidadePicos",
                "DataTreinamento"
            },
            JsonSerializer.SerializeToElement(resposta.Value)
                .EnumerateObject().Select(p => p.Name).ToArray());

        Assert.Equal(1, ambiente.Historico.ChamadasBuscarHistorico);
        Assert.Equal(0, ambiente.Historico.Chamadas);
    }

    [Fact]
    public async Task Controller_BridgeSemPontos_400_ComDetalhe_ENao500()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta =
            Assert.IsType<BadRequestObjectResult>(
                controller.TreinarPerfil(new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag,
                    Inicio = Inicio,
                    Fim = Fim
                }));

        var corpo = Assert.IsType<SimulacaoPerfilResultado>(resposta.Value);

        Assert.Single(corpo.Bloqueios);
        Assert.Equal("Nenhuma leitura foi encontrada.", corpo.DetalheBridge);
    }

    // ---------------------------------------------------------------
    // DI e configuração
    // ---------------------------------------------------------------

    [Fact]
    public async Task DI_StoreSingleton_SimulaNumEscopo_EGravaEmOutro()
    {
        await using var conexao = new SqliteConnection("Data Source=:memory:");
        await conexao.OpenAsync();

        var historico = new HistoricoFalso();
        historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseSqlite(conexao));
        services.AddSingleton<IHistoricoService>(historico);
        services.AddSingleton<HistoricoLimpezaService>();
        services.AddOptions<TreinoPerfilOptions>();
        // Mesmos registros de AddIAApiApplicationServices.
        services.AddScoped<PerfilTagService>();
        services.AddSingleton<SimulacaoPerfilStore>();

        await using var provider = services.BuildServiceProvider();

        using (var escopo = provider.CreateScope())
        {
            await escopo.ServiceProvider.GetRequiredService<AppDbContext>()
                .Database.EnsureCreatedAsync();
        }

        string id;

        using (var escopo = provider.CreateScope())
        {
            id = escopo.ServiceProvider.GetRequiredService<PerfilTagService>()
                .SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora)
                .SimulacaoId!;
        }

        Assert.Equal(1, provider.GetRequiredService<SimulacaoPerfilStore>().Quantidade);

        using (var escopo = provider.CreateScope())
        {
            Assert.Equal(
                GravacaoPerfilSimuladoStatus.Gravado,
                escopo.ServiceProvider.GetRequiredService<PerfilTagService>()
                    .GravarPerfilSimulado(Cliente, Tag, Guid.Parse(id), Agora)
                    .Status);
        }
    }

    [Fact]
    public void Options_SimulacaoValidadeMinutos_Padrao15_ELidaDaSecao()
    {
        Assert.Equal(15, new TreinoPerfilOptions().SimulacaoValidadeMinutos);

        var configuracao =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["TreinoPerfil:SimulacaoValidadeMinutos"] = "5"
                    })
                .Build();

        var services = new ServiceCollection();
        services.Configure<TreinoPerfilOptions>(
            configuracao.GetSection(TreinoPerfilOptions.SectionName));

        using var provider = services.BuildServiceProvider();

        Assert.Equal(
            5,
            provider.GetRequiredService<IOptions<TreinoPerfilOptions>>()
                .Value.SimulacaoValidadeMinutos);
    }

    // ---------------------------------------------------------------
    // Apoio
    // ---------------------------------------------------------------

    private static SimulacaoPerfilResultado Simular(PerfilTagService servico) =>
        servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

    private static async Task GravarPerfilExistenteAsync(Ambiente ambiente)
    {
        ambiente.Contexto.PerfisIa.Add(
            PerfilTagSimulacaoPorPeriodoTests.PerfilExistente());
        await ambiente.Contexto.SaveChangesAsync();
        ambiente.Contexto.ChangeTracker.Clear();
    }

    private static void AssertIgualAoCandidato(TagPerfilIa candidato, TagPerfilIa gravado)
    {
        foreach (var propriedade in typeof(TagPerfilIa).GetProperties())
        {
            // Id: o do banco. DataTreinamento: a hora da gravação (17/11).
            if (propriedade.Name is nameof(TagPerfilIa.Id)
                or nameof(TagPerfilIa.DataTreinamento))
            {
                continue;
            }

            Assert.True(
                Equals(propriedade.GetValue(candidato), propriedade.GetValue(gravado)),
                $"{propriedade.Name}: simulado {propriedade.GetValue(candidato)}, " +
                $"gravado {propriedade.GetValue(gravado)}.");
        }
    }

    private static async Task<string> LerPerfisAsync(AppDbContext contexto) =>
        JsonSerializer.Serialize(
            await contexto.PerfisIa.AsNoTracking().OrderBy(p => p.Id).ToListAsync());

    private static object? OutroValor(object? atual, Type tipo)
    {
        var alvo = Nullable.GetUnderlyingType(tipo) ?? tipo;

        return alvo switch
        {
            _ when alvo == typeof(string) => (atual as string ?? "") + "x",
            _ when alvo == typeof(double) => (double)(atual ?? 0d) + 0.125,
            _ when alvo == typeof(int) => (int)(atual ?? 0) + 1,
            _ when alvo == typeof(bool) => !(bool)(atual ?? false),
            _ when alvo == typeof(DateTime) => ((DateTime)(atual ?? default(DateTime))).AddSeconds(1),
            _ => throw new InvalidOperationException(
                $"Tipo sem valor alternativo no teste do carimbo: {tipo}. " +
                "Acrescente aqui e confira se o carimbo o formata de forma estável.")
        };
    }
}
