using System.Text.Json;
using IAApi.Services.AnomalyDetection.RegrasTag;

namespace IAApi.Services.ComparacaoClp;

/// <summary>
/// Comparação IA × alarmes do CLP de um cliente (seção <c>comparacaoClp</c> do arquivo técnico).
/// Só a tela IA × CLP lê; a detecção não lê nada daqui.
/// </summary>
/// <param name="TagUltimoAlarme">Tag com o código do último alarme do CLP (no PK2, TAG48).</param>
/// <param name="TagAlarmesAtivos">Tag com o número de alarmes ativos (no PK2, TAG49).</param>
/// <param name="ParMinutosAntes">A anomalia da IA forma par se começar até estes minutos ANTES do alarme.</param>
/// <param name="ParMinutosDepois">... ou até estes minutos DEPOIS do alarme.</param>
/// <param name="ParMinutosAposFimIa">
/// ... e se, na hora do alarme, ainda estiver ativa ou tiver terminado (última leitura anômala) há no máximo
/// estes minutos. Uma anomalia que já acabou antes não explica o alarme.
/// </param>
public sealed record ComparacaoClpConfig(
    string TagUltimoAlarme,
    string TagAlarmesAtivos,
    int ParMinutosAntes,
    int ParMinutosDepois,
    IReadOnlyList<CodigoAlarmeClp> Codigos,
    IReadOnlyList<LimiteClpTag> Limites,
    string? Observacao = null,
    int ParMinutosAposFimIa = ComparacaoClpArquivo.ParMinutosAposFimIaPadrao)
{
    public CodigoAlarmeClp? Codigo(int codigo) => Codigos.FirstOrDefault(c => c.Codigo == codigo);
}

/// <summary>Um código de alarme do CLP. <c>Processo = false</c>: não entra na comparação (ex.: 04 "fim de memória").</summary>
public sealed record CodigoAlarmeClp(int Codigo, string Descricao, bool Processo, IReadOnlyList<string> Tags, string? Observacao = null);

/// <summary>Onde o CLP alarma a tag: valor (na escala da leitura) e sentido ("abaixo" ou "acima").</summary>
public sealed record LimiteClpTag(string Tag, double Valor, string Sentido, string? Observacao = null);

/// <summary>
/// Lê e valida a seção <c>comparacaoClp</c> do arquivo técnico (objeto; campo desconhecido é erro, como nas
/// outras seções). Formato:
/// <code>
/// "comparacaoClp": {
///   "tagUltimoAlarme": "&lt;tag do último código&gt;", "tagAlarmesAtivos": "&lt;tag da contagem&gt;",
///   "parMinutosAntes": 60, "parMinutosDepois": 10,          (opcionais; padrão 60 e 10)
///   "parMinutosAposFimIa": 10,                              (opcional; padrão 10)
///   "codigos": [ { "codigo": 1, "descricao": "Falha Bomba B-01", "processo": true, "tags": "&lt;tag&gt;;&lt;tag&gt;", "observacao": "..." } ],
///   "limites": [ { "tag": "&lt;tag&gt;", "valor": 450, "sentido": "abaixo", "observacao": "..." } ],
///   "observacao": "..."
/// }
/// </code>
/// <c>{}</c> (sem nada) = o cliente fica sem comparação (a importação apaga a que houver).
/// </summary>
public static class ComparacaoClpArquivo
{
    public const string Secao = "comparacaoClp";
    public const int ParMinutosAntesPadrao = 60;
    public const int ParMinutosDepoisPadrao = 10;
    public const int ParMinutosAposFimIaPadrao = 10;
    public const int MinutosMaximos = 1440;

