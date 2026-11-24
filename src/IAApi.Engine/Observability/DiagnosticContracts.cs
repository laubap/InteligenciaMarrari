using System.Collections.ObjectModel;

namespace IAApi.IntelligenceLab.Observability;

public enum DetectorDiagnosticStatus
{
    Executed = 1,
    NotApplicable = 2,
    Disabled = 3,
    Failed = 4
}

/// <summary>
/// Códigos estáveis para fatos observados pelo Ensemble. A ausência do código
/// representa motivo desconhecido, e não uma causa inferida.
/// </summary>
public static class DetectorDiagnosticReasonCodes
{
    public const string BlockedByApplicabilityPolicy = "BlockedByApplicabilityPolicy";
    public const string InvokedAndCompleted = "InvokedAndCompleted";
    public const string ExecutionFailed = "ExecutionFailed";
    public const string DetectorReturnedNotApplicable = "DetectorReturnedNotApplicable";
    public const string InsufficientHistory = "InsufficientHistory";
    public const string EffectiveScaleUnavailable = "EffectiveScaleUnavailable";
    public const string TemporalCadenceUnavailable = "TemporalCadenceUnavailable";
    public const string InsufficientTemporalWindow = "InsufficientTemporalWindow";
    public const string EwmaDeviationUnavailable = "EwmaDeviationUnavailable";
    public const string InsufficientValidRateIntervals = "InsufficientValidRateIntervals";
    public const string InvalidRateInterval = "InvalidRateInterval";
    public const string InvalidCurrentRate = "InvalidCurrentRate";
    public const string RateScaleUnavailable = "RateScaleUnavailable";
    // Isolation Forest: resultado observado diretamente no detector.
    public const string MissingClientId = "MissingClientId";
    public const string MissingTagName = "MissingTagName";
    public const string NoTrainedModel = "NoTrainedModel";
    public const string ModelResolutionFailed = "ModelResolutionFailed";
    public const string InvalidFeatureVector = "InvalidFeatureVector";
    public const string IsolationForestProcessingFailed = "IsolationForestProcessingFailed";
    public const string ExcludedByExperimentalTemporalConfirmationPolicy =
        "ExcludedByExperimentalTemporalConfirmationPolicy";
    // BACKLOG 33: evidência independente fica fora da média ponderada
    // e entra na decisão só pelo "OU".
    public const string ExcludedIndependentEvidence =
        "ExcludedIndependentEvidence";
    // BACKLOG 33.C: motivos de não aplicação do detector de valor congelado.
    public const string ClientNotEnabledForDetector =
        "ClientNotEnabledForDetector";
    public const string SignalTypeNotSupported =
        "SignalTypeNotSupported";
    public const string NoContiguousHistory =
        "NoContiguousHistory";
    public const string FrozenValueNotApplicable =
        "FrozenValueNotApplicable";
    // BACKLOG 43: detector de regra sem a linha de cadastro da tag.
    public const string NoRegisteredRule =
        "NoRegisteredRule";
}

/// <summary>
/// Escala do limite de um detector. Unknown preserva o significado de
/// contratos legados, sem presumir que um threshold seja normalizado.
/// </summary>
public enum DetectorThresholdScale
{
    Unknown = 0,
    OriginalScore = 1,
    NormalizedScore = 2
}

public enum BaselineDiagnosticKind
{
    Global = 1,
    OperationalRegime = 2,
    BehaviorMemory = 3
}

public enum DiagnosticCompletenessStatus
{
    Complete = 1,
    Partial = 2,
    Lost = 3
}

public enum DiagnosticPublicationStatus
{
    Pending = 1,
    Published = 2,
    Dropped = 3,
    Failed = 4
}

public enum DiagnosticStage
{
    RequestReceived = 1,
    ContextLoaded = 2,
    HistoryPrepared = 3,
    DetectorsEvaluated = 4,
    RuntimeDecisionResolved = 5,
    Finalized = 6
}

public sealed record DiagnosticVersionMetadata
{
    public DiagnosticVersionMetadata(
        string apiVersion,
        string buildIdentifier,
        string commitIdentifier,
        string algorithmConfigurationVersion)
    {
        ApiVersion = DiagnosticContractGuard.Required(apiVersion, nameof(apiVersion));
        BuildIdentifier = DiagnosticContractGuard.Required(buildIdentifier, nameof(buildIdentifier));
        CommitIdentifier = DiagnosticContractGuard.Required(commitIdentifier, nameof(commitIdentifier));
        AlgorithmConfigurationVersion = DiagnosticContractGuard.Required(
            algorithmConfigurationVersion,
            nameof(algorithmConfigurationVersion));
    }

    public string ApiVersion { get; }

    public string BuildIdentifier { get; }

    public string CommitIdentifier { get; }

