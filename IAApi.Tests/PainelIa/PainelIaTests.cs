using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.PainelIa;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace IAApi.Tests.PainelIa;

/// <summary>
/// Painel "Configuração da IA" (Docs/CONTRATO_TELAS_DEMO.md, B). Offline: a
/// configuração passa pelo registro real da DI; banco SQLite em memória.
/// </summary>
public sealed class PainelIaTests
{
    private const string Cli = "CLI";
    private static readonly DateTime Agora = new(2026, 12, 7, 9, 45, 0);

    [Fact]
    public async Task SemTagNenhuma_200_ComDetectoresEContagensZero()
    {
        await using var amb = await Ambiente.CriarAsync([]);

        var ok = Assert.IsType<OkObjectResult>(await new ConfiguracaoIAController(amb.Contexto).Painel(Cli, amb.Servico()));
        var p = Assert.IsType<global::PainelIa>(ok.Value);

        Assert.Equal(Cli, p.ClienteId);
        Assert.Equal(13, p.Resumo.DetectoresTotal);
        Assert.Equal(6, p.Resumo.DetectoresLigados);
        Assert.Equal(0, p.Resumo.TagsMonitoradas);
        Assert.All(p.Chaves, c => Assert.False(c.Ligada));
        // Só leitura: diferente do GET antigo, não cria linha de configuração.
        Assert.Empty(await amb.Contexto.ConfiguracoesIA.ToListAsync());
    }

    [Fact]
    public async Task Detectores_IdsContratados_PesosELimitesDaConfiguracaoLida()
    {
        await using var amb = await Ambiente.CriarAsync(new()
        {
            ["AnomalyDetection:ZScoreWeight"] = "0.15", ["AnomalyDetection:MadWeight"] = "0.15",
            ["AnomalyDetection:EwmaWeight"] = "0.15", ["AnomalyDetection:RateOfChangeWeight"] = "0.10",
            ["AnomalyDetection:PersistenceWeight"] = "0.10", ["AnomalyDetection:LevelShiftWeight"] = "0.10",
            ["AnomalyDetection:IsolationForest:Weight"] = "0.25", ["AnomalyDetection:ZScoreThreshold"] = "2.5",
            ["AnomalyDetection:EnsembleThreshold"] = "55", ["Bridge:HorasHistorico"] = "12"
        });

        var p = await amb.Servico().ObterAsync(Cli, Agora);

        Assert.Equal(
            ["zScore", "mad", "ewma", "rateOfChange", "persistence", "levelShift", "isolationForest",
             "valorCongelado", "contadorVida", "estadoEquipamento", "faixaValida", "balancoMassa", "relacaoTags"],
            p.Detectores.Select(d => d.Id));
        Assert.Equal([15.0, 15, 15, 10, 10, 10, 25], p.Detectores.Where(d => d.Grupo == "media").Select(d => d.PesoPercentual!.Value));
        Assert.All(p.Detectores.Where(d => d.Grupo == "regra"), d => Assert.Null(d.Peso));
        var limite = p.Detectores[0].Parametros.Single();
        Assert.Equal(("limite", 2.5, "2,5 desvios"), (limite.Tipo, (double)limite.Valor, limite.Texto));
        Assert.Equal("80 %", p.Detectores.Single(d => d.Id == "levelShift").Parametros.Single(x => x.Id == "levelShiftMinimumConsistency").Texto);
        Assert.Equal(["55 de 100", "Sim", "12 h", "1 min"], p.Decisao.Select(d => d.Texto));
        Assert.Equal(Agora, p.GeradoEm);

        // Cada item tem descrição.
        Assert.All(p.Detectores, d => Assert.NotEmpty(d.Descricao));
        Assert.All(p.Detectores.SelectMany(d => d.Parametros).Concat(p.Decisao), x => Assert.NotEmpty(x.Descricao));
        Assert.All(p.Chaves, c => Assert.NotEmpty(c.Descricao));
    }

    [Fact]
    public async Task Regras_LigadaDesligadaForaDaLista_EChaves()
    {
        await using var amb = await Ambiente.CriarAsync(new()
        {
            ["AnomalyDetection:FaixaValida:Habilitado"] = "true", ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = "cli",
            ["AnomalyDetection:BalancoMassa:Habilitado"] = "true", ["AnomalyDetection:BalancoMassa:ClientesHabilitados:0"] = "OUTRO",
            ["AnomalyDetection:HistoricoCausal:Habilitado"] = "true", ["AnomalyDetection:RegimeCombinado:Habilitado"] = "true"
        });

        var p = await amb.Servico().ObterAsync(Cli, Agora);

        DetectorPainelIa D(string id) => p.Detectores.Single(d => d.Id == id);
        Assert.Equal((true, null), (D("faixaValida").Ligado, D("faixaValida").MotivoDesligado));
        Assert.Equal((false, "cliente_fora_da_lista"), (D("balancoMassa").Ligado, D("balancoMassa").MotivoDesligado));
        Assert.Equal((false, "chave_desligada"), (D("relacaoTags").Ligado, D("relacaoTags").MotivoDesligado));
        Assert.Equal((false, "sem_modelo_treinado"), (D("isolationForest").Ligado, D("isolationForest").MotivoDesligado));
        Assert.Equal(["historicoCausal", "regimeCombinado"], p.Chaves.Where(c => c.Ligada).Select(c => c.Id));
        Assert.Equal(7, p.Resumo.DetectoresLigados);
    }

