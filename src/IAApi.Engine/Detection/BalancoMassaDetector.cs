using System.Globalization;
using IAApi.IntelligenceLab.Observability;

namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 44: balanço de massa de um reservatório como evidência
/// independente (<see cref="DetectorEvidenceRole.IndependentEvidence"/>). Não
/// entra na média ponderada; quando confirma, o ensemble decide anomalia por
/// "OU" e a nota final fica em <c>max(média, 100)</c>. Só acrescenta alarmes.
///
/// A regra vem toda do cadastro (<see cref="DetectorInput.Regras"/>, linha
/// ativa de <c>TagsBalancosMassaIa</c>, com as séries das vazões buscadas pelo
/// <c>PredictionService</c>). A tag avaliada é o nível. Nenhum nome de tag ou
/// valor de planta fica no código.
///
/// Conta, por minuto <c>s</c> (leituras alinhadas pelo minuto):
/// <code>
/// resíduo(s) = [nível(s) − nível(s−1)] − [Coeficiente × Σ fator × (vazão(s) + vazão(s−1)) / 2 + Vies]
/// déficit(E) = média dos resíduos dos JanelaMinutos passos que terminam em E
/// </code>
/// Confirma quando <c>déficit &lt; −ToleranciaDeficit</c> nas
/// <c>PersistenciaMinutos</c> janelas seguidas que terminam no minuto da
/// leitura (E = T, T−1, …). Só a queda alarma (unilateral): sobra de nível
/// nunca confirma.
///
/// Não aplicável (na janela que termina no minuto da leitura): minuto faltando
/// em qualquer tag; passo com |resíduo| acima de <c>SaltoMaximoPorMinuto</c>
/// (descontinuidade de medição, não vazamento); nível fora de
/// <c>NivelMinimoAplicavel</c>–<c>NivelMaximoAplicavel</c>. Nas janelas
/// anteriores, o mesmo só impede a confirmação.
///
/// Causalidade: só pontos do nível anteriores à leitura (mais a leitura
/// atual) e pontos de vazão até a hora da leitura.
///
/// Só é registrado com <c>AnomalyDetection:BalancoMassa:Habilitado = true</c>;
/// cliente fora de <c>ClientesHabilitados</c> ⇒ não aplicável.
/// </summary>
public sealed class BalancoMassaDetector : IDetectorDeRegraCadastrada
{
    public const string NomeDetector = "Balanço de massa";

    private static readonly TimeSpan Minuto = TimeSpan.FromMinutes(1);

    private readonly BalancoMassaOptions _options;

