namespace IAApi.Services.ComparacaoClp;

/// <summary>Alarme do CLP tirado das tags de alarme. <c>Codigo = 0</c>: o CLP não publicou o código (veja <see cref="ComparacaoClpCalculo.ExtrairAlarmes"/>).</summary>
public sealed record AlarmeClpLido(int Codigo, DateTime Inicio, DateTime? Fim);

/// <summary>Uma leitura anômala gravada pela IA (<c>AnomaliasDetectadas</c> com <c>EhAnomalia</c>).</summary>
public sealed record AnomaliaIaLida(int Id, string Tag, DateTime DataDeteccao, double Valor, string? Mensagem);

/// <summary>Leituras anômalas seguidas da mesma tag (no máximo <c>intervaloMin</c> entre elas), como no detalhe técnico.</summary>
public sealed record EpisodioIa(int AnomaliaId, string Tag, DateTime Inicio, DateTime Ultima, double Valor, string? Mensagem);

/// <summary>Um par: a anomalia da IA e o alarme do CLP (índices nas listas), com quanto a IA veio antes (min).</summary>
public sealed record ParIaClp(int Ia, int Clp, int DiferencaMin);

/// <summary>
/// Cálculo da tela IA × CLP, sem banco nem Bridge (testável). Tudo em minutos inteiros (segundos descartados).
/// A descrição da IA vem da anomalia; nada aqui lê o gabarito do simulador.
/// </summary>
public static class ComparacaoClpCalculo
{
    public static DateTime Minuto(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, t.Kind);

    /// <summary>
    /// Alarmes que começam em [inicio, fim), a partir das séries do último código (ex.: TAG48) e do número de
    /// alarmes ativos (ex.: TAG49), uma leitura por minuto. Leituras antes do início só dão o estado anterior.
    /// <list type="bullet">
    /// <item>Começa alarme no minuto em que o número de ativos sobe, ou em que o último código muda para outro
    /// código diferente de 0. Sobe 1 com código novo: um alarme com esse código.</item>
    /// <item>Sobe mais de 1 no mesmo minuto: o CLP só publica o último código; o primeiro alarme fica com ele e os
    /// outros com código 0 ("sem código"). O código nunca é adivinhado por outras tags.</item>
    /// <item>Ativos voltam a 0: todos os alarmes abertos terminam nesse minuto. Se só caem (sem chegar a 0), não dá
    /// para saber qual terminou: ficam abertos (fim nulo).</item>
    /// <item>Minuto sem leitura de uma das tags: vale a última leitura dela. Antes da primeira leitura das duas,
    /// nada começa (não dá para saber se o alarme é novo).</item>
    /// </list>
    /// </summary>
    public static List<AlarmeClpLido> ExtrairAlarmes(
        IEnumerable<(DateTime DataHora, double Valor)> ultimoCodigo,
        IEnumerable<(DateTime DataHora, double Valor)> alarmesAtivos,
        DateTime inicio,
        DateTime fim)
    {
        var codigos = PorMinuto(ultimoCodigo);
        var ativos = PorMinuto(alarmesAtivos);
        var minutos = codigos.Keys.Union(ativos.Keys).Order().ToList();
        var alarmes = new List<AlarmeClpLido>();
        var abertos = new List<int>();
        int? c48 = null, c49 = null;
        int? p48 = null, p49 = null;
        // As duas tags podem mudar em minutos vizinhos (publicação de 1 min). Até 1 min de diferença é o mesmo alarme:
        // código novo sem a contagem subir deixa um "crédito"; contagem que sobe sem código novo deixa o alarme
        // "à espera do código".
        (DateTime Em, int Quantos)? credito = null;
        (DateTime Em, int Indice)? esperandoCodigo = null;

        foreach (var t in minutos)
        {
            if (t >= fim)
                break;
            if (codigos.TryGetValue(t, out var v48)) c48 = v48;
            if (ativos.TryGetValue(t, out var v49)) c49 = v49;
            if (c48 is null || c49 is null)
                continue;
            if (credito is { } cr && (t - cr.Em).TotalMinutes > 1) credito = null;
            if (esperandoCodigo is { } ec && (t - ec.Em).TotalMinutes > 1) esperandoCodigo = null;

            if (p48 is not null && p49 is not null && t >= inicio)
            {
                var novos = Math.Max(0, c49.Value - p49.Value);
                var mudouCodigo = c48 != p48 && c48 > 0;
                if (mudouCodigo && novos == 0 && esperandoCodigo is { } espera)
                {
                    // A contagem subiu no minuto anterior; o código chegou agora.
                    alarmes[espera.Indice] = alarmes[espera.Indice] with { Codigo = c48!.Value };
                    esperandoCodigo = null;
                }
                else if (mudouCodigo && novos == 0)
                {
                    abertos.Add(alarmes.Count);
                    alarmes.Add(new AlarmeClpLido(c48!.Value, t, null));
                    credito = (t, 1);
                }
                else
                {
                    if (!mudouCodigo && novos > 0 && credito is { } c)
                    {
                        // O código chegou no minuto anterior; a contagem, agora.
                        var usados = Math.Min(c.Quantos, novos);
                        novos -= usados;
                        credito = c.Quantos > usados ? (c.Em, c.Quantos - usados) : null;
                    }
                    for (var i = 0; i < novos; i++)
                    {
                        var comCodigo = i == 0 && mudouCodigo;
                        if (i == 0 && !mudouCodigo)
                            esperandoCodigo = (t, alarmes.Count);
                        abertos.Add(alarmes.Count);
                        // Sem código novo: vale o último publicado até o código chegar (se chegar).
                        alarmes.Add(new AlarmeClpLido(comCodigo || (i == 0 && c48 > 0) ? c48!.Value : 0, t, null));
                    }
                }
            }

            if (c49 == 0 && p49 > 0 && abertos.Count > 0)
            {
                foreach (var i in abertos)
                    alarmes[i] = alarmes[i] with { Fim = t };
                abertos.Clear();
            }

            (p48, p49) = (c48, c49);
        }

        return alarmes;
    }

