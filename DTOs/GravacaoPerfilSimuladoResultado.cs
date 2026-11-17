// Resultado da gravação do perfil simulado
// (POST /api/tags/treinar-perfil com simulacaoId e gravar = true;
// BACKLOG 37, D2b-1). O controller transforma o Status em 200, 400 ou 409.
//
// Tipo próprio porque o SimulacaoPerfilResultado tem Gravado sempre false
// de propósito (a simulação nunca grava).
public enum GravacaoPerfilSimuladoStatus
{
    Gravado = 0,

    // 409: id desconhecido, vencido, já usado ou perdido num reinício.
    SimulacaoDesconhecidaOuVencida = 1,

    // 409: o perfil atual mudou desde a simulação (carimbo diferente).
    PerfilAtualMudou = 2,

    // 400: o id é de outra tag ou de outro cliente. O id não é consumido.
    SimulacaoDeOutraTag = 3
}

public sealed class GravacaoPerfilSimuladoResultado
{
    public GravacaoPerfilSimuladoStatus Status { get; init; }

    public string Mensagem { get; init; } = "";

    public string SimulacaoId { get; init; } = "";

    public string ClienteId { get; init; } = "";

    public string TagName { get; init; } = "";

    // Período da simulação gravada (horário local do PC). Nulo na recusa.
    public DateTime? Inicio { get; init; }

    public DateTime? Fim { get; init; }

    // Perfil como ficou gravado (todas as colunas). Nulo na recusa.
    public TagPerfilIa? Perfil { get; init; }

    // Carimbo do perfil gravado, que passa a ser o "perfil atual".
    public string? CarimboPerfilAtual { get; init; }
}
