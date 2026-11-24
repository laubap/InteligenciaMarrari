using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

namespace IAApi.Tests;

// BACKLOG 37, D3a (27.3b): migration T37_AddTagPerfilVersao, só aditiva.
// Tudo em SQLite em memória (auxiliares dos testes da RC-5): nenhum banco
// real é aberto.
public sealed class PerfilVersaoMigrationTests
{
    private const string MigracaoT37 = "T37_AddTagPerfilVersao";
    private const string MigracaoRc5 = "20261113160248_RC5_AddTagRegimeComponente";

    private static readonly string[] ColunasEsperadas =
    [
        "Amplitude", "ClienteId", "ConfiancaDeadband", "DataTreinamento",
        "DataVersao", "DeadbandSugerido", "DesvioPadrao", "Id",
        "JustificativaDeadbandSugerido", "Maximo", "Media", "Minimo",
        "Origem", "PercentualZeros", "PerfilIaId", "PeriodoFim",
        "PeriodoInicio", "QuantidadePicos", "SimulacaoId", "TagName",
        "TotalOutliersRemovidos", "TotalRegistrosHistorico",
        "TotalRegistrosUsados", "VariacaoMedia",
        "VariacaoMinimaCalculadaAutomaticamente", "VariacaoMinimaRelevante"
    ];

    [Fact]
    public void T37_VemLogoDepoisDaRc5()
    {
        // Até a G0 do BACKLOG 43 a T37 era a última; a T43 veio depois.
        using var conexao = M.AbrirConexao();
        using var contexto = M.CriarContexto(conexao);

        var migracoes = contexto.Database.GetMigrations().ToList();
        var indiceT37 = migracoes.FindIndex(m => m.EndsWith("_" + MigracaoT37, StringComparison.Ordinal));

        Assert.True(indiceT37 > 0);
        Assert.Equal(MigracaoRc5, migracoes[indiceT37 - 1]);
        Assert.Equal(PerfilTagService.MigrationVersoes, MigracaoT37);
    }

    [Fact]
    public void Up_CriaATabelaComTodasAsColunas_OIndice_ESemFk()
    {
        using var conexao = M.AbrirConexao();
        using var contexto = M.CriarContexto(conexao);

        contexto.Database.Migrate();

        Assert.Empty(contexto.Database.GetPendingMigrations());
        Assert.True(M.TabelaExiste(conexao, "PerfisVersoesIa"));
        Assert.Equal(
            ColunasEsperadas,
            M.Colunas(conexao, "PerfisVersoesIa").OrderBy(c => c, StringComparer.Ordinal));
        Assert.True(M.IndiceExiste(conexao, "IX_PerfisVersoesIa_ClienteId_TagName_DataVersao"));
        Assert.Equal(
            0L,
            Convert.ToInt64(M.EscalarBruto(
                conexao, "SELECT COUNT(*) FROM pragma_foreign_key_list('PerfisVersoesIa')")));
        Assert.Equal(0L, M.Contar(conexao, "PerfisVersoesIa"));
    }

    [Fact]
    public void Colunas_SaoAsDePerfisIa_MaisPerfilIaId_EOsMetadados()
    {
        using var conexao = M.AbrirConexao();
        using var contexto = M.CriarContexto(conexao);
        contexto.Database.Migrate();

        var dePerfis = M.Colunas(conexao, "PerfisIa").Where(c => c != "Id");
        var metadados = new[]
        {
            "Id", "PerfilIaId", "Origem", "PeriodoInicio", "PeriodoFim", "SimulacaoId", "DataVersao"
        };

        Assert.Equal(
            dePerfis.Concat(metadados).OrderBy(c => c, StringComparer.Ordinal),
            M.Colunas(conexao, "PerfisVersoesIa").OrderBy(c => c, StringComparer.Ordinal));
    }

    [Fact]
    public void Up_NaoMudaPerfisIa_NemOsDadosExistentes()
    {
        using var conexao = M.AbrirConexao();
        using var contexto = M.CriarContexto(conexao);
        var migrator = contexto.GetService<IMigrator>();

        migrator.Migrate(MigracaoRc5);
        contexto.PerfisIa.Add(PerfilTagSimulacaoPorPeriodoTests.PerfilExistente());
        contexto.SaveChanges();

        var colunasAntes = M.Colunas(conexao, "PerfisIa");
        var linhaAntes = LinhaPerfil(conexao);
        var esquemaAntes = EsquemaPerfisIa(conexao);

        migrator.Migrate();

        Assert.Equal(colunasAntes, M.Colunas(conexao, "PerfisIa"));
        Assert.Equal(linhaAntes, LinhaPerfil(conexao));
        Assert.Equal(esquemaAntes, EsquemaPerfisIa(conexao));
    }

    [Fact]
    public void Down_VoltaARc5_PreservaPerfisIa_EUpDeNovoFunciona()
    {
        using var conexao = M.AbrirConexao();
        using var contexto = M.CriarContexto(conexao);
        var migrator = contexto.GetService<IMigrator>();

        contexto.Database.Migrate();
        var perfil = PerfilTagSimulacaoPorPeriodoTests.PerfilExistente();
        contexto.PerfisIa.Add(perfil);
        contexto.SaveChanges();
        contexto.PerfisVersoesIa.Add(
            TagPerfilVersaoIa.CopiarDe(
                perfil, OrigemVersaoPerfil.Treino24h, null, null, null, new DateTime(2026, 11, 17, 12, 0, 0)));
        contexto.SaveChanges();
        var linhaAntes = LinhaPerfil(conexao);

        // Down
        migrator.Migrate(MigracaoRc5);

        Assert.False(M.TabelaExiste(conexao, "PerfisVersoesIa"));
        Assert.Equal(linhaAntes, LinhaPerfil(conexao));
        Assert.DoesNotContain(
            contexto.Database.GetAppliedMigrations(),
            m => m.EndsWith("_" + MigracaoT37, StringComparison.Ordinal));

        // Up de novo: tabela vazia.
        migrator.Migrate();

        Assert.Empty(contexto.Database.GetPendingMigrations());
        Assert.True(M.TabelaExiste(conexao, "PerfisVersoesIa"));
        Assert.Equal(0L, M.Contar(conexao, "PerfisVersoesIa"));
        Assert.Equal(linhaAntes, LinhaPerfil(conexao));
    }

    [Fact]
    public void EnsureCreated_ComoNoReplay_CriaATabelaVazia()
    {
        using var conexao = M.AbrirConexao();
        using var contexto = M.CriarContexto(conexao);

        contexto.Database.EnsureCreated();

        Assert.True(M.TabelaExiste(conexao, "PerfisVersoesIa"));
        Assert.Empty(contexto.PerfisVersoesIa);
    }

    private static string LinhaPerfil(SqliteConnection conexao)
    {
        using var comando = conexao.CreateCommand();
        comando.CommandText = "SELECT * FROM PerfisIa ORDER BY Id";
        using var leitor = comando.ExecuteReader();
        var linhas = new List<string>();

        while (leitor.Read())
        {
            linhas.Add(string.Join(
                "|",
                Enumerable.Range(0, leitor.FieldCount)
                    .Select(i => $"{leitor.GetName(i)}={leitor.GetValue(i)}")));
        }

        return string.Join("\n", linhas);
    }

    private static string? EsquemaPerfisIa(SqliteConnection conexao) =>
        M.EscalarBruto(
                conexao,
                "SELECT group_concat(sql, ';') FROM sqlite_master " +
                "WHERE tbl_name = 'PerfisIa' ORDER BY name")
            ?.ToString();
}
