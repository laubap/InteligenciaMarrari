using System.Globalization;
using System.Text;

namespace IAApi.Cp300OfflineReplay;

// BACKLOG 27.2: compara conjuntos de perfis (o do banco e candidatos) pela
// regra P21 do placar, por janela, por tag e somado. Reaproveita o
// Cp300Placar.Calcular, uma vez por rodada (janela x conjunto de perfis).
// So le arquivos CSV/JSON e grava os relatorios.

/// <summary>Uma saida de replay: a janela avaliada e o conjunto de perfis usado.</summary>
public sealed record Cp300Rodada(string Janela, string Perfil, string CsvReplay);

public sealed record Cp300PlacarComparacaoOptions
{
    /// <summary>CSV de dados com os slots e a TAG73 (o mesmo de entrada dos replays).</summary>
    public required string CsvGabarito { get; init; }

    /// <summary>Nome do conjunto de referencia (ex.: "banco").</summary>
    public required string Base { get; init; }

    /// <summary>Uma rodada por janela e conjunto; toda janela precisa de todos os conjuntos.</summary>
    public required IReadOnlyList<Cp300Rodada> Rodadas { get; init; }

    public string? MapaPath { get; init; }
    public string? ClienteId { get; init; }
    public int JanelaAntesMinutos { get; init; } = 20;
    public int DuracaoMinimaMinutos { get; init; } = 3;
    public int ToleranciaBuracoMinutos { get; init; } = 2;

    /// <summary>BACKLOG 43 (A3): ignora o "estendeEnquanto" do mapa (ver <see cref="Cp300PlacarOptions.SemExtensao"/>).</summary>
    public bool SemExtensao { get; init; }

    /// <summary>Tag de estado para separar os falsos (decisao 8: TAG43). Null = sem separacao.</summary>
    public string? TagEstado { get; init; }

    /// <summary>Tags cujos falsos sao separados pelo valor de <see cref="TagEstado"/> (decisao 8: TAG28, TAG30, TAG32).</summary>
    public IReadOnlyList<string> TagsPorEstado { get; init; } = [];

    // Regra da decisao 9 (18/11).
    public int AtrasoMaximoMinutos { get; init; } = 2;
    public double FalsosMaximoPercentual { get; init; } = 10;
    public string? NoiteTag { get; init; } = "TAG24";
    public string? NoiteJanela { get; init; } = "madrugada";
}

/// <summary>Regra da decisao 9 para uma tag de um candidato, somando todas as janelas.</summary>
public sealed record Cp300RegraTag
{
    public required string Candidato { get; init; }
    public required string Tag { get; init; }
    public required int FalsosBase { get; init; }
    public required int FalsosCandidato { get; init; }
    public required bool FalsosOk { get; init; }
    /// <summary>Eventos que a tag detectou com a base e nao detectou com o candidato.</summary>
    public required IReadOnlyList<string> Perdidas { get; init; }
    /// <summary>Eventos em que a tag detectou mais de AtrasoMaximo minutos depois da base.</summary>
    public required IReadOnlyList<string> AtrasosAcima { get; init; }
    /// <summary>Maior (deteccao do candidato - deteccao da base), em minutos; null sem evento detectado pelos dois.</summary>
    public required int? MaiorAtrasoExtra { get; init; }
    /// <summary>Eventos que a tag so detectou com o candidato (informativo).</summary>
    public required IReadOnlyList<string> Ganhas { get; init; }
    public required int? NoiteBase { get; init; }
    public required int? NoiteCandidato { get; init; }
    /// <summary>Null = a regra da noite nao vale para esta tag (ou a janela nao foi avaliada).</summary>
    public required bool? NoiteOk { get; init; }
    public required IReadOnlyList<string> Motivos { get; init; }
    public bool Aceita => Motivos.Count == 0;

    /// <summary>(candidato - base) / base em %; null com base 0.</summary>
    public double? VariacaoPercentual =>
        FalsosBase == 0 ? null : 100.0 * (FalsosCandidato - FalsosBase) / FalsosBase;
}

public sealed record Cp300FalsosPorEstado(string Janela, string Perfil, string Tag, string Estado, int FalsosFora);

