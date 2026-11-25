namespace IAApi.Configuration.RelacaoTags;

/// <summary>
/// Calibração e prévia da relação entre tags pela API (BACKLOG 45.3;
/// plano 45.P, decisões da responsável de 25/11).
///
/// Seção: <c>RelacaoTags:Calibracao</c>, no nível de cima e <b>fora</b> de
/// <c>AnomalyDetection</c>: a detecção não lê esta classe. Mudar um valor muda
/// só o que a prévia calcula, aceita e avisa; o que a detecção usa é a linha
/// gravada (45.4), com a tolerância já calculada.
///
/// Os padrões vêm do código: o <c>appsettings.json</c> não tem a seção. Lida
/// por <c>IOptions</c>, então mudar um valor exige reiniciar a IAApi.
///
/// Rollback: remover a seção (volta aos padrões) ou reverter o commit.
/// </summary>
public sealed class RelacaoTagsCalibracaoOptions
{
    public const string SectionName = "RelacaoTags:Calibracao";

    public const int SimulacaoValidadeMinutosPadrao = 15;

    /// <summary>Padrão global de todos os clientes.</summary>
    public RelacaoTagsCalibracaoLimites Limites { get; set; } = new();

    /// <summary>
    /// <c>RelacaoTags:Calibracao:LimitesPorCliente:{clienteId}</c> sobrescreve
    /// <b>campo a campo</b> os de <see cref="Limites"/> (mesmo padrão do
    /// <c>TreinoPerfil:LimitesPorCliente</c>): cliente comparado sem
    /// diferenciar maiúsculas/minúsculas e sem os espaços das pontas.
    /// </summary>
    public Dictionary<string, RelacaoTagsCalibracaoLimitesCliente> LimitesPorCliente { get; set; } =
        new();

    /// <summary>
    /// Por quanto tempo o <c>simulacaoId</c> pode ser usado para aplicar
    /// (15 min, como no perfil). Global (não muda por cliente).
    /// </summary>
    public int SimulacaoValidadeMinutos { get; set; } =
        SimulacaoValidadeMinutosPadrao;