    private static readonly string[] CamposSecao =
        ["tagUltimoAlarme", "tagAlarmesAtivos", "parMinutosAntes", "parMinutosDepois", "parMinutosAposFimIa", "codigos", "limites", "observacao"];
    private static readonly string[] CamposCodigo = ["codigo", "descricao", "processo", "tags", "observacao"];
    private static readonly string[] CamposLimite = ["tag", "valor", "sentido", "observacao"];

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Nulo com erros = inválida; nulo sem erros = seção vazia (limpa).</summary>
    public static ComparacaoClpConfig? Ler(
        JsonElement secao, string cliente, Func<string, bool>? tagProibida, List<RegraTagErro> erros)
    {
        void Erro(string codigo, int? indice, string? tag, string? campo, string mensagem) =>
            erros.Add(new RegraTagErro(codigo, Secao, indice, tag, campo, mensagem));
        // Índice de entrada: a sublista vai no nome da seção ("comparacaoClp.codigos[2]").
        void ErroCodigo(string codigo, int? indice, string? tag, string? campo, string mensagem) =>
            erros.Add(new RegraTagErro(codigo, Secao + ".codigos", indice, tag, campo, mensagem));
        void ErroLimite(string codigo, int? indice, string? tag, string? campo, string mensagem) =>
            erros.Add(new RegraTagErro(codigo, Secao + ".limites", indice, tag, campo, mensagem));

        if (secao.ValueKind != JsonValueKind.Object)
        {
            Erro("valor_invalido", null, null, null, "A seção 'comparacaoClp' tem de ser um objeto { ... }.");
            return null;
        }

        var antes = erros.Count;
        Desconhecidos(secao, CamposSecao, null, null, Erro);
        var tagUltimo = Texto(secao, "tagUltimoAlarme", null, null, Erro);
        var tagAtivos = Texto(secao, "tagAlarmesAtivos", null, null, Erro);
        var parAntes = Inteiro(secao, "parMinutosAntes", null, null, Erro);
        var parDepois = Inteiro(secao, "parMinutosDepois", null, null, Erro);
        var parAposFim = Inteiro(secao, "parMinutosAposFimIa", null, null, Erro);
        var observacao = Texto(secao, "observacao", null, null, Erro);

        void Proibida(Registrar registrar, string tag, int? indice, string campo)
        {
            if (tagProibida?.Invoke(tag) == true)
                registrar("tag_proibida", indice, tag, campo,
                    $"a tag está na lista de tags proibidas do cliente {cliente} (nunca pode ser entrada da IA).");
        }

        var codigos = new List<CodigoAlarmeClp>();
        if (Lista(secao, "codigos", Erro) is { } listaCodigos)
        {
            var vistos = new HashSet<int>();
            for (var i = 0; i < listaCodigos.Count; i++)
            {
                var e = listaCodigos[i];
                if (e.ValueKind != JsonValueKind.Object)
                {
                    ErroCodigo("valor_invalido", i, null, null, "entrada vazia ou que não é objeto.");
                    continue;
                }
                var errosAntes = erros.Count;
                Desconhecidos(e, CamposCodigo, i, null, ErroCodigo);
                var codigo = Inteiro(e, "codigo", i, null, ErroCodigo);
                var descricao = Texto(e, "descricao", i, null, ErroCodigo);
                var processo = Booleano(e, "processo", i, null, ErroCodigo);
                var tags = Texto(e, "tags", i, null, ErroCodigo);
                var obs = Texto(e, "observacao", i, null, ErroCodigo);
                if (codigo is null)
                    ErroCodigo("campo_obrigatorio", i, null, "codigo", "'codigo' é obrigatório.");
                else if (codigo is < 1 or > 9999)
                    ErroCodigo("valor_invalido", i, null, "codigo", "'codigo' tem de ficar entre 1 e 9999.");
                else if (!vistos.Add(codigo.Value))
                    ErroCodigo("codigo_repetido", i, null, "codigo", $"o código {codigo} aparece mais de uma vez.");
                if (descricao is null)
                    ErroCodigo("campo_obrigatorio", i, null, "descricao", "'descricao' é obrigatória.");
                if (processo is null)
                    ErroCodigo("campo_obrigatorio", i, null, "processo", "'processo' é obrigatório (true ou false).");
                var listaTags = SepararTags(tags);
                if (listaTags.Distinct(StringComparer.OrdinalIgnoreCase).Count() != listaTags.Count)
                    ErroCodigo("tag_repetida", i, null, "tags", "uma tag aparece mais de uma vez em 'tags'.");
                foreach (var t in listaTags)
                    Proibida(ErroCodigo, t, i, "tags");
                if (erros.Count == errosAntes)
                    codigos.Add(new CodigoAlarmeClp(codigo!.Value, descricao!, processo!.Value, listaTags, obs));
            }
        }

        var limites = new List<LimiteClpTag>();
        if (Lista(secao, "limites", Erro) is { } listaLimites)
        {
            var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < listaLimites.Count; i++)
            {
                var e = listaLimites[i];
                if (e.ValueKind != JsonValueKind.Object)
                {
                    ErroLimite("valor_invalido", i, null, null, "entrada vazia ou que não é objeto.");
                    continue;
                }
                var errosAntes = erros.Count;
                var tag = Texto(e, "tag", i, null, ErroLimite);
                Desconhecidos(e, CamposLimite, i, tag, ErroLimite);
                var valor = Numero(e, "valor", i, tag, ErroLimite);
                var sentido = Texto(e, "sentido", i, tag, ErroLimite)?.ToLowerInvariant();
                var obs = Texto(e, "observacao", i, tag, ErroLimite);
                if (tag is null)
                    ErroLimite("campo_obrigatorio", i, null, "tag", "'tag' é obrigatória.");
                else
                {
                    if (!vistas.Add(tag))
                        ErroLimite("tag_repetida", i, tag, "tag", "tag repetida nesta seção.");
                    Proibida(ErroLimite, tag, i, "tag");
                }
                if (valor is null)
                    ErroLimite("campo_obrigatorio", i, tag, "valor", "'valor' é obrigatório.");
                if (sentido is null)
                    ErroLimite("campo_obrigatorio", i, tag, "sentido", "'sentido' é obrigatório (abaixo ou acima).");
                else if (sentido is not ("abaixo" or "acima"))
                    ErroLimite("valor_invalido", i, tag, "sentido", "'sentido' tem de ser abaixo ou acima.");
                if (erros.Count == errosAntes)
                    limites.Add(new LimiteClpTag(tag!, valor!.Value, sentido!, obs));
            }
        }

