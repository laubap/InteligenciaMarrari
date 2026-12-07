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

    // D2b-2 (PLANO_PRODUTO §3.2): avisos sobre o período. Não impedem gravar
    // e não mudam a decisão de anomalia; a tela mostra e pede confirmação.
    // Vazios quando há bloqueio (decisão de 17/11: o 400 traz só bloqueios).
    public List<AvisoTreinoPerfil> Avisos { get; set; } = [];

    // D2b-2: só texto para a tela (tag com estados; regime ativo).
    public List<AvisoTreinoPerfil> Informacoes { get; set; } = [];

    // D2b-2: série do período para o gráfico, 1 ponto por minuto de relógio
    // (último valor do minuto), sobre os pontos recebidos, antes da limpeza.
    // Vazia quando há bloqueio.
    public List<PontoSeriePerfil> Serie { get; set; } = [];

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

    // BACKLOG 24 (b), 07/12/2026: o período separado pelos estados do regime
    // da tag. Nulo quando a tag não tem regime ativo ou há bloqueio. Só
    // informa: não entra no candidato, no carimbo nem na gravação.
    public EstadosRegimeTreinoResultado? EstadosRegime { get; set; }
}

// D2b-2: um aviso ou informação da simulação. Codigo é estável (a tela
// pode usá-lo); Mensagem é o texto para o usuário. Valor e Limite são os
// números da condição que disparou (nulos quando não se aplicam).
public sealed class AvisoTreinoPerfil
{
    public string Codigo { get; set; } = "";

    public string Mensagem { get; set; } = "";

    public double? Valor { get; set; }

    public double? Limite { get; set; }
}

// D2b-2: ponto da série por minuto. DataHora = início do minuto, horário
// local do PC (sem fuso), como o resto da simulação.
public sealed class PontoSeriePerfil
{
    public DateTime DataHora { get; set; }

    public double Valor { get; set; }
}

// BACKLOG 24 (b): seção "estadosRegime" da simulação de treino.
// Componentes: tags de regime na ordem (1 = linha do regime; 2..N só com o
// regime combinado ligado). Estados: um por chave, do mais frequente para o
// menos. PontosSemEstado: pontos sem leitura da tag de regime dentro da
// tolerância (ficam fora dos estados, como na detecção). Avisos: estados
// esperados pelos mapas que não aparecem no período. Erro: a seção não pôde
// ser calculada (o resto da simulação vale do mesmo jeito).
public sealed class EstadosRegimeTreinoResultado
{
    public List<string> Componentes { get; set; } = [];
    public int MinimoAmostrasPorRegime { get; set; }
    public int PontosSemEstado { get; set; }
    public List<EstadoRegimeTreino> Estados { get; set; } = [];
    public List<AvisoEstadoRegimeTreino> Avisos { get; set; } = [];
    public string? Erro { get; set; }
}

// Um estado do regime no período. Chave: "TAG42=2|TAG43=0|TAG46=380" (valor
// mapeado de cada componente; sem mapa, o valor lido). Pontos: leituras da
// tag; Minutos: minutos de relógio distintos. P5, Mediana e P95: faixa da tag
// no estado (antes do IQR). PontosRemovidosIqr: o que o IQR do treino tiraria
// se fosse aplicado só neste estado (nulo com menos de 10 pontos). Avisos:
// "estado_poucas_amostras" quando Pontos < MinimoAmostrasPorRegime.
public sealed class EstadoRegimeTreino
{
    public string Chave { get; set; } = "";
    public int Pontos { get; set; }
    public int Minutos { get; set; }
    public double? P5 { get; set; }
    public double? Mediana { get; set; }
    public double? P95 { get; set; }
    public int? PontosRemovidosIqr { get; set; }
    public List<AvisoEstadoRegimeTreino> Avisos { get; set; } = [];
}

// Aviso da seção estadosRegime: os campos do AvisoTreinoPerfil e a chave do
// estado a que ele se refere ("TAG42=2|TAG43=2|TAG46=380"), para a tela não
// precisar tirá-la da mensagem. Sempre preenchida.
public sealed class AvisoEstadoRegimeTreino
{
    public string Codigo { get; set; } = "";
    public string Chave { get; set; } = "";
    public string Mensagem { get; set; } = "";
    public double? Valor { get; set; }
    public double? Limite { get; set; }
}