    public string AlgorithmConfigurationVersion { get; }
}

public sealed record DiagnosticCompleteness
{
    public DiagnosticCompleteness(
        DiagnosticCompletenessStatus status,
        IEnumerable<string>? missingSections = null,
        string? reason = null)
    {
        var normalizedMissingSections = (missingSections ?? [])
            .Where(section => !string.IsNullOrWhiteSpace(section))
            .Select(section => section.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (status == DiagnosticCompletenessStatus.Complete &&
            (normalizedMissingSections.Length > 0 || !string.IsNullOrWhiteSpace(reason)))
        {
            throw new ArgumentException(
                "Um diagnóstico completo não pode informar lacunas ou motivo de incompletude.",
                nameof(missingSections));
        }

        if (status != DiagnosticCompletenessStatus.Complete &&
            normalizedMissingSections.Length == 0 &&
            string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException(
                "Diagnósticos parciais ou perdidos precisam registrar a lacuna ou o motivo.",
                nameof(reason));
        }

        Status = status;
        MissingSections = Array.AsReadOnly(normalizedMissingSections);
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public DiagnosticCompletenessStatus Status { get; }

    public IReadOnlyList<string> MissingSections { get; }

    public string? Reason { get; }

    public static DiagnosticCompleteness Complete { get; } =
        new(DiagnosticCompletenessStatus.Complete);
}

public sealed record DetectorDiagnostic
{
    public DetectorDiagnostic(
        string name,
        DetectorDiagnosticStatus status,
        bool votedAnomaly,
        double weight,
        double? originalScore,
        double? normalizedScore,
        double? threshold,
        string? justification,
        IReadOnlyDictionary<string, double>? metrics = null,
        DetectorThresholdScale thresholdScale = DetectorThresholdScale.Unknown,
        IEnumerable<DiagnosticCalculationReference>? calculationReferences = null)
    {
        Name = DiagnosticContractGuard.Required(name, nameof(name));
        DiagnosticContractGuard.NonNegativeFinite(weight, nameof(weight));
        DiagnosticContractGuard.OptionalFinite(originalScore, nameof(originalScore));
        DiagnosticContractGuard.OptionalFinite(normalizedScore, nameof(normalizedScore));
        DiagnosticContractGuard.OptionalFinite(threshold, nameof(threshold));

        if (!Enum.IsDefined(thresholdScale))
        {
            throw new ArgumentOutOfRangeException(nameof(thresholdScale));
        }

        if (threshold is null && thresholdScale != DetectorThresholdScale.Unknown)
        {
            throw new ArgumentException(
                "A escala de um limite exige que o limite esteja presente.",
                nameof(thresholdScale));
        }

        if (thresholdScale == DetectorThresholdScale.NormalizedScore &&
            threshold is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(threshold),
                "Threshold normalizado deve estar entre 0 e 100.");
        }

        if (normalizedScore is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(normalizedScore),
                "Score normalizado deve estar entre 0 e 100.");
        }

        if (status == DetectorDiagnosticStatus.Executed &&
            (!originalScore.HasValue || !normalizedScore.HasValue))
        {
            throw new ArgumentException(
                "Um detector executado deve informar os dois scores.",
                nameof(originalScore));
        }

        if (status != DetectorDiagnosticStatus.Executed && votedAnomaly)
        {
            throw new ArgumentException(
                "Somente detectores executados podem votar anomalia.",
                nameof(votedAnomaly));
        }

        if (status == DetectorDiagnosticStatus.Failed &&
            string.IsNullOrWhiteSpace(justification))
        {
            throw new ArgumentException(
                "Um detector com falha precisa informar uma justificativa segura.",
                nameof(justification));
        }

        Name = name.Trim();
        Status = status;
        VotedAnomaly = votedAnomaly;
        Weight = weight;
        OriginalScore = originalScore;
        NormalizedScore = normalizedScore;
        Threshold = threshold;
        ThresholdScale = thresholdScale;
        Justification = string.IsNullOrWhiteSpace(justification)
            ? null
            : justification.Trim();
        Metrics = DiagnosticContractGuard.ReadOnlyMetrics(metrics);

        // As referências explicam métricas já capturadas pelos detectores.
        // Nenhum cálculo é repetido e nenhum valor é duplicado no contrato.
        var references = (calculationReferences ?? []).ToArray();
        if (status != DetectorDiagnosticStatus.Executed && references.Length > 0)
        {
            throw new ArgumentException(
                "Somente detectores executados podem associar evidências de cálculo.",
                nameof(calculationReferences));
        }

        var referencedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var reference in references)
        {
            if (reference is null ||
                !Metrics.ContainsKey(reference.MetricKey) ||
                !referencedKeys.Add(reference.MetricKey))
            {
                throw new ArgumentException(
                    "Cada evidência deve referenciar uma métrica existente e única.",
                    nameof(calculationReferences));
            }
        }

