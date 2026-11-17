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
/// Por enquanto só os dois bloqueios da simulação (D2a). Os limites dos
/// avisos, os limites por cliente e a validade da simulação entram no D2b.
///
/// Rollback: remover a seção (volta aos padrões) ou reverter o commit.
/// </summary>
public sealed class TreinoPerfilOptions
{
    public const string SectionName = "TreinoPerfil";

    public TreinoPerfilLimites Limites { get; set; } = new();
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
