using System.Reflection;
using System.Text.Json;
using IAApi.Configuration.TreinoPerfil;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IAApi.Tests;

// BACKLOG 37, D2a (27.3a): simulação do treino do perfil por período.
// Tudo offline: SQLite em memória e histórico falso. Não toca o Bridge.
public sealed class PerfilTagSimulacaoPorPeriodoTests
{
    private const string Cliente = "PK2";
    private const string Tag = "TAG24";

    // Período do exemplo da tarefa 27: 24 h, 1 ponto por minuto.
    private static readonly DateTime Inicio =
        new(2026, 11, 12, 15, 0, 0, DateTimeKind.Unspecified);

    private static readonly DateTime Fim =
        Inicio.AddHours(24);

    private static readonly DateTime Agora =
        new(2026, 11, 17, 12, 0, 0, DateTimeKind.Unspecified);

    [Fact]
    public async Task Simular_RecortaInicioFimExclusivo_DescartandoOPontoDoFim()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        // 1.441 pontos: [Inicio, Fim] inclusive, como o Bridge devolve.
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: true);

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Inicio, Fim, Agora);

        Assert.Empty(resultado.Bloqueios);
        Assert.Equal(1441, ambiente.Historico.UltimoRetornoTotal);
        Assert.Equal(1440, resultado.PontosRecebidos);
        Assert.Equal(1440, resultado.Candidato!.TotalRegistrosHistorico);
        Assert.Equal(
            resultado.Candidato.TotalRegistrosUsados,
            resultado.PontosUsados);
        Assert.Equal(
            resultado.Candidato.TotalOutliersRemovidos,
            resultado.PontosRemovidos);
        Assert.Equal(Inicio, resultado.Inicio);
        Assert.Equal(Fim, resultado.Fim);
        Assert.False(resultado.Gravado);
    }

    [Fact]
    public async Task Simular_NuncaGrava_E_DevolvePerfilAtualCompleto()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        ambiente.Contexto.PerfisIa.Add(PerfilExistente());
        await ambiente.Contexto.SaveChangesAsync();
        ambiente.Contexto.ChangeTracker.Clear();

        var antes = await LerPerfisAsync(ambiente.Contexto);

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Inicio, Fim, Agora);

        Assert.Empty(resultado.Bloqueios);
        Assert.False(ambiente.Contexto.ChangeTracker.HasChanges());
        Assert.Empty(ambiente.Contexto.ChangeTracker.Entries());

        var depois = await LerPerfisAsync(ambiente.Contexto);
        Assert.Equal(antes, depois);

        // O perfil atual vem com todas as colunas, inclusive as 4 da detecção.
        Assert.NotNull(resultado.PerfilAtual);
        Assert.Equal(42.5, resultado.PerfilAtual!.Media);
        Assert.Equal(3.25, resultado.PerfilAtual.DesvioPadrao);
        Assert.Equal(0.8, resultado.PerfilAtual.VariacaoMinimaRelevante);
        Assert.Equal(77.0, resultado.PerfilAtual.ConfiancaDeadband);
        Assert.NotEqual(
            resultado.PerfilAtual.Media,
            resultado.Candidato!.Media);
    }

    [Fact]
    public async Task Simular_SemPerfilAtual_NaoCriaLinhaEPerfilAtualFicaNulo()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Inicio, Fim, Agora);

        Assert.Empty(resultado.Bloqueios);
        Assert.Null(resultado.PerfilAtual);
        Assert.NotNull(resultado.Candidato);
        Assert.Equal(0, await ambiente.Contexto.PerfisIa.CountAsync());
    }

    [Fact]
    public async Task Simular_Candidato_EIgualAoPerfilQueOTreinoGravaria()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var simulado =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Inicio, Fim, Agora).Candidato!;

        // O treino de sempre, sobre exatamente os mesmos pontos.
        ambiente.Servico.TreinarPerfil(Cliente, Tag);

        var gravado =
            await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync();

        foreach (var propriedade in typeof(TagPerfilIa).GetProperties())
        {
            if (propriedade.Name is nameof(TagPerfilIa.Id)
                or nameof(TagPerfilIa.DataTreinamento))
            {
                continue;
            }

            Assert.Equal(
                propriedade.GetValue(gravado),
                propriedade.GetValue(simulado));
        }
    }

    [Theory]
    [InlineData(720, true)]
    [InlineData(719, false)]
    public async Task Simular_MinimoDePontos_720Passa_719Bloqueia(
        int pontos,
        bool passa)
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(
            Inicio,
            Inicio.AddMinutes(pontos),
            incluirFim: false);

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Inicio, Fim, Agora);

        Assert.Equal(pontos, resultado.PontosRecebidos);

        if (passa)
        {
            Assert.Empty(resultado.Bloqueios);
            Assert.NotNull(resultado.Candidato);
        }
        else
        {
            Assert.Single(resultado.Bloqueios);
            Assert.Null(resultado.Candidato);
            Assert.Null(resultado.PerfilAtual);
        }
    }

    [Theory]
    [InlineData("invertido")]
    [InlineData("igual")]
    [InlineData("futuro")]
    [InlineData("oito-dias")]
    public async Task Simular_BloqueiosDeEntrada_NaoBuscamNoBridge(string caso)
    {
        await using var ambiente = await Ambiente.CriarAsync();

        var (inicio, fim) = caso switch
        {
            "invertido" => (Fim, Inicio),
            "igual" => (Inicio, Inicio),
            "futuro" => (Agora.AddHours(-1), Agora.AddMinutes(1)),
            _ => (Inicio, Inicio.AddDays(8))
        };

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, inicio, fim, Agora);

        Assert.Single(resultado.Bloqueios);
        Assert.Null(resultado.PontosRecebidos);
        Assert.Null(resultado.Candidato);
        Assert.Equal(0, ambiente.Historico.Chamadas);
    }

    [Fact]
    public async Task Simular_FimIgualAAgora_ESeteDiasExatos_SaoPermitidos()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        var inicio = Agora.AddDays(-7);

        ambiente.Historico.AdicionarSerie(
            inicio,
            Agora,
            incluirFim: false,
            passoMinutos: 10);

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, inicio, Agora, Agora);

        Assert.Empty(resultado.Bloqueios);
        Assert.Equal(1008, resultado.PontosRecebidos);
    }

    [Fact]
    public async Task Simular_UsaOsLimitesDaConfiguracao()
    {
        await using var ambiente = await Ambiente.CriarAsync(
            new TreinoPerfilLimites
            {
                DuracaoMaximaDias = 1,
                PontosMinimos = 100
            });

        ambiente.Historico.AdicionarSerie(
            Inicio,
            Inicio.AddMinutes(100),
            incluirFim: false);

        var curto =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Inicio, Inicio.AddMinutes(100), Agora);

        Assert.Empty(curto.Bloqueios);

        var longo =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Inicio, Inicio.AddDays(2), Agora);

        Assert.Single(longo.Bloqueios);
    }

    [Fact]
    public void NormalizarParaHorarioLocal_ConverteUtc_EMantemLocalESemFuso()
    {
        var utc = new DateTime(2026, 11, 12, 18, 0, 0, DateTimeKind.Utc);
        var esperado = utc.ToLocalTime();

        var convertido = PerfilTagService.NormalizarParaHorarioLocal(utc);

        Assert.Equal(esperado.Ticks, convertido.Ticks);
        Assert.Equal(DateTimeKind.Unspecified, convertido.Kind);

        var local = new DateTime(2026, 11, 12, 15, 0, 0, DateTimeKind.Local);
        var mantido = PerfilTagService.NormalizarParaHorarioLocal(local);

        Assert.Equal(local.Ticks, mantido.Ticks);
        Assert.Equal(DateTimeKind.Unspecified, mantido.Kind);

        var semFuso = new DateTime(2026, 11, 12, 15, 0, 0);
        var igual = PerfilTagService.NormalizarParaHorarioLocal(semFuso);

        Assert.Equal(semFuso.Ticks, igual.Ticks);
        Assert.Equal(DateTimeKind.Unspecified, igual.Kind);
    }

    [Fact]
    public void Json_ComZ_ComOffset_ESemFuso_ChegaAoMesmoHorarioLocal()
    {
        const string corpo = """
            {
              "clienteId": "PK2",
              "tagName": "TAG24",
              "inicio": "2026-11-12T18:00:00Z",
              "fim": "2026-11-13T15:00:00-03:00"
            }
            """;

        var requisicao =
            JsonSerializer.Deserialize<TreinarPerfilRequest>(
                corpo,
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        var inicio =
            PerfilTagService.NormalizarParaHorarioLocal(
                requisicao.Inicio!.Value);

        var fim =
            PerfilTagService.NormalizarParaHorarioLocal(
                requisicao.Fim!.Value);

        // Mesmo instante, convertido para o horário local deste PC.
        Assert.Equal(
            DateTimeOffset.Parse("2026-11-12T18:00:00Z").LocalDateTime.Ticks,
            inicio.Ticks);

        Assert.Equal(
            DateTimeOffset.Parse("2026-11-13T15:00:00-03:00").LocalDateTime.Ticks,
            fim.Ticks);

        const string semFuso = """
            { "inicio": "2026-11-12T15:00:00", "fim": "2026-11-13T15:00:00" }
            """;

        var naive =
            JsonSerializer.Deserialize<TreinarPerfilRequest>(
                semFuso,
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        Assert.Equal(
            Inicio.Ticks,
            PerfilTagService.NormalizarParaHorarioLocal(
                naive.Inicio!.Value).Ticks);
    }

    [Fact]
    public async Task Controller_SemPeriodo_SegueOCaminhoDeSempreEGrava()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var controller =
            new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resultado =
            Assert.IsType<OkObjectResult>(
                controller.TreinarPerfil(
                    new TreinarPerfilRequest
                    {
                        ClienteId = Cliente,
                        TagName = Tag
                    }));

        // Contrato de resposta de hoje, campo a campo.
        var chaves =
            JsonSerializer.SerializeToElement(resultado.Value)
                .EnumerateObject()
                .Select(p => p.Name)
                .ToArray();

        Assert.Equal(
            new[]
            {
                "mensagem", "ClienteId", "TagName", "Media",
                "DesvioPadrao", "Minimo", "Maximo", "Amplitude",
                "PercentualZeros", "VariacaoMedia", "QuantidadePicos",
                "DataTreinamento"
            },
            chaves);

        Assert.Equal(1, await ambiente.Contexto.PerfisIa.CountAsync());
        Assert.Equal(1, ambiente.Historico.ChamadasBuscarHistorico);
        Assert.Equal(0, ambiente.Historico.Chamadas);
    }

    [Fact]
    public async Task Controller_ComPeriodo_Simula_NaoGravaEDevolve200()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var controller =
            new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resultado =
            Assert.IsType<OkObjectResult>(
                controller.TreinarPerfil(
                    new TreinarPerfilRequest
                    {
                        ClienteId = Cliente,
                        TagName = Tag,
                        Inicio = Inicio,
                        Fim = Fim
                    }));

        var corpo = Assert.IsType<SimulacaoPerfilResultado>(resultado.Value);

        Assert.False(corpo.Gravado);
        Assert.Equal(1440, corpo.PontosRecebidos);
        Assert.Equal(0, await ambiente.Contexto.PerfisIa.CountAsync());
        Assert.Equal(0, ambiente.Historico.ChamadasBuscarHistorico);
    }

    [Fact]
    public async Task Controller_ComBloqueio_Devolve400ComOMesmoCorpo()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        var controller =
            new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resultado =
            Assert.IsType<BadRequestObjectResult>(
                controller.TreinarPerfil(
                    new TreinarPerfilRequest
                    {
                        ClienteId = Cliente,
                        TagName = Tag,
                        Inicio = Fim,
                        Fim = Inicio
                    }));

        var corpo = Assert.IsType<SimulacaoPerfilResultado>(resultado.Value);

        Assert.Single(corpo.Bloqueios);
        Assert.Null(corpo.Candidato);
    }

    [Fact]
    public async Task Controller_SoInicioOuSoFim_Ou_SemTag_Devolve400SemBuscar()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        var controller =
            new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        Assert.IsType<BadRequestObjectResult>(
            controller.TreinarPerfil(
                new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag,
                    Inicio = Inicio
                }));

        Assert.IsType<BadRequestObjectResult>(
            controller.TreinarPerfil(
                new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag,
                    Fim = Fim
                }));

        Assert.IsType<BadRequestObjectResult>(
            controller.TreinarPerfil(
                new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = " ",
                    Inicio = Inicio,
                    Fim = Fim
                }));

        Assert.Equal(0, ambiente.Historico.Chamadas);
        Assert.Equal(0, ambiente.Historico.ChamadasBuscarHistorico);
    }

    [Fact]
    public void Options_SemSecao_UsaPadroes_ComSecao_Le7dEPontos()
    {
        var padrao =
            new TreinoPerfilOptions().Limites;

        Assert.Equal(7, padrao.DuracaoMaximaDias);
        Assert.Equal(720, padrao.PontosMinimos);

        var configuracao =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["TreinoPerfil:Limites:DuracaoMaximaDias"] = "3",
                        ["TreinoPerfil:Limites:PontosMinimos"] = "500"
                    })
                .Build();

        var services = new ServiceCollection();
        services.Configure<TreinoPerfilOptions>(
            configuracao.GetSection(TreinoPerfilOptions.SectionName));

        using var provider = services.BuildServiceProvider();

        var lido =
            provider.GetRequiredService<IOptions<TreinoPerfilOptions>>()
                .Value.Limites;

        Assert.Equal(3, lido.DuracaoMaximaDias);
        Assert.Equal(500, lido.PontosMinimos);
    }

    [Fact]
    public void TreinoPerfilOptions_SoOPerfilTagServiceDependeDela()
    {
        // A detecção não pode ler a seção TreinoPerfil (PLANO_PRODUTO §9.2).
        var alvo = typeof(IOptions<TreinoPerfilOptions>);

        var dependentes =
            typeof(PerfilTagService).Assembly
                .GetTypes()
                .Where(tipo =>
                    tipo.GetConstructors(
                            BindingFlags.Public |
                            BindingFlags.NonPublic |
                            BindingFlags.Instance)
                        .Any(ctor =>
                            ctor.GetParameters()
                                .Any(p => p.ParameterType == alvo)))
                .Select(tipo => tipo.Name)
                .ToArray();

        Assert.Equal(new[] { nameof(PerfilTagService) }, dependentes);
    }

    internal static TagPerfilIa PerfilExistente() =>
        new()
        {
            ClienteId = Cliente,
            TagName = Tag,
            Media = 42.5,
            DesvioPadrao = 3.25,
            Minimo = 30,
            Maximo = 55,
            Amplitude = 25,
            PercentualZeros = 1.5,
            VariacaoMedia = 0.4,
            QuantidadePicos = 3,
            TotalRegistrosHistorico = 200,
            TotalRegistrosUsados = 190,
            TotalOutliersRemovidos = 10,
            VariacaoMinimaRelevante = 0.8,
            DeadbandSugerido = 0.8,
            ConfiancaDeadband = 77.0,
            VariacaoMinimaCalculadaAutomaticamente = true,
            JustificativaDeadbandSugerido = "perfil de ensaio",
            DataTreinamento = new DateTime(2026, 10, 30, 10, 0, 0)
        };

    private static async Task<string> LerPerfisAsync(AppDbContext contexto) =>
        JsonSerializer.Serialize(
            await contexto.PerfisIa.AsNoTracking().OrderBy(p => p.Id).ToListAsync());

    // Reaproveitado pelos testes do D2b-1 (PerfilTagGravacaoSimuladaTests).
    internal sealed class Ambiente : IAsyncDisposable
    {
        private readonly SqliteConnection _conexao;
        private readonly IOptions<TreinoPerfilOptions>? _opcoes;

        private Ambiente(
            SqliteConnection conexao,
            AppDbContext contexto,
            HistoricoFalso historico,
            IOptions<TreinoPerfilOptions>? opcoes,
            SimulacaoPerfilStore? simulacoes)
        {
            _conexao = conexao;
            _opcoes = opcoes;
            Contexto = contexto;
            Historico = historico;
            Servico = NovoServico(simulacoes);
        }

        public AppDbContext Contexto { get; }

        public HistoricoFalso Historico { get; }

        public PerfilTagService Servico { get; }

        // D2b-1: outro serviço sobre o mesmo banco e o mesmo histórico, com
        // outro store (por exemplo, um store novo imita o reinício da API).
        public PerfilTagService NovoServico(
            SimulacaoPerfilStore? simulacoes) =>
            new(
                Historico,
                Contexto,
                new HistoricoLimpezaService(),
                _opcoes,
                simulacoes);

        public static async Task<Ambiente> CriarAsync(
            TreinoPerfilLimites? limites = null,
            SimulacaoPerfilStore? simulacoes = null,
            int? simulacaoValidadeMinutos = null,
            // D2b-2: opções completas (por exemplo, LimitesPorCliente).
            // Quando informadas, valem no lugar das duas acima.
            TreinoPerfilOptions? opcoesCompletas = null)
        {
            var conexao = new SqliteConnection("Data Source=:memory:");
            await conexao.OpenAsync();

            var contexto =
                new AppDbContext(
                    new DbContextOptionsBuilder<AppDbContext>()
                        .UseSqlite(conexao)
                        .Options);

            await contexto.Database.EnsureCreatedAsync();

            var historico = new HistoricoFalso();

            IOptions<TreinoPerfilOptions>? opcoes = null;

            if (opcoesCompletas is not null)
            {
                opcoes = Options.Create(opcoesCompletas);
            }
            else if (limites is not null ||
                simulacaoValidadeMinutos.HasValue)
            {
                var valores = new TreinoPerfilOptions();

                if (limites is not null)
                {
                    valores.Limites = limites;
                }

                if (simulacaoValidadeMinutos.HasValue)
                {
                    valores.SimulacaoValidadeMinutos =
                        simulacaoValidadeMinutos.Value;
                }

                opcoes = Options.Create(valores);
            }

            return new Ambiente(
                conexao, contexto, historico, opcoes, simulacoes);
        }

        public async ValueTask DisposeAsync()
        {
            await Contexto.DisposeAsync();
            await _conexao.DisposeAsync();
        }
    }

    // Imita o Bridge: período com início e fim inclusivos, e erro quando
    // não há nenhum ponto. Série determinística com oscilação e um pico.
    internal sealed class HistoricoFalso : IHistoricoService
    {
        private readonly List<LeituraBruta> _leituras = [];

        public int Chamadas { get; private set; }

        public int ChamadasBuscarHistorico { get; private set; }

        public int UltimoRetornoTotal { get; private set; }

        public void AdicionarSerie(
            DateTime inicio,
            DateTime fim,
            bool incluirFim,
            int passoMinutos = 1)
        {
            var indice = 0;

            for (var t = inicio;
                 incluirFim ? t <= fim : t < fim;
                 t = t.AddMinutes(passoMinutos))
            {
                var valor =
                    50.0 +
                    5.0 * Math.Sin(indice / 17.0) +
                    (indice % 7) * 0.3;

                _leituras.Add(
                    new LeituraBruta
                    {
                        DataHora = t,
                        Valor = (float)valor
                    });

                indice++;
            }
        }

        // D2b-2: leituras quaisquer (zeros, buracos, trechos constantes).
        public void AdicionarLeituras(
            IEnumerable<LeituraBruta> leituras) =>
            _leituras.AddRange(leituras);

        public List<LeituraBruta> BuscarHistorico(
            string clienteId,
            string tagName,
            string tipoTag)
        {
            ChamadasBuscarHistorico++;
            return [.. _leituras];
        }

        public List<LeituraBruta> BuscarHistoricoPorPeriodo(
            string clienteId,
            string tagName,
            DateTime inicio,
            DateTime fim)
        {
            Chamadas++;

            var resultado =
                _leituras
                    .Where(l => l.DataHora >= inicio && l.DataHora <= fim)
                    .ToList();

            UltimoRetornoTotal = resultado.Count;

            if (resultado.Count == 0)
            {
                throw new InvalidOperationException(
                    "Nenhuma leitura foi encontrada.");
            }

            return resultado;
        }
    }
}
