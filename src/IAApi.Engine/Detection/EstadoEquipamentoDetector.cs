using System.Globalization;
using IAApi.IntelligenceLab.Observability;

namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 43 (A3): estado do equipamento como evidência independente
/// (<see cref="DetectorEvidenceRole.IndependentEvidence"/>). Não entra na
/// média ponderada; quando confirma, o ensemble decide anomalia por "OU" e
/// a nota final fica em <c>max(média, 100)</c>. Só acrescenta alarmes.
///
/// A regra vem toda do cadastro (<see cref="DetectorInput.Regras"/>, linha
/// ativa de <c>TagsEstadosEquipamentoIa</c>): nome do equipamento, lista
/// <c>valor=rótulo</c> dos estados anômalos e tolerância. Nenhum nome de
/// tag, código de estado ou rótulo fica no código. A leitura atual é
/// comparada com a lista; se casar (dentro da tolerância), confirma. A
/// mensagem é montada só com o nome do equipamento e o rótulo cadastrados.
///
/// Por ser regra cadastrada (<see cref="IDetectorDeRegraCadastrada"/>), a
/// política de aplicabilidade o libera numa tag discreta só quando a tag tem
/// a linha de estado; sem ela, a tag continua bloqueada para tudo.
///
/// Só é registrado com <c>AnomalyDetection:EstadoEquipamento:Habilitado = true</c>;
/// cliente fora de <c>ClientesHabilitados</c> ⇒ não aplicável.
/// </summary>
public sealed class EstadoEquipamentoDetector : IDetectorDeRegraCadastrada
{
    public const string NomeDetector = "Estado do equipamento";

    private readonly EstadoEquipamentoOptions _options;

    public EstadoEquipamentoDetector(EstadoEquipamentoOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public string Nome => NomeDetector;

    // Evidência independente: fica fora da média, o peso não é usado.
    public double Peso => 0;

    public bool TemCadastroPara(DetectorInput input) =>
        input?.Regras?.EstadoEquipamento is not null;

    public DetectorResult Detectar(DetectorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!_options.EstaHabilitadoPara(input.ClienteId))
        {
            return NaoAplicavel(
                "Detector de estado do equipamento não habilitado para este cliente.",
                DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector);
        }

        var regra = input.Regras?.EstadoEquipamento;
        if (regra is null)
        {
            return NaoAplicavel(
                "Tag sem estado de equipamento cadastrado.",
                DetectorDiagnosticReasonCodes.NoRegisteredRule);
        }

        var valor = input.ValorAtual;
        if (!double.IsFinite(valor))
        {
            return NaoAplicavel(
                "Leitura atual não numérica; estado não avaliado.",
                DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable);
        }

        var estado = regra.Estados.Encontrar(valor, regra.ToleranciaEstado);
        var confirmado = estado is not null;

        var metricas = new Dictionary<string, double>
        {
            ["valorEstado"] = valor,
            ["estadoAnomalo"] = confirmado ? 1 : 0,
            ["toleranciaEstado"] = regra.ToleranciaEstado,
            ["estadosAnomalosCadastrados"] = regra.Estados.Estados.Count
        };
        if (confirmado)
            metricas["valorEstadoCadastrado"] = estado!.Valor;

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
        string Texto(Func<double, string> numero) => confirmado
            ? $"{regra.Equipamento} em {estado!.Rotulo} (estado {numero(valor)})."
            : $"{regra.Equipamento}: estado {numero(valor)} fora da lista de estados anômalos cadastrados.";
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