        var vazia = tagUltimo is null && tagAtivos is null && parAntes is null && parDepois is null && parAposFim is null &&
                    codigos.Count == 0 && limites.Count == 0 && observacao is null &&
                    !secao.TryGetProperty("codigos", out _) && !secao.TryGetProperty("limites", out _);
        if (vazia)
            return null;

        if (tagUltimo is null)
            Erro("campo_obrigatorio", null, null, "tagUltimoAlarme", "'tagUltimoAlarme' é obrigatória (a tag com o código do último alarme do CLP).");
        else
            Proibida(Erro, tagUltimo, null, "tagUltimoAlarme");
        if (tagAtivos is null)
            Erro("campo_obrigatorio", null, null, "tagAlarmesAtivos", "'tagAlarmesAtivos' é obrigatória (a tag com o número de alarmes ativos).");
        else
            Proibida(Erro, tagAtivos, null, "tagAlarmesAtivos");
        if (tagUltimo is not null && tagAtivos is not null && string.Equals(tagUltimo, tagAtivos, StringComparison.OrdinalIgnoreCase))
            Erro("valor_invalido", null, tagUltimo, "tagAlarmesAtivos", "'tagUltimoAlarme' e 'tagAlarmesAtivos' têm de ser tags diferentes.");
        foreach (var l in limites.Where(l => string.Equals(l.Tag, tagUltimo, StringComparison.OrdinalIgnoreCase) ||
                                             string.Equals(l.Tag, tagAtivos, StringComparison.OrdinalIgnoreCase)))
            ErroLimite("valor_invalido", null, l.Tag, "tag", "as tags de alarme do CLP não têm limite (são códigos e contagens).");
        if (parAntes is < 0 or > MinutosMaximos)
            Erro("valor_invalido", null, null, "parMinutosAntes", $"'parMinutosAntes' tem de ficar entre 0 e {MinutosMaximos}.");
        if (parDepois is < 0 or > MinutosMaximos)
            Erro("valor_invalido", null, null, "parMinutosDepois", $"'parMinutosDepois' tem de ficar entre 0 e {MinutosMaximos}.");
        if (parAposFim is < 0 or > MinutosMaximos)
            Erro("valor_invalido", null, null, "parMinutosAposFimIa", $"'parMinutosAposFimIa' tem de ficar entre 0 e {MinutosMaximos}.");

