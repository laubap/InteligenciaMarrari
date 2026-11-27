using System.Globalization;
using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection.RegrasTag;

namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 45: relação entre tags como evidência independente
/// (<see cref="DetectorEvidenceRole.IndependentEvidence"/>). Não entra na
/// média ponderada; quando confirma, o ensemble decide anomalia por "OU" e a
/// nota final fica em <c>max(média, 100)</c>. Só acrescenta alarmes.
///
/// A regra vem toda do cadastro (<see cref="DetectorInput.Regras"/>, linhas
/// ativas de <c>TagsRelacoesIa</c>, com as séries das entradas e da condição
/// buscadas pelo <c>PredictionService</c>). A tag avaliada é a prevista.
/// Nenhum nome de tag, estado ou valor de planta fica no código.
///
/// Para cada relação, por minuto <c>s</c> (leituras alinhadas pelo minuto):
/// <code>
/// resíduo(s) = prevista(s) − [Intercepto + Σ coeficiente × entrada(s)]
/// desvio(E)  = média dos resíduos dos JanelaMinutos minutos que terminam em E
/// </code>
/// A janela só é avaliável com todas as tags presentes em todos os minutos e
/// a condição de estado verdadeira em todos eles. A relação confirma quando
/// <c>|desvio| &gt; ToleranciaDesvio</c> nas <c>PersistenciaMinutos</c> janelas
/// seguidas que terminam no minuto da leitura (E = T, T−1, …), dos dois lados,
/// <b>e</b> o resíduo do próprio minuto da leitura também passa da tolerância,
/// no mesmo sentido do desvio (BACKLOG 45.2b, o mesmo princípio do contador
/// de vida da A2): quando a relação volta ao normal, o alarme desliga no mesmo
/// minuto, sem esperar a janela esvaziar. Janela, persistência e tolerância
/// não mudam.
/// Várias relações na mesma tag (uma por condição de estado): o detector
/// confirma se qualquer uma confirmar; é aplicável se alguma for avaliável na
/// janela que termina no minuto da leitura.
///
/// Causalidade: só pontos da prevista anteriores à leitura (mais a leitura
/// atual) e pontos das outras tags até a hora da leitura.
///
/// Só é registrado com <c>AnomalyDetection:RelacaoTags:Habilitado = true</c>;
/// cliente fora de <c>ClientesHabilitados</c> ⇒ não aplicável.
/// </summary>
public sealed class RelacaoTagsDetector : IDetectorDeRegraCadastrada
{
    public const string NomeDetector = "Relação entre tags";

    private static readonly TimeSpan Minuto = TimeSpan.FromMinutes(1);

    private readonly RelacaoTagsOptions _options;

