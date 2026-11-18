using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IAApi.Cp300OfflineReplay;

// Subcomando "cadastrar-regimes" (RC-12, PLANO_REGIME_COMBINADO.md §6.3;
// BACKLOG, linha RC-12). E a CARGA UNICA dos regimes do PK2 iguais a "combr":
// a D5 (API de regime, tarefa 37) passa a editar as mesmas linhas depois.
//
// E a unica parte desta ferramenta que abre um banco em arquivo. Regras:
//   - nunca cria banco: o arquivo tem de existir e ter a migration RC-5;
//   - sem --gravar, so le (conexao somente leitura) e mostra o que faria;
//   - grava numa transacao e confere as linhas antes do commit;
//   - so toca nas linhas de regime do cliente informado.
// As linhas saem do mesmo codigo que monta o banco em memoria do replay
// (Cp300Replay.MontarConfiguracoesRegime), com os valores padrao do modelo.
// Nao chama a API nem o Bridge. Quem garante que a IAApi esta parada e que
// existe copia de seguranca e o roteiro (Docs/ROTEIRO_RC12.md).

/// <summary>O que o subcomando faz.</summary>
public enum Cp300CadastroRegimesAcao
{
    /// <summary>Grava as configuracoes de --regime (recusa se o cliente ja tiver alguma).</summary>
    Cadastrar,

    /// <summary>So mostra as configuracoes do cliente.</summary>
    Listar,

    /// <summary>Ativo = false em todas as configuracoes do cliente (rollback sem apagar).</summary>
    Desativar,

    /// <summary>Apaga os componentes e as configuracoes do cliente.</summary>
    Remover
}

/// <summary>Parametros do subcomando cadastrar-regimes.</summary>
public sealed record Cp300CadastroRegimesOptions
{
    /// <summary>Arquivo SQLite (ia_config.db ou copia). Tem de existir.</summary>
    public required string BancoPath { get; init; }

    /// <summary>ClienteId exatamente como em TagsIaConfig (ex.: PK2).</summary>
    public required string ClienteId { get; init; }

    public Cp300CadastroRegimesAcao Acao { get; init; } = Cp300CadastroRegimesAcao.Cadastrar;

    /// <summary>Tag analisada -> componentes ("TAG42+TAG43+TAG46"), como em --regime.</summary>
    public IReadOnlyDictionary<string, string> Regimes { get; init; } = new Dictionary<string, string>();

    /// <summary>Tag de regime -> mapa canonico, como em --regime-mapa.</summary>
    public IReadOnlyDictionary<string, string> Mapas { get; init; } = new Dictionary<string, string>();

    /// <summary>False (padrao) = simulacao: abre o banco so para leitura e nao grava nada.</summary>
    public bool Gravar { get; init; }

    public TextWriter? Log { get; init; }
}

/// <summary>Um componente 2..N como esta (ou ficaria) no banco.</summary>
public sealed record Cp300ComponenteRegime(int Ordem, string TagRegime, string? MapaEstados, double ToleranciaEstado);

/// <summary>Uma configuracao de regime como esta (ou ficaria) no banco.</summary>
public sealed record Cp300ConfiguracaoRegime(
    string ClienteId,
    string TagName,
    string TagRegime,
    string? MapaEstados,
    bool Ativo,
    int LagMinutos,
    int ToleranciaAlinhamentoMinutos,
    double ToleranciaEstado,
    int MinimoAmostrasPorRegime,
    IReadOnlyList<Cp300ComponenteRegime> Componentes)
{
    /// <summary>Uma linha de texto estavel (InvariantCulture), usada no log e na conferencia.</summary>
    public string Descrever()
    {
        var tags = string.Join(Cp300Replay.SeparadorComponentes, new[] { TagRegime }.Concat(Componentes.Select(c => c.TagRegime)));
        var cabecalho = FormattableString.Invariant(
            $"{ClienteId} {TagName} <- {tags} | Ativo={(Ativo ? 1 : 0)} Lag={LagMinutos} TolAlinh={ToleranciaAlinhamentoMinutos} TolEstado={ToleranciaEstado:R} Minimo={MinimoAmostrasPorRegime} | mapas: 1={MapaEstados ?? "(sem)"}");
        return cabecalho + string.Concat(Componentes.Select(c =>
            FormattableString.Invariant($" {c.Ordem}={c.MapaEstados ?? "(sem)"}(tol {c.ToleranciaEstado:R})")));
    }
}