        CalculationReferences = Array.AsReadOnly(references);
    }

    public string Name { get; }
    public DetectorDiagnosticStatus Status { get; }
    public bool VotedAnomaly { get; }
    public double Weight { get; }
    public double? OriginalScore { get; }
    public double? NormalizedScore { get; }
    public double? Threshold { get; }
    public DetectorThresholdScale ThresholdScale { get; }
    public string? Justification { get; }
    public IReadOnlyDictionary<string, double> Metrics { get; }
    public IReadOnlyList<DiagnosticCalculationReference> CalculationReferences { get; }
}

/// <summary>
/// Linha de rastreabilidade da média ponderada. Os valores refletem a mesma
/// agregação já executada pelo Ensemble e não estabelecem causalidade.
/// Null representa informação indisponível, não zero inferido.
/// </summary>
public sealed record DetectorAggregationDiagnostic
{
    public DetectorAggregationDiagnostic(
        string detector,
        string? family,
        bool registered,
        bool? executed,
        bool applicable,
        bool votedAnomaly,
        double? normalizedScore,
        double? configuredWeight,
        double? effectiveWeight,
        bool? participatedInAggregation,
        double? weightedNumeratorContribution,
        bool? executionCompleted = null,
        string? executionReasonCode = null,
        string? nonApplicabilityReasonCode = null,
        string? aggregationExclusionReasonCode = null)
    {
        Detector = DiagnosticContractGuard.Required(detector, nameof(detector));
        DiagnosticContractGuard.OptionalFinite(normalizedScore, nameof(normalizedScore));
        DiagnosticContractGuard.OptionalFinite(configuredWeight, nameof(configuredWeight));
        DiagnosticContractGuard.OptionalFinite(effectiveWeight, nameof(effectiveWeight));
        DiagnosticContractGuard.OptionalFinite(weightedNumeratorContribution,
            nameof(weightedNumeratorContribution));
        if (normalizedScore is < 0 or > 100 || configuredWeight < 0 ||
            effectiveWeight < 0 || weightedNumeratorContribution < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(normalizedScore));
        }

        if (executed != true && votedAnomaly)
        {
            throw new ArgumentException("Somente detector executado pode votar anomalia.",
                nameof(votedAnomaly));
        }

        if (participatedInAggregation == true &&
            (executed != true || !applicable || !normalizedScore.HasValue ||
             !effectiveWeight.HasValue || !weightedNumeratorContribution.HasValue))
        {
            throw new ArgumentException(
                "Participação efetiva exige execução, aplicabilidade e contribuição observada.",
                nameof(participatedInAggregation));
        }

        if (normalizedScore.HasValue && effectiveWeight.HasValue &&
            weightedNumeratorContribution.HasValue &&
            Math.Abs(weightedNumeratorContribution.Value -
                     normalizedScore.Value * effectiveWeight.Value) > 0.0000001)
        {
            throw new ArgumentException(
                "A contribuição não corresponde ao score normalizado e peso efetivo observados.",
                nameof(weightedNumeratorContribution));
        }

