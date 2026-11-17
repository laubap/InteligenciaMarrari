namespace IAApi.Configuration.TreinoPerfil;

/// <summary>
/// Limites da simulação de treino do perfil por período
/// (BACKLOG 37, passo D2 = 27.3a; <c>Docs/PLANO_PRODUTO.md</c> §9.2).
///
/// Seção: <c>TreinoPerfil</c>, no nível de cima e <b>fora</b> de
/// <c>AnomalyDetection</c>: a detecção não lê esta classe. Mudar um valor
/// muda só o que a simulação aceita e os avisos da tela; nunca a decisão de
/// anomalia.
///
/// Os padrões vêm do código: o <c>appsettings.json</c> não tem a seção.
/// Lida por <c>IOptions</c>, então mudar um valor exige reiniciar a IAApi.
///
/// D2a: os dois bloqueios da simulação. D2b-1: a validade da simulação.
/// D2b-2: os limites dos avisos (§3.2) e os limites por cliente.
///
/// Rollback: remover a seção (volta aos padrões) ou reverter o commit.
/// </summary>
public sealed class TreinoPerfilOptions
{
    public const string SectionName = "TreinoPerfil";

    public const int SimulacaoValidadeMinutosPadrao = 15;

    /// <summary>Padrão global de todos os clientes.</summary>
    public TreinoPerfilLimites Limites { get; set; } = new();

    /// <summary>
    /// D2b-2: <c>TreinoPerfil:LimitesPorCliente:{clienteId}</c> sobrescreve
    /// <b>campo a campo</b> os de <see cref="Limites"/>. Um cliente só
    /// aparece aqui quando precisa de valor diferente; os campos que ele não
    /// informa continuam com o padrão global. Vale também para os bloqueios
    /// do D2a. Mesmo padrão de chave da RC-7: cliente comparado sem
    /// diferenciar maiúsculas/minúsculas e sem os espaços das pontas.
    /// </summary>
    public Dictionary<string, TreinoPerfilLimitesCliente> LimitesPorCliente { get; set; } =
        new();

    /// <summary>
    /// D2b-1: por quanto tempo o <c>simulacaoId</c> pode ser usado para
    /// gravar (<c>PLANO_PRODUTO.md</c> §3.3; 15 min aprovados em 17/11).
    /// Depois disso, gravar responde <c>409</c> e a tela pede nova simulação.
    /// Global (não muda por cliente).
    /// </summary>
    public int SimulacaoValidadeMinutos { get; set; } =
        SimulacaoValidadeMinutosPadrao;

    /// <summary>
    /// D2b-2: limites que valem para <paramref name="clienteId"/>: uma cópia
    /// do padrão global com os campos que o cliente informou. Nunca altera
    /// <see cref="Limites"/>. Sem entrada do cliente, devolve uma cópia do
    /// padrão global.
    /// </summary>
    public TreinoPerfilLimites LimitesDoCliente(
        string? clienteId)
    {
        var limites =
            (Limites ?? new TreinoPerfilLimites()).Copiar();

        if (LimitesPorCliente is null ||
            string.IsNullOrWhiteSpace(clienteId))
        {
            return limites;
        }

        var cliente =
            clienteId.Trim();

        foreach (var (chave, doCliente) in LimitesPorCliente)
        {
            if (doCliente is not null &&
                chave is not null &&
                string.Equals(
                    chave.Trim(),
                    cliente,
                    StringComparison.OrdinalIgnoreCase))
            {
                doCliente.AplicarSobre(
                    limites);

                break;
            }
        }

        return limites;
    }
}

