using System.Globalization;
using IAApi.IntelligenceLab.Observability;

namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 43 (A2): contador de vida (heartbeat do equipamento ou da
/// publicação) como evidência independente
/// (<see cref="DetectorEvidenceRole.IndependentEvidence"/>). Não entra na
/// média ponderada; quando confirma, o ensemble decide anomalia por "OU" e a
/// nota final fica em <c>max(média, 100)</c>. Só acrescenta alarmes.
///
/// A regra vem toda do cadastro (<see cref="DetectorInput.Regras"/>, linha
/// ativa de <c>TagsContadoresVidaIa</c>): avanço esperado por minuto, valor
/// máximo antes de voltar a 0, tolerância e janela. Nenhum nome de tag ou
/// valor de contador fica no código.
///
/// Conta: a referência é a última leitura do histórico com
/// <c>DataHora &lt;= agora − janela</c>. O avanço é a soma dos passos entre as
/// leituras seguintes, até a leitura atual; com <c>ValorMaximo</c>, cada passo
/// é contado módulo <c>(ValorMaximo + 1)</c> (a volta a 0 não vira recuo). O
/// avanço médio é essa soma dividida pelos minutos entre a referência e a
/// leitura atual. Confirma quando o avanço médio fica abaixo de
/// <c>AvancoEsperadoPorMinuto × (1 − tolerância/100)</c> <b>e</b> o avanço do
/// último intervalo (leitura anterior → atual, por minuto) também fica abaixo
/// desse mínimo. A segunda condição desliga o alarme no mesmo minuto em que a
/// comunicação volta, sem esperar a janela sair da falha.
///
/// Lacunas no histórico: o avanço continua medido pelo tempo decorrido (o
/// próprio contador mostra se a publicação andou). Só quando um passo cobre
/// tempo bastante para o contador ter dado uma volta inteira (com
/// <c>ValorMaximo</c>), a conta fica ambígua e a regra não se aplica. Sem
/// <c>ValorMaximo</c>, um recuo (o contador não deveria voltar) conta como
/// avanço 0.
///
/// Por ser regra cadastrada (<see cref="IDetectorDeRegraCadastrada"/>), a
/// política de aplicabilidade o libera numa tag declarada contador só quando
/// a tag tem a linha de contador de vida.
///
/// Só é registrado com <c>AnomalyDetection:ContadorVida:Habilitado = true</c>;
/// cliente fora de <c>ClientesHabilitados</c> ⇒ não aplicável.
/// </summary>
public sealed class ContadorVidaDetector : IDetectorDeRegraCadastrada
{
    public const string NomeDetector = "Contador de vida";

    private readonly ContadorVidaOptions _options;

    public ContadorVidaDetector(ContadorVidaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public string Nome => NomeDetector;

    // Evidência independente: fica fora da média, o peso não é usado.
    public double Peso => 0;

    public bool TemCadastroPara(DetectorInput input) =>
        input?.Regras?.ContadorVida is not null;

    /// <summary>
    /// Passo do contador entre duas leituras. Com <paramref name="valorMaximo"/>,
    /// módulo <c>(valorMaximo + 1)</c>; sem, um recuo vale 0.
    /// </summary>
    public static double Passo(double anterior, double atual, double? valorMaximo)
    {
        var bruto = atual - anterior;
        if (valorMaximo is { } maximo)
        {
            var modulo = maximo + 1;
            return ((bruto % modulo) + modulo) % modulo;
        }

        return bruto < 0 ? 0 : bruto;
    }

    public DetectorResult Detectar(DetectorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!_options.EstaHabilitadoPara(input.ClienteId))
        {
            return NaoAplicavel(
                "Detector de contador de vida não habilitado para este cliente.",
                DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector);
        }

        var regra = input.Regras?.ContadorVida;
        if (regra is null)
        {
            return NaoAplicavel(
                "Tag sem contador de vida cadastrado.",
                DetectorDiagnosticReasonCodes.NoRegisteredRule);
        }

        var valor = input.ValorAtual;
        if (!double.IsFinite(valor))
        {
            return NaoAplicavel(
                "Leitura atual não numérica; contador não avaliado.",
                DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        var tolerancia = regra.ToleranciaPercentual ?? _options.ToleranciaPercentualPadrao;
        var janela = regra.JanelaMinutos ?? _options.JanelaMinutosPadrao;
        var esperado = regra.AvancoEsperadoPorMinuto;
        var minimo = esperado * (100 - tolerancia) / 100.0;
        var agora = input.DataHoraAtual;

        // Leituras anteriores à atual (a atual, se vier no histórico, é a do pedido).
        var anteriores = new List<HistoricoDetectorPoint>(input.Historico.Count);
        foreach (var ponto in input.Historico)
        {
            if (ponto.DataHora < agora && double.IsFinite(ponto.Valor))
                anteriores.Add(ponto);
        }

        var limite = agora.AddMinutes(-janela);
        var referencia = -1;
        for (var i = anteriores.Count - 1; i >= 0; i--)
        {
            if (anteriores[i].DataHora <= limite)
            {
                referencia = i;
                break;
            }
        }

        if (referencia < 0)
        {
            return NaoAplicavel(
                $"Sem leitura de {janela} min atrás no histórico; avanço do contador não medido.",
                DetectorDiagnosticReasonCodes.InsufficientHistory);
        }

        var avanco = 0.0;
        var voltas = 0;
        var recuos = 0;
        var maiorPassoMinutos = 0.0;
        var ultimoPasso = 0.0;
        var ultimoMinutos = 0.0;
        var anteriorData = anteriores[referencia].DataHora;
        var anteriorValor = anteriores[referencia].Valor;
        for (var i = referencia + 1; i <= anteriores.Count; i++)
        {
            var data = i < anteriores.Count ? anteriores[i].DataHora : agora;
            var atual = i < anteriores.Count ? anteriores[i].Valor : valor;
            var minutos = (data - anteriorData).TotalMinutes;
            maiorPassoMinutos = Math.Max(maiorPassoMinutos, minutos);

            if (regra.ValorMaximo is { } maximo && minutos * esperado >= maximo + 1)
            {
                return NaoAplicavel(
                    $"Lacuna de {Numero(Math.Round(minutos, 2))} min entre leituras: o contador pode ter " +
                    $"passado de {Numero(maximo)} mais de uma vez; avanço não medido.",
                    DetectorDiagnosticReasonCodes.NoContiguousHistory);
            }

            if (atual < anteriorValor)
            {
                if (regra.ValorMaximo is null)
                    recuos++;
                else
                    voltas++;
            }

            ultimoPasso = Passo(anteriorValor, atual, regra.ValorMaximo);
            ultimoMinutos = minutos;
            avanco += ultimoPasso;
            anteriorData = data;
            anteriorValor = atual;
        }

        var minutosAvaliados = (agora - anteriores[referencia].DataHora).TotalMinutes;
        var media = avanco / minutosAvaliados;
        // Avanço do último intervalo (leitura anterior → atual). O alarme exige
        // as duas condições: a média da janela baixa E o último intervalo baixo.
        // A segunda desliga o alarme assim que a comunicação volta, sem esperar
        // a janela sair da falha.
        var ultimoIntervalo = ultimoPasso / ultimoMinutos;
        var mediaBaixa = media < minimo;
        var ultimoBaixo = ultimoIntervalo < minimo;
        var confirmado = mediaBaixa && ultimoBaixo;
        var retomado = mediaBaixa && !ultimoBaixo;
        var parado = avanco == 0;

        var metricas = new Dictionary<string, double>
        {
            ["valorLido"] = valor,
            ["avancoNaJanela"] = avanco,
            ["avancoMedioPorMinuto"] = media,
            ["avancoUltimoIntervaloPorMinuto"] = ultimoIntervalo,
            ["minutosUltimoIntervalo"] = ultimoMinutos,
            ["avancoEsperadoPorMinuto"] = esperado,
            ["avancoMinimoPorMinuto"] = minimo,
            ["toleranciaPercentual"] = tolerancia,
            ["janelaMinutos"] = janela,
            ["minutosAvaliados"] = minutosAvaliados,
            ["leiturasAvaliadas"] = anteriores.Count - referencia + 1,
            ["maiorPassoMinutos"] = maiorPassoMinutos,
            ["voltasA0"] = voltas,
            ["recuos"] = recuos,
            ["contadorParado"] = parado ? 1 : 0,
            ["mediaBaixa"] = mediaBaixa ? 1 : 0,
            ["ultimoIntervaloBaixo"] = ultimoBaixo ? 1 : 0,
            ["avancoBaixo"] = confirmado ? 1 : 0
        };
        if (regra.ValorMaximo is { } valorMaximo)
            metricas["valorMaximo"] = valorMaximo;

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
            var minutosTexto = numero(Math.Round(minutosAvaliados, 2));
            var cadastro = $"o cadastro espera {numero(esperado)} por minuto " +
                           $"(mínimo {numero(Math.Round(minimo, 4))}, tolerância {numero(tolerancia)} %)";
            var volta = voltas > 0 && regra.ValorMaximo is { } m
                ? $" Passou de {numero(m)} e voltou a 0 na janela (avanço contado módulo {numero(m + 1)})."
                : "";

            if (confirmado && parado)
            {
                return $"Contador parado em {numero(valor)} nos últimos {minutosTexto} min; {cadastro}: " +
                       "indica falha de comunicação ou do equipamento." + volta;
            }

            if (confirmado)
            {
                return $"Contador avançou {numero(Math.Round(media, 2))} por minuto nos últimos {minutosTexto} min; " +
                       $"{cadastro}: indica perda de publicações ou falha de comunicação." + volta;
            }

            if (retomado)
            {
                return $"Contador avançou {numero(Math.Round(media, 2))} por minuto nos últimos {minutosTexto} min, " +
                       $"mas o último intervalo já avançou {numero(Math.Round(ultimoIntervalo, 2))} por minuto; " +
                       $"{cadastro}: avanço retomado, sem alarme." + volta;
            }

            return $"Contador avançou {numero(Math.Round(media, 2))} por minuto nos últimos {minutosTexto} min; " +
                   $"{cadastro}." + volta;
        }
    }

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