/// <summary>Resultado: as configuracoes do cliente antes e (com --gravar) depois.</summary>
public sealed record Cp300CadastroRegimesResultado(
    Cp300CadastroRegimesAcao Acao,
    bool Gravado,
    IReadOnlyList<Cp300ConfiguracaoRegime> Antes,
    IReadOnlyList<Cp300ConfiguracaoRegime> Planejado,
    IReadOnlyList<Cp300ConfiguracaoRegime> Depois);

public static class Cp300CadastroRegimes
{
    /// <summary>Migration que cria TagsRegimesComponentesIa e MapaEstados (RC-5, tarefa 35).</summary>
    public const string MigracaoRc5 = "_RC5_AddTagRegimeComponente";

    public static async Task<Cp300CadastroRegimesResultado> RunAsync(Cp300CadastroRegimesOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var log = options.Log ?? TextWriter.Null;
        if (string.IsNullOrWhiteSpace(options.ClienteId))
            throw new ArgumentException("Informe --cliente.");
        var clienteId = options.ClienteId.Trim();
        if (string.IsNullOrWhiteSpace(options.BancoPath))
            throw new ArgumentException("Informe --db.");
        var caminho = Path.GetFullPath(options.BancoPath);
        // Nunca cria banco: Mode=ReadWrite (sem Create) tambem recusaria, mas a mensagem fica clara aqui.
        if (!File.Exists(caminho))
            throw new InvalidOperationException($"Banco nao encontrado: {caminho}. O subcomando nunca cria banco.");

        var acao = options.Acao;
        var gravar = options.Gravar && acao != Cp300CadastroRegimesAcao.Listar;
        if (acao == Cp300CadastroRegimesAcao.Cadastrar)
        {
            if (options.Regimes.Count == 0)
                throw new ArgumentException("Cadastrar exige pelo menos um --regime.");
            // Mesmas regras do replay com --regime-combinado, sem as que dependem do CSV.
            Cp300Replay.ValidateRegimes(options.Regimes, options.Mapas, regimeCombinado: true, tags: null, dataset: null);
        }
        else if (options.Regimes.Count > 0 || options.Mapas.Count > 0)
        {
            throw new ArgumentException($"--regime e --regime-mapa so valem para cadastrar (acao: {acao}).");
        }

        var conexao = new SqliteConnectionStringBuilder
        {
            DataSource = caminho,
            Mode = gravar ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
            // Sem pool: o arquivo fica livre ao terminar (copia, hash, roteiro).
            Pooling = false
        }.ToString();

        log.WriteLine($"Banco: {caminho} | Cliente: {clienteId} | Acao: {acao} | " +
                      (gravar ? "GRAVAR" : "simulacao (somente leitura; nada sera gravado)"));

        await using var connection = new SqliteConnection(conexao);
        await connection.OpenAsync();
        ConferirMigracaoRc5(connection);

        var dbOptions = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(dbOptions);

        var antes = await LerAsync(db, clienteId);
        EscreverLista(log, "Antes", antes);

        IReadOnlyList<Cp300ConfiguracaoRegime> planejado;
        switch (acao)
        {
            case Cp300CadastroRegimesAcao.Listar:
                return new Cp300CadastroRegimesResultado(acao, false, antes, antes, antes);

            case Cp300CadastroRegimesAcao.Cadastrar:
            {
                await RecusarSeClienteJaTemRegimeAsync(db, clienteId);
                var configuracoes = await MontarAsync(db, clienteId, options.Regimes, options.Mapas, log);
                planejado = configuracoes.Select(c => Descrever(c.Configuracao, c.Extras))
                    .OrderBy(c => c.TagName, StringComparer.Ordinal).ToList();
                EscreverLista(log, "Planejado", planejado);
                if (!gravar)
                    return Simulacao(log, acao, antes, planejado);

                await using var transacao = await db.Database.BeginTransactionAsync();
                foreach (var (_, configuracao, _) in configuracoes)
                    db.TagsRegimesOperacionaisIa.Add(configuracao);
                await db.SaveChangesAsync();
                foreach (var (_, configuracao, extras) in configuracoes)
                {
                    foreach (var extra in extras)
                    {
                        extra.ConfiguracaoId = configuracao.Id;
                        db.TagsRegimesComponentesIa.Add(extra);
                    }
                }

                await db.SaveChangesAsync();
                return await ConferirEConfirmarAsync(db, transacao, clienteId, log, acao, antes, planejado);
            }

            case Cp300CadastroRegimesAcao.Desativar:
            {
                planejado = antes.Select(c => c with { Ativo = false }).ToList();
                EscreverLista(log, "Planejado", planejado);
                if (!gravar)
                    return Simulacao(log, acao, antes, planejado);

                await using var transacao = await db.Database.BeginTransactionAsync();
                var agora = DateTime.UtcNow;
                foreach (var configuracao in await db.TagsRegimesOperacionaisIa.Where(c => c.ClienteId == clienteId).ToListAsync())
                {
                    configuracao.Ativo = false;
                    configuracao.DataAtualizacao = agora;
                }

                await db.SaveChangesAsync();
                return await ConferirEConfirmarAsync(db, transacao, clienteId, log, acao, antes, planejado);
            }

            case Cp300CadastroRegimesAcao.Remover:
            {
                planejado = [];
                log.WriteLine($"Planejado: apagar {antes.Count} configuracao(oes) e {antes.Sum(c => c.Componentes.Count)} componente(s).");
                if (!gravar)
                    return Simulacao(log, acao, antes, planejado);

                await using var transacao = await db.Database.BeginTransactionAsync();
                var configuracoes = await db.TagsRegimesOperacionaisIa.Where(c => c.ClienteId == clienteId).ToListAsync();
                var ids = configuracoes.Select(c => c.Id).ToList();
                // Componentes primeiro: nao depende do PRAGMA foreign_keys para a cascata.
                db.TagsRegimesComponentesIa.RemoveRange(
                    await db.TagsRegimesComponentesIa.Where(c => ids.Contains(c.ConfiguracaoId)).ToListAsync());
                db.TagsRegimesOperacionaisIa.RemoveRange(configuracoes);
                await db.SaveChangesAsync();
                return await ConferirEConfirmarAsync(db, transacao, clienteId, log, acao, antes, planejado);
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(options), acao, "Acao desconhecida.");
        }
    }