        if (erros.Count > antes)
            return null;
        return new ComparacaoClpConfig(
            tagUltimo!, tagAtivos!, parAntes ?? ParMinutosAntesPadrao, parDepois ?? ParMinutosDepoisPadrao,
            codigos.OrderBy(c => c.Codigo).ToList(), limites, observacao, parAposFim ?? ParMinutosAposFimIaPadrao);
    }

    /// <summary>Nomes de tag trocados (grafia do banco), na mesma ordem.</summary>
    public static ComparacaoClpConfig Renomear(ComparacaoClpConfig c, Func<string, string> nome) =>
        c with
        {
            TagUltimoAlarme = nome(c.TagUltimoAlarme),
            TagAlarmesAtivos = nome(c.TagAlarmesAtivos),
            Codigos = c.Codigos.Select(x => x with { Tags = x.Tags.Select(nome).ToList() }).ToList(),
            Limites = c.Limites.Select(x => x with { Tag = nome(x.Tag) }).ToList()
        };

    /// <summary>Todas as tags citadas (alarmes, códigos e limites).</summary>
    public static IEnumerable<string> Tags(ComparacaoClpConfig c) =>
        new[] { c.TagUltimoAlarme, c.TagAlarmesAtivos }
            .Concat(c.Codigos.SelectMany(x => x.Tags))
            .Concat(c.Limites.Select(x => x.Tag));

    /// <summary>Forma gravada no banco (<c>ComparacaoClpConfigIa.Conteudo</c>).</summary>
    public static string Serializar(ComparacaoClpConfig c) => JsonSerializer.Serialize(c, Json);

    /// <summary>Nulo se vazio ou ilegível (a tela trata como "não configurado").</summary>
    public static ComparacaoClpConfig? Desserializar(string? conteudo)
    {
        if (string.IsNullOrWhiteSpace(conteudo))
            return null;
        try
        {
            return JsonSerializer.Deserialize<ComparacaoClpConfig>(conteudo, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A seção no formato do arquivo (para o "arquivo anterior" da importação). Vazia = <c>{}</c>.</summary>
    public static Dictionary<string, object> ParaArquivo(ComparacaoClpConfig? c)
    {
        var secao = new Dictionary<string, object>();
        if (c is null)
            return secao;
        secao["tagUltimoAlarme"] = c.TagUltimoAlarme;
        secao["tagAlarmesAtivos"] = c.TagAlarmesAtivos;
        secao["parMinutosAntes"] = c.ParMinutosAntes;
        secao["parMinutosDepois"] = c.ParMinutosDepois;
        secao["parMinutosAposFimIa"] = c.ParMinutosAposFimIa;
        secao["codigos"] = c.Codigos.Select(x =>
        {
            var d = new Dictionary<string, object>
            {
                ["codigo"] = x.Codigo, ["descricao"] = x.Descricao, ["processo"] = x.Processo, ["tags"] = string.Join(";", x.Tags)
            };
            if (x.Observacao is not null) d["observacao"] = x.Observacao;
            return d;
        }).ToList();
        secao["limites"] = c.Limites.Select(x =>
        {
            var d = new Dictionary<string, object> { ["tag"] = x.Tag, ["valor"] = x.Valor, ["sentido"] = x.Sentido };
            if (x.Observacao is not null) d["observacao"] = x.Observacao;
            return d;
        }).ToList();
        if (c.Observacao is not null)
            secao["observacao"] = c.Observacao;
        return secao;
    }

    public static List<string> SepararTags(string? texto) =>
        (texto ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    // ------------------------------------------------------------------

    private delegate void Registrar(string codigo, int? indice, string? tag, string? campo, string mensagem);

    private static void Desconhecidos(JsonElement e, string[] campos, int? indice, string? tag, Registrar erro)
    {
        foreach (var p in e.EnumerateObject())
            if (!campos.Contains(p.Name, StringComparer.Ordinal))
                erro("campo_desconhecido", indice, tag, p.Name,
                    indice is null
                        ? $"JSON inválido: o campo '{p.Name}' não existe na seção 'comparacaoClp'."
                        : $"JSON inválido: o campo '{p.Name}' não existe nesta entrada.");
    }

    private static List<JsonElement>? Lista(JsonElement e, string campo, Registrar erro)
    {
        if (!e.TryGetProperty(campo, out var v) || v.ValueKind == JsonValueKind.Null)
            return null;
        if (v.ValueKind == JsonValueKind.Array)
            return v.EnumerateArray().ToList();
        erro("valor_invalido", null, null, campo, $"'{campo}' tem de ser uma lista [ ... ].");
        return null;
    }

    private static string? Texto(JsonElement e, string campo, int? indice, string? tag, Registrar erro)
    {
        if (!e.TryGetProperty(campo, out var v) || v.ValueKind == JsonValueKind.Null)
            return null;
        if (v.ValueKind != JsonValueKind.String)
        {
            erro("valor_invalido", indice, tag, campo, $"'{campo}' tem de ser texto.");
            return null;
        }
        var texto = v.GetString()?.Trim();
        return string.IsNullOrEmpty(texto) ? null : texto;
    }

    private static int? Inteiro(JsonElement e, string campo, int? indice, string? tag, Registrar erro)
    {
        if (!e.TryGetProperty(campo, out var v) || v.ValueKind == JsonValueKind.Null)
            return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n))
            return n;
        erro("valor_invalido", indice, tag, campo, $"'{campo}' tem de ser um número inteiro.");
        return null;
    }

    private static double? Numero(JsonElement e, string campo, int? indice, string? tag, Registrar erro)
    {
        if (!e.TryGetProperty(campo, out var v) || v.ValueKind == JsonValueKind.Null)
            return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var n) && double.IsFinite(n))
            return n;
        erro("valor_invalido", indice, tag, campo, $"'{campo}' tem de ser um número.");
        return null;
    }

    private static bool? Booleano(JsonElement e, string campo, int? indice, string? tag, Registrar erro)
    {
        if (!e.TryGetProperty(campo, out var v) || v.ValueKind == JsonValueKind.Null)
            return null;
        if (v.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return v.GetBoolean();
        erro("valor_invalido", indice, tag, campo, $"'{campo}' tem de ser true ou false.");
        return null;
    }
}
