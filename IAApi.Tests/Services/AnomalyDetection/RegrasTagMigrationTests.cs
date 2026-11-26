using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 43, G0 parte 1: migration T43_AddRegrasTag (4 tabelas de regras
/// por tag), só aditiva. Tudo em SQLite em memória: nenhum banco real é
/// aberto. Os nomes de tag e de equipamento são fictícios.
/// </summary>
public class RegrasTagMigrationTests
{
    private const string MigracaoT43 = "T43_AddRegrasTag";
    private const string MigracaoT37 = "20261117185507_T37_AddTagPerfilVersao";

    private static readonly string[] Tabelas =
        ["TagsContadoresVidaIa", "TagsEstadosEquipamentoIa", "TagsFaixasValidasIa", "TagsValoresCongeladosIa"];

    [Fact]
    public void T43_VemLogoDepoisDaT37()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        var migracoes = context.Database.GetMigrations().ToList();

        // A5 (24/11): a T43_A5_SomenteEvidenciaIndependente veio depois da T43.
        var t43 = migracoes.FindIndex(m => m.EndsWith("_" + MigracaoT43, StringComparison.Ordinal));
        Assert.True(t43 > 0);
        Assert.Equal(MigracaoT37, migracoes[t43 - 1]);
        Assert.Equal("_" + MigracaoT43, IAApi.Cp300OfflineReplay.CadastroRegrasTag.MigracaoT43);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Up_EmSqliteVazio_CriaAs4TabelasComColunasEIndicesUnicos()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        context.Database.Migrate();

        Assert.Empty(context.Database.GetPendingMigrations());
        foreach (var tabela in Tabelas)
        {
            Assert.True(M.TabelaExiste(connection, tabela), tabela);
            Assert.True(M.IndiceExiste(connection, $"IX_{tabela}_ClienteId_TagName"), tabela);
            Assert.Equal(0L, M.Contar(connection, tabela));
        }

        string[] comuns = ["Ativo", "ClienteId", "DataAtualizacao", "DataCriacao", "Id", "Observacao", "TagName"];
        AssertColunas(connection, "TagsContadoresVidaIa",
            [.. comuns, "AvancoEsperadoPorMinuto", "JanelaMinutos", "ToleranciaPercentual", "ValorMaximo"]);
        AssertColunas(connection, "TagsEstadosEquipamentoIa",
            // T45.5: RotulosEstados (migration T45_5_RotulosEstados).
            [.. comuns, "EquipamentoIaId", "EstadosAnomalos", "RotulosEstados", "ToleranciaEstado"]);
        AssertColunas(connection, "TagsFaixasValidasIa",
            [.. comuns, "Maximo", "MaximoIndicaFalha", "Minimo", "MinimoIndicaFalha", "RetencaoMinutos", "Tolerancia"]);
        AssertColunas(connection, "TagsValoresCongeladosIa",
            [.. comuns, "JanelaAnteriorPontos", "MinimoMinutos", "MinimoPontos", "MinutosRepouso",
             "TaxaMaximaPassosIguaisAntes", "ToleranciaIgualdade"]);
        Assert.True(M.IndiceExiste(connection, "IX_TagsEstadosEquipamentoIa_EquipamentoIaId"));
    }

    [Fact]
    public void Up_PadroesDoModelo_GravamELeem()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        context.Database.Migrate();
        var equipamento = NovoEquipamento(context);

        context.TagsContadoresVidaIa.Add(new TagContadorVidaIa { ClienteId = "C1", TagName = "VIDA", AvancoEsperadoPorMinuto = 12 });
        context.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
            { ClienteId = "C1", TagName = "EST", EquipamentoIaId = equipamento.Id, EstadosAnomalos = "7=Parado por defeito" });
        context.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = "C1", TagName = "NIVEL", Minimo = -5, Maximo = 5 });
        context.TagsValoresCongeladosIa.Add(new TagValorCongeladoIa { ClienteId = "C1", TagName = "NIVEL", MinimoMinutos = 30 });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var contador = context.TagsContadoresVidaIa.Single();
        Assert.True(contador.Ativo);
        Assert.Null(contador.ValorMaximo);
        Assert.Null(contador.ToleranciaPercentual);
        Assert.Null(contador.JanelaMinutos);
        var estado = context.TagsEstadosEquipamentoIa.Include(e => e.EquipamentoIa).Single();
        Assert.Equal("Equipamento X", estado.EquipamentoIa!.Nome);
        Assert.Equal(0.001, estado.ToleranciaEstado);
        var faixa = context.TagsFaixasValidasIa.Single();
        Assert.False(faixa.MinimoIndicaFalha);
        Assert.True(faixa.MaximoIndicaFalha);
        Assert.Equal(0, faixa.Tolerancia);
        Assert.Null(faixa.RetencaoMinutos);
        var congelado = context.TagsValoresCongeladosIa.Single();
        Assert.Equal(30, congelado.MinimoMinutos);
        Assert.Null(congelado.MinimoPontos);
    }

    [Fact]
    public void Up_RecusaDuplicataPorClienteETag_EAceitaOutroCliente()
    {
        using var connection = M.AbrirConexao();
        using (var context = M.CriarContexto(connection))
        {
            context.Database.Migrate();
            context.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = "C1", TagName = "T", Minimo = 0, Maximo = 1 });
            context.SaveChanges();
        }

        AssertFalhaAoGravar(connection, c => c.TagsFaixasValidasIa.Add(
            new TagFaixaValidaIa { ClienteId = "C1", TagName = "T", Minimo = 0, Maximo = 2 }));

        using var outro = M.CriarContexto(connection);
        outro.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = "C2", TagName = "T", Minimo = 0, Maximo = 2 });
        outro.SaveChanges();
        Assert.Equal(2L, M.Contar(connection, "TagsFaixasValidasIa"));
    }

    [Fact]
    public void Up_ChecksRecusamFaixaInvertidaAvancoNaoPositivoEEstadosVazios()
    {
        using var connection = M.AbrirConexao();
        int equipamentoId;
        using (var context = M.CriarContexto(connection))
        {
            context.Database.Migrate();
            equipamentoId = NovoEquipamento(context).Id;
        }

        AssertFalhaAoGravar(connection, c => c.TagsFaixasValidasIa.Add(
            new TagFaixaValidaIa { ClienteId = "C1", TagName = "T", Minimo = 5, Maximo = 5 }));
        AssertFalhaAoGravar(connection, c => c.TagsContadoresVidaIa.Add(
            new TagContadorVidaIa { ClienteId = "C1", TagName = "T", AvancoEsperadoPorMinuto = 0 }));
        AssertFalhaAoGravar(connection, c => c.TagsEstadosEquipamentoIa.Add(
            new TagEstadoEquipamentoIa { ClienteId = "C1", TagName = "T", EquipamentoIaId = equipamentoId, EstadosAnomalos = "" }));
        // Equipamento inexistente: FK.
        AssertFalhaAoGravar(connection, c => c.TagsEstadosEquipamentoIa.Add(
            new TagEstadoEquipamentoIa { ClienteId = "C1", TagName = "T", EquipamentoIaId = equipamentoId + 999, EstadosAnomalos = "1=A" }));
    }

    [Fact]
    public void Up_ApagarEquipamentoComRegra_FalhaERegraContinua()
    {
        using var connection = M.AbrirConexao();
        int equipamentoId;
        using (var context = M.CriarContexto(connection))
        {
            context.Database.Migrate();
            equipamentoId = NovoEquipamento(context).Id;
            context.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
                { ClienteId = "C1", TagName = "EST", EquipamentoIaId = equipamentoId, EstadosAnomalos = "1=A" });
            context.SaveChanges();
        }

        AssertFalhaAoGravar(connection, c => c.EquipamentosIa.Remove(c.EquipamentosIa.Single(e => e.Id == equipamentoId)));
        Assert.Equal(1L, M.Contar(connection, "TagsEstadosEquipamentoIa"));
        Assert.Equal(1L, M.Contar(connection, "EquipamentosIa"));
    }

    [Fact]
    public void Down_VoltaAT37_ApagaSoAs4Tabelas_PreservaOResto_EUpDeNovoFunciona()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        var migrator = context.GetService<IMigrator>();
        context.Database.Migrate();

        var equipamento = NovoEquipamento(context);
        context.TagsIaConfig.Add(new TagIaConfig { ClienteId = "C1", TagName = "EST", IaAtiva = true });
        context.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
            { ClienteId = "C1", TagName = "EST", EquipamentoIaId = equipamento.Id, EstadosAnomalos = "1=A" });
        context.SaveChanges();

        // Down
        migrator.Migrate(MigracaoT37);

        foreach (var tabela in Tabelas)
            Assert.False(M.TabelaExiste(connection, tabela), tabela);
        Assert.True(M.TabelaExiste(connection, "PerfisVersoesIa"));
        Assert.Equal(1L, M.Contar(connection, "EquipamentosIa"));
        Assert.Equal(1L, M.Contar(connection, "TagsIaConfig"));
        Assert.DoesNotContain(context.Database.GetAppliedMigrations(), m => m.EndsWith("_" + MigracaoT43, StringComparison.Ordinal));

        // Up de novo: tabelas vazias.
        migrator.Migrate();
        Assert.Empty(context.Database.GetPendingMigrations());
        foreach (var tabela in Tabelas)
            Assert.Equal(0L, M.Contar(connection, tabela));
    }

    [Fact]
    public void EnsureCreated_ComoNoReplay_CriaAs4Tabelas()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        context.Database.EnsureCreated();

        foreach (var tabela in Tabelas)
            Assert.True(M.TabelaExiste(connection, tabela), tabela);
    }

    private static EquipamentoIa NovoEquipamento(AppDbContext context)
    {
        var equipamento = new EquipamentoIa { ClienteId = "C1", Nome = "Equipamento X" };
        context.EquipamentosIa.Add(equipamento);
        context.SaveChanges();
        return equipamento;
    }

    private static void AssertColunas(Microsoft.Data.Sqlite.SqliteConnection connection, string tabela, string[] esperadas) =>
        Assert.Equal(
            esperadas.OrderBy(c => c, StringComparer.Ordinal),
            M.Colunas(connection, tabela).OrderBy(c => c, StringComparer.Ordinal));

    private static void AssertFalhaAoGravar(Microsoft.Data.Sqlite.SqliteConnection connection, Action<AppDbContext> alterar)
    {
        using var context = M.CriarContexto(connection);
        alterar(context);
        Assert.Throws<DbUpdateException>(() => context.SaveChanges());
    }
}
