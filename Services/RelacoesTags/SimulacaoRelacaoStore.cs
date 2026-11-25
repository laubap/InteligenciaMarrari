/// <summary>
/// BACKLOG 45.3: prévias da relação entre tags guardadas por pouco tempo
/// (15 min por padrão, <c>RelacaoTags:Calibracao:SimulacaoValidadeMinutos</c>),
/// para que "aplicar" (45.4) grave exatamente o candidato da prévia, sem nova
/// busca ao Bridge. Mesma base do store do perfil
/// (<see cref="SimulacaoStore{TGuardada}"/>), com o seu próprio lock: toda
/// gravação da relação (aplicar, restaurar, ativar, desativar) passará por
/// <see cref="SimulacaoStore{TGuardada}.Sincronizar{T}"/> deste store.
///
/// <c>Singleton</c>; reiniciar a IAApi apaga tudo. A detecção não lê esta classe.
/// </summary>
public sealed class SimulacaoRelacaoStore :
    SimulacaoStore<SimulacaoRelacaoGuardada>
{
    public SimulacaoRelacaoGuardada Registrar(
        string clienteId,
        int? relacaoId,
        string carimboAtual,
        CandidatoRelacao candidato,
        DateTime agora,
        TimeSpan validade)
    {
        ArgumentNullException.ThrowIfNull(
            candidato);

        return Guardar(
            new SimulacaoRelacaoGuardada(
                Guid.NewGuid(),
                clienteId,
                relacaoId,
                carimboAtual,
                candidato,
                agora,
                agora + validade),
            agora);
    }
}

/// <summary>
/// Uma prévia guardada: o candidato (imutável), a relação de origem (nula
/// numa relação nova) e o carimbo que a prévia viu, para o <c>409</c> da 45.4.
/// </summary>
public sealed record SimulacaoRelacaoGuardada(
    Guid Id,
    string ClienteId,
    int? RelacaoId,
    string CarimboAtual,
    CandidatoRelacao Candidato,
    DateTime CriadaEm,
    DateTime ValidaAte) :
    ISimulacaoGuardada;
