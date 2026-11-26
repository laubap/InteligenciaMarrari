using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 45 (etapa 45.1): migration T45_RelacaoTags (tabelas TagsRelacoesIa
/// e TagsRelacoesVersoesIa), só aditiva. SQLite em memória: nenhum banco real
/// é aberto. Nomes de tag e de equipamento fictícios.
/// </summary>
public class RelacaoTagsMigrationTests
{
    private const string MigracaoT45 = "T45_RelacaoTags";
    private const string MigracaoT44 = "20261125143253_T44_BalancoMassa";
    private const string Tabela = "TagsRelacoesIa";
    private const string TabelaVersoes = "TagsRelacoesVersoesIa";

    [Fact]
    public void T45_VemLogoDepoisDaT44_ESemMudancaPendente()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        var migracoes = context.Database.GetMigrations().ToList();

        // T45.5 (26/11): a T45_5_RotulosEstados veio depois da T45.
        var t45 = migracoes.FindIndex(m => m.EndsWith("_" + MigracaoT45, StringComparison.Ordinal));
        Assert.True(t45 > 0);
        Assert.Equal(MigracaoT44, migracoes[t45 - 1]);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Up_EmSqliteVazio_CriaAsDuasTabelasComColunasEIndices_ESemFkNasVersoes()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        // Só até a T45: a T46 (26/11) acrescenta colunas (RelacaoDinamicaMigrationTests).
        context.GetService<IMigrator>().Migrate("20261125163107_" + MigracaoT45);

        Assert.True(M.TabelaExiste(connection, Tabela));
        Assert.True(M.TabelaExiste(connection, TabelaVersoes));
        Assert.True(M.IndiceExiste(connection, $"IX_{Tabela}_ClienteId_TagName_Nome"));
        Assert.True(M.IndiceExiste(connection, $"IX_{Tabela}_EquipamentoIaId"));
        Assert.True(M.IndiceExiste(connection, $"IX_{TabelaVersoes}_ClienteId_RelacaoIaId"));
        Assert.Equal(0L, M.Contar(connection, Tabela));
        Assert.Equal(0L, M.Contar(connection, TabelaVersoes));

        var colunas = new[]
        {
            "Ativo", "ClienteId", "CondicaoEstado", "DataAtualizacao", "DataCriacao", "Entradas", "EquipamentoIaId", "Id",
            "Intercepto", "JanelaMinutos", "Multiplicador", "Nome", "Observacao", "PeriodoFim", "PeriodoInicio",
            "PersistenciaMinutos", "Pontos", "R2", "Sigma1Minuto", "SimulacaoId", "TagName", "ToleranciaDesvio"
        };
        Assert.Equal(colunas, M.Colunas(connection, Tabela).OrderBy(c => c, StringComparer.Ordinal));
        // Versão = todas as colunas da relação + RelacaoIaId, Origem e DataVersao.
        Assert.Equal(
            colunas.Concat(["DataVersao", "Origem", "RelacaoIaId"]).OrderBy(c => c, StringComparer.Ordinal),
            M.Colunas(connection, TabelaVersoes).OrderBy(c => c, StringComparer.Ordinal));
        Assert.Equal(0L, M.EscalarBruto(connection, $"SELECT COUNT(*) FROM pragma_foreign_key_list('{TabelaVersoes}')"));
        Assert.Equal(1L, M.EscalarBruto(connection, $"SELECT COUNT(*) FROM pragma_foreign_key_list('{Tabela}')"));
    }

    [Fact]
    public void Up_PadroesDoModelo_GravamELeem()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        context.Database.Migrate();

        context.TagsRelacoesIa.Add(Linha("PREVISTA", "R1"));
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var linha = context.TagsRelacoesIa.Single();
        Assert.True(linha.Ativo);
        Assert.Equal("ENTRADA.A=1.5;ENTRADA.B=-0.25", linha.Entradas);
        Assert.Equal((3.0, 2.0, 12.0, 6.0), (linha.Intercepto, linha.Sigma1Minuto, linha.ToleranciaDesvio, linha.Multiplicador));
        Assert.Null(linha.CondicaoEstado);
        Assert.Null(linha.JanelaMinutos);
        Assert.Null(linha.PersistenciaMinutos);
        Assert.Null(linha.PeriodoInicio);
        Assert.Null(linha.PeriodoFim);
        Assert.Null(linha.Pontos);
        Assert.Null(linha.R2);
        Assert.Null(linha.SimulacaoId);
        Assert.Null(linha.EquipamentoIaId);
        Assert.Null(linha.DataAtualizacao);
    }

    [Fact]
    public void Up_MesmaTagComNomesDiferentes_Aceita_MesmoNomeRecusa_OutroClienteAceita()
    {
        using var connection = M.AbrirConexao();
        using (var context = M.CriarContexto(connection))
        {
            context.Database.Migrate();
            context.TagsRelacoesIa.Add(Linha("PREVISTA", "R1"));
            context.TagsRelacoesIa.Add(Linha("PREVISTA", "R2", l => l.CondicaoEstado = "EST=2"));
            context.SaveChanges();
        }

        AssertFalhaAoGravar(connection, c => c.TagsRelacoesIa.Add(Linha("PREVISTA", "R1")));

        using var outro = M.CriarContexto(connection);
        var linha = Linha("PREVISTA", "R1");
        linha.ClienteId = "C2";
        outro.TagsRelacoesIa.Add(linha);
        outro.SaveChanges();
        Assert.Equal(3L, M.Contar(connection, Tabela));
    }

    [Fact]
    public void Up_ChecksRecusamValoresInvalidos_EEquipamentoInexistente()
    {
        using var connection = M.AbrirConexao();
        using (var context = M.CriarContexto(connection))
            context.Database.Migrate();

        AssertFalhaAoGravar(connection, c => c.TagsRelacoesIa.Add(Linha("P", "R", l => l.ToleranciaDesvio = 0)));
        AssertFalhaAoGravar(connection, c => c.TagsRelacoesIa.Add(Linha("P", "R", l => l.Sigma1Minuto = 0)));
        AssertFalhaAoGravar(connection, c => c.TagsRelacoesIa.Add(Linha("P", "R", l => l.Multiplicador = -6)));
        AssertFalhaAoGravar(connection, c => c.TagsRelacoesIa.Add(Linha("P", "R", l => l.Entradas = "")));
        AssertFalhaAoGravar(connection, c => c.TagsRelacoesIa.Add(Linha("P", "", null)));
        AssertFalhaAoGravar(connection, c => c.TagsRelacoesIa.Add(Linha("P", "R", l => l.EquipamentoIaId = 999)));
        Assert.Equal(0L, M.Contar(connection, Tabela));
    }

    [Fact]
    public void Up_ApagarEquipamentoComRelacao_Falha_EVersaoNaoTemFk()
    {
        using var connection = M.AbrirConexao();
        int equipamentoId;
        using (var context = M.CriarContexto(connection))
        {
            context.Database.Migrate();
            var equipamento = new EquipamentoIa { ClienteId = "C1", Nome = "Bomba X" };
            context.EquipamentosIa.Add(equipamento);
            context.SaveChanges();
            equipamentoId = equipamento.Id;
            var relacao = Linha("PREVISTA", "R1", l => l.EquipamentoIaId = equipamentoId);
            context.TagsRelacoesIa.Add(relacao);
            context.SaveChanges();
            // Versão de uma relação e de um equipamento que não existem: sem FK, grava.
            context.TagsRelacoesVersoesIa.Add(TagRelacaoVersaoIa.CopiarDe(
                Linha("OUTRA", "R9", l => { l.Id = 777; l.EquipamentoIaId = 888; }),
                OrigemVersaoRelacao.Calibracao, new DateTime(2026, 11, 25, 10, 0, 0)));
            context.SaveChanges();
        }

        AssertFalhaAoGravar(connection, c => c.EquipamentosIa.Remove(c.EquipamentosIa.Single(e => e.Id == equipamentoId)));
        Assert.Equal(1L, M.Contar(connection, Tabela));
        Assert.Equal(1L, M.Contar(connection, TabelaVersoes));
        Assert.Equal(1L, M.Contar(connection, "EquipamentosIa"));
    }

    [Fact]
    public void Down_VoltaAT44_ApagaSoAsDuasTabelas_PreservaOResto_EUpDeNovoFunciona()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        var migrator = context.GetService<IMigrator>();
        context.Database.Migrate();

        context.TagsIaConfig.Add(new TagIaConfig { ClienteId = "C1", TagName = "PREVISTA", IaAtiva = true });
        context.TagsBalancosMassaIa.Add(new TagBalancoMassaIa
        {
            ClienteId = "C1", TagName = "NIVEL", Fluxos = "E=+1", Coeficiente = 1, ToleranciaDeficit = 1
        });
        context.TagsRelacoesIa.Add(Linha("PREVISTA", "R1"));
        context.SaveChanges();

        migrator.Migrate(MigracaoT44);

        Assert.False(M.TabelaExiste(connection, Tabela));
        Assert.False(M.TabelaExiste(connection, TabelaVersoes));
        Assert.Equal(1L, M.Contar(connection, "TagsBalancosMassaIa"));
        Assert.Equal(1L, M.Contar(connection, "TagsIaConfig"));
        Assert.DoesNotContain(context.Database.GetAppliedMigrations(), m => m.EndsWith("_" + MigracaoT45, StringComparison.Ordinal));

        migrator.Migrate();
        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.Equal(0L, M.Contar(connection, Tabela));
    }

    [Fact]
    public void EnsureCreated_ComoNoReplay_CriaAsDuasTabelas()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        context.Database.EnsureCreated();

        Assert.True(M.TabelaExiste(connection, Tabela));
        Assert.True(M.TabelaExiste(connection, TabelaVersoes));
    }

    internal static TagRelacaoIa Linha(string tag, string nome, Action<TagRelacaoIa>? ajustar = null)
    {
        var linha = new TagRelacaoIa
        {
            ClienteId = "C1",
            TagName = tag,
            Nome = nome,
            Entradas = "ENTRADA.A=1.5;ENTRADA.B=-0.25",
            Intercepto = 3,
            Sigma1Minuto = 2,
            ToleranciaDesvio = 12,
            Multiplicador = 6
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
