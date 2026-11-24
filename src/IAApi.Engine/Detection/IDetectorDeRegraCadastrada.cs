namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 43 (G0 parte 2): detector de regra cadastrada por tag (contador de
/// vida, estado do equipamento, faixa válida).
///
/// A política de aplicabilidade bloqueia qualquer detector numa tag
/// classificada com alta confiança como discreta, contador ou set-point. Um
/// detector de regra só é liberado nessa tag quando ela tem a linha de
/// cadastro da própria regra (<see cref="TemCadastroPara"/>): quem declara a
/// natureza do sinal é o cadastro. Sem a linha, a tag continua bloqueada
/// para tudo, como antes.
/// </summary>
public interface IDetectorDeRegraCadastrada : IDetectorDeEvidenciaIndependente
{
    /// <summary>True se <paramref name="input"/> traz a linha de cadastro desta regra para a tag.</summary>
    bool TemCadastroPara(DetectorInput input);
}
