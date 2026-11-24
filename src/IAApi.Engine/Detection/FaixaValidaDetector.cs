using System.Globalization;
using IAApi.IntelligenceLab.Observability;

namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 43 (A4): faixa válida (escala física do instrumento) como
/// evidência independente (<see cref="DetectorEvidenceRole.IndependentEvidence"/>).
/// Não entra na média ponderada; quando confirma, o ensemble decide anomalia
/// por "OU" e a nota final fica em <c>max(média, 100)</c>. Só acrescenta
/// alarmes.
///
/// A regra vem toda do cadastro (<see cref="DetectorInput.Regras"/>, linha
/// ativa de <c>TagsFaixasValidasIa</c>): mínimo e máximo da escala, na
/// unidade da tag, se cada limite indica falha, tolerância e retenção.
/// Nenhum nome de tag ou limite fica no código.
///
/// Classificação da leitura (<c>t</c> = tolerância do cadastro):
/// <list type="bullet">
///   <item>abaixo de <c>Minimo − t</c> ou acima de <c>Maximo + t</c>: fora da
///   escala, sempre falha do instrumento ou do sinal;</item>
///   <item>até <c>t</c> do mínimo (ou do máximo): no limite; só é falha se a
///   flag daquele lado (<c>MinimoIndicaFalha</c>/<c>MaximoIndicaFalha</c>)
///   estiver ligada;</item>
///   <item>o resto: dentro da faixa.</item>
/// </list>
///
/// Retenção (<c>RetencaoMinutos</c> da linha; nula = padrão da chave,
/// <c>RetencaoMinutosPadrao</c>, 0 pela decisão 4): com N &gt; 0, a regra
/// continua confirmando por até N minutos depois da última leitura inválida
/// do histórico. Com 0, só a leitura atual conta.
///
/// Por ser regra cadastrada (<see cref="IDetectorDeRegraCadastrada"/>), a
/// política de aplicabilidade o libera numa tag discreta/contador/set-point
/// só quando a tag tem a linha de faixa válida.
///
/// Só é registrado com <c>AnomalyDetection:FaixaValida:Habilitado = true</c>;
/// cliente fora de <c>ClientesHabilitados</c> ⇒ não aplicável.
/// </summary>
public sealed class FaixaValidaDetector : IDetectorDeRegraCadastrada
{
    public const string NomeDetector = "Faixa válida";

    private readonly FaixaValidaOptions _options;

