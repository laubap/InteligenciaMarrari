using System.Text.Json;
using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 43 (A5): coluna <c>TagsIaConfig.SomenteEvidenciaIndependente</c>
/// (migration só aditiva), leitura pelo <see cref="PredictionContextLoader"/>
/// e contrato HTTP do <see cref="TagIaConfig"/> sem mudança. SQLite em
/// memória; nomes fictícios; nenhum banco real.
/// </summary>
public class SomenteEvidenciaLeituraTests
{
    private const string Cliente = "C1";
    private const string MigracaoA5 = "T43_A5_SomenteEvidenciaIndependente";
    private const string MigracaoT43 = "20261124152804_T43_AddRegrasTag";

    // ------------------------------------------------------------------
    // Migration
    // ------------------------------------------------------------------

    [Fact]
    public void A5_VemLogoDepoisDaT43_ESemMudancaPendente()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        var migracoes = context.Database.GetMigrations().ToList();

        // BACKLOG 44 (25/11): a T44_BalancoMassa veio depois da A5.
        var a5 = migracoes.FindIndex(m => m.EndsWith("_" + MigracaoA5, StringComparison.Ordinal));
        Assert.True(a5 > 0);
        Assert.Equal(MigracaoT43, migracoes[a5 - 1]);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Up_LinhaExistenteFicaFalse_Down_ApagaSoAColuna_UpDeNovo()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        var migrator = context.GetService<IMigrator>();
        migrator.Migrate(MigracaoT43);
        Assert.DoesNotContain("SomenteEvidenciaIndependente", M.Colunas(connection, "TagsIaConfig"));

        M.EscalarBruto(connection,
            "INSERT INTO \"TagsIaConfig\" (\"ClienteId\", \"TagName\", \"IaAtiva\", \"DataConfiguracao\") " +
            "VALUES ('C1', 'T1', 1, '2026-11-24 00:00:00')");

        migrator.Migrate();
        Assert.Contains("SomenteEvidenciaIndependente", M.Colunas(connection, "TagsIaConfig"));
        Assert.Equal(0L, M.EscalarBruto(connection, "SELECT \"SomenteEvidenciaIndependente\" FROM \"TagsIaConfig\""));

        migrator.Migrate(MigracaoT43);
        Assert.DoesNotContain("SomenteEvidenciaIndependente", M.Colunas(connection, "TagsIaConfig"));
        Assert.Equal(1L, M.Contar(connection, "TagsIaConfig"));

        migrator.Migrate();
        Assert.Empty(context.Database.GetPendingMigrations());
    }

    // ------------------------------------------------------------------
    // Leitura
    // ------------------------------------------------------------------

    [Fact]
    public void ComChaveLigada_OpcaoChegaNasRegras()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection, somenteEvidencia: true, comFaixa: true);

        var regras = Loader(db, FaixaLigada()).CarregarRegras(Cliente, "T1");

        Assert.NotNull(regras);
        Assert.True(regras.SomenteEvidenciaIndependente);
        Assert.NotNull(regras.FaixaValida);
    }

    [Fact]
    public void SemAOpcao_False_ResultadoIgualAoDeAntes()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection, somenteEvidencia: false, comFaixa: true);

        var regras = Loader(db, FaixaLigada()).CarregarRegras(Cliente, "T1");

        Assert.NotNull(regras);
        Assert.False(regras.SomenteEvidenciaIndependente);
        Assert.Equal(new RegrasTagEntrada(null, null, regras.FaixaValida, null), regras);
    }

    [Fact]
    public void ChavesDesligadas_NadaELido_OpcaoNaoVale()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection, somenteEvidencia: true, comFaixa: true);

        Assert.Null(Loader(db, RegrasTagChaves.Desligadas).CarregarRegras(Cliente, "T1"));
        Assert.Null(new PredictionContextLoader(db, new ProcessoAnaliseService(db)).CarregarRegras(Cliente, "T1"));
    }

    [Fact]
    public void TagProibida_Nulo_MesmoComAOpcao()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection, somenteEvidencia: true, comFaixa: true);
        var chaves = new RegrasTagChaves(
            faixaValida: new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] },
            proibidas: new OperationalRegimeForbiddenTagsOptions { TagsProibidasPorCliente = new() { [Cliente] = ["T1"] } });

        Assert.Null(Loader(db, chaves).CarregarRegras(Cliente, "T1"));
    }

    [Fact]
    public void OpcaoSemRegra_AindaChega_EOutroClienteEOutraTagNaoSaoAfetados()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection, somenteEvidencia: true, comFaixa: false);
        var chaves = new RegrasTagChaves(
            faixaValida: new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cliente, "OUTRO"] });

        var regras = Loader(db, chaves).CarregarRegras(Cliente, "T1");
        Assert.NotNull(regras);
        Assert.True(regras.SomenteEvidenciaIndependente);
        Assert.Null(Loader(db, chaves).CarregarRegras(Cliente, "T2"));
        Assert.Null(Loader(db, chaves).CarregarRegras("OUTRO", "T1"));
    }

    // ------------------------------------------------------------------
    // Contrato HTTP
    // ------------------------------------------------------------------

    [Fact]
    public void TagIaConfig_JsonIgualAoDeAntes_SemAOpcao()
    {
        var config = new TagIaConfig
        {
            Id = 7, ClienteId = "C1", TagName = "T1", IaAtiva = true,
            SomenteEvidenciaIndependente = true,
            DataConfiguracao = new DateTime(2026, 11, 24, 10, 0, 0)
        };

        foreach (var opcoes in new[] { new JsonSerializerOptions(), new JsonSerializerOptions(JsonSerializerDefaults.Web) })
        {
            var json = JsonSerializer.Serialize(config, opcoes);
            Assert.DoesNotContain("omenteEvidencia", json);
        }

        Assert.Equal(
            "{\"id\":7,\"clienteId\":\"C1\",\"tagName\":\"T1\",\"iaAtiva\":true,\"dataConfiguracao\":\"2026-11-24T10:00:00\"}",
            JsonSerializer.Serialize(config, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        // POST com o campo: ignorado (o valor só muda pelo cadastrar-regras).
        var lido = JsonSerializer.Deserialize<TagIaConfig>(
            "{\"clienteId\":\"C1\",\"tagName\":\"T1\",\"somenteEvidenciaIndependente\":true}",
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.False(lido!.SomenteEvidenciaIndependente);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static PredictionContextLoader Loader(AppDbContext db, RegrasTagChaves chaves) =>
        new(db, new ProcessoAnaliseService(db), chaves);

    private static RegrasTagChaves FaixaLigada() => new(
        faixaValida: new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

    private static AppDbContext Banco(SqliteConnection connection, bool somenteEvidencia, bool comFaixa)
    {
        var db = M.CriarContexto(connection);
        db.Database.Migrate();
        db.TagsIaConfig.Add(new TagIaConfig { ClienteId = Cliente, TagName = "T1", IaAtiva = true, SomenteEvidenciaIndependente = somenteEvidencia });
        db.TagsIaConfig.Add(new TagIaConfig { ClienteId = Cliente, TagName = "T2", IaAtiva = true });
        db.TagsIaConfig.Add(new TagIaConfig { ClienteId = "OUTRO", TagName = "T1", IaAtiva = true });
        if (comFaixa)
            db.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cliente, TagName = "T1", Minimo = 0, Maximo = 100 });
        db.SaveChanges();
        db.ChangeTracker.Clear();
        return db;
    }
}