    [Fact]
    public async Task Contagens_SoDoCliente_SoAtivas_EClienteSemDiferenciarMaiusculas()
    {
        await using var amb = await Ambiente.CriarAsync([]);
        var c = amb.Contexto;
        c.TagsIaConfig.AddRange(
            new TagIaConfig { ClienteId = Cli, TagName = "CLI.A", SomenteEvidenciaIndependente = true },
            new TagIaConfig { ClienteId = Cli, TagName = "CLI.B" },
            new TagIaConfig { ClienteId = Cli, TagName = "CLI.PARADA", IaAtiva = false },
            new TagIaConfig { ClienteId = "CLI2", TagName = "CLI2.A" });
        c.PerfisIa.AddRange(
            new TagPerfilIa { ClienteId = Cli, TagName = "CLI.A" },
            new TagPerfilIa { ClienteId = Cli, TagName = "CLI.PARADA" },
            new TagPerfilIa { ClienteId = "CLI2", TagName = "CLI2.A" });
        c.TagsRegimesOperacionaisIa.Add(new TagRegimeOperacionalIa { ClienteId = Cli, TagName = "CLI.B", TagRegime = "CLI.A" });
        c.TagsFaixasValidasIa.AddRange(
            new TagFaixaValidaIa { ClienteId = Cli, TagName = "CLI.A", Minimo = 0, Maximo = 1 },
            new TagFaixaValidaIa { ClienteId = Cli, TagName = "CLI.B", Minimo = 0, Maximo = 1, Ativo = false },
            new TagFaixaValidaIa { ClienteId = "CLI2", TagName = "CLI2.A", Minimo = 0, Maximo = 1 });
        foreach (var nome in new[] { "r1", "r2" })
            c.TagsRelacoesIa.Add(new TagRelacaoIa
            {
                ClienteId = Cli, TagName = "CLI.A", Nome = nome, Entradas = "CLI.B=1", Sigma1Minuto = 1, ToleranciaDesvio = 1, Multiplicador = 6
            });
        await c.SaveChangesAsync();
        var modelo = amb.Modelos.ObterCaminhoModelo(Cli, "CLI.A");
        Directory.CreateDirectory(Path.GetDirectoryName(modelo)!);
        await File.WriteAllTextAsync(modelo, "{}");

        var p = await amb.Servico().ObterAsync("cli", Agora);

        Assert.Equal(Cli, p.ClienteId);
        var r = p.Resumo;
        Assert.Equal((2, 1, 1, 1, 2), (r.TagsMonitoradas, r.TagsComPerfil, r.TagsComRegime, r.TagsSomenteRegras, r.RelacoesAtivas));
        int? Tags(string id) => p.Detectores.Single(d => d.Id == id).TagsComRegra;
        Assert.Equal(1, Tags("faixaValida"));
        Assert.Equal(1, Tags("relacaoTags"));
        Assert.Equal(1, Tags("isolationForest"));
        Assert.Null(Tags("valorCongelado"));
        Assert.Null(Tags("zScore"));
        Assert.True(p.Detectores.Single(d => d.Id == "isolationForest").Ligado);
    }

    private sealed class Ambiente : IAsyncDisposable
    {
        private SqliteConnection _conexao = null!;
        private ServiceProvider _provider = null!;
        private string _pasta = "";

        public AppDbContext Contexto { get; private set; } = null!;

        public IsolationForestPersistenceService Modelos => _provider.GetRequiredService<IsolationForestPersistenceService>();

        public static async Task<Ambiente> CriarAsync(Dictionary<string, string?> valores)
        {
            var amb = new Ambiente { _conexao = new SqliteConnection("Data Source=:memory:") };
            await amb._conexao.OpenAsync();
            amb.Contexto = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(amb._conexao).Options);
            await amb.Contexto.Database.MigrateAsync();
            amb._pasta = Directory.CreateTempSubdirectory("painel-ia-").FullName;

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddSingleton<IWebHostEnvironment>(new AmbienteWeb(amb._pasta));
            services.AddSingleton(amb.Contexto);
            services.AddAnomalyDetectionConfiguration(configuration);
            services.AddIsolationForestServices(configuration);
            services.AddSingleton<PainelIaService>();
            amb._provider = services.BuildServiceProvider();
            return amb;
        }

        public PainelIaService Servico() => _provider.GetRequiredService<PainelIaService>();

        public async ValueTask DisposeAsync()
        {
            await _provider.DisposeAsync();
            await Contexto.DisposeAsync();
            await _conexao.DisposeAsync();
            Directory.Delete(_pasta, recursive: true);
        }
    }

    private sealed class AmbienteWeb(string raiz) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = raiz;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "teste";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = raiz;
        public string EnvironmentName { get; set; } = "Test";
    }
}