    private static Cp300CadastroRegimesResultado Simulacao(
        TextWriter log, Cp300CadastroRegimesAcao acao,
        IReadOnlyList<Cp300ConfiguracaoRegime> antes, IReadOnlyList<Cp300ConfiguracaoRegime> planejado)
    {
        log.WriteLine("SIMULACAO: nada foi gravado. Para gravar, repita com --gravar.");
        return new Cp300CadastroRegimesResultado(acao, false, antes, planejado, antes);
    }

    /// <summary>Le de volta dentro da transacao; so confirma se for igual ao planejado.</summary>
    private static async Task<Cp300CadastroRegimesResultado> ConferirEConfirmarAsync(
        AppDbContext db, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transacao, string clienteId, TextWriter log,
        Cp300CadastroRegimesAcao acao, IReadOnlyList<Cp300ConfiguracaoRegime> antes, IReadOnlyList<Cp300ConfiguracaoRegime> planejado)
    {
        db.ChangeTracker.Clear();
        var depois = await LerAsync(db, clienteId);
        var esperado = planejado.Select(c => c.Descrever()).ToList();
        var obtido = depois.Select(c => c.Descrever()).ToList();
        if (!esperado.SequenceEqual(obtido, StringComparer.Ordinal))
        {
            await transacao.RollbackAsync();
            EscreverLista(log, "Lido (diferente do planejado)", depois);
            throw new InvalidOperationException("Conferencia falhou: o banco lido de volta difere do planejado. Transacao desfeita; nada gravado.");
        }

        await transacao.CommitAsync();
        EscreverLista(log, "Gravado e conferido", depois);
        log.WriteLine($"GRAVADO: {acao} no cliente {clienteId} ({depois.Count} configuracao(oes), " +
                      $"{depois.Sum(c => c.Componentes.Count)} componente(s) agora).");
        return new Cp300CadastroRegimesResultado(acao, true, antes, planejado, depois);
    }