        Family = string.IsNullOrWhiteSpace(family) ? null : family.Trim();
        Registered = registered;
        Executed = executed;
        Applicable = applicable;
        VotedAnomaly = votedAnomaly;
        NormalizedScore = normalizedScore;
        ConfiguredWeight = configuredWeight;
        EffectiveWeight = effectiveWeight;
        ParticipatedInAggregation = participatedInAggregation;
        WeightedNumeratorContribution = weightedNumeratorContribution;
        ExecutionCompleted = executionCompleted;
        ExecutionReasonCode = NormalizeOptionalCode(executionReasonCode);
        NonApplicabilityReasonCode = NormalizeOptionalCode(nonApplicabilityReasonCode);
        AggregationExclusionReasonCode = NormalizeOptionalCode(aggregationExclusionReasonCode);
    }

    public string Detector { get; }
    public string? Family { get; }
    public bool Registered { get; }
    /// <summary>True significa que a chamada ao detector foi realmente tentada.</summary>
    public bool? Executed { get; }
    public bool Applicable { get; }
    public bool VotedAnomaly { get; }
    public double? NormalizedScore { get; }
    public double? ConfiguredWeight { get; }
    public double? EffectiveWeight { get; }
    public bool? ParticipatedInAggregation { get; }
    public double? WeightedNumeratorContribution { get; }
    public bool? ExecutionCompleted { get; }
    public string? ExecutionReasonCode { get; }
    public string? NonApplicabilityReasonCode { get; }
    public string? AggregationExclusionReasonCode { get; }

    private static string? NormalizeOptionalCode(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record EnsembleDiagnostic
{
    public EnsembleDiagnostic(
        bool applicable,
        bool legacyAnomaly,
        double originalScore,
        double normalizedScore,
        double threshold,
        int registeredDetectorCount,
        int applicableDetectorCount,
        int alertCount,
        double applicableWeightSum,
        IEnumerable<DetectorAggregationDiagnostic>? contributions = null,
        string? aggregationPolicy = null)
    {
        DiagnosticContractGuard.Range(originalScore, 0, 5, nameof(originalScore));
        DiagnosticContractGuard.Range(normalizedScore, 0, 100, nameof(normalizedScore));
        DiagnosticContractGuard.Range(threshold, 0, 100, nameof(threshold));
        DiagnosticContractGuard.NonNegative(registeredDetectorCount, nameof(registeredDetectorCount));
        DiagnosticContractGuard.NonNegative(applicableDetectorCount, nameof(applicableDetectorCount));
        DiagnosticContractGuard.NonNegative(alertCount, nameof(alertCount));
        DiagnosticContractGuard.NonNegativeFinite(applicableWeightSum, nameof(applicableWeightSum));

        if (applicableDetectorCount > registeredDetectorCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(applicableDetectorCount),
                "ApplicableDetectorCount não pode exceder RegisteredDetectorCount.");
        }

        if (alertCount > applicableDetectorCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(alertCount),
                "AlertCount não pode exceder ApplicableDetectorCount.");
        }

        Applicable = applicable;
        LegacyAnomaly = legacyAnomaly;
        OriginalScore = originalScore;
        NormalizedScore = normalizedScore;
        Threshold = threshold;
        RegisteredDetectorCount = registeredDetectorCount;
        ApplicableDetectorCount = applicableDetectorCount;
        AlertCount = alertCount;
        ApplicableWeightSum = applicableWeightSum;
        Contributions = contributions is null
            ? null
            : Array.AsReadOnly(contributions.ToArray());
        AggregationPolicy = string.IsNullOrWhiteSpace(aggregationPolicy)
            ? null
            : aggregationPolicy.Trim();
    }

    public bool Applicable { get; }
    public bool LegacyAnomaly { get; }
    public double OriginalScore { get; }
    public double NormalizedScore { get; }
    public double Threshold { get; }
    public int RegisteredDetectorCount { get; }
    public int ApplicableDetectorCount { get; }
    public int AlertCount { get; }
    public double ApplicableWeightSum { get; }

    /// <summary>
    /// Nome explícito M3.1 para a soma usada no denominador da agregação.
    /// Mantém ApplicableWeightSum para leitores M1 existentes.
    /// </summary>
    public double EffectiveWeightSum => ApplicableWeightSum;
    public IReadOnlyList<DetectorAggregationDiagnostic>? Contributions { get; }
    public string? AggregationPolicy { get; }
}

public sealed record BaselineDiagnostic
{
    public BaselineDiagnostic(
        BaselineDiagnosticKind kind,
        bool applied,
        string reason,
        double mean,
        double standardDeviation,
        double deadband,
        double deadbandConfidence,
        int sampleCount,
        double? regimeValue,
        string? behaviorCode,
        int? behaviorSnapshotVersion,
        string? regimeKey = null)
    {
        Reason = DiagnosticContractGuard.Required(reason, nameof(reason));
        DiagnosticContractGuard.Finite(mean, nameof(mean));
        DiagnosticContractGuard.NonNegativeFinite(standardDeviation, nameof(standardDeviation));
        DiagnosticContractGuard.NonNegativeFinite(deadband, nameof(deadband));
        DiagnosticContractGuard.NonNegativeFinite(deadbandConfidence, nameof(deadbandConfidence));
        DiagnosticContractGuard.NonNegative(sampleCount, nameof(sampleCount));
        DiagnosticContractGuard.OptionalFinite(regimeValue, nameof(regimeValue));

        if (behaviorSnapshotVersion is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(behaviorSnapshotVersion));
        }

        Kind = kind;
        Applied = applied;
        Mean = mean;
        StandardDeviation = standardDeviation;
        Deadband = deadband;
        DeadbandConfidence = deadbandConfidence;
        SampleCount = sampleCount;
        RegimeValue = regimeValue;
        BehaviorCode = string.IsNullOrWhiteSpace(behaviorCode) ? null : behaviorCode.Trim();
        BehaviorSnapshotVersion = behaviorSnapshotVersion;
        RegimeKey = string.IsNullOrWhiteSpace(regimeKey) ? null : regimeKey.Trim();
    }

    public BaselineDiagnosticKind Kind { get; }
    public bool Applied { get; }
    public string Reason { get; }
    public double Mean { get; }
    public double StandardDeviation { get; }
    public double Deadband { get; }
    public double DeadbandConfidence { get; }
    public int SampleCount { get; }
    public double? RegimeValue { get; }
    public string? BehaviorCode { get; }
    public int? BehaviorSnapshotVersion { get; }

    /// <summary>
    /// RC-9 (PLANO_REGIME_COMBINADO.md §6.3): chave do regime combinado
    /// (ex.: <c>TAG42=2|TAG43=0|TAG46=380</c>), só quando o baseline de regime
    /// foi aplicado com componentes (chave <c>AnomalyDetection:RegimeCombinado</c>
    /// ligada). Só instrumentação; não entra em nenhuma decisão.
    /// Nula = omitida do JSON em qualquer serializador (exportador JSONL com
    /// <c>JsonIgnoreCondition.Never</c> e endpoint de diagnóstico), para o
    /// JSON ficar igual ao anterior com a chave desligada.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RegimeKey { get; }
}