    public FaixaValidaDetector(FaixaValidaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public string Nome => NomeDetector;

    // Evidência independente: fica fora da média, o peso não é usado.
    public double Peso => 0;

    public bool TemCadastroPara(DetectorInput input) =>
        input?.Regras?.FaixaValida is not null;

    /// <summary>Posição de uma leitura em relação à escala cadastrada.</summary>
    public enum PosicaoNaFaixa
    {
        Dentro = 0,
        NoMinimo = 1,
        NoMaximo = 2,
        AbaixoDaEscala = 3,
        AcimaDaEscala = 4
    }

    /// <summary>Classifica <paramref name="valor"/> pela escala de <paramref name="regra"/>.</summary>
    public static PosicaoNaFaixa Classificar(double valor, RegraFaixaValida regra)
    {
        ArgumentNullException.ThrowIfNull(regra);

        if (valor < regra.Minimo - regra.Tolerancia)
            return PosicaoNaFaixa.AbaixoDaEscala;
        if (valor > regra.Maximo + regra.Tolerancia)
            return PosicaoNaFaixa.AcimaDaEscala;
        if (valor <= regra.Minimo + regra.Tolerancia)
            return PosicaoNaFaixa.NoMinimo;
        if (valor >= regra.Maximo - regra.Tolerancia)
            return PosicaoNaFaixa.NoMaximo;
        return PosicaoNaFaixa.Dentro;
    }

    /// <summary>True se a posição indica falha pelo cadastro.</summary>
    public static bool IndicaFalha(PosicaoNaFaixa posicao, RegraFaixaValida regra) => posicao switch
    {
        PosicaoNaFaixa.AbaixoDaEscala or PosicaoNaFaixa.AcimaDaEscala => true,
        PosicaoNaFaixa.NoMinimo => regra.MinimoIndicaFalha,
        PosicaoNaFaixa.NoMaximo => regra.MaximoIndicaFalha,
        _ => false
    };

    public DetectorResult Detectar(DetectorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!_options.EstaHabilitadoPara(input.ClienteId))
        {
            return NaoAplicavel(
                "Detector de faixa válida não habilitado para este cliente.",
                DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector);
        }

        var regra = input.Regras?.FaixaValida;
        if (regra is null)
        {
            return NaoAplicavel(
                "Tag sem faixa válida cadastrada.",
                DetectorDiagnosticReasonCodes.NoRegisteredRule);
        }

        var valor = input.ValorAtual;
        if (!double.IsFinite(valor))
        {
            return NaoAplicavel(
                "Leitura atual não numérica; faixa não avaliada.",
                DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        var retencao = regra.RetencaoMinutos ?? _options.RetencaoMinutosPadrao;
        var posicao = Classificar(valor, regra);
        var invalidaAgora = IndicaFalha(posicao, regra);

        // Retenção: a última leitura inválida do histórico nos últimos N minutos.
        HistoricoDetectorPoint? retida = null;
        if (!invalidaAgora && retencao > 0)
        {
            var desde = input.DataHoraAtual.AddMinutes(-retencao);
            for (var i = input.Historico.Count - 1; i >= 0; i--)
            {
                var ponto = input.Historico[i];
                if (ponto.DataHora > input.DataHoraAtual)
                    continue;
                if (ponto.DataHora < desde)
                    break;
                if (IndicaFalha(Classificar(ponto.Valor, regra), regra))
                {
                    retida = ponto;
                    break;
                }
            }
        }

        var confirmado = invalidaAgora || retida is not null;

        var metricas = new Dictionary<string, double>
        {
            ["valorLido"] = valor,
            ["minimoCadastrado"] = regra.Minimo,
            ["maximoCadastrado"] = regra.Maximo,
            ["toleranciaFaixa"] = regra.Tolerancia,
            ["posicaoNaFaixa"] = (int)posicao,
            ["leituraInvalida"] = invalidaAgora ? 1 : 0,
            ["retencaoMinutos"] = retencao,
            ["faixaInvalida"] = confirmado ? 1 : 0
        };
        if (retida is not null)
        {
            metricas["valorRetido"] = retida.Valor;
            metricas["minutosDesdeLeituraInvalida"] = (input.DataHoraAtual - retida.DataHora).TotalMinutes;
        }

        string explicacao;
        if (invalidaAgora)
        {
            explicacao = $"Leitura {Numero(valor)} {Descrever(posicao)} da escala cadastrada " +
                         $"({Numero(regra.Minimo)} a {Numero(regra.Maximo)}): indica falha do instrumento ou do sinal.";
        }
        else if (retida is not null)
        {
            explicacao = $"Leitura {Numero(valor)} dentro da escala cadastrada " +
                         $"({Numero(regra.Minimo)} a {Numero(regra.Maximo)}), mas a leitura de " +
                         $"{retida.DataHora:HH:mm} ({Numero(retida.Valor)}) indicou falha; " +
                         $"retenção de {retencao} min.";
        }
        else
        {
            explicacao = $"Leitura {Numero(valor)} válida pela escala cadastrada " +
                         $"({Numero(regra.Minimo)} a {Numero(regra.Maximo)}).";
        }

        return new DetectorResult
        {
            Aplicavel = true,
            EhAnomalia = confirmado,
            Score = confirmado ? 100 / 20.0 : 0,
            ScoreNormalizado = confirmado ? 100 : 0,
            Peso = Peso,
            Detector = Nome,
            EvidenceRole = DetectorEvidenceRole.IndependentEvidence,
            Explicacao = explicacao,
            Metricas = metricas
        };
    }

    private static string Descrever(PosicaoNaFaixa posicao) => posicao switch
    {
        PosicaoNaFaixa.NoMinimo => "no mínimo",
        PosicaoNaFaixa.NoMaximo => "no máximo",
        PosicaoNaFaixa.AbaixoDaEscala => "abaixo",
        PosicaoNaFaixa.AcimaDaEscala => "acima",
        _ => "dentro"
    };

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
