namespace IAApi.Services.AnomalyDetection;

public class DetectorResult
{
    public bool Aplicavel { get; set; } = true;

    public bool EhAnomalia { get; set; }

    // Score compatível com as regras antigas da aplicação.
    public double Score { get; set; }

    // Score comum entre 0 e 100 utilizado pelo ensemble.
    public double ScoreNormalizado { get; set; }

    public double Peso { get; set; }

    public double LimiteInferior { get; set; }

    public double LimiteSuperior { get; set; }

    public double Media { get; set; }

    public double DesvioPadrao { get; set; }

    public string Detector { get; set; } = "";

    public string Explicacao { get; set; } = "";

    /// <summary>
    /// BACKLOG 43 (G1): a mesma frase da <see cref="Explicacao"/> com os
    /// números em pt-BR, só para o campo <c>Mensagem</c>. Preenchida pelos
    /// detectores de regra; nula nos demais. Fora do JSON.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ExplicacaoCliente { get; set; }

    public Dictionary<string, double> Metricas { get; set; } = new();

    /// <summary>
    /// Causa interna estruturada para um retorno não aplicável. Permanece
    /// fora do contrato HTTP e é propagada apenas pelo diagnóstico offline.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? NonApplicabilityReasonCode { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public DetectorEvidenceRole EvidenceRole { get; set; } =
        DetectorEvidenceRole.StatisticalEvidence;

    [System.Text.Json.Serialization.JsonIgnore]
    public UnderlyingEvidenceKind UnderlyingEvidenceKind { get; set; } =
        UnderlyingEvidenceKind.Unknown;

    [System.Text.Json.Serialization.JsonIgnore]
    public TemporalConfirmationSnapshot? TemporalConfirmation { get; set; }

    /// <summary>
    /// Política efetivamente aplicada na agregação desta leitura. É evidência
    /// passiva do caminho executado; não participa da decisão nem do JSON HTTP.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? AggregationPolicy { get; set; }

    // Resultado individual de cada detector executado.
    public List<DetectorDebugItem> DetalhesDetectores { get; set; } = new();
}
