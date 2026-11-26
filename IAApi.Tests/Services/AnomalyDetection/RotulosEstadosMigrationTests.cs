using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// T45.5: migration T45_5_RotulosEstados (coluna RotulosEstados em
/// TagsEstadosEquipamentoIa), só aditiva, e a garantia de que a detecção não
/// lê a coluna. SQLite em memória: nenhum banco real é aberto. Nomes de tag e
/// de equipamento fictícios.
/// </summary>
public class RotulosEstadosMigrationTests
{
    private const string MigracaoT45_5 = "T45_5_RotulosEstados";
    private const string MigracaoT45 = "20261125163107_T45_RelacaoTags";
    private const string Tabela = "TagsEstadosEquipamentoIa";
    private const string Cliente = "C1";

    [Fact]
    public void T45_5_VemLogoDepoisDaT45_ESemMudancaPendente()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        var migracoes = context.Database.GetMigrations().ToList();

        // T46.1 (26/11): a T46_RelacaoDinamica veio depois da T45_5.
        var t45_5 = migracoes.FindIndex(m => m.EndsWith("_" + MigracaoT45_5, StringComparison.Ordinal));
        Assert.True(t45_5 > 0);
        Assert.Equal(MigracaoT45, migracoes[t45_5 - 1]);
        Assert.Equal("_" + MigracaoT45_5, IAApi.Cp300OfflineReplay.CadastroRegrasTag.MigracaoT45_5);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Up_SobreLinhaExistente_AcrescentaColunaNula_ESoIsso()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        var migrator = context.GetService<IMigrator>();
        migrator.Migrate(MigracaoT45);
        var colunasAntes = M.Colunas(connection, Tabela);
        InserirLinhaBruta(connection);