public sealed record HistoryQualityDiagnostic
{
    public HistoryQualityDiagnostic(
        int originalPointCount,
        int validPointCount,
        int invalidValueCount,
        int invalidTimestampCount,
        int duplicateTimestampCount,
        int outOfOrderTransitionCount,
        double medianIntervalMinutes,
        double largestGapMinutes,
        double criticalGapThresholdMinutes,
        bool hasCriticalGap)
    {
        DiagnosticContractGuard.NonNegative(originalPointCount, nameof(originalPointCount));
        DiagnosticContractGuard.NonNegative(validPointCount, nameof(validPointCount));
        DiagnosticContractGuard.NonNegative(invalidValueCount, nameof(invalidValueCount));
        DiagnosticContractGuard.NonNegative(invalidTimestampCount, nameof(invalidTimestampCount));
        DiagnosticContractGuard.NonNegative(duplicateTimestampCount, nameof(duplicateTimestampCount));
        DiagnosticContractGuard.NonNegative(outOfOrderTransitionCount, nameof(outOfOrderTransitionCount));
        DiagnosticContractGuard.NonNegativeFinite(medianIntervalMinutes, nameof(medianIntervalMinutes));
        DiagnosticContractGuard.NonNegativeFinite(largestGapMinutes, nameof(largestGapMinutes));
        DiagnosticContractGuard.NonNegativeFinite(criticalGapThresholdMinutes, nameof(criticalGapThresholdMinutes));

        if (validPointCount > originalPointCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(validPointCount));
        }

        OriginalPointCount = originalPointCount;
        ValidPointCount = validPointCount;
        InvalidValueCount = invalidValueCount;
        InvalidTimestampCount = invalidTimestampCount;
        DuplicateTimestampCount = duplicateTimestampCount;
        OutOfOrderTransitionCount = outOfOrderTransitionCount;
        MedianIntervalMinutes = medianIntervalMinutes;
        LargestGapMinutes = largestGapMinutes;
        CriticalGapThresholdMinutes = criticalGapThresholdMinutes;
        HasCriticalGap = hasCriticalGap;
    }

    public int OriginalPointCount { get; }
    public int ValidPointCount { get; }
    public int InvalidValueCount { get; }
    public int InvalidTimestampCount { get; }
    public int DuplicateTimestampCount { get; }
    public int OutOfOrderTransitionCount { get; }
    public double MedianIntervalMinutes { get; }
    public double LargestGapMinutes { get; }
    public double CriticalGapThresholdMinutes { get; }
    public bool HasCriticalGap { get; }
}

public sealed record TemporalConfirmationDiagnostic
{
    public TemporalConfirmationDiagnostic(
        string status,
        int consecutivePoints,
        double durationMinutes,
        double requiredDurationMinutes,
        int requiredPoints,
        bool interruptedByGap)
    {
        Status = DiagnosticContractGuard.Required(status, nameof(status));
        DiagnosticContractGuard.NonNegative(consecutivePoints, nameof(consecutivePoints));
        DiagnosticContractGuard.NonNegativeFinite(durationMinutes, nameof(durationMinutes));
        DiagnosticContractGuard.NonNegativeFinite(requiredDurationMinutes, nameof(requiredDurationMinutes));
        DiagnosticContractGuard.NonNegative(requiredPoints, nameof(requiredPoints));

        ConsecutivePoints = consecutivePoints;
        DurationMinutes = durationMinutes;
        RequiredDurationMinutes = requiredDurationMinutes;
        RequiredPoints = requiredPoints;
        InterruptedByGap = interruptedByGap;
    }

    public string Status { get; }
    public int ConsecutivePoints { get; }
    public double DurationMinutes { get; }
    public double RequiredDurationMinutes { get; }
    public int RequiredPoints { get; }
    public bool InterruptedByGap { get; }
}

