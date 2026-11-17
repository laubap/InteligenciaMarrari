using System.Collections.Concurrent;

/// <summary>
/// BACKLOG 37, D2b-1 (27.3a; <c>Docs/PLANO_PRODUTO.md</c> §3.3): guarda em
/// memória, por pouco tempo, o resultado de cada simulação de treino do
/// perfil, para que "gravar" grave <b>exatamente</b> o que foi simulado,
/// sem nova busca ao Bridge.
///
/// Registrado como <c>Singleton</c>: o <c>PerfilTagService</c> é
/// <c>Scoped</c>, e a simulação e a gravação chegam em requisições
/// diferentes. Reiniciar a IAApi apaga tudo; o id vira desconhecido e a
/// gravação responde <c>409</c> (desenho aprovado).
///
/// Por que uma classe nova: o <c>IMemoryCache</c> não é usado na IAApi, e
/// os stores com <c>ConcurrentDictionary</c> que existem guardam estado da
/// detecção, que não deve ser misturado com isto. Esta classe não lê
/// configuração (a validade vem de quem registra) e não é lida pela
/// detecção. Se um dia a simulação passar a ficar no banco, esta classe sai.
///
/// O instante <c>agora</c> vem sempre de quem chama (horário local do PC),
/// como no D2a, para que os testes controlem o relógio.
/// </summary>
public sealed class SimulacaoPerfilStore
{
    private readonly ConcurrentDictionary<Guid, SimulacaoPerfilGuardada> _simulacoes = new();

    private readonly object _gravacaoLock = new();

    /// <summary>Quantidade de simulações guardadas (inclusive vencidas ainda não removidas).</summary>
    public int Quantidade =>
        _simulacoes.Count;

    public SimulacaoPerfilGuardada Registrar(
        string clienteId,
        string tagName,
        DateTime inicio,
        DateTime fim,
        string carimboPerfilAtual,
        TagProfileStatisticsResult statistics,
        DateTime agora,
        TimeSpan validade)
    {
        ArgumentNullException.ThrowIfNull(
            statistics);

        RemoverVencidas(
            agora);

        var guardada =
            new SimulacaoPerfilGuardada(
                Guid.NewGuid(),
                clienteId,
                tagName,
                inicio,
                fim,
                carimboPerfilAtual,
                statistics,
                agora,
                agora + validade);

        _simulacoes[guardada.Id] =
            guardada;

        return guardada;
    }

    /// <summary>
    /// Devolve a simulação se ela existe e ainda vale (<c>agora</c> até
    /// <c>ValidaAte</c>, inclusive). Vencida é removida e devolve nulo.
    /// Não consome: veja <see cref="Consumir"/>.
    /// </summary>
    public SimulacaoPerfilGuardada? Obter(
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
    /// Serializa as gravações de perfil desta instância: conferir o carimbo
    /// e gravar acontecem sem outra gravação no meio. Desde o D3a, todos os
    /// caminhos de gravação passam por aqui (gravação simulada, treino sem
    /// período e <c>retreinar-perfil</c>; desde o D3b, o voltar e a leitura
    /// do perfil com a versão anterior). Gravar é raro
    /// (uma tag por vez, pela tela), então um lock único basta.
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

/// <summary>
/// Uma simulação guardada. As estatísticas são imutáveis (propriedades
/// <c>init</c>); a gravação passa por elas o mesmo <c>AtualizarPerfil</c>
/// que produziu o candidato. Início e fim vão para a versão guardada (D3a).
/// </summary>
public sealed record SimulacaoPerfilGuardada(
    Guid Id,
    string ClienteId,
    string TagName,
    DateTime Inicio,
    DateTime Fim,
    string CarimboPerfilAtual,
    TagProfileStatisticsResult Statistics,
    DateTime CriadaEm,
    DateTime ValidaAte);
