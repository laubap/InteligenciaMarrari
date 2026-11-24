using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IAApi.Cp300OfflineReplay;

// Infraestrutura comum dos subcomandos que gravam cadastro num banco da IAApi
// em arquivo: "cadastrar-regimes" (RC-12) e "cadastrar-regras" (BACKLOG 43).
// Extraida do cadastrar-regimes sem mudar o comportamento nem as mensagens:
//   - nunca cria banco (o arquivo tem de existir);
//   - sem gravar, conexao somente leitura;
//   - confere a migration exigida antes de qualquer leitura;
//   - resolve a grafia da tag em TagsIaConfig (com ou sem "<cliente>.").
internal static class CadastroBanco
{
    /// <summary>Caminho completo de um banco que ja existe.</summary>
    public static string CaminhoExistente(string? bancoPath)
    {
        if (string.IsNullOrWhiteSpace(bancoPath))
            throw new ArgumentException("Informe --db.");
        var caminho = Path.GetFullPath(bancoPath);
        // Nunca cria banco: Mode=ReadWrite (sem Create) tambem recusaria, mas a mensagem fica clara aqui.
        if (!File.Exists(caminho))
            throw new InvalidOperationException($"Banco nao encontrado: {caminho}. O subcomando nunca cria banco.");
        return caminho;
    }

    public static string StringConexao(string caminho, bool gravar) =>
        new SqliteConnectionStringBuilder
        {
            DataSource = caminho,
            Mode = gravar ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
            // Sem pool: o arquivo fica livre ao terminar (copia, hash, roteiro).
            Pooling = false
        }.ToString();

    /// <summary>Recusa banco sem __EFMigrationsHistory ou sem a migration cujo nome termina em <paramref name="sufixo"/>.</summary>
    public static void ConferirMigracao(SqliteConnection connection, string sufixo, string mensagemSeFaltar)
    {
        using var comando = connection.CreateCommand();
        comando.CommandText =
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsHistory'";
        if (Convert.ToInt64(comando.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
            throw new InvalidOperationException("O banco nao tem __EFMigrationsHistory: nao parece um ia_config.db da IAApi.");
        comando.CommandText = "SELECT COUNT(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" LIKE $sufixo";
        comando.Parameters.AddWithValue("$sufixo", "%" + sufixo);
        if (Convert.ToInt64(comando.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
            throw new InvalidOperationException(mensagemSeFaltar);
    }

    /// <summary>Tags do cliente em TagsIaConfig, com a grafia do banco (o runtime compara exato).</summary>
    public static async Task<List<string>> TagsMonitoradasAsync(AppDbContext db, string clienteId)
    {
        var monitoradas = await db.TagsIaConfig.AsNoTracking()
            .Where(t => t.ClienteId == clienteId)
            .Select(t => t.TagName)
            .ToListAsync();
        if (monitoradas.Count == 0)
            throw new InvalidOperationException(
                $"O cliente '{clienteId}' nao tem nenhuma tag em TagsIaConfig (confira a grafia exata do ClienteId).");
        return monitoradas;
    }

    /// <summary>
    /// Convencao de nomes do cliente: o banco (TagsIaConfig, PerfisIa) e o
    /// Bridge podem usar "&lt;cliente&gt;.TAG", enquanto um CSV de replay usa
    /// "TAG". A tag e procurada como veio e, se nao achar, como
    /// "&lt;cliente&gt;.&lt;tag&gt;". Nula se nao achar de nenhum jeito.
    /// </summary>
    public static string? ResolverMonitorada(IReadOnlyList<string> monitoradas, string clienteId, string tag)
    {
        var prefixo = clienteId + ".";
        return monitoradas.FirstOrDefault(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) ??
               monitoradas.FirstOrDefault(t => string.Equals(t, prefixo + tag, StringComparison.OrdinalIgnoreCase));
    }
}
