namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 43 (A5, opção "só evidência independente"): marca, antes da
/// execução, um detector de evidência independente (papel
/// <see cref="DetectorEvidenceRole.IndependentEvidence"/>: fora da média,
/// decisão por "OU"). Hoje o papel só aparece no resultado, depois de o
/// detector rodar; a política de aplicabilidade precisa dele antes.
///
/// Numa tag cadastrada com <see cref="RegrasTagEntrada.SomenteEvidenciaIndependente"/>,
/// só os detectores com este marcador continuam liberados; os outros (os da
/// média) ficam bloqueados.
/// </summary>
public interface IDetectorDeEvidenciaIndependente : IAnomalyDetector
{
}