public sealed record Cp300PlacarComparacaoResultado
{
    public required Cp300PlacarComparacaoOptions Opcoes { get; init; }
    public required IReadOnlyList<string> Janelas { get; init; }
    /// <summary>Conjuntos de perfis: a base primeiro, depois os candidatos na ordem das rodadas.</summary>
    public required IReadOnlyList<string> Perfis { get; init; }
    /// <summary>Janela -> conjunto -> placar.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyDictionary<string, Cp300PlacarResultado>> Placares { get; init; }
    public required IReadOnlyList<Cp300RegraTag> Regras { get; init; }
    public required IReadOnlyList<Cp300FalsosPorEstado> Estados { get; init; }
    public required IReadOnlyList<string> Avisos { get; init; }
    public required string Mapa { get; init; }
}

public static class Cp300PlacarComparacao
{
    /// <summary>Mesmo alinhamento do relatorio de regime do replay: ultimo estado ate 2 min antes.</summary>
    public const double MinutosAlinhamentoEstado = 2;

    /// <summary>"janela:perfil=caminho" (o caminho pode ter ':', como em C:\...).</summary>
    public static Cp300Rodada ParseRodada(string texto)
    {
        var igual = texto.IndexOf('=');
        var doisPontos = igual < 0 ? -1 : texto.IndexOf(':', 0, igual);
        if (igual < 0 || doisPontos < 0)
            throw new ArgumentException($"--rodada deve ser janela:perfil=replay.csv (veio '{texto}').");
        return new Cp300Rodada(texto[..doisPontos], texto[(doisPontos + 1)..igual], texto[(igual + 1)..]);
    }

    public static Cp300PlacarComparacaoResultado Calcular(Cp300PlacarComparacaoOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var (janelas, perfis) = Validar(options);
        var avisos = new List<string>();

        var placares = new Dictionary<string, IReadOnlyDictionary<string, Cp300PlacarResultado>>(StringComparer.Ordinal);
        string? mapa = null;
        foreach (var janela in janelas)
        {
            var porPerfil = new Dictionary<string, Cp300PlacarResultado>(StringComparer.Ordinal);
            foreach (var rodada in options.Rodadas.Where(r => r.Janela == janela))
            {
                var placar = Cp300Placar.Calcular(new Cp300PlacarOptions
                {
                    CsvReplay = rodada.CsvReplay,
                    CsvGabarito = options.CsvGabarito,
                    MapaPath = options.MapaPath,
                    JanelaAntesMinutos = options.JanelaAntesMinutos,
                    DuracaoMinimaMinutos = options.DuracaoMinimaMinutos,
                    ToleranciaBuracoMinutos = options.ToleranciaBuracoMinutos,
                    ClienteId = options.ClienteId,
                    SemExtensao = options.SemExtensao
                });
                mapa ??= placar.Mapa;
                porPerfil[rodada.Perfil] = placar;
                foreach (var aviso in placar.Avisos)
                    if (!avisos.Contains(aviso))
                        avisos.Add(aviso);
            }

            ConferirComparaveis(janela, porPerfil[options.Base], porPerfil);
            placares[janela] = porPerfil;
        }

        if (options.NoiteTag is not null && options.NoiteJanela is not null && !janelas.Contains(options.NoiteJanela))
            avisos.Add($"Regra da noite ({options.NoiteTag} na janela {options.NoiteJanela}) nao avaliada: janela ausente.");

        var regras = new List<Cp300RegraTag>();
        foreach (var candidato in perfis.Where(p => p != options.Base))
        {
            var tags = placares[janelas[0]][options.Base].Tags;
            foreach (var tag in tags)
                regras.Add(Regra(options, janelas, placares, candidato, tag));
        }

        return new Cp300PlacarComparacaoResultado
        {
            Opcoes = options,
            Janelas = janelas,
            Perfis = perfis,
            Placares = placares,
            Regras = regras,
            Estados = Estados(options, janelas, perfis, placares, avisos),
            Avisos = avisos,
            Mapa = mapa ?? ""
        };
    }

