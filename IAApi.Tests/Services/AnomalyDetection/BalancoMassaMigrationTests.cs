using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 44 (etapa 44.1): migration T44_BalancoMassa (tabela
/// TagsBalancosMassaIa), só aditiva. SQLite em memória: nenhum banco real é
/// aberto. Nomes de tag e de equipamento fictícios.
/// </summary>
public class BalancoMassaMigrationTests
{
    private const string MigracaoT44 = "T44_BalancoMassa";
    private const string MigracaoA5 = "20261124193324_T43_A5_SomenteEvidenciaIndependente";
    private const string Tabela = "TagsBalancosMassaIa";

    [Fact]
    public void T44_VemLogoDepoisDaA5_ESemMudancaPendente()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        var migracoes = context.Database.GetMigrations().ToList();

        // BACKLOG 45: a T44 deixou de ser a última (a T45 vem depois).
        var t44 = migracoes.FindIndex(m => m.EndsWith("_" + MigracaoT44, StringComparison.Ordinal));
        Assert.True(t44 > 0);
        Assert.Equal(MigracaoA5, migracoes[t44 - 1]);
        Assert.Equal("_" + MigracaoT44, IAApi.Cp300OfflineReplay.CadastroRegrasTag.MigracaoT44);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Up_EmSqliteVazio_CriaATabelaComColunasEIndices()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        context.Database.Migrate();

        Assert.True(M.TabelaExiste(connection, Tabela));
        Assert.True(M.IndiceExiste(connection, $"IX_{Tabela}_ClienteId_TagName"));
        Assert.True(M.IndiceExiste(connection, $"IX_{Tabela}_EquipamentoIaId"));
        Assert.Equal(0L, M.Contar(connection, Tabela));
        Assert.Equal(
            new[]
            {
                "Ativo", "ClienteId", "Coeficiente", "DataAtualizacao", "DataCriacao", "EquipamentoIaId", "Fluxos", "Id",
                "JanelaMinutos", "NivelMaximoAplicavel", "NivelMinimoAplicavel", "Observacao", "PersistenciaMinutos",
                "SaltoMaximoPorMinuto", "TagName", "ToleranciaDeficit", "Vies"
            },
            M.Colunas(connection, Tabela).OrderBy(c => c, StringComparer.Ordinal));
    }

    [Fact]
    public void Up_PadroesDoModelo_GravamELeem()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        context.Database.Migrate();

        context.TagsBalancosMassaIa.Add(Linha("NIVEL"));
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var linha = context.TagsBalancosMassaIa.Single();
        Assert.True(linha.Ativo);
        Assert.Equal("ENTRA=+1;SAI=-1", linha.Fluxos);
        Assert.Equal(0, linha.Vies);
        Assert.Null(linha.SaltoMaximoPorMinuto);
        Assert.Null(linha.JanelaMinutos);
        Assert.Null(linha.PersistenciaMinutos);
        Assert.Null(linha.NivelMinimoAplicavel);
        Assert.Null(linha.NivelMaximoAplicavel);
        Assert.Null(linha.EquipamentoIaId);
        Assert.Null(linha.DataAtualizacao);
    }

    [Fact]
    public void Up_RecusaDuplicataPorClienteETag_EAceitaOutroCliente()
    {
        using var connection = M.AbrirConexao();
        using (var context = M.CriarContexto(connection))
        {
            context.Database.Migrate();
            context.TagsBalancosMassaIa.Add(Linha("NIVEL"));
            context.SaveChanges();
        }

        AssertFalhaAoGravar(connection, c => c.TagsBalancosMassaIa.Add(Linha("NIVEL")));

        using var outro = M.CriarContexto(connection);
        var linha = Linha("NIVEL");
        linha.ClienteId = "C2";
        outro.TagsBalancosMassaIa.Add(linha);
        outro.SaveChanges();
        Assert.Equal(2L, M.Contar(connection, Tabela));
    }

    [Fact]
    public void Up_ChecksRecusamCoeficienteToleranciaEFluxosInvalidos_EEquipamentoInexistente()
    {
        using var connection = M.AbrirConexao();
        using (var context = M.CriarContexto(connection))
            context.Database.Migrate();

        AssertFalhaAoGravar(connection, c => c.TagsBalancosMassaIa.Add(Linha("N", l => l.Coeficiente = 0)));
        AssertFalhaAoGravar(connection, c => c.TagsBalancosMassaIa.Add(Linha("N", l => l.ToleranciaDeficit = 0)));
        AssertFalhaAoGravar(connection, c => c.TagsBalancosMassaIa.Add(Linha("N", l => l.Fluxos = "")));
        AssertFalhaAoGravar(connection, c => c.TagsBalancosMassaIa.Add(Linha("N", l => l.EquipamentoIaId = 999)));
        Assert.Equal(0L, M.Contar(connection, Tabela));
    }

    [Fact]
    public void Up_ApagarEquipamentoComBalanco_FalhaEBalancoContinua()
    {
        using var connection = M.AbrirConexao();
        int equipamentoId;
        using (var context = M.CriarContexto(connection))
        {
            context.Database.Migrate();
            var equipamento = new EquipamentoIa { ClienteId = "C1", Nome = "Tanque X" };
            context.EquipamentosIa.Add(equipamento);
            context.SaveChanges();
            equipamentoId = equipamento.Id;
            context.TagsBalancosMassaIa.Add(Linha("NIVEL", l => l.EquipamentoIaId = equipamentoId));
            context.SaveChanges();
        }

        AssertFalhaAoGravar(connection, c => c.EquipamentosIa.Remove(c.EquipamentosIa.Single(e => e.Id == equipamentoId)));
        Assert.Equal(1L, M.Contar(connection, Tabela));
        Assert.Equal(1L, M.Contar(connection, "EquipamentosIa"));
    }

    [Fact]
    public void Down_VoltaAA5_ApagaSoATabela_PreservaOResto_EUpDeNovoFunciona()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        var migrator = context.GetService<IMigrator>();
        context.Database.Migrate();

        context.TagsIaConfig.Add(new TagIaConfig { ClienteId = "C1", TagName = "NIVEL", IaAtiva = true, SomenteEvidenciaIndependente = true });
        context.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = "C1", TagName = "NIVEL", Minimo = 0, Maximo = 10 });
        context.TagsBalancosMassaIa.Add(Linha("NIVEL"));
        context.SaveChanges();

        migrator.Migrate(MigracaoA5);

        Assert.False(M.TabelaExiste(connection, Tabela));
        Assert.Equal(1L, M.Contar(connection, "TagsFaixasValidasIa"));
        Assert.Equal(1L, M.Contar(connection, "TagsIaConfig"));
        Assert.Equal(1L, M.EscalarBruto(connection, "SELECT \"SomenteEvidenciaIndependente\" FROM \"TagsIaConfig\""));
        Assert.DoesNotContain(context.Database.GetAppliedMigrations(), m => m.EndsWith("_" + MigracaoT44, StringComparison.Ordinal));

        migrator.Migrate();
        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.Equal(0L, M.Contar(connection, Tabela));
    }

    [Fact]
    public void EnsureCreated_ComoNoReplay_CriaATabela()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        context.Database.EnsureCreated();

        Assert.True(M.TabelaExiste(connection, Tabela));
    }

    private static TagBalancoMassaIa Linha(string tag, Action<TagBalancoMassaIa>? ajustar = null)
    {
        var linha = new TagBalancoMassaIa
        {
            ClienteId = "C1",
            TagName = tag,
            Fluxos = "ENTRA=+1;SAI=-1",
            Coeficiente = 0.5,
            ToleranciaDeficit = 1
        };
        ajustar?.Invoke(linha);
        return linha;
    }

    private static void AssertFalhaAoGravar(Microsoft.Data.Sqlite.SqliteConnection connection, Action<AppDbContext> alterar)
    {
        using var context = M.CriarContexto(connection);
        alterar(context);
        Assert.Throws<DbUpdateException>(() => context.SaveChanges());
    }
}
