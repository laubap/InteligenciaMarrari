using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using IAApi.Configuration.TreinoPerfil;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAApi.Cp300OfflineReplay;

// BACKLOG 27.1: perfis de arquivo para o replay (--perfis) e perfis candidatos
// calculados com o PerfilTagService.SimularPerfilPorPeriodo de producao sobre o
// CSV (subcomando simular-perfis). Isolamento: so le e grava arquivos; SQLite
// em memoria; sem Bridge, sem API e sem o ia_config.db.

/// <summary>Perfis lidos de um JSON no formato Q3 (<see cref="Cp300Perfis.Ler"/>).</summary>
public sealed class Cp300PerfisArquivo
{
    public required string Caminho { get; init; }

    /// <summary>SHA-256 do arquivo, hex maiusculo.</summary>
    public required string Sha256 { get; init; }

    public required string ClienteId { get; init; }

    /// <summary>Nome curto da tag (sem o prefixo "cliente.") -> perfil; sem diferenciar maiusculas.</summary>
    public required IReadOnlyDictionary<string, TagPerfilIa> PorTag { get; init; }

    public TagPerfilIa? Buscar(string tag) =>
        PorTag.TryGetValue(Cp300Perfis.NomeCurto(tag, ClienteId), out var perfil) ? perfil : null;

    /// <summary>
    /// Copia nova do perfil da tag (todas as colunas, menos o Id), com o
    /// cliente e o nome da tag como o replay os usa (os do CSV).
    /// </summary>
    public TagPerfilIa CopiaPara(string tagNoCsv, string clienteId)
    {
        var origem = Buscar(tagNoCsv) ?? throw new InvalidOperationException($"Sem perfil para {tagNoCsv}.");
        var copia = new TagPerfilIa();
        foreach (var propriedade in Cp300Perfis.Propriedades)
            propriedade.SetValue(copia, propriedade.GetValue(origem));
        copia.Id = 0;
        copia.ClienteId = clienteId;
        copia.TagName = tagNoCsv;
        return copia;
    }
}

/// <summary>
/// Formato Q3 (o mesmo de tools/D3c/d3c_ler_copia.py):
/// <c>{ "origem", "tabela": "PerfisIa", "clienteId", "colunas": [...], "linhas": [ { coluna: valor } ] }</c>.
/// Decisoes de 18/11 (BACKLOG 27, "27.1 e 27.2"): TagName aceito como
/// "PK2.TAG22" ou "TAG22"; obrigatorios o TagName e os 4 campos da deteccao;
/// Id ignorado; coluna desconhecida recusada. Erros de conteudo saem como
/// <see cref="ArgumentException"/> (codigo 2 na linha de comando).
/// </summary>
public static class Cp300Perfis
{
    /// <summary>Colunas de PerfisIa, na ordem do Q3 (ordem das colunas no SQLite).</summary>
    public static readonly IReadOnlyList<string> Colunas =
    [
        "Id", "ClienteId", "TagName", "Media", "DesvioPadrao", "Minimo", "Maximo", "DataTreinamento",
        "Amplitude", "PercentualZeros", "QuantidadePicos", "VariacaoMedia", "TotalOutliersRemovidos",
        "TotalRegistrosHistorico", "TotalRegistrosUsados", "ConfiancaDeadband", "DeadbandSugerido",
        "JustificativaDeadbandSugerido", "VariacaoMinimaCalculadaAutomaticamente", "VariacaoMinimaRelevante"
    ];

    /// <summary>Os 4 campos que a deteccao usa (PredictionDetectionPreparationService).</summary>
    public static readonly IReadOnlyList<string> CamposDaDeteccao =
        ["Media", "DesvioPadrao", "VariacaoMinimaRelevante", "ConfiancaDeadband"];

    internal static readonly PropertyInfo[] Propriedades = Colunas
        .Select(c => typeof(TagPerfilIa).GetProperty(c)
                     ?? throw new InvalidOperationException($"TagPerfilIa sem a propriedade {c}."))
        .ToArray();