    /// <summary>
    /// Limites que valem para <paramref name="clienteId"/>: cópia do padrão
    /// global com os campos que o cliente informou. Nunca altera
    /// <see cref="Limites"/>.
    /// </summary>
    public RelacaoTagsCalibracaoLimites LimitesDoCliente(
        string? clienteId)
    {
        var limites =
            (Limites ?? new RelacaoTagsCalibracaoLimites()).Copiar();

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
/// Parâmetros da calibração, bloqueios e limites dos avisos. Valores
/// aprovados em 25/11 (decisão 2 da 45.P): <c>MinutosMinimos</c> 300,
/// <c>EntradasMaximas</c> 4, R² &lt; 0,9, aplicabilidade &lt; 20 %, folga &gt; 0,8;
/// multiplicador 6 (o da conferência). Período máximo e os avisos de buraco,
/// valor congelado e anomalias com os mesmos padrões do treino do perfil
/// (D2a/D2b-2).
///
/// Ao acrescentar um campo aqui, acrescentar o mesmo campo, anulável, em
/// <see cref="RelacaoTagsCalibracaoLimitesCliente"/> (um teste confere).
/// </summary>
public sealed class RelacaoTagsCalibracaoLimites
{
    /// <summary>Bloqueio: período mais longo que isto (carga no Bridge), como no D2a.</summary>
    public int DuracaoMaximaDias { get; set; } = 7;

    /// <summary>Tolerância = Multiplicador × σ robusto do desvio da janela no período.</summary>
    public double Multiplicador { get; set; } = 6;

    /// <summary>Bloqueio: menos minutos válidos (todas as tags e a condição) que isto.</summary>
    public int MinutosMinimos { get; set; } = 300;

    /// <summary>Bloqueio: mais entradas que isto.</summary>
    public int EntradasMaximas { get; set; } = 4;

    /// <summary>
    /// Rota <c>estados</c> (45.4): máximo de tags por pedido (cada tag é uma
    /// busca no Bridge de até <see cref="DuracaoMaximaDias"/> dias). Nulo =
    /// <see cref="EntradasMaximas"/> + <see cref="TagsCondicaoPadrao"/>
    /// (veja <see cref="MaximoTagsEstados"/>).
    /// </summary>
    public int? TagsEstadosMaximas { get; set; }

    /// <summary>Parcela "de condição" do padrão de <see cref="TagsEstadosMaximas"/>.</summary>
    public const int TagsCondicaoPadrao = 4;

    /// <summary>Máximo de tags por pedido na rota <c>estados</c>, com o padrão resolvido.</summary>
    public int MaximoTagsEstados() =>
        TagsEstadosMaximas ?? EntradasMaximas + TagsCondicaoPadrao;

    /// <summary>Aviso <c>r2_baixo</c>: R² do ajuste abaixo disto.</summary>
    public double R2Minimo { get; set; } = 0.9;

    /// <summary>Aviso <c>pouco_aplicavel</c>: minutos do período com janela avaliável abaixo deste percentual.</summary>
    public double AplicabilidadeMinimaPercentual { get; set; } = 20;

    /// <summary>Aviso <c>folga_baixa</c>: maior |desvio| ÷ tolerância no próprio período acima disto.</summary>
    public double FolgaMaxima { get; set; } = 0.8;

    /// <summary>Aviso <c>buraco</c>: maior trecho sem leitura de uma tag, em minutos, maior ou igual a isto.</summary>
    public int BuracoMaximoMinutos { get; set; } = 15;

    /// <summary>Aviso <c>buraco</c>: minutos com leitura de uma tag abaixo deste percentual do período.</summary>
    public double CoberturaMinimaPercentual { get; set; } = 95;

    /// <summary>Aviso <c>valor_congelado</c>: minutos seguidos com o mesmo valor não nulo, a partir disto.</summary>
    public int ValorCongeladoMinutos { get; set; } = 15;

    /// <summary>Aviso <c>anomalias_no_periodo</c>: anomalias da prevista e das entradas no período, a partir disto.</summary>
    public int AnomaliasNoPeriodoMinimo { get; set; } = 1;

    public RelacaoTagsCalibracaoLimites Copiar() =>
        (RelacaoTagsCalibracaoLimites)MemberwiseClone();
}

/// <summary>
/// Os mesmos campos de <see cref="RelacaoTagsCalibracaoLimites"/>, anuláveis.
/// Só os informados sobrescrevem o padrão global.
/// </summary>
public sealed class RelacaoTagsCalibracaoLimitesCliente
{
    public int? DuracaoMaximaDias { get; set; }

    public double? Multiplicador { get; set; }

    public int? MinutosMinimos { get; set; }

    public int? EntradasMaximas { get; set; }

    public int? TagsEstadosMaximas { get; set; }

    public double? R2Minimo { get; set; }

    public double? AplicabilidadeMinimaPercentual { get; set; }

    public double? FolgaMaxima { get; set; }

    public int? BuracoMaximoMinutos { get; set; }

    public double? CoberturaMinimaPercentual { get; set; }

    public int? ValorCongeladoMinutos { get; set; }

    public int? AnomaliasNoPeriodoMinimo { get; set; }

    internal void AplicarSobre(
        RelacaoTagsCalibracaoLimites limites)
    {
        limites.DuracaoMaximaDias = DuracaoMaximaDias ?? limites.DuracaoMaximaDias;
        limites.Multiplicador = Multiplicador ?? limites.Multiplicador;
        limites.MinutosMinimos = MinutosMinimos ?? limites.MinutosMinimos;
        limites.EntradasMaximas = EntradasMaximas ?? limites.EntradasMaximas;
        limites.TagsEstadosMaximas = TagsEstadosMaximas ?? limites.TagsEstadosMaximas;
        limites.R2Minimo = R2Minimo ?? limites.R2Minimo;
        limites.AplicabilidadeMinimaPercentual = AplicabilidadeMinimaPercentual ?? limites.AplicabilidadeMinimaPercentual;
        limites.FolgaMaxima = FolgaMaxima ?? limites.FolgaMaxima;
        limites.BuracoMaximoMinutos = BuracoMaximoMinutos ?? limites.BuracoMaximoMinutos;
        limites.CoberturaMinimaPercentual = CoberturaMinimaPercentual ?? limites.CoberturaMinimaPercentual;
        limites.ValorCongeladoMinutos = ValorCongeladoMinutos ?? limites.ValorCongeladoMinutos;
        limites.AnomaliasNoPeriodoMinimo = AnomaliasNoPeriodoMinimo ?? limites.AnomaliasNoPeriodoMinimo;
    }
}