    public RelacaoTagsDetector(RelacaoTagsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public string Nome => NomeDetector;

    // Evidência independente: fica fora da média, o peso não é usado.
    public double Peso => 0;

    public bool TemCadastroPara(DetectorInput input) =>
        input?.Regras?.Relacoes is { Count: > 0 };

    /// <summary>Instante truncado no minuto (alinhamento das tags).</summary>
    public static DateTime MinutoDe(DateTime instante) =>
        new(instante.Ticks - instante.Ticks % TimeSpan.TicksPerMinute, instante.Kind);

    public DetectorResult Detectar(DetectorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!_options.EstaHabilitadoPara(input.ClienteId))
        {
            return NaoAplicavel(
                "Detector de relação entre tags não habilitado para este cliente.",
                DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector);
        }

        var relacoes = input.Regras?.Relacoes;
        if (relacoes is not { Count: > 0 })
        {
            return NaoAplicavel(
                "Tag sem relação entre tags cadastrada.",
                DetectorDiagnosticReasonCodes.NoRegisteredRule);
        }

        var valor = input.ValorAtual;
        if (!double.IsFinite(valor))
        {
            return NaoAplicavel(
                "Leitura atual não numérica; relação não avaliada.",
                DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        var agora = input.DataHoraAtual;
        var t = MinutoDe(agora);

        // Prevista por minuto: histórico anterior à leitura e a leitura atual.
        var prevista = new Dictionary<DateTime, double>();
        foreach (var ponto in input.Historico)
        {
            if (ponto.DataHora < agora && double.IsFinite(ponto.Valor))
                prevista[MinutoDe(ponto.DataHora)] = ponto.Valor;
        }

        prevista[t] = valor;

        var avaliacoes = relacoes.Select(r => Avaliar(r, t, agora, prevista, input.TagName)).ToList();
        var aplicaveis = avaliacoes.Where(a => a.Aplicavel).ToList();
        if (aplicaveis.Count == 0)
        {
            // Todas não aplicáveis: o motivo da primeira (ordem do cadastro).
            var primeira = avaliacoes[0];
            var explicacao = avaliacoes.Count == 1
                ? primeira.Explicacao
                : string.Join(" ", avaliacoes.Select(a => $"[{a.Regra.Nome}] {a.Explicacao}"));
            return NaoAplicavel(explicacao, primeira.Motivo!);
        }

        // A que decide: a primeira que confirma; sem confirmação, a de maior |desvio|/tolerância.
        var decisiva = aplicaveis.FirstOrDefault(a => a.Confirmada) ??
                       aplicaveis.OrderByDescending(a => Math.Abs(a.Desvio) / a.Regra.ToleranciaDesvio).First();
        var confirmado = decisiva.Confirmada;
        var regra = decisiva.Regra;

        var metricas = new Dictionary<string, double>
        {
            ["valorLido"] = valor,
            ["previsto"] = decisiva.PrevistoAtual,
            ["residuoAtual"] = valor - decisiva.PrevistoAtual,
            ["desvioMedio"] = decisiva.Desvio,
            ["toleranciaDesvio"] = regra.ToleranciaDesvio,
            ["razaoDesvioTolerancia"] = Math.Abs(decisiva.Desvio) / regra.ToleranciaDesvio,
            ["janelaMinutos"] = decisiva.Janela,
            ["persistenciaMinutos"] = decisiva.Persistencia,
            ["janelasSeguidasForaDaTolerancia"] = decisiva.Seguidas,
            ["ultimoMinutoForaDaTolerancia"] = decisiva.UltimoMinutoFora ? 1 : 0,
            ["relacoesCadastradas"] = relacoes.Count,
            ["relacoesAplicaveis"] = aplicaveis.Count,
            ["relacoesConfirmadas"] = aplicaveis.Count(a => a.Confirmada),
            ["relacaoConfirmada"] = confirmado ? 1 : 0
        };
        // BACKLOG 46 (T46.2): métricas só da relação dinâmica (a estática não muda).
        if (decisiva.Tau is { } tauDecisiva)
        {
            metricas["tauMinutos"] = tauDecisiva;
            metricas["minutosAquecimento"] = decisiva.MinutosAquecimento;
            if (regra.LimiteDescontinuidade is { } limite)
                metricas["limiteDescontinuidade"] = limite;
            if (decisiva.PassoAtual is { } passo)
                metricas["passoAtual"] = passo;
        }

        var nome = string.IsNullOrWhiteSpace(regra.Equipamento)
            ? $"\"{regra.Nome}\""
            : $"\"{regra.Nome}\" ({regra.Equipamento})";
        var lado = decisiva.Desvio > 0 ? "acima" : "abaixo";

        return new DetectorResult
        {
            Aplicavel = true,
            EhAnomalia = confirmado,
            Score = confirmado ? 100 / 20.0 : 0,
            ScoreNormalizado = confirmado ? 100 : 0,
            Peso = Peso,
            Detector = Nome,
            EvidenceRole = DetectorEvidenceRole.IndependentEvidence,
            Explicacao = Texto(Numero, e => e.Termo()),
            ExplicacaoCliente = Texto(
                NumeroPtBr.Formatar,
                e => e.Expoente == 1 ? e.Tag : e.Tag + "^" + NumeroPtBr.Formatar(e.Expoente)),
            Metricas = metricas
        };

        // BACKLOG 43 (G1): a mesma frase, com números técnicos ou em pt-BR.
        string Texto(Func<double, string> numero, Func<EntradaRelacao, string> termo)
        {
            // BACKLOG 46: "tag^p" quando o expoente não é 1 (sem expoente, o texto de antes).
            var entradas = string.Join(", ", regra.Entradas.Entradas.Select(termo)) +
                           (regra.TauMinutos is { } tauTexto ? $" com resposta lenta (τ {numero(Math.Round(tauTexto, 2))} min)" : "");
            var cadastro = $"tolerância ±{numero(regra.ToleranciaDesvio)}, janela de {decisiva.Janela} min, " +
                           $"{decisiva.Persistencia} avaliação(ões) seguida(s)";
            if (confirmado)
            {
                return
                    $"Relação {nome} fora do normal: {input.TagName} ficou em média {numero(Math.Round(Math.Abs(decisiva.Desvio), 2))} " +
                    $"{lado} do previsto por {entradas} nos últimos {decisiva.Janela} min, em {decisiva.Persistencia} avaliação(ões) " +
                    $"seguida(s) ({cadastro}). Possível erro de medição de uma das tags ou mudança no processo.";
            }

            return
                $"Relação {nome}: {input.TagName} em média {numero(Math.Round(decisiva.Desvio, 2))} em relação ao previsto por " +
                $"{entradas} nos últimos {decisiva.Janela} min ({cadastro}; {decisiva.Seguidas} janela(s) seguida(s) fora; " +
                $"último minuto {(decisiva.UltimoMinutoFora ? "fora" : "dentro")} da tolerância no sentido do desvio).";
        }
    }

    private sealed record AvaliacaoRelacao(
        RegraRelacaoTags Regra,
        bool Aplicavel,
        bool Confirmada,
        double Desvio,
        double PrevistoAtual,
        int Janela,
        int Persistencia,
        int Seguidas,
        bool UltimoMinutoFora,
        string Explicacao,
        string? Motivo)
    {
        // BACKLOG 46 (T46.2): só na relação dinâmica.
        public double? Tau { get; init; }
        public int MinutosAquecimento { get; init; }
        public double? PassoAtual { get; init; }
    }

    private AvaliacaoRelacao Avaliar(
        RegraRelacaoTags regra,
        DateTime t,
        DateTime agora,
        Dictionary<DateTime, double> prevista,
        string tagPrevista)
    {
        var janela = regra.JanelaMinutos ?? _options.JanelaMinutosPadrao;
        var persistencia = regra.PersistenciaMinutos ?? _options.PersistenciaMinutosPadrao;

        AvaliacaoRelacao NaoAvaliavel(string explicacao, string motivo) =>
            new(regra, false, false, 0, 0, janela, persistencia, 0, false, explicacao, motivo);

        if (regra.Series is null)
        {
            return NaoAvaliavel(
                "Séries das entradas da relação não lidas" +
                (regra.FalhaSeries is null ? "." : $" ({regra.FalhaSeries}).") +
                " Relação não avaliada.",
                DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        // Entradas e condição por minuto, até a hora da leitura.
        var series = new Dictionary<string, Dictionary<DateTime, double>>(StringComparer.OrdinalIgnoreCase);
        foreach (var tag in regra.TagsAuxiliares)
        {
            var serie = new Dictionary<DateTime, double>();
            if (regra.Series.TryGetValue(tag, out var pontos))
            {
                foreach (var ponto in pontos)
                {
                    if (ponto.DataHora <= agora && double.IsFinite(ponto.Valor))
                        serie[MinutoDe(ponto.DataHora)] = ponto.Valor;
                }
            }

            series[tag] = serie;
        }

        var atual = AvaliarJanela(t, janela, regra, prevista, series, tagPrevista);
        switch (atual.Situacao)
        {
            case SituacaoJanela.Faltando:
                var semInicio = !prevista.Keys.Any(m => m <= t - (janela - 1) * Minuto);
                return NaoAvaliavel(
                    semInicio
                        ? $"Histórico de {tagPrevista} com menos de {janela} min; relação não avaliada."
                        : $"Sem leitura de {atual.Faltando} em {atual.Minuto:yyyy-MM-dd HH:mm}; " +
                          $"relação dos últimos {janela} min não avaliada.",
                    semInicio
                        ? DetectorDiagnosticReasonCodes.InsufficientHistory
                        : DetectorDiagnosticReasonCodes.NoContiguousHistory);
            case SituacaoJanela.ForaDaCondicao:
                return NaoAvaliavel(
                    $"{atual.Faltando} fora da condição cadastrada ({regra.Condicao!.Formatar()}) em " +
                    $"{atual.Minuto:yyyy-MM-dd HH:mm}; relação dos últimos {janela} min não avaliada.",
                    DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
            case SituacaoJanela.ForaDoDominio:
                return NaoAvaliavel(
                    $"Valor de {atual.Faltando} fora do domínio do expoente (valor negativo com expoente não inteiro) em " +
                    $"{atual.Minuto:yyyy-MM-dd HH:mm}; relação dos últimos {janela} min não avaliada.",
                    DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        // BACKLOG 46 (T46.2): relação dinâmica (a janela atual já tem todas as
        // tags, a condição e o domínio; daqui em diante o previsto tem memória).
        if (regra.TauMinutos is { } tau)
            return AvaliarDinamica(regra, t, prevista, series, tagPrevista, janela, persistencia, tau, NaoAvaliavel);

        var seguidas = 0;
        for (var k = 0; k < persistencia; k++)
        {
            var avaliacao = k == 0 ? atual : AvaliarJanela(t - k * Minuto, janela, regra, prevista, series, tagPrevista);
            if (avaliacao.Situacao != SituacaoJanela.Ok || !(Math.Abs(avaliacao.Desvio) > regra.ToleranciaDesvio))
                break;
            seguidas++;
        }

        // BACKLOG 45.2b: o resíduo do minuto da leitura também fora da
        // tolerância, no mesmo sentido do desvio médio (a relação que voltou ao
        // normal desliga o alarme no mesmo minuto).
        var previstoAtual = Previsto(regra, series, t);
        var residuoAtual = prevista[t] - previstoAtual;
        var ultimoMinutoFora = Math.Abs(residuoAtual) > regra.ToleranciaDesvio &&
                               residuoAtual > 0 == atual.Desvio > 0;

        return new AvaliacaoRelacao(
            regra, true, seguidas >= persistencia && ultimoMinutoFora, atual.Desvio, previstoAtual, janela, persistencia,
            seguidas, ultimoMinutoFora, "", null);
    }

    /// <summary>
    /// BACKLOG 46 (T46.2): relação dinâmica, sem memória entre ciclos. O
    /// previsto começa no valor real no início do trecho (aquecimento de
    /// <c>AquecimentoTaus × τ</c> minutos antes das janelas) e, a cada minuto,
    /// anda <c>1/τ</c> do caminho até o equilíbrio
    /// (<c>Intercepto + Σ coeficiente × entrada^p</c>). Minuto sem alguma tag,
    /// fora da condição ou fora do domínio ⇒ o previsto recomeça no real no
    /// minuto válido seguinte (esse minuto não tem resíduo).
    /// Descontinuidade (com o sentido cadastrado): passo de 1 min
    /// <c>e = [y(m) − y(m−1)] − [Eq(m) − y(m−1)] / τ</c> além do limite ⇒ o
    /// previsto recomeça no real em m e a relação fica não aplicável por
    /// <c>BloqueioDescontinuidadeMinutos</c>; a confirmação exige as
    /// <c>PersistenciaMinutos</c> avaliações seguidas aplicáveis.
    /// Desvio, tolerância, persistência e último minuto: como na relação estática.
    /// </summary>
    private AvaliacaoRelacao AvaliarDinamica(
        RegraRelacaoTags regra,
        DateTime t,
        Dictionary<DateTime, double> prevista,
        Dictionary<string, Dictionary<DateTime, double>> series,
        string tagPrevista,
        int janela,
        int persistencia,
        double tau,
        Func<string, string, AvaliacaoRelacao> naoAvaliavel)
    {
        var aquecimento = _options.MinutosAquecimento(tau);
        var inicio = t - (aquecimento + janela + persistencia) * Minuto;
        var bloqueio = _options.BloqueioDescontinuidadeMinutos;

        var residuos = new Dictionary<DateTime, double>();
        var descontinuidades = new List<(DateTime Minuto, double Passo)>();
        double? previsto = null;
        DateTime? recomeco = null;
        double? passoAtual = null;
        for (var m = inicio; m <= t; m += Minuto)
        {
            if (!prevista.TryGetValue(m, out var y) || !MinutoValido(regra, series, m))
            {
                previsto = null;
                continue;
            }

            var equilibrio = Previsto(regra, series, m);
            double? passo = prevista.TryGetValue(m - Minuto, out var anterior)
                ? (y - anterior) - (equilibrio - anterior) / tau
                : null;
            if (m == t)
                passoAtual = passo;
            if (passo is { } e && EhDescontinuidade(regra, e))
            {
                descontinuidades.Add((m, e));
                previsto = y;
                recomeco = m;
                continue;
            }

            if (previsto is null)
            {
                previsto = y;
                recomeco = m;
                continue;
            }

            previsto += (equilibrio - previsto.Value) / tau;
            residuos[m] = y - previsto.Value;
        }

        // Descontinuidade nos últimos (bloqueio + persistência − 1) minutos ⇒ não aplicável.
        var limiteBloqueio = t - (bloqueio + persistencia - 2) * Minuto;
        if (descontinuidades.LastOrDefault(d => d.Minuto >= limiteBloqueio) is { Minuto: var dm, Passo: var dp } &&
            dm != default)
        {
            var ate = dm + (bloqueio + persistencia - 2) * Minuto;
            return naoAvaliavel(
                $"Descontinuidade em {tagPrevista} às {dm:HH:mm}: variação de {Numero(Math.Round(dp, 2))} em 1 min além do " +
                $"limite de {Numero(Math.Round(regra.LimiteDescontinuidade!.Value, 2))} que a relação permite " +
                $"(sentido: {regra.SentidoDescontinuidade}). Previsto recomeçado no valor real; relação não aplicável " +
                $"até {ate:HH:mm}.",
                DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        double? Desvio(DateTime fim)
        {
            var soma = 0.0;
            for (var m = fim - (janela - 1) * Minuto; m <= fim; m += Minuto)
            {
                if (!residuos.TryGetValue(m, out var r))
                    return null;
                soma += r;
            }

            return soma / janela;
        }

        if (Desvio(t) is not { } desvio)
        {
            var semHistorico = !prevista.Keys.Any(m => m < (recomeco ?? t));
            return naoAvaliavel(
                $"Previsto da relação recomeçado no valor real em {recomeco:yyyy-MM-dd HH:mm} " +
                (semHistorico ? "(início do histórico)" : "(minuto faltando ou fora da condição antes)") +
                $"; relação dos últimos {janela} min não avaliada.",
                semHistorico
                    ? DetectorDiagnosticReasonCodes.InsufficientHistory
                    : DetectorDiagnosticReasonCodes.NoContiguousHistory);
        }

        var seguidas = 0;
        for (var k = 0; k < persistencia; k++)
        {
            if (Desvio(t - k * Minuto) is not { } d || !(Math.Abs(d) > regra.ToleranciaDesvio))
                break;
            seguidas++;
        }

        var residuoAtual = residuos[t];
        var ultimoMinutoFora = Math.Abs(residuoAtual) > regra.ToleranciaDesvio && residuoAtual > 0 == desvio > 0;
        var primeiro = prevista.Keys.Where(m => m >= inicio).DefaultIfEmpty(t).Min();
        return new AvaliacaoRelacao(
            regra, true, seguidas >= persistencia && ultimoMinutoFora, desvio, previsto!.Value, janela, persistencia,
            seguidas, ultimoMinutoFora, "", null)
        {
            Tau = tau,
            // Minutos simulados antes das janelas (= o aquecimento quando o histórico cobre o trecho).
            MinutosAquecimento = (int)Math.Round((t - primeiro).TotalMinutes) - janela - persistencia,
            PassoAtual = passoAtual
        };
    }

    /// <summary>BACKLOG 46: todas as entradas presentes, condição verdadeira e valores no domínio do expoente.</summary>
    private bool MinutoValido(
        RegraRelacaoTags regra,
        Dictionary<string, Dictionary<DateTime, double>> series,
        DateTime m)
    {
        foreach (var entrada in regra.Entradas.Entradas)
        {
            if (!series[entrada.Tag].TryGetValue(m, out var x) || !double.IsFinite(entrada.Aplicar(x)))
                return false;
        }

        if (regra.Condicao is { } condicao)
        {
            foreach (var c in condicao.Condicoes)
            {
                if (!series[c.Tag].TryGetValue(m, out var estado) || Math.Abs(estado - c.Valor) > _options.ToleranciaCondicao)
                    return false;
            }
        }

        return true;
    }

    private static bool EhDescontinuidade(RegraRelacaoTags regra, double passo)
    {
        if (regra.SentidoDescontinuidade is not { } sentido || regra.LimiteDescontinuidade is not { } limite)
            return false;
        return sentido switch
        {
            "queda" => passo < -limite,
            "subida" => passo > limite,
            "ambos" => Math.Abs(passo) > limite,
            _ => false
        };
    }

    private enum SituacaoJanela
    {
        Ok,
        Faltando,
        ForaDaCondicao,
        ForaDoDominio
    }

    private readonly record struct AvaliacaoJanela(
        SituacaoJanela Situacao,
        double Desvio,
        string? Faltando,
        DateTime Minuto);

    /// <summary>Janela dos <paramref name="janela"/> minutos que termina no minuto <paramref name="fim"/>.</summary>
    private AvaliacaoJanela AvaliarJanela(
        DateTime fim,
        int janela,
        RegraRelacaoTags regra,
        Dictionary<DateTime, double> prevista,
        Dictionary<string, Dictionary<DateTime, double>> series,
        string tagPrevista)
    {
        var inicio = fim - (janela - 1) * Minuto;
        var soma = 0.0;
        for (var m = inicio; m <= fim; m += Minuto)
        {
            if (!prevista.TryGetValue(m, out var real))
                return new AvaliacaoJanela(SituacaoJanela.Faltando, 0, tagPrevista, m);

            foreach (var entrada in regra.Entradas.Entradas)
            {
                if (!series[entrada.Tag].ContainsKey(m))
                    return new AvaliacaoJanela(SituacaoJanela.Faltando, 0, entrada.Tag, m);
            }

            if (regra.Condicao is { } condicao)
            {
                foreach (var c in condicao.Condicoes)
                {
                    if (!series[c.Tag].TryGetValue(m, out var estado))
                        return new AvaliacaoJanela(SituacaoJanela.Faltando, 0, c.Tag, m);
                    if (Math.Abs(estado - c.Valor) > _options.ToleranciaCondicao)
                        return new AvaliacaoJanela(SituacaoJanela.ForaDaCondicao, 0, c.Tag, m);
                }
            }

            if (ForaDoDominio(regra, series, m) is { } fora)
                return new AvaliacaoJanela(SituacaoJanela.ForaDoDominio, 0, fora.Termo(), m);

            soma += real - Previsto(regra, series, m);
        }

        return new AvaliacaoJanela(SituacaoJanela.Ok, soma / janela, null, default);
    }

    private static double Previsto(
        RegraRelacaoTags regra,
        Dictionary<string, Dictionary<DateTime, double>> series,
        DateTime minuto)
    {
        var previsto = regra.Intercepto;
        foreach (var entrada in regra.Entradas.Entradas)
        {
            if (!series[entrada.Tag].TryGetValue(minuto, out var x))
                return double.NaN;
            // BACKLOG 46: coeficiente × entrada^expoente (expoente 1 = a própria entrada).
            previsto += entrada.Coeficiente * entrada.Aplicar(x);
        }

        return previsto;
    }

    /// <summary>BACKLOG 46: primeira entrada cujo valor fica fora do domínio do expoente no minuto.</summary>
    private static EntradaRelacao? ForaDoDominio(
        RegraRelacaoTags regra,
        Dictionary<string, Dictionary<DateTime, double>> series,
        DateTime minuto) =>
        regra.Entradas.Entradas.FirstOrDefault(e =>
            series[e.Tag].TryGetValue(minuto, out var x) && !double.IsFinite(e.Aplicar(x)));

    private static string Numero(double valor) =>
        valor.ToString("G", CultureInfo.InvariantCulture);

    private DetectorResult NaoAplicavel(
        string explicacao,
        string reasonCode) => new()
    {
        Aplicavel = false,
        EhAnomalia = false,
        Score = 0,
        ScoreNormalizado = 0,
        Peso = Peso,
        Detector = Nome,
        EvidenceRole = DetectorEvidenceRole.IndependentEvidence,
        Explicacao = explicacao,
        NonApplicabilityReasonCode = reasonCode,
        Metricas = new Dictionary<string, double>()
    };
}