/// <summary>
/// Limites da simulação. Bloqueios recusam a simulação (<c>400</c>); avisos
/// e informações só aparecem na tela (<c>PLANO_PRODUTO.md</c> §3.2, valores
/// aprovados em 17/11, calibrados com o simulador: recalibrar com dados da
/// planta).
///
/// Ao acrescentar um campo aqui, acrescentar o mesmo campo, anulável, em
/// <see cref="TreinoPerfilLimitesCliente"/> (um teste confere).
/// </summary>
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

    /// <summary>Aviso <c>periodo_curto</c>: duração abaixo disto (P01: só 24 h cobrem a noite).</summary>
    public double DuracaoMinimaHoras { get; set; } = 24;

    /// <summary>Aviso <c>buraco</c>: maior trecho sem leitura, em minutos, maior ou igual a isto.</summary>
    public int BuracoMaximoMinutos { get; set; } = 15;

    /// <summary>Aviso <c>buraco</c>: minutos com leitura abaixo deste percentual do período.</summary>
    public double CoberturaMinimaPercentual { get; set; } = 95;

    /// <summary>Aviso <c>maioria_zeros</c>: zeros (pontos recebidos) acima deste percentual.</summary>
    public double ZerosMaximoPercentual { get; set; } = 50;

    /// <summary>
    /// Informação <c>tag_com_estados</c>: zeros (pontos recebidos) a partir
    /// deste percentual e até <see cref="ZerosMaximoPercentual"/>.
    /// </summary>
    public double ZerosInformativoPercentual { get; set; } = 10;

    /// <summary>Aviso <c>valor_congelado</c>: minutos seguidos com o mesmo valor não nulo, a partir disto.</summary>
    public int ValorCongeladoMinutos { get; set; } = 15;

    /// <summary>
    /// Aviso <c>pontos_removidos</c>: (recebidos − usados) ÷ recebidos a
    /// partir deste percentual. Um aviso só para "pontos usados abaixo dos
    /// recebidos" e "muitos outliers" (decisão de 17/11).
    /// </summary>
    public double OutliersMaximoPercentual { get; set; } = 10;

    /// <summary>Aviso <c>anomalias_no_periodo</c>: anomalias da tag registradas no período, a partir disto.</summary>
    public int AnomaliasNoPeriodoMinimo { get; set; } = 1;

    /// <summary>Aviso <c>mudanca_grande</c>: |Δmédia| acima disto, em desvios do perfil atual.</summary>
    public double MudancaMediaDesvios { get; set; } = 2;

    /// <summary>Aviso <c>mudanca_grande</c>: desvio novo ÷ atual abaixo disto.</summary>
    public double RazaoDesvioMinima { get; set; } = 0.5;

    /// <summary>Aviso <c>mudanca_grande</c>: desvio novo ÷ atual acima disto.</summary>
    public double RazaoDesvioMaxima { get; set; } = 2;

    public TreinoPerfilLimites Copiar() =>
        (TreinoPerfilLimites)MemberwiseClone();
}

/// <summary>
/// D2b-2: os mesmos campos de <see cref="TreinoPerfilLimites"/>, anuláveis.
/// Só os informados sobrescrevem o padrão global.
/// </summary>
public sealed class TreinoPerfilLimitesCliente
{
    public int? DuracaoMaximaDias { get; set; }

    public int? PontosMinimos { get; set; }

    public double? DuracaoMinimaHoras { get; set; }

    public int? BuracoMaximoMinutos { get; set; }

    public double? CoberturaMinimaPercentual { get; set; }

    public double? ZerosMaximoPercentual { get; set; }

    public double? ZerosInformativoPercentual { get; set; }

    public int? ValorCongeladoMinutos { get; set; }

    public double? OutliersMaximoPercentual { get; set; }

    public int? AnomaliasNoPeriodoMinimo { get; set; }

    public double? MudancaMediaDesvios { get; set; }

    public double? RazaoDesvioMinima { get; set; }

    public double? RazaoDesvioMaxima { get; set; }

    internal void AplicarSobre(
        TreinoPerfilLimites limites)
    {
        limites.DuracaoMaximaDias =
            DuracaoMaximaDias ?? limites.DuracaoMaximaDias;

        limites.PontosMinimos =
            PontosMinimos ?? limites.PontosMinimos;

        limites.DuracaoMinimaHoras =
            DuracaoMinimaHoras ?? limites.DuracaoMinimaHoras;

        limites.BuracoMaximoMinutos =
            BuracoMaximoMinutos ?? limites.BuracoMaximoMinutos;

        limites.CoberturaMinimaPercentual =
            CoberturaMinimaPercentual ?? limites.CoberturaMinimaPercentual;

        limites.ZerosMaximoPercentual =
            ZerosMaximoPercentual ?? limites.ZerosMaximoPercentual;

        limites.ZerosInformativoPercentual =
            ZerosInformativoPercentual ?? limites.ZerosInformativoPercentual;

        limites.ValorCongeladoMinutos =
            ValorCongeladoMinutos ?? limites.ValorCongeladoMinutos;

        limites.OutliersMaximoPercentual =
            OutliersMaximoPercentual ?? limites.OutliersMaximoPercentual;

        limites.AnomaliasNoPeriodoMinimo =
            AnomaliasNoPeriodoMinimo ?? limites.AnomaliasNoPeriodoMinimo;

        limites.MudancaMediaDesvios =
            MudancaMediaDesvios ?? limites.MudancaMediaDesvios;

        limites.RazaoDesvioMinima =
            RazaoDesvioMinima ?? limites.RazaoDesvioMinima;

        limites.RazaoDesvioMaxima =
            RazaoDesvioMaxima ?? limites.RazaoDesvioMaxima;
    }
}
