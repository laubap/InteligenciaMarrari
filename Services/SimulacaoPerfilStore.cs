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
/// BACKLOG 45.3: o dicionário, a validade, o uso único e o lock passaram
/// para a base comum <see cref="SimulacaoStore{TGuardada}"/>, sem mudança
/// de comportamento; aqui fica só o registro de uma simulação do perfil.
/// O lock de gravação continua só do perfil: desde o D3a, todos os caminhos
/// de gravação do perfil passam por <see cref="SimulacaoStore{TGuardada}.Sincronizar{T}"/>
/// (gravação simulada, treino sem período, <c>retreinar-perfil</c>; desde
/// o D3b, o voltar e a leitura do perfil com a versão anterior).
///
/// O instante <c>agora</c> vem sempre de quem chama (horário local do PC),
/// como no D2a, para que os testes controlem o relógio.
/// </summary>
public sealed class SimulacaoPerfilStore :
    SimulacaoStore<SimulacaoPerfilGuardada>
{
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

        return Guardar(
            new SimulacaoPerfilGuardada(
                Guid.NewGuid(),
                clienteId,
                tagName,
                inicio,
                fim,
                carimboPerfilAtual,
                statistics,
                agora,
                agora + validade),
            agora);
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
    DateTime ValidaAte) :
    ISimulacaoGuardada;