    private static (List<string> Janelas, List<string> Perfis) Validar(Cp300PlacarComparacaoOptions o)
    {
        if (o.Rodadas.Count == 0)
            throw new ArgumentException("Informe as rodadas (--rodada janela:perfil=replay.csv).");
        foreach (var r in o.Rodadas)
        {
            foreach (var nome in new[] { r.Janela, r.Perfil })
                if (string.IsNullOrWhiteSpace(nome) || nome.IndexOfAny([':', '=']) >= 0 || nome.Trim() != nome)
                    throw new ArgumentException($"Nome de janela ou de perfil invalido: '{nome}' (sem ':', '=' e espacos nas pontas).");
            if (!File.Exists(r.CsvReplay))
                throw new ArgumentException($"Replay nao encontrado: {r.CsvReplay}");
        }

        var janelas = o.Rodadas.Select(r => r.Janela).Distinct(StringComparer.Ordinal).ToList();
        var perfis = o.Rodadas.Select(r => r.Perfil).Distinct(StringComparer.Ordinal).ToList();
        if (!perfis.Contains(o.Base, StringComparer.Ordinal))
            throw new ArgumentException($"A base '{o.Base}' nao aparece nas rodadas.");
        if (perfis.Count < 2)
            throw new ArgumentException("Informe ao menos um conjunto alem da base.");
        perfis.Remove(o.Base);
        perfis.Insert(0, o.Base);

        foreach (var janela in janelas)
        {
            foreach (var perfil in perfis)
            {
                var n = o.Rodadas.Count(r => r.Janela == janela && r.Perfil == perfil);
                if (n != 1)
                    throw new ArgumentException(n == 0
                        ? $"Falta a rodada {janela}:{perfil} (toda janela precisa de todos os conjuntos)."
                        : $"Rodada repetida: {janela}:{perfil}.");
            }
        }

        if (o.AtrasoMaximoMinutos < 0 || o.FalsosMaximoPercentual < 0)
            throw new ArgumentException("--atraso-maximo e --falsos-maximo-percentual devem ser >= 0.");
        if (o.TagEstado is null != (o.TagsPorEstado.Count == 0))
            throw new ArgumentException("--estado exige a tag de estado e as tags separadas (ex.: TAG43=TAG28,TAG30,TAG32).");
        return (janelas, perfis);
    }

    /// <summary>As rodadas de uma janela so sao comparaveis com as mesmas tags, o mesmo trecho e os mesmos eventos.</summary>
    private static void ConferirComparaveis(
        string janela, Cp300PlacarResultado basePlacar, IReadOnlyDictionary<string, Cp300PlacarResultado> porPerfil)
    {
        foreach (var (perfil, p) in porPerfil)
        {
            var problema =
                !p.Tags.SequenceEqual(basePlacar.Tags, StringComparer.Ordinal) ? "tags diferentes" :
                p.ReplayInicio != basePlacar.ReplayInicio || p.ReplayFim != basePlacar.ReplayFim ? "trecho do replay diferente" :
                !p.Eventos.Select(Chave).SequenceEqual(basePlacar.Eventos.Select(Chave)) ? "eventos diferentes" :
                p.PorTag.Select(t => t.Avaliados).SequenceEqual(basePlacar.PorTag.Select(t => t.Avaliados)) ? null :
                "minutos avaliados diferentes (leituras com erro?)";
            if (problema is not null)
                throw new InvalidDataException(
                    $"Janela {janela}: a rodada '{perfil}' nao e comparavel com a base ({problema}).");
        }
    }

    private static string Chave(Cp300PlacarEvento e) =>
        $"{e.Slot}|{e.Codigo}|{e.Inicio:O}|{e.Fim:O}";

    private static string Rotulo(string janela, Cp300PlacarEvento e) =>
        $"{janela} {e.Slot} {e.Codigo:00} {e.Inicio:dd/MM HH:mm}";