    public BalancoMassaDetector(BalancoMassaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public string Nome => NomeDetector;

    // Evidência independente: fica fora da média, o peso não é usado.
    public double Peso => 0;

    public bool TemCadastroPara(DetectorInput input) =>
        input?.Regras?.BalancoMassa is not null;

    /// <summary>Instante truncado no minuto (alinhamento das tags).</summary>
    public static DateTime MinutoDe(DateTime instante) =>
        new(instante.Ticks - instante.Ticks % TimeSpan.TicksPerMinute, instante.Kind);

    public DetectorResult Detectar(DetectorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!_options.EstaHabilitadoPara(input.ClienteId))
        {
            return NaoAplicavel(
                "Detector de balanço de massa não habilitado para este cliente.",
                DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector);
        }

        var regra = input.Regras?.BalancoMassa;
        if (regra is null)
        {
            return NaoAplicavel(
                "Tag sem balanço de massa cadastrado.",
                DetectorDiagnosticReasonCodes.NoRegisteredRule);
        }

        var valor = input.ValorAtual;
        if (!double.IsFinite(valor))
        {
            return NaoAplicavel(
                "Leitura atual não numérica; balanço não avaliado.",
                DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        if (regra.Vazoes is null)
        {
            return NaoAplicavel(
                "Vazões do balanço não lidas" +
                (regra.FalhaVazoes is null ? "." : $" ({regra.FalhaVazoes}).") +
                " Balanço não avaliado.",
                DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        var janela = regra.JanelaMinutos ?? _options.JanelaMinutosPadrao;
        var persistencia = regra.PersistenciaMinutos ?? _options.PersistenciaMinutosPadrao;
        var agora = input.DataHoraAtual;
        var t = MinutoDe(agora);

        // Nível por minuto: histórico anterior à leitura e a leitura atual.
        var nivel = new Dictionary<DateTime, double>();
        foreach (var ponto in input.Historico)
        {
            if (ponto.DataHora < agora && double.IsFinite(ponto.Valor))
                nivel[MinutoDe(ponto.DataHora)] = ponto.Valor;
        }

        nivel[t] = valor;

        // Vazões por minuto, até a hora da leitura.
        var vazoes = new List<(string Tag, double Fator, Dictionary<DateTime, double> Serie)>();
        foreach (var fluxo in regra.Fluxos.Fluxos)
        {
            var serie = new Dictionary<DateTime, double>();
            if (regra.Vazoes.TryGetValue(fluxo.Tag, out var pontos))
            {
                foreach (var ponto in pontos)
                {
                    if (ponto.DataHora <= agora && double.IsFinite(ponto.Valor))
                        serie[MinutoDe(ponto.DataHora)] = ponto.Valor;
                }
            }

            vazoes.Add((fluxo.Tag, fluxo.Fator, serie));
        }

        var atual = AvaliarJanela(t, janela, regra, nivel, vazoes);
        switch (atual.Situacao)
        {
            case SituacaoJanela.Faltando:
                var semInicio = !nivel.Keys.Any(m => m <= t - janela * Minuto);
                return NaoAplicavel(
                    semInicio
                        ? $"Histórico do nível com menos de {janela} min; balanço não avaliado."
                        : $"Sem leitura de {atual.Faltando} em {atual.MinutoFaltando:yyyy-MM-dd HH:mm}; " +
                          $"balanço dos últimos {janela} min não avaliado.",
                    semInicio
                        ? DetectorDiagnosticReasonCodes.InsufficientHistory
                        : DetectorDiagnosticReasonCodes.NoContiguousHistory);
            case SituacaoJanela.Salto:
                return NaoAplicavel(
                    $"Passo de {Numero(Math.Round(atual.MaiorSalto, 2))} unidades de nível num minuto, acima do " +
                    $"salto máximo cadastrado ({Numero(regra.SaltoMaximoPorMinuto!.Value)}): descontinuidade de " +
                    $"medição nos últimos {janela} min; balanço não avaliado.",
                    DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
            case SituacaoJanela.ForaDaFaixa:
                return NaoAplicavel(
                    $"Nível fora da faixa em que o balanço é avaliado ({FaixaTexto(regra)}) nos últimos {janela} min.",
                    DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        var tolerancia = regra.ToleranciaDeficit;
        var seguidas = 0;
        for (var k = 0; k < persistencia; k++)
        {
            var avaliacao = k == 0 ? atual : AvaliarJanela(t - k * Minuto, janela, regra, nivel, vazoes);
            if (avaliacao.Situacao != SituacaoJanela.Ok || !(avaliacao.Deficit < -tolerancia))
                break;
            seguidas++;
        }

        var confirmado = seguidas >= persistencia;
        var deficit = atual.Deficit;
        var deficitVazao = -deficit / regra.Coeficiente;
        var nome = string.IsNullOrWhiteSpace(regra.Equipamento)
            ? $"do nível {input.TagName}"
            : $"de {regra.Equipamento}";

        var metricas = new Dictionary<string, double>
        {
            ["valorLido"] = valor,
            ["residuoMedioPorMinuto"] = deficit,
            ["deficitEmUnidadesDeVazao"] = deficitVazao,
            ["toleranciaDeficit"] = tolerancia,
            ["janelaMinutos"] = janela,
            ["persistenciaMinutos"] = persistencia,
            ["janelasSeguidasComDeficit"] = seguidas,
            ["coeficiente"] = regra.Coeficiente,
            ["vies"] = regra.Vies,
            ["vazaoLiquidaMedia"] = atual.VazaoLiquidaMedia,
            ["variacaoNivelPorMinuto"] = atual.VariacaoNivelMedia,
            ["maiorResiduoPasso"] = atual.MaiorSalto,
            ["vazoes"] = vazoes.Count,
            ["deficitConfirmado"] = confirmado ? 1 : 0
        };
        if (regra.SaltoMaximoPorMinuto is { } saltoMaximo)
            metricas["saltoMaximoPorMinuto"] = saltoMaximo;

        return new DetectorResult
        {
            Aplicavel = true,
            EhAnomalia = confirmado,
            Score = confirmado ? 100 / 20.0 : 0,
            ScoreNormalizado = confirmado ? 100 : 0,
            Peso = Peso,
            Detector = Nome,
            EvidenceRole = DetectorEvidenceRole.IndependentEvidence,
            Explicacao = Texto(Numero),
            ExplicacaoCliente = Texto(NumeroPtBr.Formatar),
            Metricas = metricas
        };

        // BACKLOG 43 (G1): a mesma frase, com números técnicos ou em pt-BR.
        string Texto(Func<double, string> numero)
        {
            var cadastro = $"tolerância {numero(tolerancia)} por minuto, janela de {janela} min, " +
                           $"{persistencia} avaliação(ões) seguida(s)";
            if (confirmado)
            {
                return
                    $"Balanço de massa {nome} não fecha: o nível caiu {numero(Math.Round(-deficit, 2))} unidades por minuto " +
                    $"além do que as vazões explicam nos últimos {janela} min, em {persistencia} avaliação(ões) seguida(s) " +
                    $"(≈ {numero(Math.Round(deficitVazao, 1))} unidades de vazão; {cadastro}). " +
                    "Possível vazamento ou erro de medição de nível ou vazão.";
            }

            return
                $"Balanço de massa {nome}: resíduo médio de {numero(Math.Round(deficit, 2))} unidades de nível por minuto " +
                $"nos últimos {janela} min ({cadastro}; {seguidas} janela(s) seguida(s) com déficit).";
        }
    }

    private enum SituacaoJanela
    {
        Ok,
        Faltando,
        Salto,
        ForaDaFaixa
    }

    private readonly record struct AvaliacaoJanela(
        SituacaoJanela Situacao,
        double Deficit,
        double MaiorSalto,
        double VazaoLiquidaMedia,
        double VariacaoNivelMedia,
        string? Faltando,
        DateTime MinutoFaltando);

    /// <summary>Janela de <paramref name="janela"/> passos que termina no minuto <paramref name="fim"/>.</summary>
    private static AvaliacaoJanela AvaliarJanela(
        DateTime fim,
        int janela,
        RegraBalancoMassa regra,
        Dictionary<DateTime, double> nivel,
        List<(string Tag, double Fator, Dictionary<DateTime, double> Serie)> vazoes)
    {
        var inicio = fim - janela * Minuto;
        for (var m = inicio; m <= fim; m += Minuto)
        {
            if (!nivel.TryGetValue(m, out var n))
                return Faltou("o nível", m);
            foreach (var vazao in vazoes)
            {
                if (!vazao.Serie.ContainsKey(m))
                    return Faltou(vazao.Tag, m);
            }

            if ((regra.NivelMinimoAplicavel is { } minimo && n < minimo) ||
                (regra.NivelMaximoAplicavel is { } maximo && n > maximo))
                return new AvaliacaoJanela(SituacaoJanela.ForaDaFaixa, 0, 0, 0, 0, null, default);
        }

        var soma = 0.0;
        var somaVazao = 0.0;
        var somaNivel = 0.0;
        var maiorSalto = 0.0;
        for (var s = inicio + Minuto; s <= fim; s += Minuto)
        {
            var anterior = s - Minuto;
            var liquida = 0.0;
            foreach (var vazao in vazoes)
                liquida += vazao.Fator * (vazao.Serie[s] + vazao.Serie[anterior]) / 2.0;
            var variacao = nivel[s] - nivel[anterior];
            var residuo = variacao - (regra.Coeficiente * liquida + regra.Vies);
            soma += residuo;
            somaVazao += liquida;
            somaNivel += variacao;
            maiorSalto = Math.Max(maiorSalto, Math.Abs(residuo));
        }

        var situacao = regra.SaltoMaximoPorMinuto is { } salto && maiorSalto > salto
            ? SituacaoJanela.Salto
            : SituacaoJanela.Ok;
        return new AvaliacaoJanela(situacao, soma / janela, maiorSalto, somaVazao / janela, somaNivel / janela, null, default);

        static AvaliacaoJanela Faltou(string quem, DateTime minuto) =>
            new(SituacaoJanela.Faltando, 0, 0, 0, 0, quem, minuto);
    }

    private static string FaixaTexto(RegraBalancoMassa regra) =>
        $"{(regra.NivelMinimoAplicavel is { } a ? Numero(a) : "-")} a {(regra.NivelMaximoAplicavel is { } b ? Numero(b) : "-")}";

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