    private static readonly string[] FormatosData =
    [
        "yyyy-MM-dd HH:mm:ss.FFFFFFF", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss"
    ];

    /// <summary>Formato de data do EF no SQLite (o mesmo que o Q3 traz).</summary>
    private const string FormatoDataGravacao = "yyyy-MM-dd HH:mm:ss.FFFFFFF";

    /// <summary>Retira o prefixo "cliente." (sem diferenciar maiusculas) e os espacos das pontas.</summary>
    public static string NomeCurto(string tagName, string clienteId)
    {
        var nome = tagName.Trim();
        var prefixo = clienteId.Trim() + ".";
        return nome.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase) ? nome[prefixo.Length..].Trim() : nome;
    }

    /// <summary>
    /// BACKLOG 43 (--perfis repetido): uniao de arquivos de perfis do mesmo
    /// cliente, na ordem. Uma tag em mais de um arquivo e recusada (nao ha
    /// regra para escolher). Com um arquivo so, devolve o proprio arquivo.
    /// </summary>
    public static Cp300PerfisArquivo Unir(IReadOnlyList<Cp300PerfisArquivo> arquivos)
    {
        ArgumentNullException.ThrowIfNull(arquivos);
        if (arquivos.Count == 0)
            throw new ArgumentException("--perfis: nenhum arquivo.");
        if (arquivos.Count == 1)
            return arquivos[0];

        var porTag = new Dictionary<string, TagPerfilIa>(StringComparer.OrdinalIgnoreCase);
        var origem = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var arquivo in arquivos)
        {
            foreach (var (tag, perfil) in arquivo.PorTag)
            {
                if (origem.TryGetValue(tag, out var primeiro))
                    throw new ArgumentException(
                        $"--perfis: {tag} esta em mais de um arquivo ({primeiro} e {arquivo.Caminho}).");
                porTag[tag] = perfil;
                origem[tag] = arquivo.Caminho;
            }
        }

        return new Cp300PerfisArquivo
        {
            Caminho = string.Join(" + ", arquivos.Select(a => a.Caminho)),
            Sha256 = string.Join(" + ", arquivos.Select(a => a.Sha256)),
            ClienteId = arquivos[0].ClienteId,
            PorTag = porTag
        };
    }

    /// <summary>Nome como no PerfisIa do banco: "cliente.tag" (sem repetir o prefixo).</summary>
    public static string NomeNoBanco(string tagName, string clienteId) =>
        $"{clienteId.Trim()}.{NomeCurto(tagName, clienteId)}";

    public static Cp300PerfisArquivo Ler(string path, string clienteEsperado)
    {
        var caminho = Path.GetFullPath(path);
        if (!File.Exists(caminho))
            throw new ArgumentException($"--perfis: arquivo nao encontrado: {caminho}");

        var bytes = File.ReadAllBytes(caminho);
        var sha = Convert.ToHexString(SHA256.HashData(bytes));
        var conteudo = bytes.AsMemory();
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            conteudo = conteudo[3..];

        JsonDocument documento;
        try
        {
            documento = JsonDocument.Parse(conteudo);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException($"--perfis: JSON invalido ({ex.Message}).");
        }

        using (documento)
        {
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
                throw new ArgumentException("--perfis: o JSON deve ser um objeto com \"linhas\".");

            if (raiz.TryGetProperty("tabela", out var tabela) &&
                !(tabela.ValueKind == JsonValueKind.String && tabela.GetString() == "PerfisIa"))
                throw new ArgumentException($"--perfis: \"tabela\" deve ser \"PerfisIa\" (veio {tabela.GetRawText()}).");

            var cliente = clienteEsperado.Trim();
            var temClienteNaRaiz = false;
            if (raiz.TryGetProperty("clienteId", out var clienteRaiz))
            {
                ConferirCliente(clienteRaiz, cliente, "clienteId do arquivo");
                temClienteNaRaiz = true;
            }

            if (raiz.TryGetProperty("colunas", out var colunas))
            {
                if (colunas.ValueKind != JsonValueKind.Array)
                    throw new ArgumentException("--perfis: \"colunas\" deve ser uma lista.");
                foreach (var coluna in colunas.EnumerateArray())
                {
                    if (coluna.ValueKind != JsonValueKind.String || !Colunas.Contains(coluna.GetString(), StringComparer.Ordinal))
                        throw new ArgumentException($"--perfis: coluna desconhecida em \"colunas\": {coluna.GetRawText()}.");
                }
            }

            if (!raiz.TryGetProperty("linhas", out var linhas) || linhas.ValueKind != JsonValueKind.Array)
                throw new ArgumentException("--perfis: falta a lista \"linhas\".");
            if (linhas.GetArrayLength() == 0)
                throw new ArgumentException("--perfis: \"linhas\" esta vazia.");

            var porTag = new Dictionary<string, TagPerfilIa>(StringComparer.OrdinalIgnoreCase);
            var numero = 0;
            foreach (var linha in linhas.EnumerateArray())
            {
                numero++;
                var perfil = LerLinha(linha, numero, cliente, temClienteNaRaiz);
                var curto = NomeCurto(perfil.TagName, cliente);
                if (Cp300Replay.IsLabelTag(curto))
                    throw new ArgumentException(
                        $"--perfis: {perfil.TagName} (linha {numero}) e rotulo do simulador (TAG60-TAG81) e nunca pode ser entrada da IA.");
                if (!porTag.TryAdd(curto, perfil))
                    throw new ArgumentException($"--perfis: tag repetida: {curto} (linha {numero}).");
            }

            return new Cp300PerfisArquivo
            {
                Caminho = caminho,
                Sha256 = sha,
                ClienteId = cliente,
                PorTag = porTag
            };
        }
    }

    private static void ConferirCliente(JsonElement valor, string esperado, string onde)
    {
        if (valor.ValueKind != JsonValueKind.String ||
            !string.Equals(valor.GetString()?.Trim(), esperado, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(
                $"--perfis: {onde} = {valor.GetRawText()}, diferente do cliente do CSV ({esperado}).");
    }

    private static TagPerfilIa LerLinha(JsonElement linha, int numero, string cliente, bool temClienteNaRaiz)
    {
        if (linha.ValueKind != JsonValueKind.Object)
            throw new ArgumentException($"--perfis: a linha {numero} nao e um objeto.");

        var perfil = new TagPerfilIa();
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var campo in linha.EnumerateObject())
        {
            var indice = Array.FindIndex(Propriedades, p => p.Name == campo.Name);
            if (indice < 0)
                throw new ArgumentException($"--perfis: coluna desconhecida \"{campo.Name}\" (linha {numero}).");
            vistos.Add(campo.Name);
            if (campo.Name == "Id")
                continue;
            if (campo.Name == "ClienteId")
            {
                ConferirCliente(campo.Value, cliente, $"ClienteId da linha {numero}");
                continue;
            }

            var propriedade = Propriedades[indice];
            propriedade.SetValue(perfil, Converter(campo.Value, propriedade.PropertyType, campo.Name, numero));
        }

        if (!temClienteNaRaiz && !vistos.Contains("ClienteId"))
            throw new ArgumentException(
                $"--perfis: sem cliente na linha {numero} (informe \"clienteId\" no arquivo ou \"ClienteId\" em cada linha).");
        if (!vistos.Contains("TagName") || string.IsNullOrWhiteSpace(perfil.TagName))
            throw new ArgumentException($"--perfis: falta o TagName na linha {numero}.");
        foreach (var obrigatorio in CamposDaDeteccao)
        {
            if (!vistos.Contains(obrigatorio))
                throw new ArgumentException($"--perfis: falta {obrigatorio} na linha {numero} ({perfil.TagName}).");
        }

        perfil.ClienteId = cliente;
        return perfil;
    }

    private static object? Converter(JsonElement valor, Type tipo, string coluna, int numero)
    {
        string Erro(string esperado) =>
            $"--perfis: {coluna} na linha {numero} deve ser {esperado} (veio {valor.GetRawText()}).";

        if (tipo == typeof(double))
        {
            if (valor.ValueKind != JsonValueKind.Number || !valor.TryGetDouble(out var d) || !double.IsFinite(d))
                throw new ArgumentException(Erro("numero finito"));
            return d;
        }

        if (tipo == typeof(int))
        {
            if (valor.ValueKind != JsonValueKind.Number || !valor.TryGetInt32(out var i))
                throw new ArgumentException(Erro("inteiro"));
            return i;
        }

        if (tipo == typeof(bool))
        {
            return valor.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                // O Q3 vem do SQLite: bool como 0/1.
                JsonValueKind.Number when valor.TryGetInt32(out var b) && b is 0 or 1 => b == 1,
                _ => throw new ArgumentException(Erro("true/false ou 0/1"))
            };
        }

        if (tipo == typeof(string))
        {
            return valor.ValueKind switch
            {
                JsonValueKind.String => valor.GetString(),
                JsonValueKind.Null when coluna == "JustificativaDeadbandSugerido" => null,
                _ => throw new ArgumentException(Erro("texto"))
            };
        }

        if (tipo == typeof(DateTime))
        {
            if (valor.ValueKind != JsonValueKind.String ||
                !DateTime.TryParseExact(valor.GetString(), FormatosData, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var data))
                throw new ArgumentException(Erro("data (yyyy-MM-dd HH:mm:ss[.fffffff], sem fuso)"));
            return data;
        }

        throw new InvalidOperationException($"Tipo nao suportado: {tipo.Name} ({coluna}).");
    }

    /// <summary>
    /// Grava os perfis no formato Q3 (sem a coluna Id), com o TagName como no
    /// banco ("cliente.tag"), em ordem de TagName. UTF-8 sem BOM.
    /// </summary>
    public static void Gravar(string path, string origem, string clienteId, IEnumerable<TagPerfilIa> perfis)
    {
        var colunas = Colunas.Where(c => c != "Id").ToArray();
        var propriedades = Propriedades.Where(p => p.Name != "Id").ToArray();
        var linhas = perfis
            .Select(p => (Nome: NomeNoBanco(p.TagName, clienteId), Perfil: p))
            .OrderBy(x => x.Nome, StringComparer.Ordinal)
            .ToList();

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var stream = File.Create(path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        writer.WriteStartObject();
        writer.WriteString("origem", origem);
        writer.WriteString("tabela", "PerfisIa");
        writer.WriteString("clienteId", clienteId);
        writer.WriteStartArray("colunas");
        foreach (var coluna in colunas)
            writer.WriteStringValue(coluna);
        writer.WriteEndArray();
        writer.WriteStartArray("linhas");
        foreach (var (nome, perfil) in linhas)
        {
            writer.WriteStartObject();
            foreach (var propriedade in propriedades)
            {
                var valor = propriedade.Name switch
                {
                    "ClienteId" => clienteId,
                    "TagName" => nome,
                    _ => propriedade.GetValue(perfil)
                };
                writer.WritePropertyName(propriedade.Name);
                switch (valor)
                {
                    case null: writer.WriteNullValue(); break;
                    case double d: writer.WriteNumberValue(d); break;
                    case int i: writer.WriteNumberValue(i); break;
                    case bool b: writer.WriteNumberValue(b ? 1 : 0); break;
                    case DateTime dt: writer.WriteStringValue(dt.ToString(FormatoDataGravacao, CultureInfo.InvariantCulture)); break;
                    case string s: writer.WriteStringValue(s); break;
                    default: throw new InvalidOperationException($"Tipo nao suportado: {valor.GetType().Name}.");
                }
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
    }
}

/// <summary>Parametros do subcomando simular-perfis.</summary>
public sealed record Cp300SimularPerfisOptions
{
    /// <summary>CSV de entrada: ClienteId,TagName,DataHora,Valor.</summary>
    public required string CsvEntrada { get; init; }

    /// <summary>JSON de saida (formato Q3). O relatorio vai ao lado: &lt;nome&gt;.avisos.md.</summary>
    public required string JsonSaida { get; init; }

    /// <summary>Inicio do periodo do candidato.</summary>
    public required DateTime Inicio { get; init; }

    /// <summary>Fim (exclusivo) do periodo do candidato.</summary>
    public required DateTime Fim { get; init; }

    /// <summary>Cliente usado quando o CSV nao tem a coluna ClienteId.</summary>
    public string? ClienteId { get; init; }

    /// <summary>Tags. Null = todas do CSV, exceto rotulos TAG60-TAG81.</summary>
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>
    /// JSON Q3 com o perfil atual (do banco). Opcional: com ele, a simulacao
    /// devolve os avisos contra o perfil atual (mudanca grande).
    /// </summary>
    public string? PerfisAtuaisPath { get; init; }

    /// <summary>
    /// Limites de TreinoPerfil. Null = padroes da classe, que sao os da API
    /// (o appsettings.json nao tem a secao). Uso em testes.
    /// </summary>
    public TreinoPerfilLimites? Limites { get; init; }

    public TextWriter? Log { get; init; }
}

public sealed record Cp300SimularPerfisResumo(
    IReadOnlyList<SimulacaoPerfilResultado> Resultados,
    string JsonSaida,
    string JsonSha256,
    string RelatorioSaida,
    int? MinutosFalhaNoPeriodo)
{
    public IReadOnlyList<string> TagsBloqueadas =>
        Resultados.Where(r => r.Bloqueios.Count > 0).Select(r => r.TagName).ToList();
}

/// <summary>
/// Perfis candidatos com o PerfilTagService.SimularPerfilPorPeriodo de
/// producao, sem mudanca: historico do CSV em [inicio, fim), agora = fim e os
/// limites de TreinoPerfil. Trava da TAG73 no periodo (o runtime nao tem).
/// </summary>
public static class Cp300SimularPerfis
{
    public static async Task<Cp300SimularPerfisResumo> RunAsync(Cp300SimularPerfisOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var log = options.Log ?? TextWriter.Null;
        if (options.Fim <= options.Inicio)
            throw new ArgumentException("--fim deve ser posterior a --inicio.");

        var dataset = Cp300Csv.Load(options.CsvEntrada, options.ClienteId);
        var tags = Cp300Replay.SelectTags(dataset, options.Tags);
        if (tags.Count == 0)
            throw new InvalidOperationException("Nenhuma tag para simular.");
        var clienteId = dataset.ClienteId;
        var perfisAtuais = options.PerfisAtuaisPath is null ? null : Cp300Perfis.Ler(options.PerfisAtuaisPath, clienteId);

        log.WriteLine($"Cliente: {clienteId} | Tags: {tags.Count} | Periodo do candidato: [{options.Inicio:O}, {options.Fim:O}) | agora = fim");
        var minutosFalha = Cp300Replay.CountLabelMinutes(dataset, options.Inicio, options.Fim, inclusiveEnd: false);
        Cp300Replay.CheckLabel(log, "periodo do candidato", minutosFalha, options.Inicio, options.Fim, permitir: false);

        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(dbOptions);
        await db.Database.EnsureCreatedAsync();

        if (perfisAtuais is not null)
        {
            log.WriteLine($"Perfis atuais: {perfisAtuais.Caminho} | SHA-256 {perfisAtuais.Sha256}");
            foreach (var tag in tags.Where(t => perfisAtuais.Buscar(t) is not null))
                db.PerfisIa.Add(perfisAtuais.CopiaPara(tag, clienteId));
            await db.SaveChangesAsync();
            foreach (var tag in tags.Where(t => perfisAtuais.Buscar(t) is null))
                log.WriteLine($"Perfis atuais: {tag} sem perfil no arquivo (sem comparacao).");
        }

        var limites = options.Limites ?? new TreinoPerfilLimites();
        var treinoOptions = Options.Create(new TreinoPerfilOptions { Limites = limites });
        // BuscarHistoricoPorPeriodo do CSV tem fim inclusivo, como o do Bridge;
        // a simulacao corta o ponto do fim ([inicio, fim)).
        var historico = new CsvHistorySource(dataset.Readings, 24, incluiLeituraAtual: false);
        var servico = new PerfilTagService(historico, db, new HistoricoLimpezaService(), treinoOptions);

        var resultados = new List<SimulacaoPerfilResultado>();
        var candidatos = new List<TagPerfilIa>();
        foreach (var tag in tags)
        {
            var resultado = servico.SimularPerfilPorPeriodo(clienteId, tag, options.Inicio, options.Fim, agora: options.Fim);
            resultados.Add(resultado);
            if (resultado.Bloqueios.Count > 0 || resultado.Candidato is null)
            {
                log.WriteLine($"Bloqueado {tag}: pontos={resultado.PontosRecebidos?.ToString(CultureInfo.InvariantCulture) ?? "-"} " +
                              string.Join(" | ", resultado.Bloqueios));
                continue;
            }

            var candidato = resultado.Candidato;
            candidato.DataTreinamento = options.Fim;
            candidatos.Add(candidato);
            log.WriteLine($"Candidato {tag}: pontos={resultado.PontosRecebidos} usados={resultado.PontosUsados} " +
                          $"media={Cp300Replay.Fmt(candidato.Media)} desvio={Cp300Replay.Fmt(candidato.DesvioPadrao)} " +
                          $"deadband={Cp300Replay.Fmt(candidato.VariacaoMinimaRelevante)} " +
                          $"confianca={Cp300Replay.Fmt(candidato.ConfiancaDeadband)} " +
                          $"avisos={(resultado.Avisos.Count == 0 ? "-" : string.Join(",", resultado.Avisos.Select(a => a.Codigo)))}");
        }

        var origem = $"simular-perfis: {Path.GetFileName(options.CsvEntrada)} [{options.Inicio:yyyy-MM-ddTHH:mm:ss}, " +
                     $"{options.Fim:yyyy-MM-ddTHH:mm:ss}) com PerfilTagService.SimularPerfilPorPeriodo";
        Cp300Perfis.Gravar(options.JsonSaida, origem, clienteId, candidatos);
        var jsonSha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(options.JsonSaida)));
        var relatorio = CaminhoRelatorio(options.JsonSaida);
        File.WriteAllText(relatorio,
            Relatorio(options, dataset, clienteId, perfisAtuais, minutosFalha, limites, resultados, jsonSha),
            new UTF8Encoding(false));

        log.WriteLine($"Candidatos: {candidatos.Count} | Bloqueadas: {resultados.Count - candidatos.Count}");
        return new Cp300SimularPerfisResumo(resultados, Path.GetFullPath(options.JsonSaida), jsonSha,
            Path.GetFullPath(relatorio), minutosFalha);
    }

    public static string CaminhoRelatorio(string jsonSaida)
    {
        var cheio = Path.GetFullPath(jsonSaida);
        return Path.Combine(Path.GetDirectoryName(cheio)!, Path.GetFileNameWithoutExtension(cheio) + ".avisos.md");
    }

    private static string Relatorio(
        Cp300SimularPerfisOptions options, Cp300Dataset dataset, string clienteId, Cp300PerfisArquivo? atuais,
        int? minutosFalha, TreinoPerfilLimites limites, List<SimulacaoPerfilResultado> resultados, string jsonSha)
    {
        static string F(double? v) => Cp300Replay.Fmt(v);
        static string Par(double? atual, double? candidato) => atual is null ? F(candidato) : $"{F(atual)} → {F(candidato)}";

        var entrada = Path.GetFullPath(options.CsvEntrada);
        var sb = new StringBuilder();
        sb.AppendLine("# Perfis candidatos (simular-perfis)");
        sb.AppendLine();
        sb.AppendLine($"- **Entrada:** `{entrada}` (SHA-256 `{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entrada)))}`)");
        sb.AppendLine($"- **Cliente:** {clienteId} | **período:** [{options.Inicio:yyyy-MM-dd HH:mm}, {options.Fim:yyyy-MM-dd HH:mm}) | `agora` = fim");
        sb.AppendLine(atuais is null
            ? "- **Perfis atuais:** não informados (sem comparação com o banco)."
            : $"- **Perfis atuais:** `{atuais.Caminho}` (SHA-256 `{atuais.Sha256}`)");
        sb.AppendLine(minutosFalha is null
            ? "- **Trava TAG73:** TAG73 ausente no CSV, não verificada."
            : $"- **Trava TAG73:** {minutosFalha} min com TAG73 = 1 no período.");
        sb.AppendLine($"- **Limites (TreinoPerfil):** {limites.PontosMinimos} pontos, {limites.DuracaoMaximaDias} dias, " +
                      $"período curto < {limites.DuracaoMinimaHoras:G} h, pontos removidos ≥ {limites.OutliersMaximoPercentual:G} %.");
        sb.AppendLine("- **Limitação offline:** o banco em memória não tem `AnomaliasDetectadas` nem `TagsRegimesOperacionaisIa`; " +
                      "o aviso `anomalias_no_periodo` e a informação `regime_ativo` não são avaliados aqui.");
        var bloqueadas = resultados.Count(r => r.Bloqueios.Count > 0);
        sb.AppendLine($"- **JSON:** `{Path.GetFullPath(options.JsonSaida)}` (SHA-256 `{jsonSha}`), " +
                      $"{resultados.Count - bloqueadas} perfis; {bloqueadas} bloqueadas.");
        sb.AppendLine();
        sb.AppendLine("| Tag | Pontos (recebidos / usados / removidos) | Média | Desvio | Deadband | Confiança | Avisos | Informações |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var r in resultados)
        {
            var a = r.PerfilAtual;
            var c = r.Candidato;
            var pontos = $"{r.PontosRecebidos?.ToString(CultureInfo.InvariantCulture) ?? "-"} / " +
                         $"{r.PontosUsados?.ToString(CultureInfo.InvariantCulture) ?? "-"} / " +
                         $"{r.PontosRemovidos?.ToString(CultureInfo.InvariantCulture) ?? "-"}";
            if (r.Bloqueios.Count > 0 || c is null)
            {
                sb.AppendLine($"| {r.TagName} | {pontos} | **bloqueada** | | | | | |");
                continue;
            }

            sb.AppendLine($"| {r.TagName} | {pontos} | {Par(a?.Media, c.Media)} | {Par(a?.DesvioPadrao, c.DesvioPadrao)} | " +
                          $"{Par(a?.VariacaoMinimaRelevante, c.VariacaoMinimaRelevante)} | {Par(a?.ConfiancaDeadband, c.ConfiancaDeadband)} | " +
                          $"{(r.Avisos.Count == 0 ? "—" : string.Join(", ", r.Avisos.Select(x => $"`{x.Codigo}`")))} | " +
                          $"{(r.Informacoes.Count == 0 ? "—" : string.Join(", ", r.Informacoes.Select(x => $"`{x.Codigo}`")))} |");
        }

        if (atuais is not null)
            sb.AppendLine().AppendLine("Média, desvio, deadband e confiança: atual (arquivo) → candidato.");

        if (bloqueadas > 0)
        {
            sb.AppendLine().AppendLine("## Bloqueios").AppendLine();
            foreach (var r in resultados.Where(r => r.Bloqueios.Count > 0))
                sb.AppendLine($"- **{r.TagName}:** {string.Join(" | ", r.Bloqueios)}");
        }

        var comMensagem = resultados.Where(r => r.Avisos.Count + r.Informacoes.Count > 0).ToList();
        if (comMensagem.Count > 0)
        {
            sb.AppendLine().AppendLine("## Avisos e informações").AppendLine();
            foreach (var r in comMensagem)
            {
                foreach (var x in r.Avisos)
                    sb.AppendLine($"- **{r.TagName}** aviso `{x.Codigo}`: {x.Mensagem}");
                foreach (var x in r.Informacoes)
                    sb.AppendLine($"- **{r.TagName}** informação `{x.Codigo}`: {x.Mensagem}");
            }
        }

        return sb.ToString();
    }
}