public sealed record RuntimeDecisionDiagnostic
{
    public RuntimeDecisionDiagnostic(
        bool legacyAnomaly,
        bool finalAnomaly,
        bool emitNewEvidence,
        bool usedLegacyFallback,
        string source,
        IEnumerable<string>? reasons,
        TemporalConfirmationDiagnostic? temporalConfirmation)
    {
        LegacyAnomaly = legacyAnomaly;
        FinalAnomaly = finalAnomaly;
        EmitNewEvidence = emitNewEvidence;
        UsedLegacyFallback = usedLegacyFallback;
        Source = DiagnosticContractGuard.Required(source, nameof(source));
        Reasons = DiagnosticContractGuard.ReadOnlyStrings(reasons, nameof(reasons));
        TemporalConfirmation = temporalConfirmation;
    }

    public bool LegacyAnomaly { get; }
    public bool FinalAnomaly { get; }
    public bool EmitNewEvidence { get; }
    public bool UsedLegacyFallback { get; }
    public string Source { get; }
    public IReadOnlyList<string> Reasons { get; }
    public TemporalConfirmationDiagnostic? TemporalConfirmation { get; }
}

public sealed record RegimeDiagnostic(
    string? State,
    string? ActiveRegimeId,
    string? CandidateRegimeId,
    bool CandidateBaselineReady,
    bool OperationalBaselineChanged,
    bool Promotion);

public sealed record BehaviorMemoryDiagnostic(
    bool Recognized,
    bool BaselineApplied,
    string? BehaviorCode,
    string? Classification,
    int? SnapshotVersion,
    double? CompatibilityConfidence,
    string? Reason);

public sealed record MultivariateDiagnostic
{
    public MultivariateDiagnostic(
        string groupName,
        bool applicable,
        bool anomaly,
        double? normalizedScore,
        double? threshold,
        double? mahalanobisSquared,
        long minuteIndex,
        int ageMinutes,
        IEnumerable<string>? tags,
        string? reason)
    {
        GroupName = DiagnosticContractGuard.Required(groupName, nameof(groupName));
        DiagnosticContractGuard.OptionalFinite(normalizedScore, nameof(normalizedScore));
        DiagnosticContractGuard.OptionalFinite(threshold, nameof(threshold));
        DiagnosticContractGuard.OptionalFinite(mahalanobisSquared, nameof(mahalanobisSquared));
        if (normalizedScore is < 0 or > 100 || threshold is < 0 or > 100 || mahalanobisSquared < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(normalizedScore));
        }

        if (!applicable && anomaly)
        {
            throw new ArgumentException(
                "Uma análise multivariada não aplicável não pode votar anomalia.",
                nameof(anomaly));
        }

        DiagnosticContractGuard.NonNegative(ageMinutes, nameof(ageMinutes));
        Applicable = applicable;
        Anomaly = anomaly;
        NormalizedScore = normalizedScore;
        Threshold = threshold;
        MahalanobisSquared = mahalanobisSquared;
        MinuteIndex = minuteIndex;
        AgeMinutes = ageMinutes;
        Tags = DiagnosticContractGuard.ReadOnlyStrings(tags, nameof(tags));
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public string GroupName { get; }
    public bool Applicable { get; }
    public bool Anomaly { get; }
    public double? NormalizedScore { get; }
    public double? Threshold { get; }
    public double? MahalanobisSquared { get; }
    public long MinuteIndex { get; }
    public int AgeMinutes { get; }
    public IReadOnlyList<string> Tags { get; }
    public string? Reason { get; }
}

public sealed record DiagnosticTiming
{
    public DiagnosticTiming(
        TimeSpan total,
        IReadOnlyDictionary<string, TimeSpan>? stages = null)
    {
        if (total < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(total));
        }

        var copiedStages = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase);
        foreach (var stage in stages ?? new Dictionary<string, TimeSpan>())
        {
            if (string.IsNullOrWhiteSpace(stage.Key) || stage.Value < TimeSpan.Zero)
            {
                throw new ArgumentException("Estágios de tempo devem possuir nome e duração não negativa.");
            }

            copiedStages.Add(stage.Key.Trim(), stage.Value);
        }

        Total = total;
        Stages = new ReadOnlyDictionary<string, TimeSpan>(copiedStages);
    }

    public TimeSpan Total { get; }
    public IReadOnlyDictionary<string, TimeSpan> Stages { get; }
}

public sealed record DiagnosticFailure
{
    public DiagnosticFailure(
        string stage,
        string code,
        string safeMessage,
        bool affectedOperationalResponse)
    {
        Stage = DiagnosticContractGuard.Required(stage, nameof(stage));
        Code = DiagnosticContractGuard.Required(code, nameof(code));
        SafeMessage = DiagnosticContractGuard.Required(safeMessage, nameof(safeMessage));
        AffectedOperationalResponse = affectedOperationalResponse;
    }

