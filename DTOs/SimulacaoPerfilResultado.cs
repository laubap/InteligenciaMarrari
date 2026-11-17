// Resposta da simulação de treino do perfil por período
// (POST /api/tags/treinar-perfil com Inicio e Fim; BACKLOG 37, D2a).
//
// A simulação nunca grava: Gravado é sempre false. Com bloqueios, o
// Candidato é nulo e o controller responde 400 com este mesmo corpo.
public sealed class SimulacaoPerfilResultado
{
    public string Mensagem { get; set; } = "";

    public bool Gravado { get; } = false;

    public string ClienteId { get; set; } = "";

    public string TagName { get; set; } = "";

    // Período pedido, em horário local do PC. Recorte [Inicio, Fim).
    public DateTime Inicio { get; set; }

    public DateTime Fim { get; set; }

    // Pontos do período antes da limpeza; nulo se a busca nem ocorreu.
    public int? PontosRecebidos { get; set; }

    public int? PontosUsados { get; set; }

    public int? PontosRemovidos { get; set; }

    // Perfil gravado hoje para a tag (todas as colunas); nulo se não houver.
    public TagPerfilIa? PerfilAtual { get; set; }

    // Perfil que o período produziria (todas as colunas); não gravado.
    public TagPerfilIa? Candidato { get; set; }

    public List<string> Bloqueios { get; set; } = [];

    // D2b-1: texto original do Bridge quando a busca falhou (por exemplo,
    // nenhum ponto no período). Vem junto do bloqueio; nulo nos outros casos.
    public string? DetalheBridge { get; set; }

    // D2b-1: id para gravar exatamente este candidato
    // ({ clienteId, tagName, simulacaoId, gravar: true }). Nulo com bloqueio.
    public string? SimulacaoId { get; set; }

    // D2b-1: até quando o id pode ser usado (horário local do PC).
    public DateTime? ValidaAte { get; set; }

    // D2b-1: carimbo do perfil atual em que a prévia se baseou. Se o perfil
    // mudar antes da gravação, gravar responde 409.
    public string? CarimboPerfilAtual { get; set; }
}