    private static void ConferirMigracaoRc5(SqliteConnection connection)
    {
        using var comando = connection.CreateCommand();
        comando.CommandText =
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsHistory'";
        if (Convert.ToInt64(comando.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
            throw new InvalidOperationException("O banco nao tem __EFMigrationsHistory: nao parece um ia_config.db da IAApi.");
        comando.CommandText = "SELECT COUNT(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" LIKE $sufixo";
        comando.Parameters.AddWithValue("$sufixo", "%" + MigracaoRc5);
        if (Convert.ToInt64(comando.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
            throw new InvalidOperationException(
                "O banco nao tem a migration RC-5 (RC5_AddTagRegimeComponente; tarefa 35). Nada foi feito.");
    }

    private static async Task RecusarSeClienteJaTemRegimeAsync(AppDbContext db, string clienteId)
    {
        // Sem diferenciar caixa: "pk2" e "PK2" seriam a mesma planta para quem le.
        var clientes = await db.TagsRegimesOperacionaisIa.AsNoTracking().Select(c => c.ClienteId).ToListAsync();
        var existentes = clientes.Count(c => string.Equals(c?.Trim(), clienteId, StringComparison.OrdinalIgnoreCase));
        if (existentes > 0)
            throw new InvalidOperationException(
                $"O cliente {clienteId} ja tem {existentes} configuracao(oes) de regime. Carga unica: " +
                "use --remover (ou --desativar) antes, ou edite pela API de regime (D5). Nada foi gravado.");
    }

    private static async Task<List<(string Alvo, TagRegimeOperacionalIa Configuracao, List<TagRegimeComponenteIa> Extras)>> MontarAsync(
        AppDbContext db, string clienteId, IReadOnlyDictionary<string, string> regimes, IReadOnlyDictionary<string, string> mapas,
        TextWriter log)
    {
        // A tag analisada tem de estar monitorada no cliente, com a grafia do banco
        // (o provider compara ClienteId e TagName exatos).
        var monitoradas = await db.TagsIaConfig.AsNoTracking()
            .Where(t => t.ClienteId == clienteId)
            .Select(t => t.TagName)
            .ToListAsync();
        if (monitoradas.Count == 0)
            throw new InvalidOperationException(
                $"O cliente '{clienteId}' nao tem nenhuma tag em TagsIaConfig (confira a grafia exata do ClienteId).");

        // Convencao de nomes do cliente: no PK2 o banco (TagsIaConfig, PerfisIa) e o
        // Bridge usam "PK2.TAG27", enquanto o CSV do replay usa "TAG27". A tag
        // analisada e procurada como veio e, se nao achar, como "<cliente>.<tag>".
        var prefixo = clienteId + ".";
        string NomeAlvo(string alvo)
        {
            var nome = monitoradas.FirstOrDefault(t => string.Equals(t, alvo, StringComparison.OrdinalIgnoreCase)) ??
                       monitoradas.FirstOrDefault(t => string.Equals(t, prefixo + alvo, StringComparison.OrdinalIgnoreCase));
            return nome ?? throw new InvalidOperationException(
                $"--regime: {alvo} nao esta em TagsIaConfig do cliente {clienteId} (nem como {prefixo}{alvo}).");
        }

        var alvosResolvidos = regimes.Keys.Select(NomeAlvo).ToList();
        var comPrefixo = alvosResolvidos.Count(a => a.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase));
        if (comPrefixo != 0 && comPrefixo != alvosResolvidos.Count)
            throw new InvalidOperationException(
                $"Tags analisadas misturam nomes com e sem o prefixo {prefixo} em TagsIaConfig; " +
                "nao da para decidir a grafia dos componentes. Nada foi gravado.");

        // O componente vai para o Bridge com a grafia gravada (BuscarHistoricoPorPeriodo
        // usa TagRegime como veio). Se as tags analisadas usam o prefixo, o componente
        // sem prefixo ganha o mesmo; componente que ja tem '.' fica como veio.
        string NomeComponente(string tag)
        {
            var t = tag.Trim();
            return comPrefixo > 0 && !t.Contains('.') ? prefixo + t : t;
        }

        if (comPrefixo > 0)
            log.WriteLine($"Nomes: as tags do cliente em TagsIaConfig usam o prefixo '{prefixo}' (como o Bridge); " +
                          $"componentes e mapas sem prefixo serao gravados com ele (ex.: TAG42 -> {prefixo}TAG42).");

        var mapasGravados = mapas.ToDictionary(p => NomeComponente(p.Key), p => p.Value, StringComparer.OrdinalIgnoreCase);
        var configuracoes = Cp300Replay.MontarConfiguracoesRegime(
            clienteId, regimes, mapasGravados, regimeCombinado: true, NomeAlvo, NomeComponente);

        // Defesa extra: a regra de rotulo vale tambem para o nome gravado.
        foreach (var (alvo, configuracao, extras) in configuracoes)
        {
            foreach (var tag in new[] { configuracao.TagRegime }.Concat(extras.Select(e => e.TagRegime)))
            {
                if (Cp300Replay.IsLabelTag(tag))
                    throw new InvalidOperationException($"{alvo}: {tag} e rotulo do simulador (TAG60-TAG81). Nada foi gravado.");
            }
        }

        // Regime de 1 componente segue o caminho atual do runtime, que ignora o mapa.
        // O mapa nao e gravado (decisao da RC-12, 18/11): a linha fica igual a
        // do caminho atual, e a D5 nao a recusa por "mapa com 1 componente".
        foreach (var (alvo, configuracao, extras) in configuracoes)
        {
            if (extras.Count == 0 && configuracao.MapaEstados is not null)
            {
                log.WriteLine($"AVISO Regime {alvo}: 1 componente; o mapa de {configuracao.TagRegime} nao sera gravado " +
                              "(o runtime o ignoraria).");
                configuracao.MapaEstados = null;
            }
        }

        return configuracoes;
    }

    private static async Task<List<Cp300ConfiguracaoRegime>> LerAsync(AppDbContext db, string clienteId)
    {
        var configuracoes = await db.TagsRegimesOperacionaisIa.AsNoTracking()
            .Where(c => c.ClienteId == clienteId)
            .ToListAsync();
        var ids = configuracoes.Select(c => c.Id).ToList();
        var componentes = await db.TagsRegimesComponentesIa.AsNoTracking()
            .Where(c => ids.Contains(c.ConfiguracaoId))
            .ToListAsync();
        return configuracoes
            .OrderBy(c => c.TagName, StringComparer.Ordinal)
            .Select(c => Descrever(c, componentes.Where(x => x.ConfiguracaoId == c.Id)))
            .ToList();
    }

    private static Cp300ConfiguracaoRegime Descrever(TagRegimeOperacionalIa c, IEnumerable<TagRegimeComponenteIa> extras) =>
        new(c.ClienteId, c.TagName, c.TagRegime, c.MapaEstados, c.Ativo, c.LagMinutos, c.ToleranciaAlinhamentoMinutos,
            c.ToleranciaEstado, c.MinimoAmostrasPorRegime,
            extras.OrderBy(x => x.Ordem).Select(x => new Cp300ComponenteRegime(x.Ordem, x.TagRegime, x.MapaEstados, x.ToleranciaEstado)).ToList());

    private static void EscreverLista(TextWriter log, string titulo, IReadOnlyList<Cp300ConfiguracaoRegime> configuracoes)
    {
        log.WriteLine($"{titulo}: {configuracoes.Count} configuracao(oes), {configuracoes.Sum(c => c.Componentes.Count)} componente(s)");
        foreach (var configuracao in configuracoes.OrderBy(c => c.TagName, StringComparer.Ordinal))
            log.WriteLine("  " + configuracao.Descrever());
    }
}
