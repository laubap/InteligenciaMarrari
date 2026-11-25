using System.Collections.Concurrent;

/// <summary>
/// Uma simulação guardada num <see cref="SimulacaoStore{TGuardada}"/>: o id
/// de uso único e até quando ele vale (horário local do PC).
/// </summary>
public interface ISimulacaoGuardada
{
    Guid Id { get; }

    DateTime ValidaAte { get; }
}

/// <summary>
/// Base comum dos stores de simulação (BACKLOG 45.3): guarda em memória, por
/// pouco tempo, o resultado de cada simulação, para que "gravar"/"aplicar"
/// grave <b>exatamente</b> o que foi simulado, sem nova busca ao Bridge.
///
/// Extraída do <see cref="SimulacaoPerfilStore"/> (BACKLOG 37, D2b-1) sem
/// mudar o comportamento dele: mesmo dicionário, mesma limpeza das vencidas
/// ao registrar, mesma validade inclusive, mesmo uso único e um lock de
/// gravação <b>por store</b> (o do perfil e o da relação entre tags não se
/// bloqueiam). Cada store concreto é registrado como <c>Singleton</c>.
///
/// Reiniciar a IAApi apaga tudo; o id vira desconhecido (<c>409</c>). O
/// instante <c>agora</c> vem sempre de quem chama, para os testes
/// controlarem o relógio. A detecção não lê esta classe.
/// </summary>
public abstract class SimulacaoStore<TGuardada>
    where TGuardada : class, ISimulacaoGuardada
{
    private readonly ConcurrentDictionary<Guid, TGuardada> _simulacoes = new();

    private readonly object _gravacaoLock = new();

    /// <summary>Quantidade de simulações guardadas (inclusive vencidas ainda não removidas).</summary>
    public int Quantidade =>
        _simulacoes.Count;

    /// <summary>
    /// Remove as vencidas em <paramref name="agora"/> e guarda
    /// <paramref name="guardada"/> (o id já vem nela).
    /// </summary>
    protected TGuardada Guardar(
        TGuardada guardada,
        DateTime agora)
    {
        ArgumentNullException.ThrowIfNull(
            guardada);

        RemoverVencidas(
            agora);

        _simulacoes[guardada.Id] =
            guardada;

        return guardada;
    }

    /// <summary>
    /// Devolve a simulação se ela existe e ainda vale (<c>agora</c> até
    /// <c>ValidaAte</c>, inclusive). Vencida é removida e devolve nulo.
    /// Não consome: veja <see cref="Consumir"/>.
    /// </summary>
    public TGuardada? Obter(
        Guid simulacaoId,
        DateTime agora)
    {
        if (!_simulacoes.TryGetValue(
                simulacaoId,
                out var guardada))
        {
            return null;
        }

        if (agora > guardada.ValidaAte)
        {
            _simulacoes.TryRemove(
                simulacaoId,
                out _);

            return null;
        }

        return guardada;
    }

    /// <summary>Uso único: remove a simulação. Verdadeiro se ela ainda existia.</summary>
    public bool Consumir(
        Guid simulacaoId) =>
        _simulacoes.TryRemove(
            simulacaoId,
            out _);

    /// <summary>
    /// Serializa as gravações deste store: conferir o carimbo e gravar
    /// acontecem sem outra gravação no meio. Gravar é raro (uma linha por vez,
    /// pela tela), então um lock único por store basta.
    /// </summary>
    public T Sincronizar<T>(
        Func<T> acao)
    {
        ArgumentNullException.ThrowIfNull(
            acao);

        lock (_gravacaoLock)
        {
            return acao();
        }
    }

    private void RemoverVencidas(
        DateTime agora)
    {
        foreach (var (id, guardada) in _simulacoes)
        {
            if (agora > guardada.ValidaAte)
            {
                _simulacoes.TryRemove(
                    id,
                    out _);
            }
        }
    }
}