    public string Stage { get; }
    public string Code { get; }
    public string SafeMessage { get; }
    public bool AffectedOperationalResponse { get; }
}

public sealed record IntelligenceLabReadingDiagnostic
{
    // Compatibilidade com consumidores que ja conhecem o instante UTC.
    public IntelligenceLabReadingDiagnostic(
        DiagnosticContext context,
        DiagnosticVersionMetadata version,
        string clienteId,
        string tagName,
        DateTimeOffset readingTimestampUtc,
        double readingValue,
        DiagnosticCompleteness completeness,
        DiagnosticTiming timing,
        BaselineDiagnostic? baseline = null,
        HistoryQualityDiagnostic? historyQuality = null,
        IEnumerable<DetectorDiagnostic>? detectors = null,
        EnsembleDiagnostic? ensemble = null,
        RuntimeDecisionDiagnostic? runtimeDecision = null,
        RegimeDiagnostic? regime = null,
        BehaviorMemoryDiagnostic? behaviorMemory = null,
        IEnumerable<MultivariateDiagnostic>? multivariate = null,
        DiagnosticFailure? failure = null,
        DateTimeOffset? completedAtUtc = null)
        : this(context, version, clienteId, tagName,
            readingTimestampUtc.UtcDateTime, readingValue, completeness, timing,
            baseline, historyQuality, detectors, ensemble, runtimeDecision, regime,
            behaviorMemory, multivariate, failure, completedAtUtc)
    {
    }

    // A origem industrial pode informar apenas a data civil, sem fuso.
    // Nao atribuir UTC a DateTimeKind.Unspecified.
    public IntelligenceLabReadingDiagnostic(
        DiagnosticContext context,
        DiagnosticVersionMetadata version,
        string clienteId,
        string tagName,
        DateTime readingTimestamp,
        double readingValue,
        DiagnosticCompleteness completeness,
        DiagnosticTiming timing,
        BaselineDiagnostic? baseline = null,
        HistoryQualityDiagnostic? historyQuality = null,
        IEnumerable<DetectorDiagnostic>? detectors = null,
        EnsembleDiagnostic? ensemble = null,
        RuntimeDecisionDiagnostic? runtimeDecision = null,
        RegimeDiagnostic? regime = null,
        BehaviorMemoryDiagnostic? behaviorMemory = null,
        IEnumerable<MultivariateDiagnostic>? multivariate = null,
        DiagnosticFailure? failure = null,
        DateTimeOffset? completedAtUtc = null)
    {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        Version = version ?? throw new ArgumentNullException(nameof(version));
        ClienteId = DiagnosticContractGuard.Required(clienteId, nameof(clienteId));
        TagName = DiagnosticContractGuard.Required(tagName, nameof(tagName));
        DiagnosticContractGuard.Finite(readingValue, nameof(readingValue));

        Completeness = completeness ?? throw new ArgumentNullException(nameof(completeness));
        Timing = timing ?? throw new ArgumentNullException(nameof(timing));

        var recordedDetectors = (detectors ?? []).ToArray();

        if (recordedDetectors.Any(detector => detector is null))
        {
            throw new ArgumentException(
                "A coleção de detectores não pode conter elementos nulos.",
                nameof(detectors));
        }

        if (completeness.Status == DiagnosticCompletenessStatus.Complete)
        {
            if (baseline is null || historyQuality is null || ensemble is null || runtimeDecision is null)
            {
                throw new ArgumentException(
                    "Diagnósticos completos exigem baseline, qualidade de histórico, ensemble e decisão runtime.",
                    nameof(completeness));
            }

            if (recordedDetectors.Length != ensemble.RegisteredDetectorCount ||
                recordedDetectors.Count(detector => detector.Status == DetectorDiagnosticStatus.Executed) !=
                    ensemble.ApplicableDetectorCount ||
                recordedDetectors.Count(detector => detector.VotedAnomaly) != ensemble.AlertCount)
            {
                throw new ArgumentException(
                    "Diagnóstico completo não corresponde ao inventário, aos detectores aplicáveis ou aos votos do Ensemble.",
                    nameof(detectors));
            }
        }

        ReadingTimestampOriginal = readingTimestamp;
        ReadingTimestampUtc = readingTimestamp.Kind == DateTimeKind.Unspecified
            ? null
            : new DateTimeOffset(readingTimestamp).ToUniversalTime();
        ReadingValue = readingValue;
        Baseline = baseline;
        HistoryQuality = historyQuality;
        Detectors = Array.AsReadOnly(recordedDetectors);
        Ensemble = ensemble;
        RuntimeDecision = runtimeDecision;
        Regime = regime;
        BehaviorMemory = behaviorMemory;
        Multivariate = Array.AsReadOnly((multivariate ?? []).ToArray());
        Failure = failure;
        CompletedAtUtc = completedAtUtc?.ToUniversalTime();
    }