    private static Cp300RegraTag Regra(
        Cp300PlacarComparacaoOptions o, List<string> janelas,
        Dictionary<string, IReadOnlyDictionary<string, Cp300PlacarResultado>> placares, string candidato, string tag)
    {
        int falsosBase = 0, falsosCand = 0;
        var perdidas = new List<string>();
        var atrasos = new List<string>();
        var ganhas = new List<string>();
        int? maiorExtra = null;
        foreach (var janela in janelas)
        {
            var b = placares[janela][o.Base];
            var c = placares[janela][candidato];
            falsosBase += b.PorTag.Single(t => t.Tag == tag).FalsosFora;
            falsosCand += c.PorTag.Single(t => t.Tag == tag).FalsosFora;
            for (var i = 0; i < b.Eventos.Count; i++)
            {
                var temB = b.Eventos[i].DeteccaoPorTag.TryGetValue(tag, out var tb);
                var temC = c.Eventos[i].DeteccaoPorTag.TryGetValue(tag, out var tc);
                var rotulo = Rotulo(janela, b.Eventos[i]);
                if (temB && !temC)
                    perdidas.Add(rotulo);
                else if (!temB && temC)
                    ganhas.Add(rotulo);
                else if (temB && temC)
                {
                    var extra = (int)(tc - tb).TotalMinutes;
                    maiorExtra = Math.Max(maiorExtra ?? int.MinValue, extra);
                    if (extra > o.AtrasoMaximoMinutos)
                        atrasos.Add($"{rotulo} (+{extra} min)");
                }
            }
        }

        // Decisao 9: no maximo FalsosMaximoPercentual acima da base (com base 0, nenhum falso a mais).
        var falsosOk = falsosCand * 100.0 <= falsosBase * (100.0 + o.FalsosMaximoPercentual) + 1e-9;

        int? noiteBase = null, noiteCand = null;
        bool? noiteOk = null;
        if (o.NoiteTag is not null && o.NoiteJanela is not null &&
            string.Equals(o.NoiteTag, tag, StringComparison.OrdinalIgnoreCase) && placares.ContainsKey(o.NoiteJanela))
        {
            noiteBase = placares[o.NoiteJanela][o.Base].PorTag.Single(t => t.Tag == tag).FalsosFora;
            noiteCand = placares[o.NoiteJanela][candidato].PorTag.Single(t => t.Tag == tag).FalsosFora;
            noiteOk = noiteCand <= noiteBase;
        }

        var motivos = new List<string>();
        if (perdidas.Count > 0)
            motivos.Add($"perdeu {perdidas.Count} deteccao(oes): {string.Join("; ", perdidas)}");
        if (atrasos.Count > 0)
            motivos.Add($"atraso acima de {o.AtrasoMaximoMinutos} min: {string.Join("; ", atrasos)}");
        if (!falsosOk)
            motivos.Add($"falsos fora {falsosCand} contra {falsosBase} da base (limite +{o.FalsosMaximoPercentual.ToString("G", CultureInfo.InvariantCulture)} %)");
        if (noiteOk == false)
            motivos.Add($"{tag} na janela {o.NoiteJanela} piorou: {noiteCand} falsos contra {noiteBase}");

        return new Cp300RegraTag
        {
            Candidato = candidato, Tag = tag, FalsosBase = falsosBase, FalsosCandidato = falsosCand, FalsosOk = falsosOk,
            Perdidas = perdidas, AtrasosAcima = atrasos, MaiorAtrasoExtra = maiorExtra, Ganhas = ganhas,
            NoiteBase = noiteBase, NoiteCandidato = noiteCand, NoiteOk = noiteOk, Motivos = motivos
        };
    }

    private static List<Cp300FalsosPorEstado> Estados(
        Cp300PlacarComparacaoOptions o, List<string> janelas, List<string> perfis,
        Dictionary<string, IReadOnlyDictionary<string, Cp300PlacarResultado>> placares, List<string> avisos)
    {
        var lista = new List<Cp300FalsosPorEstado>();
        if (o.TagEstado is null)
            return lista;

        var gabarito = Cp300Csv.Load(o.CsvGabarito, o.ClienteId);
        var chave = gabarito.Readings.Keys.FirstOrDefault(k => string.Equals(k, o.TagEstado, StringComparison.OrdinalIgnoreCase))
                    ?? throw new ArgumentException($"--estado: {o.TagEstado} ausente no gabarito.");
        var serie = gabarito.Readings[chave];
        foreach (var janela in janelas)
        {
            foreach (var perfil in perfis)
            {
                var placar = placares[janela][perfil];
                foreach (var tag in o.TagsPorEstado)
                {
                    var porTag = placar.PorTag.FirstOrDefault(t => string.Equals(t.Tag, tag, StringComparison.OrdinalIgnoreCase));
                    if (porTag is null)
                    {
                        var aviso = $"--estado: {tag} fora do replay; nao separada.";
                        if (!avisos.Contains(aviso))
                            avisos.Add(aviso);
                        continue;
                    }

                    var contagem = new SortedDictionary<string, int>(StringComparer.Ordinal);
                    foreach (var minuto in porTag.MinutosFalsosFora)
                    {
                        var estado = EstadoEm(serie, minuto);
                        contagem[estado] = contagem.GetValueOrDefault(estado) + 1;
                    }

                    lista.AddRange(contagem.Select(p => new Cp300FalsosPorEstado(janela, perfil, porTag.Tag, p.Key, p.Value)));
                }
            }
        }

        return lista;
    }