        migrator.Migrate();

        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.Equal(
            colunasAntes.Append("RotulosEstados").OrderBy(c => c, StringComparer.Ordinal),
            M.Colunas(connection, Tabela).OrderBy(c => c, StringComparer.Ordinal));
        var linha = context.TagsEstadosEquipamentoIa.AsNoTracking().Single();
        Assert.Equal(("EST", "4=Falha", 0.001), (linha.TagName, linha.EstadosAnomalos, linha.ToleranciaEstado));
        Assert.Null(linha.RotulosEstados);
    }

    [Fact]
    public void Up_GravaELeOsRotulos_ENuloPorPadrao()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        context.Database.Migrate();
        var equipamento = new EquipamentoIa { ClienteId = Cliente, Nome = "Bomba X" };
        context.EquipamentosIa.Add(equipamento);
        context.SaveChanges();

        context.TagsEstadosEquipamentoIa.Add(Linha(equipamento.Id, "A", "0=Parada;2=Operando;4=Falha"));
        context.TagsEstadosEquipamentoIa.Add(Linha(equipamento.Id, "B", null));
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var linhas = context.TagsEstadosEquipamentoIa.AsNoTracking().OrderBy(l => l.TagName).ToList();
        Assert.Equal("0=Parada;2=Operando;4=Falha", linhas[0].RotulosEstados);
        Assert.Null(linhas[1].RotulosEstados);
        Assert.Null(new TagEstadoEquipamentoIa().RotulosEstados);
    }

    [Fact]
    public void Down_VoltaAT45_TiraSoAColuna_PreservaALinha_EUpDeNovoFunciona()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        var migrator = context.GetService<IMigrator>();
        context.Database.Migrate();
        var equipamento = new EquipamentoIa { ClienteId = Cliente, Nome = "Bomba X" };
        context.EquipamentosIa.Add(equipamento);
        context.SaveChanges();
        context.TagsEstadosEquipamentoIa.Add(Linha(equipamento.Id, "A", "0=Parada;4=Falha"));
        context.TagsRelacoesIa.Add(RelacaoTagsMigrationTests.Linha("PREVISTA", "R1"));
        context.SaveChanges();

        migrator.Migrate(MigracaoT45);

        Assert.DoesNotContain("RotulosEstados", M.Colunas(connection, Tabela));
        Assert.Equal(1L, M.Contar(connection, Tabela));
        Assert.Equal("4=Falha", M.EscalarBruto(connection, $"SELECT \"EstadosAnomalos\" FROM \"{Tabela}\""));
        Assert.Equal(1L, M.Contar(connection, "TagsRelacoesIa"));
        Assert.Equal(1L, M.Contar(connection, "EquipamentosIa"));

        migrator.Migrate();
        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.Contains("RotulosEstados", M.Colunas(connection, Tabela));
    }

    // ------------------------------------------------------------------
    // A detecção não lê a coluna
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("0=Parada;2=Operando;4=Falha")]
    [InlineData("4=Outro rótulo")]   // diverge do EstadosAnomalos: o cadastro recusaria
    [InlineData("texto inválido")]
    public void Detector_RegraDeEstadoIgual_ComQualquerRotulo(string? rotulos)
    {
        using var connection = M.AbrirConexao();
        using var db = M.CriarContexto(connection);
        db.Database.Migrate();
        InserirLinhaBruta(connection, rotulos);

        var regra = Loader(db).CarregarRegras(Cliente, "EST")!.EstadoEquipamento!;

        Assert.Equal(("Bomba X", "4=Falha", 0.001), (regra.Equipamento, regra.Estados.Formatar(), regra.ToleranciaEstado));
    }

    [Fact]
    public void Detector_BancoSemAMigration_LeARegraDeEstadoComoAntes()
    {
        // Banco parado na T45 (sem a coluna): o carregador projeta só as
        // colunas de que precisa, então a detecção não depende desta migration.
        using var connection = M.AbrirConexao();
        using var db = M.CriarContexto(connection);
        db.GetService<IMigrator>().Migrate(MigracaoT45);
        InserirLinhaBruta(connection);

        var regra = Loader(db).CarregarRegras(Cliente, "EST")!.EstadoEquipamento!;

        Assert.Equal(("Bomba X", "4=Falha"), (regra.Equipamento, regra.Estados.Formatar()));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static TagEstadoEquipamentoIa Linha(int equipamentoId, string tag, string? rotulos) => new()
    {
        ClienteId = Cliente,
        TagName = tag,
        EquipamentoIaId = equipamentoId,
        EstadosAnomalos = "4=Falha",
        RotulosEstados = rotulos
    };

    /// <summary>SQL direto: vale antes e depois da migration (sem o modelo novo).</summary>
    private static void InserirLinhaBruta(Microsoft.Data.Sqlite.SqliteConnection connection, string? rotulos = null)
    {
        M.EscalarBruto(connection,
            "INSERT INTO \"EquipamentosIa\" (\"ClienteId\", \"Nome\", \"DataCriacao\", \"DataAtualizacao\") " +
            "VALUES ('C1', 'Bomba X', '2026-11-26 00:00:00', '2026-11-26 00:00:00')");
        M.EscalarBruto(connection,
            $"INSERT INTO \"{Tabela}\" (\"ClienteId\", \"TagName\", \"Ativo\", \"EquipamentoIaId\", \"EstadosAnomalos\", \"ToleranciaEstado\", \"DataCriacao\") " +
            "VALUES ('C1', 'EST', 1, (SELECT MAX(\"Id\") FROM \"EquipamentosIa\"), '4=Falha', 0.001, '2026-11-26 00:00:00')");
        if (rotulos is not null)
            M.EscalarBruto(connection, $"UPDATE \"{Tabela}\" SET \"RotulosEstados\" = '{rotulos.Replace("'", "''")}'");
    }

    private static PredictionContextLoader Loader(AppDbContext db) =>
        new(db, new ProcessoAnaliseService(db), new RegrasTagChaves(
            new ValorCongeladoOptions(),
            new ContadorVidaOptions(),
            new EstadoEquipamentoOptions { Habilitado = true, ClientesHabilitados = [Cliente] },
            new FaixaValidaOptions()));
}