    public DiagnosticContext Context { get; }
    public DiagnosticVersionMetadata Version { get; }
    public string ClienteId { get; }
    public string TagName { get; }
    /// <summary>Data/hora original recebida para diagnostico, com Kind preservado.</summary>
    public DateTime ReadingTimestampOriginal { get; }
    public string ReadingTimestampKind => ReadingTimestampOriginal.Kind.ToString();
    /// <summary>Null quando a origem nao permite estabelecer UTC com seguranca.</summary>
    public DateTimeOffset? ReadingTimestampUtc { get; }
    public double ReadingValue { get; }
    public DiagnosticCompleteness Completeness { get; }
    public DiagnosticTiming Timing { get; }
    public BaselineDiagnostic? Baseline { get; }
    public HistoryQualityDiagnostic? HistoryQuality { get; }
    public IReadOnlyList<DetectorDiagnostic> Detectors { get; }
    public EnsembleDiagnostic? Ensemble { get; }
    public RuntimeDecisionDiagnostic? RuntimeDecision { get; }
    public RegimeDiagnostic? Regime { get; }
    public BehaviorMemoryDiagnostic? BehaviorMemory { get; }
    public IReadOnlyList<MultivariateDiagnostic> Multivariate { get; }
    public DiagnosticFailure? Failure { get; }
    public DateTimeOffset? CompletedAtUtc { get; }
}

public sealed record DiagnosticStageObservation
{
    public DiagnosticStageObservation(
        DiagnosticStage stage,
        DateTimeOffset observedAtUtc,
        TimeSpan elapsed,
        IReadOnlyDictionary<string, string>? attributes = null)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        }

        Stage = stage;
        ObservedAtUtc = observedAtUtc.ToUniversalTime();
        Elapsed = elapsed;
        Attributes = DiagnosticContractGuard.ReadOnlyAttributes(attributes);
    }

    public DiagnosticStage Stage { get; }
    public DateTimeOffset ObservedAtUtc { get; }
    public TimeSpan Elapsed { get; }
    public IReadOnlyDictionary<string, string> Attributes { get; }
}

public sealed record DiagnosticPublicationResult
{
    public DiagnosticPublicationResult(
        Guid diagnosticId,
        DiagnosticPublicationStatus status,
        string? reason = null)
    {
        if (diagnosticId == Guid.Empty)
        {
            throw new ArgumentException("DiagnosticId deve ser diferente de vazio.", nameof(diagnosticId));
        }

        if (status is DiagnosticPublicationStatus.Dropped or DiagnosticPublicationStatus.Failed &&
            string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException(
                "Publicações descartadas ou com falha precisam registrar o motivo.",
                nameof(reason));
        }

        DiagnosticId = diagnosticId;
        Status = status;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public Guid DiagnosticId { get; }
    public DiagnosticPublicationStatus Status { get; }
    public string? Reason { get; }
}

internal static class DiagnosticContractGuard
{
    public static string Required(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("O valor é obrigatório.", paramName);
        }

        return value.Trim();
    }

    public static void Finite(double value, string paramName)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(paramName, "O valor deve ser finito.");
        }
    }

    public static void OptionalFinite(double? value, string paramName)
    {
        if (value.HasValue)
        {
            Finite(value.Value, paramName);
        }
    }

    public static void NonNegativeFinite(double value, string paramName)
    {
        Finite(value, paramName);
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(paramName);
        }
    }

    public static void Range(double value, double min, double max, string paramName)
    {
        Finite(value, paramName);
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(paramName);
        }
    }

    public static void NonNegative(int value, string paramName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(paramName);
        }
    }

    public static IReadOnlyDictionary<string, double> ReadOnlyMetrics(
        IReadOnlyDictionary<string, double>? metrics)
    {
        var copied = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var metric in metrics ?? new Dictionary<string, double>())
        {
            Required(metric.Key, nameof(metrics));
            Finite(metric.Value, nameof(metrics));
            copied.Add(metric.Key.Trim(), metric.Value);
        }

        return new ReadOnlyDictionary<string, double>(copied);
    }

    public static IReadOnlyDictionary<string, string> ReadOnlyAttributes(
        IReadOnlyDictionary<string, string>? attributes)
    {
        var copied = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var attribute in attributes ?? new Dictionary<string, string>())
        {
            copied.Add(
                Required(attribute.Key, nameof(attributes)),
                Required(attribute.Value, nameof(attributes)));
        }

        return new ReadOnlyDictionary<string, string>(copied);
    }

    public static IReadOnlyList<string> ReadOnlyStrings(
        IEnumerable<string>? values,
        string paramName)
    {
        return Array.AsReadOnly((values ?? [])
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray());
    }
}
