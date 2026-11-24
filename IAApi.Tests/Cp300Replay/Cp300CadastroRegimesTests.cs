using System.Security.Cryptography;
using IAApi.Cp300OfflineReplay;
using IAApi.Services.AnomalyDetection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

/// <summary>
/// RC-12: subcomando cadastrar-regimes (carga unica dos regimes do PK2 iguais
/// a "combr"). Cada teste cria um SQLite TEMPORARIO com a cadeia de migrations;
/// nenhum banco real e aberto, nada fala com a API ou o Bridge.
/// </summary>
public sealed class Cp300CadastroRegimesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "IAApi-Cp300Cadastro-Tests", Guid.NewGuid().ToString("N"));

    public Cp300CadastroRegimesTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    // Exatamente os argumentos da 27.2 com a combr (manifesto de
    // dados/27_2/medicao_20261118_143225_combr) e da RC-11 (§7.1).
    private static readonly string[] RegimesCombr =
    [
        "TAG27=TAG42+TAG43+TAG46", "TAG29=TAG42+TAG43+TAG46", "TAG31=TAG42+TAG43+TAG46",
        "TAG28=TAG43+TAG42+TAG46", "TAG30=TAG43+TAG42+TAG46", "TAG32=TAG43+TAG42+TAG46",
        "TAG26=TAG45", "TAG24=TAG46"
    ];

    private static readonly string[] MapasCombr = ["TAG42=2:2;*:0", "TAG43=2:2;*:0", "TAG46=380:380;*:450"];

    private const string Bomba = "2:2;*:0";
    private const string SetPoint = "380:380;*:450";

    // Configuracao alvo de PLANO_REGIME_COMBINADO.md §6.2 + TAG24/TAG26 da combr,
    // com os padroes do modelo; TAG24 sem mapa (1 componente; decisao da RC-12).
    private static readonly string[] Esperado =
    [
        "PK2 TAG24 <- TAG46 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1=(sem)",
        "PK2 TAG26 <- TAG45 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1=(sem)",
        $"PK2 TAG27 <- TAG42+TAG43+TAG46 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1={Bomba} 2={Bomba}(tol 0.001) 3={SetPoint}(tol 0.001)",
        $"PK2 TAG28 <- TAG43+TAG42+TAG46 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1={Bomba} 2={Bomba}(tol 0.001) 3={SetPoint}(tol 0.001)",
        $"PK2 TAG29 <- TAG42+TAG43+TAG46 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1={Bomba} 2={Bomba}(tol 0.001) 3={SetPoint}(tol 0.001)",
        $"PK2 TAG30 <- TAG43+TAG42+TAG46 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1={Bomba} 2={Bomba}(tol 0.001) 3={SetPoint}(tol 0.001)",
        $"PK2 TAG31 <- TAG42+TAG43+TAG46 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1={Bomba} 2={Bomba}(tol 0.001) 3={SetPoint}(tol 0.001)",
        $"PK2 TAG32 <- TAG43+TAG42+TAG46 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1={Bomba} 2={Bomba}(tol 0.001) 3={SetPoint}(tol 0.001)"
    ];

    // ------------------------------------------------------------------
    // Cadastrar
    // ------------------------------------------------------------------

    [Fact]
    public async Task Simulacao_NaoGravaNada_EMostraAs8Configuracoes()
    {
        var banco = CriarBanco();
        var hashAntes = Hash(banco);
        var log = new StringWriter();

        var resultado = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, log: log));

        Assert.False(resultado.Gravado);
        Assert.Empty(resultado.Antes);
        Assert.Equal(Esperado, resultado.Planejado.Select(c => c.Descrever()));
        Assert.Empty(resultado.Depois);
        Assert.Equal(hashAntes, Hash(banco));
        Assert.Equal(0, ContarRegimes(banco));
        Assert.Contains("SIMULACAO: nada foi gravado", log.ToString());
        Assert.Contains("AVISO Regime TAG24: 1 componente; o mapa de TAG46 nao sera gravado", log.ToString());
    }

    [Fact]
    public async Task Gravar_CombrCompleta_8ConfiguracoesE12Componentes_IguaisAoPlanoDoReplay()
    {
        var banco = CriarBanco();
        var log = new StringWriter();

        var resultado = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true, log: log));

        Assert.True(resultado.Gravado);
        Assert.Equal(Esperado, resultado.Depois.Select(c => c.Descrever()));
        Assert.Contains("GRAVADO: Cadastrar no cliente PK2 (8 configuracao(oes), 12 componente(s) agora)", log.ToString());

        // Lido de novo, numa conexao nova, direto das tabelas.
        await using var db = Contexto(banco);
        var linhas = await db.TagsRegimesOperacionaisIa.AsNoTracking().OrderBy(c => c.TagName).ToListAsync();
        Assert.Equal(8, linhas.Count);
        Assert.All(linhas, c =>
        {
            Assert.Equal("PK2", c.ClienteId);
            Assert.True(c.Ativo);
            Assert.Equal(0, c.LagMinutos);
            Assert.Equal(2, c.ToleranciaAlinhamentoMinutos);
            Assert.Equal(0.001, c.ToleranciaEstado);
            Assert.Equal(30, c.MinimoAmostrasPorRegime);
            Assert.Null(c.DataAtualizacao);
        });
        var componentes = await db.TagsRegimesComponentesIa.AsNoTracking().ToListAsync();
        Assert.Equal(12, componentes.Count);
        var tag30 = linhas.Single(c => c.TagName == "TAG30");
        Assert.Equal("TAG43", tag30.TagRegime);
        Assert.Equal(
            new[] { (2, "TAG42", Bomba), (3, "TAG46", SetPoint) },
            componentes.Where(c => c.ConfiguracaoId == tag30.Id).OrderBy(c => c.Ordem)
                .Select(c => (c.Ordem, c.TagRegime, c.MapaEstados!)));
    }

    /// <summary>Tags do PK2 como estao no ia_config.db e no Bridge (conferido na copia em 18/11).</summary>
    private static readonly string[] TagsPk2ComPrefixo = Enumerable.Range(22, 12).Select(n => $"PK2.TAG{n}").ToArray();

    [Fact]
    public async Task Gravar_BancoComNomesPK2Prefixados_ComponentesEMapasGanhamOPrefixo_MesmosArgumentosDaCombr()
    {
        var banco = CriarBanco(tagsPk2: TagsPk2ComPrefixo);
        var log = new StringWriter();

        var resultado = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true, log: log));

        Assert.True(resultado.Gravado);
        Assert.Equal(EsperadoComPrefixo(), resultado.Depois.Select(c => c.Descrever()));
        Assert.Contains("usam o prefixo 'PK2.'", log.ToString());
        Assert.Contains("AVISO Regime PK2.TAG24: 1 componente; o mapa de PK2.TAG46 nao sera gravado", log.ToString());
        await using var db = Contexto(banco);
        Assert.Equal(
            new[] { "PK2.TAG42", "PK2.TAG43", "PK2.TAG45", "PK2.TAG46" },
            (await db.TagsRegimesOperacionaisIa.AsNoTracking().Select(c => c.TagRegime).ToListAsync())
                .Concat(await db.TagsRegimesComponentesIa.AsNoTracking().Select(c => c.TagRegime).ToListAsync())
                .Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Gravar_RecusaTagsAnalisadasComEsemPrefixoMisturadas()
    {
        var banco = CriarBanco(tagsPk2: ["PK2.TAG27", "TAG29"]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true,
                regimes: ["TAG27=TAG42+TAG43+TAG46", "TAG29=TAG42+TAG43+TAG46"], mapas: [])));

        Assert.Contains("misturam nomes com e sem o prefixo PK2.", ex.Message);
        Assert.Equal(0, ContarRegimes(banco));
    }

    [Theory]
    [InlineData("PK2.TAG29", new[] { "PK2.TAG42", "PK2.TAG43", "PK2.TAG46" }, "PK2.TAG42=2|PK2.TAG43=0|PK2.TAG46=450")]
    [InlineData("PK2.TAG30", new[] { "PK2.TAG43", "PK2.TAG42", "PK2.TAG46" }, "PK2.TAG43=0|PK2.TAG42=2|PK2.TAG46=450")]
    [InlineData("PK2.TAG24", new[] { "PK2.TAG46" }, null)]
    public async Task Provider_ChaveLigada_LeAsLinhasGravadasComPrefixo(string tag, string[] consultas, string? chave)
    {
        var banco = CriarBanco(tagsPk2: TagsPk2ComPrefixo);
        await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true));

        await using var db = Contexto(banco);
        var historico = new HistoricoFalso();
        var resolucao = Provider(db, historico, chaveLigada: true).Resolve("PK2", tag, Alvo(), Minuto(41));

        Assert.True(resolucao.Applied, resolucao.Reason);
        Assert.Equal(40, resolucao.SelectedSamples);
        Assert.Equal(chave, resolucao.CurrentRegimeKey);
        Assert.Equal(consultas, historico.Consultas);
    }

    private static IEnumerable<string> EsperadoComPrefixo() =>
        Esperado.Select(l => "PK2 " + l["PK2 ".Length..].Replace("TAG", "PK2.TAG", StringComparison.Ordinal));

    [Fact]
    public async Task Gravar_NaoTocaEmOutroCliente_EResolveAGrafiaDaTagPeloBanco()
    {
        var banco = CriarBanco(tagsPk2: ["tag22", "TAG24", "TAG26", "TAG27", "TAG28", "TAG29", "TAG30", "TAG31", "TAG32"]);
        await using (var db = Contexto(banco))
        {
            db.TagsRegimesOperacionaisIa.Add(new TagRegimeOperacionalIa { ClienteId = "PK7", TagName = "TAG10", TagRegime = "TAG11" });
            await db.SaveChangesAsync();
        }

        var resultado = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true,
            regimes: ["tag22=TAG46"], mapas: []));

        Assert.True(resultado.Gravado);
        // A grafia gravada e a do TagsIaConfig (o provider compara exato).
        Assert.Equal("tag22", Assert.Single(resultado.Depois).TagName);
        await using var conferencia = Contexto(banco);
        var pk7 = await conferencia.TagsRegimesOperacionaisIa.AsNoTracking().SingleAsync(c => c.ClienteId == "PK7");
        Assert.Equal("TAG11", pk7.TagRegime);
        Assert.True(pk7.Ativo);
    }

    [Fact]
    public async Task Gravar_RecusaSeOClienteJaTemRegime_SemDiferenciarCaixa_ENaoGrava()
    {
        var banco = CriarBanco();
        await using (var db = Contexto(banco))
        {
            db.TagsRegimesOperacionaisIa.Add(new TagRegimeOperacionalIa { ClienteId = "pk2", TagName = "TAG99", TagRegime = "TAG42" });
            await db.SaveChangesAsync();
        }

        var hashAntes = Hash(banco);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true)));

        Assert.Contains("ja tem 1 configuracao(oes)", ex.Message);
        Assert.Equal(hashAntes, Hash(banco));
    }

    [Theory]
    [InlineData("TAG27=TAG73+TAG43+TAG46", "TAG73 (componente 1) e rotulo do simulador")]
    [InlineData("TAG27=TAG42+TAG60+TAG46", "TAG60 (componente 2) e rotulo do simulador")]
    [InlineData("TAG27=TAG42+TAG43+TAG81", "TAG81 (componente 3) e rotulo do simulador")]
    [InlineData("TAG27=TAG42+TAG42", "componente repetido")]
    [InlineData("TAG27=TAG27+TAG42", "nao pode ser tag de regime de si mesma")]
    [InlineData("TAG99=TAG42+TAG43", "TAG99 nao esta em TagsIaConfig do cliente PK2")]
    public async Task Gravar_RecusaConfiguracaoInvalida_SemTocarNoBanco(string regime, string mensagem)
    {
        var banco = CriarBanco();
        var hashAntes = Hash(banco);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true, regimes: [regime], mapas: [])));

        Assert.Contains(mensagem, ex.Message);
        Assert.Equal(hashAntes, Hash(banco));
    }

    [Fact]
    public async Task Gravar_RecusaMapaDeTagQueNaoEComponente()
    {
        var banco = CriarBanco();

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true, regimes: ["TAG27=TAG42+TAG43"], mapas: ["TAG46=380:380;*:450"])));

        Assert.Contains("TAG46: a tag nao e componente", ex.Message);
        Assert.Equal(0, ContarRegimes(banco));
    }

    [Fact]
    public async Task Gravar_RecusaClienteSemTagsMonitoradas()
    {
        var banco = CriarBanco();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true, cliente: "pk2")));

        Assert.Contains("nao tem nenhuma tag em TagsIaConfig", ex.Message);
        Assert.Equal(0, ContarRegimes(banco));
    }

    [Fact]
    public async Task Recusa_BancoInexistente_SemCriarArquivo()
    {
        var banco = Path.Combine(_root, "nao_existe.db");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true)));

        Assert.Contains("nunca cria banco", ex.Message);
        Assert.False(File.Exists(banco));
    }

    [Fact]
    public async Task Recusa_BancoSemAMigrationRc5()
    {
        var banco = CriarBanco(ateMigracao: "20261002183911_B325_AddRichBehaviorSnapshotIdentity");
        var hashAntes = Hash(banco);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true)));

        Assert.Contains("nao tem a migration RC-5", ex.Message);
        Assert.Equal(hashAntes, Hash(banco));
    }

    // ------------------------------------------------------------------
    // Listar, desativar e remover (rollback)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Listar_SoLe()
    {
        var banco = CriarBanco();
        await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true));
        var hashAntes = Hash(banco);

        var resultado = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, acao: Cp300CadastroRegimesAcao.Listar, regimes: [], mapas: []));

        Assert.False(resultado.Gravado);
        Assert.Equal(Esperado, resultado.Antes.Select(c => c.Descrever()));
        Assert.Equal(hashAntes, Hash(banco));
    }

    [Fact]
    public async Task Desativar_PoeAtivoFalseSoNoCliente_EMantemOsComponentes()
    {
        var banco = CriarBanco();
        await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true));
        await using (var db = Contexto(banco))
        {
            db.TagsRegimesOperacionaisIa.Add(new TagRegimeOperacionalIa { ClienteId = "PK7", TagName = "TAG10", TagRegime = "TAG11" });
            await db.SaveChangesAsync();
        }

        var simulado = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, acao: Cp300CadastroRegimesAcao.Desativar, regimes: [], mapas: []));
        Assert.False(simulado.Gravado);
        Assert.All(simulado.Planejado, c => Assert.False(c.Ativo));
        Assert.Equal(8, ContarRegimes(banco, somenteAtivos: true, cliente: "PK2"));

        var resultado = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true, acao: Cp300CadastroRegimesAcao.Desativar, regimes: [], mapas: []));

        Assert.True(resultado.Gravado);
        Assert.All(resultado.Depois, c => Assert.False(c.Ativo));
        Assert.Equal(0, ContarRegimes(banco, somenteAtivos: true, cliente: "PK2"));
        Assert.Equal(1, ContarRegimes(banco, somenteAtivos: true, cliente: "PK7"));
        await using var conferencia = Contexto(banco);
        Assert.Equal(12, await conferencia.TagsRegimesComponentesIa.CountAsync());
        Assert.All(await conferencia.TagsRegimesOperacionaisIa.Where(c => c.ClienteId == "PK2").ToListAsync(),
            c => Assert.NotNull(c.DataAtualizacao));
    }

    [Fact]
    public async Task Remover_ApagaComponentesEConfiguracoesDoCliente_EDepoisPermiteCadastrarDeNovo()
    {
        var banco = CriarBanco();
        await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true));
        await using (var db = Contexto(banco))
        {
            db.TagsRegimesOperacionaisIa.Add(new TagRegimeOperacionalIa { ClienteId = "PK7", TagName = "TAG10", TagRegime = "TAG11" });
            await db.SaveChangesAsync();
        }

        var resultado = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true, acao: Cp300CadastroRegimesAcao.Remover, regimes: [], mapas: []));

        Assert.True(resultado.Gravado);
        Assert.Empty(resultado.Depois);
        Assert.Equal(0, ContarRegimes(banco, cliente: "PK2"));
        Assert.Equal(1, ContarRegimes(banco, cliente: "PK7"));
        await using (var conferencia = Contexto(banco))
            Assert.Equal(0, await conferencia.TagsRegimesComponentesIa.CountAsync());

        var denovo = await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true));
        Assert.Equal(Esperado, denovo.Depois.Select(c => c.Descrever()));
    }

    [Fact]
    public async Task RegimeEMapa_SoValemParaCadastrar()
    {
        var banco = CriarBanco();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Cp300CadastroRegimes.RunAsync(Opcoes(banco, acao: Cp300CadastroRegimesAcao.Remover)));
    }

    // ------------------------------------------------------------------
    // O provider real le as linhas gravadas como o replay as monta
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("TAG29", new[] { "TAG42", "TAG43", "TAG46" }, "TAG42=2|TAG43=0|TAG46=450")]
    [InlineData("TAG30", new[] { "TAG43", "TAG42", "TAG46" }, "TAG43=0|TAG42=2|TAG46=450")]
    [InlineData("TAG24", new[] { "TAG46" }, null)]
    [InlineData("TAG26", new[] { "TAG45" }, null)]
    public async Task Provider_ChaveLigada_LeAsLinhasGravadas(string tag, string[] consultas, string? chave)
    {
        var banco = CriarBanco();
        await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true));

        await using var db = Contexto(banco);
        var historico = new HistoricoFalso();
        var resolucao = Provider(db, historico, chaveLigada: true).Resolve("PK2", tag, Alvo(), Minuto(41));

        Assert.True(resolucao.Applied, resolucao.Reason);
        Assert.Equal(40, resolucao.SelectedSamples);
        Assert.Equal(chave, resolucao.CurrentRegimeKey);
        Assert.Equal(consultas, historico.Consultas);
    }

    [Fact]
    public async Task Provider_ChaveDesligada_ComAsLinhasAtivas_AplicaSoOComponente1()
    {
        // Achado da RC-12 (18/11): depois do cadastro, desligar a chave NAO e
        // rollback completo. Rollback = --desativar (ou --remover).
        var banco = CriarBanco();
        await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true));

        await using (var db = Contexto(banco))
        {
            var historico = new HistoricoFalso();
            var resolucao = Provider(db, historico, chaveLigada: false).Resolve("PK2", "TAG29", Alvo(), Minuto(41));
            Assert.True(resolucao.Applied, resolucao.Reason);
            Assert.Null(resolucao.CurrentRegimeKey);
            Assert.Equal(new[] { "TAG42" }, historico.Consultas);
        }

        await Cp300CadastroRegimes.RunAsync(Opcoes(banco, gravar: true, acao: Cp300CadastroRegimesAcao.Desativar, regimes: [], mapas: []));
        await using (var db = Contexto(banco))
        {
            foreach (var ligada in new[] { false, true })
            {
                var historico = new HistoricoFalso();
                var resolucao = Provider(db, historico, chaveLigada: ligada).Resolve("PK2", "TAG29", Alvo(), Minuto(41));
                Assert.False(resolucao.Applied);
                Assert.Contains("desativada", resolucao.Reason);
                Assert.Empty(historico.Consultas);
            }
        }
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private Cp300CadastroRegimesOptions Opcoes(
        string banco, bool gravar = false, Cp300CadastroRegimesAcao acao = Cp300CadastroRegimesAcao.Cadastrar,
        string[]? regimes = null, string[]? mapas = null, string cliente = "PK2", TextWriter? log = null) =>
        new()
        {
            BancoPath = banco,
            ClienteId = cliente,
            Acao = acao,
            Regimes = Cp300Replay.ParseRegimes(regimes ?? RegimesCombr, regimeCombinado: true),
            Mapas = Cp300Replay.ParseRegimeMapas(mapas ?? MapasCombr),
            Gravar = gravar,
            Log = log
        };

    /// <summary>SQLite em arquivo temporario com a cadeia de migrations e as tags monitoradas do PK2.</summary>
    private string CriarBanco(string? ateMigracao = null, string[]? tagsPk2 = null)
    {
        var caminho = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".db");
        using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                   .UseSqlite($"Data Source={caminho};Pooling=False").Options))
        {
            if (ateMigracao is null)
                db.Database.Migrate();
            else
                db.GetService<IMigrator>().Migrate(ateMigracao);
            // SQL direto: funciona em qualquer migration (A5 acrescentou uma coluna ao TagsIaConfig).
            foreach (var tag in tagsPk2 ?? Enumerable.Range(22, 12).Select(n => $"TAG{n}").ToArray())
                db.Database.ExecuteSqlRaw(
                    "INSERT INTO \"TagsIaConfig\" (\"ClienteId\", \"TagName\", \"IaAtiva\", \"DataConfiguracao\") VALUES ({0}, {1}, 1, {2})",
                    "PK2", tag, "2026-11-24 00:00:00");
            db.Database.ExecuteSqlRaw(
                    "INSERT INTO \"TagsIaConfig\" (\"ClienteId\", \"TagName\", \"IaAtiva\", \"DataConfiguracao\") VALUES ({0}, {1}, 1, {2})",
                    "PK7", "TAG10", "2026-11-24 00:00:00");
            db.SaveChanges();
        }

        return caminho;
    }

    private static AppDbContext Contexto(string banco) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={banco};Pooling=False").Options);

    private static int ContarRegimes(string banco, bool somenteAtivos = false, string? cliente = null)
    {
        using var db = Contexto(banco);
        return db.TagsRegimesOperacionaisIa.AsNoTracking()
            .Count(c => (cliente == null || c.ClienteId == cliente) && (!somenteAtivos || c.Ativo));
    }

    private static string Hash(string arquivo)
    {
        SqliteConnection.ClearAllPools();
        // O .db e o conteudo do -wal. Abrir um banco WAL so para leitura pode
        // criar um -wal VAZIO (comportamento do SQLite, sem gravacao): vazio e
        // ausente contam igual. O -shm e indice em memoria compartilhada, nao dado.
        var wal = arquivo + "-wal";
        var conteudoWal = File.Exists(wal) && new FileInfo(wal).Length > 0
            ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(wal)))
            : "sem-wal";
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(arquivo))) + "|" + conteudoWal;
    }

    private static OperationalRegimeBaselineProvider Provider(AppDbContext db, IHistoricoService historico, bool chaveLigada) =>
        new(
            db,
            historico,
            new OperationalRegimeBaselineService(
                new OperationalRegimeHistoryResolver(),
                new TagProfileStatisticsCalculator(new HistoricoLimpezaService())),
            Microsoft.Extensions.Options.Options.Create(new OperationalRegimeForbiddenTagsOptions
            {
                TagsProibidasPorCliente = new() { ["PK2"] = Enumerable.Range(60, 22).Select(n => $"TAG{n}").ToList() }
            }),
            Microsoft.Extensions.Options.Options.Create(new RegimeCombinadoOptions { Habilitado = chaveLigada }));

    private static DateTime Minuto(int minuto) => new DateTime(2026, 11, 19, 8, 0, 0, DateTimeKind.Utc).AddMinutes(minuto);

    /// <summary>Tag analisada: 40 pontos (00:01..00:40), acima do minimo de 30.</summary>
    private static List<LeituraBruta> Alvo() =>
        Enumerable.Range(1, 40).Select(m => new LeituraBruta { DataHora = Minuto(m), Valor = 100f + (m % 3) }).ToList();

    /// <summary>Componentes constantes: B-01 ligada (2), B-02 parada (0), set-point de dia (450); TAG45 = 2.</summary>
    private sealed class HistoricoFalso : IHistoricoService
    {
        private static readonly Dictionary<string, float> Valores = new()
        {
            ["TAG42"] = 2f, ["TAG43"] = 0f, ["TAG46"] = 450f, ["TAG45"] = 2f
        };

        public List<string> Consultas { get; } = [];

        public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) =>
            throw new NotSupportedException("O provider usa so BuscarHistoricoPorPeriodo.");

        public List<LeituraBruta> BuscarHistoricoPorPeriodo(string clienteId, string tagName, DateTime inicio, DateTime fim)
        {
            Consultas.Add(tagName);
            var curto = tagName.Contains('.') ? tagName[(tagName.LastIndexOf('.') + 1)..] : tagName;
            return Enumerable.Range(0, 42)
                .Select(m => new LeituraBruta { DataHora = Minuto(m), Valor = Valores[curto] })
                .Where(p => p.DataHora >= inicio && p.DataHora <= fim)
                .ToList();
        }
    }
}