    /// <summary>Valor da tag de estado no minuto t: o ultimo ate t, se tiver no maximo 2 min; senao "sem_estado".</summary>
    internal static string EstadoEm(LeituraBruta[] serie, DateTime t)
    {
        var i = CsvHistorySource.LowerBound(serie, t.AddTicks(1)) - 1;
        if (i < 0 || (t - serie[i].DataHora).TotalMinutes > MinutosAlinhamentoEstado)
            return "sem_estado";
        return Cp300Replay.Fmt(serie[i].Valor);
    }
}

/// <summary>Saidas do placar-comparar: Markdown e CSVs.</summary>
public static class Cp300PlacarComparacaoRelatorio
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static IReadOnlyList<string> Gravar(Cp300PlacarComparacaoResultado r, string prefixo)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(prefixo));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        var arquivos = new (string Caminho, string Conteudo)[]
        {
            (prefixo + ".md", Markdown(r)),
            (prefixo + "_regra.csv", CsvRegra(r)),
            (prefixo + "_por_tag.csv", CsvPorTag(r)),
            (prefixo + "_eventos.csv", CsvEventos(r)),
            (prefixo + "_estado.csv", CsvEstado(r))
        };
        foreach (var (caminho, conteudo) in arquivos)
            File.WriteAllText(caminho, conteudo, new UTF8Encoding(true));
        return arquivos.Select(a => Path.GetFullPath(a.Caminho)).ToList();
    }

    private static string Pct(double? v) =>
        v is null ? "—" : (v.Value >= 0 ? "+" : "") + v.Value.ToString("0.0", Pt) + " %";

    private static string Celula(Cp300PlacarEvento e) =>
        e.PrimeiroAlarme is null
            ? "não"
            : $"{e.PrimeiroAlarme:HH:mm} (+{e.AtrasoMinutos}) {string.Join("+", e.TagsDeteccao)}";

    public static string Markdown(Cp300PlacarComparacaoResultado r)
    {
        var o = r.Opcoes;
        var sb = new StringBuilder();
        sb.AppendLine("# Comparação de perfis (placar-comparar, BACKLOG 27.2)");
        sb.AppendLine();
        sb.AppendLine($"- **Gabarito:** `{o.CsvGabarito}` | **mapa:** `{r.Mapa}`");
        sb.AppendLine($"- **Regra P21 do placar:** N = {o.JanelaAntesMinutos} min sem alarme antes, D = {o.DuracaoMinimaMinutos} min seguidos.");
        if (o.SemExtensao)
            sb.AppendLine("- **Extensão dos eventos (`estendeEnquanto`):** desligada (`--sem-extensao`); evento só no intervalo do slot.");
        sb.AppendLine($"- **Base:** `{o.Base}` | **candidatos:** {string.Join(", ", r.Perfis.Skip(1).Select(p => $"`{p}`"))} | **janelas:** {string.Join(", ", r.Janelas)}");
        sb.AppendLine($"- **Regra para aceitar o candidato numa tag (decisão 9, somando as janelas):** nenhum evento detectado pela tag com a base é perdido; " +
                      $"atraso da tag no máximo {o.AtrasoMaximoMinutos} min maior; falsos fora no máximo {o.FalsosMaximoPercentual.ToString("G", Pt)} % acima da base " +
                      $"(com base 0, nenhum a mais)" +
                      (o.NoiteTag is null || o.NoiteJanela is null ? "." : $"; {o.NoiteTag} na janela `{o.NoiteJanela}` sem piorar (falsos fora)."));
        sb.AppendLine("- A detecção por tag é o início da primeira sequência de ≥ D min da tag elegível dentro do evento; uma tag excluída por alarme antes do evento (P21) não detecta.");
        sb.AppendLine();

        sb.AppendLine("## Resumo por janela");
        sb.AppendLine();
        sb.AppendLine("| Janela | Perfis | Eventos detectados | Falsos fora | Coincidências | Minutos-tag fora das falhas |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var janela in r.Janelas)
            foreach (var perfil in r.Perfis)
            {
                var p = r.Placares[janela][perfil];
                sb.AppendLine($"| {janela} | {perfil} | {p.Eventos.Count(e => e.Detectado)} de {p.Eventos.Count} | {p.AlarmesFalsosFora} | " +
                              $"{p.AlarmesCoincidencia} | {p.PorTag.Sum(t => t.AvaliadosFora)} |");
            }

        foreach (var perfil in r.Perfis)
        {
            var todos = r.Janelas.Select(j => r.Placares[j][perfil]).ToList();
            sb.AppendLine($"| **Total** | {perfil} | {todos.Sum(p => p.Eventos.Count(e => e.Detectado))} de {todos.Sum(p => p.Eventos.Count)} | " +
                          $"{todos.Sum(p => p.AlarmesFalsosFora)} | {todos.Sum(p => p.AlarmesCoincidencia)} | {todos.Sum(p => p.PorTag.Sum(t => t.AvaliadosFora))} |");
        }

        foreach (var candidato in r.Perfis.Skip(1))
        {
            var regras = r.Regras.Where(x => x.Candidato == candidato).ToList();
            sb.AppendLine();
            sb.AppendLine($"## Regra por tag: `{candidato}` contra `{o.Base}`");
            sb.AppendLine();
            sb.AppendLine($"**Aceitas:** {(regras.Any(x => x.Aceita) ? string.Join(", ", regras.Where(x => x.Aceita).Select(x => x.Tag)) : "nenhuma")} | " +
                          $"**recusadas:** {(regras.Any(x => !x.Aceita) ? string.Join(", ", regras.Where(x => !x.Aceita).Select(x => x.Tag)) : "nenhuma")}");
            sb.AppendLine();
            sb.AppendLine("| Tag | Falsos fora (base → candidato) | Variação | Detecções perdidas | Maior atraso extra | Detecções ganhas | Noite | Aceita |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var x in regras)
            {
                var noite = x.NoiteOk is null ? "—" : $"{x.NoiteBase} → {x.NoiteCandidato}";
                var extra = x.MaiorAtrasoExtra is null ? "—" : $"{(x.MaiorAtrasoExtra >= 0 ? "+" : "")}{x.MaiorAtrasoExtra} min";
                sb.AppendLine($"| {x.Tag} | {x.FalsosBase} → {x.FalsosCandidato} | " +
                              $"{(x.FalsosBase == 0 && x.FalsosCandidato > 0 ? "base 0" : Pct(x.VariacaoPercentual))} | " +
                              $"{x.Perdidas.Count} | {extra} | {x.Ganhas.Count} | {noite} | {(x.Aceita ? "**sim**" : "não")} |");
            }

            var recusadas = regras.Where(x => !x.Aceita).ToList();
            if (recusadas.Count > 0)
            {
                sb.AppendLine();
                foreach (var x in recusadas)
                    sb.AppendLine($"- **{x.Tag}:** {string.Join(" | ", x.Motivos)}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Eventos (detecção do evento: primeiro alarme, atraso e tags)");
        sb.AppendLine();
        sb.AppendLine("| Janela | Evento | Falha | " + string.Join(" | ", r.Perfis) + " |");
        sb.AppendLine("|---|---|---|" + string.Concat(r.Perfis.Select(_ => "---|")));
        var algum = false;
        foreach (var janela in r.Janelas)
        {
            var eventos = r.Placares[janela][o.Base].Eventos;
            for (var i = 0; i < eventos.Count; i++)
            {
                algum = true;
                var e = eventos[i];
                sb.AppendLine($"| {janela} | {e.Slot} {e.Codigo:00} {e.Inicio:dd/MM HH:mm}–{e.Fim:HH:mm} | {e.NomeFalha} | " +
                              string.Join(" | ", r.Perfis.Select(p => Celula(r.Placares[janela][p].Eventos[i]))) + " |");
            }
        }

        if (!algum)
            sb.AppendLine("| — | nenhum evento nas janelas | | " + string.Join(" | ", r.Perfis.Select(_ => "")) + " |");

        if (o.TagEstado is not null)
        {
            sb.AppendLine();
            sb.AppendLine($"## Falsos fora por valor da {o.TagEstado} (somando as janelas)");
            sb.AppendLine();
            sb.AppendLine($"Alinhamento: último valor da {o.TagEstado} até {Cp300PlacarComparacao.MinutosAlinhamentoEstado.ToString("G", Pt)} min antes; senão `sem_estado`.");
            sb.AppendLine();
            sb.AppendLine("| Perfis | Tag | Falsos por valor |");
            sb.AppendLine("|---|---|---|");
            foreach (var perfil in r.Perfis)
                foreach (var tag in o.TagsPorEstado)
                {
                    var porValor = r.Estados.Where(x => x.Perfil == perfil && string.Equals(x.Tag, tag, StringComparison.OrdinalIgnoreCase))
                        .GroupBy(x => x.Estado).OrderBy(g => g.Key, StringComparer.Ordinal)
                        .Select(g => $"{g.Key}={g.Sum(x => x.FalsosFora)}").ToList();
                    sb.AppendLine($"| {perfil} | {tag} | {(porValor.Count == 0 ? "nenhum" : string.Join(" ", porValor))} |");
                }
        }

        if (r.Avisos.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## Avisos");
            sb.AppendLine();
            foreach (var a in r.Avisos)
                sb.AppendLine($"- {a}");
        }

        return sb.ToString();
    }

    private static string Csv(IEnumerable<string> campos) => string.Join(",", campos.Select(Cp300Csv.Escape));

    public static string CsvRegra(Cp300PlacarComparacaoResultado r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("candidato,tag,falsos_base,falsos_candidato,variacao_percentual,falsos_ok,perdidas,atrasos_acima," +
                      "maior_atraso_extra_min,ganhas,noite_base,noite_candidato,noite_ok,aceita,motivos");
        foreach (var x in r.Regras)
            sb.AppendLine(Csv([
                x.Candidato, x.Tag, x.FalsosBase.ToString(Inv), x.FalsosCandidato.ToString(Inv),
                x.VariacaoPercentual?.ToString("0.###", Inv) ?? "", B(x.FalsosOk),
                string.Join(";", x.Perdidas), string.Join(";", x.AtrasosAcima), x.MaiorAtrasoExtra?.ToString(Inv) ?? "",
                string.Join(";", x.Ganhas), x.NoiteBase?.ToString(Inv) ?? "", x.NoiteCandidato?.ToString(Inv) ?? "",
                x.NoiteOk is null ? "" : B(x.NoiteOk.Value), B(x.Aceita), string.Join(" | ", x.Motivos)
            ]));
        return sb.ToString();
    }

    public static string CsvPorTag(Cp300PlacarComparacaoResultado r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("janela,perfil,tag,avaliados,avaliados_fora,alarmes,atribuidos,coincidencias,falsos_fora");
        foreach (var janela in r.Janelas)
            foreach (var perfil in r.Perfis)
                foreach (var t in r.Placares[janela][perfil].PorTag)
                    sb.AppendLine(Csv([
                        janela, perfil, t.Tag, t.Avaliados.ToString(Inv), t.AvaliadosFora.ToString(Inv), t.Alarmes.ToString(Inv),
                        t.Atribuidos.ToString(Inv), t.Coincidencias.ToString(Inv), t.FalsosFora.ToString(Inv)
                    ]));
        return sb.ToString();
    }

    public static string CsvEventos(Cp300PlacarComparacaoResultado r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("janela,slot,codigo,falha,inicio,fim,perfil,detectado,primeiro_alarme,atraso_min,tags_deteccao,deteccao_por_tag");
        foreach (var janela in r.Janelas)
            foreach (var perfil in r.Perfis)
                foreach (var e in r.Placares[janela][perfil].Eventos)
                    sb.AppendLine(Csv([
                        janela, e.Slot, e.Codigo.ToString(Inv), e.NomeFalha,
                        e.Inicio.ToString("yyyy-MM-dd'T'HH:mm", Inv), e.Fim.ToString("yyyy-MM-dd'T'HH:mm", Inv), perfil, B(e.Detectado),
                        e.PrimeiroAlarme?.ToString("yyyy-MM-dd'T'HH:mm", Inv) ?? "", e.AtrasoMinutos?.ToString(Inv) ?? "",
                        string.Join("+", e.TagsDeteccao),
                        string.Join(";", e.DeteccaoPorTag.OrderBy(p => p.Key, StringComparer.Ordinal)
                            .Select(p => $"{p.Key}={p.Value.ToString("HH:mm", Inv)}"))
                    ]));
        return sb.ToString();
    }

    public static string CsvEstado(Cp300PlacarComparacaoResultado r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("janela,perfil,tag,estado,falsos_fora");
        foreach (var x in r.Estados)
            sb.AppendLine(Csv([x.Janela, x.Perfil, x.Tag, x.Estado, x.FalsosFora.ToString(Inv)]));
        return sb.ToString();
    }

    private static string B(bool v) => v ? "1" : "0";
}
