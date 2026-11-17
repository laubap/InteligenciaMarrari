namespace IAApi.Configuration.TreinoPerfil;

/// <summary>
/// Limites da simulação de treino do perfil por período
/// (BACKLOG 37, passo D2 = 27.3a; <c>Docs/PLANO_PRODUTO.md</c> §9.2).
///
/// Seção: <c>TreinoPerfil</c>, no nível de cima e <b>fora</b> de
/// <c>AnomalyDetection</c>: a detecção não lê esta classe. Mudar um valor
/// muda só o que a simulação aceita; nunca a decisão de anomalia.
///
/// Os padrões vêm do código: o <c>appsettings.json</c> não tem a seção.
/// Lida por <c>IOptions</c>, então mudar um valor exige reiniciar a IAApi.
///
/// D2a: os dois bloqueios da simulação. D2b-1: a validade da simulação.
/// Os limites dos avisos e os limites por cliente entram no D2b-2.
///
/// Rollback: remover a seção (volta aos padrões) ou reverter o commit.
/// </summary>
public sealed class TreinoPerfilOptions
{
    public const string SectionName = "TreinoPerfil";

    public const int SimulacaoValidadeMinutosPadrao = 15;

    public TreinoPerfilLimites Limites { get; set; } = new();

    /// <summary>
    /// D2b-1: por quanto tempo o <c>simulacaoId</c> pode ser usado para
    /// gravar (<c>PLANO_PRODUTO.md</c> §3.3; 15 min aprovados em 17/11).
    /// Depois disso, gravar responde <c>409</c> e a tela pede nova simulação.
    /// </summary>
    public int SimulacaoValidadeMinutos { get; set; } =
        SimulacaoValidadeMinutosPadrao;
}

public sealed class TreinoPerfilLimites
{
    public const int DuracaoMaximaDiasPadrao = 7;

    public const int PontosMinimosPadrao = 720;

    /// <summary>Bloqueio: duração do período acima disto (carga no Bridge).</summary>
    public int DuracaoMaximaDias { get; set; } =
        DuracaoMaximaDiasPadrao;

    /// <summary>
    /// Bloqueio: pontos recebidos abaixo disto (720 = 12 h a 1 ponto por
    /// minuto; recusaria o treino de ~3 h de 30/10).
    /// </summary>
    public int PontosMinimos { get; set; } =
        PontosMinimosPadrao;
}