    /// <summary>
    /// Episódios que começam em [inicio, fim). As anomalias devem vir desde <c>inicio - intervaloMin</c> (para saber
    /// se a primeira do período continua um episódio anterior, que então fica de fora).
    /// </summary>
    public static List<EpisodioIa> Episodios(IEnumerable<AnomaliaIaLida> anomalias, int intervaloMin, DateTime inicio, DateTime fim)
    {
        var episodios = new List<EpisodioIa>();
        foreach (var porTag in anomalias.GroupBy(a => a.Tag, StringComparer.OrdinalIgnoreCase))
        {
            AnomaliaIaLida? primeira = null, ultima = null;
            foreach (var a in porTag.OrderBy(a => a.DataDeteccao).ThenBy(a => a.Id))
            {
                if (primeira is null || (a.DataDeteccao - ultima!.DataDeteccao).TotalMinutes > intervaloMin)
                {
                    Fechar(primeira, ultima);
                    primeira = a;
                }
                ultima = a;
            }
            Fechar(primeira, ultima);
        }

        return episodios.OrderBy(e => e.Inicio).ThenBy(e => e.AnomaliaId).ToList();

        void Fechar(AnomaliaIaLida? primeira, AnomaliaIaLida? ultima)
        {
            if (primeira is null || primeira.DataDeteccao < inicio || primeira.DataDeteccao >= fim)
                return;
            episodios.Add(new EpisodioIa(primeira.Id, primeira.Tag, Minuto(primeira.DataDeteccao), ultima!.DataDeteccao,
                primeira.Valor, primeira.Mensagem));
        }
    }

    /// <summary>
    /// Pares: a anomalia está numa tag relacionada ao código (alarme de processo), começa entre
    /// <c>ParMinutosAntes</c> antes e <c>ParMinutosDepois</c> depois do alarme (limites incluídos) e, na hora do
    /// alarme, ainda está ativa ou terminou (última leitura anômala) há no máximo <c>ParMinutosAposFimIa</c>.
    /// Se mais de uma anomalia servir para o mesmo alarme, fica a mais recente (a que começou por último; empate:
    /// a de maior id). Uma anomalia pode ser par de vários alarmes; cada alarme tem no máximo uma anomalia.
    /// <c>DiferencaMin</c> = alarme − anomalia: positivo = a IA veio antes.
    /// </summary>
    public static List<ParIaClp> Parear(
        IReadOnlyList<EpisodioIa> ia, IReadOnlyList<AlarmeClpLido> clp, ComparacaoClpConfig config, Func<string, string> curto)
    {
        var pares = new List<ParIaClp>();
        for (var c = 0; c < clp.Count; c++)
        {
            if (config.Codigo(clp[c].Codigo) is not { Processo: true } codigo || codigo.Tags.Count == 0)
                continue;
            var tags = codigo.Tags.Select(curto).ToHashSet(StringComparer.OrdinalIgnoreCase);
            ParIaClp? escolhido = null;
            for (var i = 0; i < ia.Count; i++)
            {
                if (!tags.Contains(curto(ia[i].Tag)))
                    continue;
                var alarme = Minuto(clp[c].Inicio);
                var diferenca = (int)Math.Round((alarme - Minuto(ia[i].Inicio)).TotalMinutes);
                var aposFim = (int)Math.Round((alarme - Minuto(ia[i].Ultima)).TotalMinutes);
                if (diferenca > config.ParMinutosAntes || -diferenca > config.ParMinutosDepois ||
                    aposFim > config.ParMinutosAposFimIa)
                    continue;
                if (escolhido is null || MaisRecente(ia[i], ia[escolhido.Ia]))
                    escolhido = new ParIaClp(i, c, diferenca);
            }

            if (escolhido is not null)
                pares.Add(escolhido);
        }

        return pares;
    }

    private static bool MaisRecente(EpisodioIa a, EpisodioIa b) =>
        a.Inicio != b.Inicio ? a.Inicio > b.Inicio : a.AnomaliaId > b.AnomaliaId;

    /// <summary>Alarmes que entram na tela: os de processo e os de código fora da tabela (ou sem código).</summary>
    public static bool EntraNaComparacao(ComparacaoClpConfig config, int codigo) =>
        config.Codigo(codigo) is not { Processo: false };

    private static Dictionary<DateTime, int> PorMinuto(IEnumerable<(DateTime DataHora, double Valor)> serie)
    {
        var porMinuto = new Dictionary<DateTime, int>();
        foreach (var (t, v) in serie.OrderBy(x => x.DataHora))
            if (double.IsFinite(v))
                porMinuto[Minuto(t)] = (int)Math.Round(v);
        return porMinuto;
    }
}
