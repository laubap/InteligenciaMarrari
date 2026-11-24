namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// Decide se um detector pode participar do ensemble para o perfil
/// comportamental inferido.
///
/// Nesta A2 somente classificações de alta confiança restringem detectores.
/// Unknown/baixa confiança preservam o comportamento legado.
/// </summary>
public sealed class DetectorApplicabilityPolicy
{
    public const double MinimumRoutingConfidence = 0.85;

    /// <param name="input">
    /// Leitura avaliada. Só é usada para liberar um
    /// <see cref="IDetectorDeRegraCadastrada"/> cuja regra está cadastrada
    /// para a tag (BACKLOG 43). Nula = comportamento anterior.
    /// </param>
    public DetectorApplicabilityDecision Evaluate(
        IAnomalyDetector detector,
        TagBehaviorProfile profile,
        DetectorInput? input = null)
    {
        ArgumentNullException.ThrowIfNull(detector);
        ArgumentNullException.ThrowIfNull(profile);

        // BACKLOG 43 (A5): tag cadastrada "só evidência independente" ⇒ os
        // detectores da média ficam bloqueados; os de evidência seguem a regra
        // de sempre abaixo (ex.: o congelado continua bloqueado em tag discreta).
        if (input?.Regras?.SomenteEvidenciaIndependente == true &&
            detector is not IDetectorDeEvidenciaIndependente)
        {
            return DetectorApplicabilityDecision.Block(
                "Tag cadastrada só com detectores de evidência independente; " +
                "detector da média bloqueado.");
        }

        // BACKLOG 43: o cadastro da regra declara a natureza da tag (contador,
        // estado...). Sem a linha de cadastro, segue a regra de sempre abaixo.
        if (detector is IDetectorDeRegraCadastrada regra &&
            input is not null &&
            regra.TemCadastroPara(input))
        {
            return DetectorApplicabilityDecision.Allow(
                "Regra cadastrada para a tag; o cadastro declara a natureza do sinal.");
        }

        if (!profile.IsHighConfidence(
                MinimumRoutingConfidence))
        {
            return DetectorApplicabilityDecision.Allow(
                "Perfil desconhecido ou de baixa confiança; " +
                "compatibilidade com o ensemble legado.");
        }

        return profile.Type switch
        {
            TagBehaviorType.Continuous =>
                DetectorApplicabilityDecision.Allow(
                    "Detector permitido para sinal contínuo."),

            TagBehaviorType.Discrete =>
                DetectorApplicabilityDecision.Block(
                    "Detector contínuo bloqueado para tag discreta " +
                    "classificada com alta confiança."),

            TagBehaviorType.Counter =>
                DetectorApplicabilityDecision.Block(
                    "Detector contínuo bloqueado para contador " +
                    "classificado com alta confiança."),

            TagBehaviorType.Setpoint =>
                DetectorApplicabilityDecision.Block(
                    "Detector contínuo bloqueado para setpoint " +
                    "classificado com alta confiança."),

            _ =>
                DetectorApplicabilityDecision.Allow(
                    "Tipo comportamental desconhecido; comportamento legado.")
        };
    }
}

public sealed record DetectorApplicabilityDecision(
    bool IsAllowed,
    string Reason)
{
    public static DetectorApplicabilityDecision Allow(
        string reason)
    {
        return new DetectorApplicabilityDecision(
            true,
            reason);
    }

    public static DetectorApplicabilityDecision Block(
        string reason)
    {
        return new DetectorApplicabilityDecision(
            false,
            reason);
    }
}
