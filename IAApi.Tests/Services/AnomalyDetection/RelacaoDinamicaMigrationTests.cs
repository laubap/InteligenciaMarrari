using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 46 (T46.1): migration T46_RelacaoDinamica (TauMinutos,
/// SentidoDescontinuidade e MultiplicadorDescontinuidade em TagsRelacoesIa e
/// TagsRelacoesVersoesIa), só aditiva. SQLite em memória: nenhum banco real é
/// aberto. Nomes fictícios.
/// </summary>
public class RelacaoDinamicaMigrationTests
{
    private const string MigracaoT46 = "T46_RelacaoDinamica";
    private const string MigracaoT45_5 = "20261126145232_T45_5_RotulosEstados";
    private const string Tabela = "TagsRelacoesIa";
    private const string TabelaVersoes = "TagsRelacoesVersoesIa";
    private static readonly string[] Novas = ["MultiplicadorDescontinuidade", "SentidoDescontinuidade", "TauMinutos"];

    [Fact]
    public void T46_VemLogoDepoisDaT45_5_ESemMudancaPendente()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);

        var migracoes = context.Database.GetMigrations().ToList();

        // 01/12: a T47_DetalheTecnico veio depois da T46.
        var t46 = migracoes.FindIndex(m => m.EndsWith("_" + MigracaoT46, StringComparison.Ordinal));
        Assert.True(t46 > 0);
        Assert.Equal(MigracaoT45_5, migracoes[t46 - 1]);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Up_SobreLinhasExistentes_AcrescentaAsTresColunasNulasNasDuasTabelas_ESoIsso()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        var migrator = context.GetService<IMigrator>();
        migrator.Migrate(MigracaoT45_5);
        var antes = M.Colunas(connection, Tabela);
        var antesVersoes = M.Colunas(connection, TabelaVersoes);
        // Linhas inseridas por SQL (o modelo novo já tem as colunas da T46).
        M.EscalarBruto(connection,
            $"INSERT INTO \"{Tabela}\" (\"ClienteId\", \"TagName\", \"Nome\", \"Ativo\", \"Entradas\", \"Intercepto\", " +
            "\"Sigma1Minuto\", \"ToleranciaDesvio\", \"Multiplicador\", \"DataCriacao\") " +
            "VALUES ('C1', 'PREVISTA', 'R1', 1, 'ENTRADA.A=1.5;ENTRADA.B=-0.25', 3, 2, 12, 6, '2026-11-26 00:00:00')");
        M.EscalarBruto(connection,
            $"INSERT INTO \"{TabelaVersoes}\" (\"RelacaoIaId\", \"ClienteId\", \"TagName\", \"Nome\", \"Ativo\", \"Entradas\", " +
            "\"Intercepto\", \"Sigma1Minuto\", \"ToleranciaDesvio\", \"Multiplicador\", \"DataCriacao\", \"Origem\", \"DataVersao\") " +
            "VALUES (1, 'C1', 'PREVISTA', 'R1', 1, 'A=1', 0, 1, 2, 6, '2026-11-26 00:00:00', 'calibracao', '2026-11-26 00:00:00')");

        migrator.Migrate();

        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.Equal(antes.Concat(Novas).OrderBy(c => c, StringComparer.Ordinal),
            M.Colunas(connection, Tabela).OrderBy(c => c, StringComparer.Ordinal));
        Assert.Equal(antesVersoes.Concat(Novas).OrderBy(c => c, StringComparer.Ordinal),
            M.Colunas(connection, TabelaVersoes).OrderBy(c => c, StringComparer.Ordinal));
        var linha = context.TagsRelacoesIa.AsNoTracking().Single();
        Assert.Equal(("R1", "ENTRADA.A=1.5;ENTRADA.B=-0.25", 12.0), (linha.Nome, linha.Entradas, linha.ToleranciaDesvio));
        Assert.Null(linha.TauMinutos);
        Assert.Null(linha.SentidoDescontinuidade);
        Assert.Null(linha.MultiplicadorDescontinuidade);
        var versao = context.TagsRelacoesVersoesIa.AsNoTracking().Single();
        Assert.Null(versao.TauMinutos);
        Assert.Null(versao.SentidoDescontinuidade);
        Assert.Null(versao.MultiplicadorDescontinuidade);
    }

    [Fact]
    public void Up_GravaELeOsCamposNovos_ENulosPorPadrao_ASemCheck()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        context.Database.Migrate();

        context.TagsRelacoesIa.Add(RelacaoTagsMigrationTests.Linha("TEMP", "Dinâmica", l =>
        {
            l.Entradas = "CORRENTE^2=0.0088";
            l.TauMinutos = 44.78643859881629;
            l.SentidoDescontinuidade = SentidoDescontinuidadeRelacao.Queda;
            l.MultiplicadorDescontinuidade = 8;
        }));
        context.TagsRelacoesIa.Add(RelacaoTagsMigrationTests.Linha("TEMP", "Estática"));
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var linhas = context.TagsRelacoesIa.AsNoTracking().OrderBy(l => l.Id).ToList();
        Assert.Equal(("CORRENTE^2=0.0088", 44.78643859881629, "queda", 8.0),
            (linhas[0].Entradas, linhas[0].TauMinutos!.Value, linhas[0].SentidoDescontinuidade, linhas[0].MultiplicadorDescontinuidade!.Value));
        Assert.Null(linhas[1].TauMinutos);
        Assert.Null(new TagRelacaoIa().TauMinutos);
        Assert.Null(new TagRelacaoIa().SentidoDescontinuidade);
        Assert.Null(new TagRelacaoIa().MultiplicadorDescontinuidade);
        // Sem CHECK (como na T45.5; no SQLite exigiria reconstruir a tabela): a validação é no código.
        // Os CHECKs continuam só os 5 da T45 (tolerância, σ, multiplicador, entradas e nome).
        var sql = (string)M.EscalarBruto(connection, $"SELECT sql FROM sqlite_master WHERE type = 'table' AND name = '{Tabela}'")!;
        Assert.Equal(5, sql.Split("CONSTRAINT \"CK_").Length - 1);
    }

    [Fact]
    public void Down_VoltaAT45_5_TiraSoAsColunas_PreservaAsLinhas_EUpDeNovoFunciona()
    {
        using var connection = M.AbrirConexao();
        using var context = M.CriarContexto(connection);
        var migrator = context.GetService<IMigrator>();
        context.Database.Migrate();
        var relacao = RelacaoTagsMigrationTests.Linha("TEMP", "R1", l => l.TauMinutos = 30);
        context.TagsRelacoesIa.Add(relacao);
        context.SaveChanges();
        context.TagsRelacoesVersoesIa.Add(TagRelacaoVersaoIa.CopiarDe(relacao, OrigemVersaoRelacao.Calibracao, new DateTime(2026, 11, 26)));
        context.SaveChanges();

        migrator.Migrate(MigracaoT45_5);

        foreach (var tabela in new[] { Tabela, TabelaVersoes })
        {
            Assert.Empty(M.Colunas(connection, tabela).Intersect(Novas));
            Assert.Equal(1L, M.Contar(connection, tabela));
        }
        Assert.Equal("ENTRADA.A=1.5;ENTRADA.B=-0.25", M.EscalarBruto(connection, $"SELECT \"Entradas\" FROM \"{Tabela}\""));

        migrator.Migrate();
        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.Equal(Novas, M.Colunas(connection, Tabela).Intersect(Novas).OrderBy(c => c, StringComparer.Ordinal));
    }
}
