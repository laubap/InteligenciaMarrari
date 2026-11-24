/// <summary>
/// BACKLOG 43 (G0): escala física do instrumento de uma tag (por exemplo, os
/// limites de escala do transmissor), na unidade da tag.
///
/// Leitura fora de [Minimo, Maximo] sempre indica falha do instrumento ou do
/// sinal. Leitura no limite só indica falha se a flag daquele lado estiver
/// ligada (por exemplo, um zero que o processo nunca lê).
///
/// Cadastro genérico, no estilo de <see cref="TagRegimeOperacionalIa"/>: uma
/// linha por cliente + tag. Nada aqui executa detecção; o detector entra na
/// parte 2 da G0, atrás da chave <c>AnomalyDetection:FaixaValida:Habilitado</c>
/// (desligada por padrão).
/// </summary>
public class TagFaixaValidaIa
{
    public int Id { get; set; }

    /// <summary>Cliente/tenant dono da configuração.</summary>
    public string ClienteId { get; set; } = "";

    /// <summary>Tag do instrumento, com a grafia de <see cref="TagIaConfig.TagName"/>.</summary>
    public string TagName { get; set; } = "";

    /// <summary>False = a linha fica guardada, mas a regra não se aplica.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>Início da escala, na unidade da tag.</summary>
    public double Minimo { get; set; }

    /// <summary>Fim da escala, na unidade da tag (&gt; Minimo).</summary>
    public double Maximo { get; set; }

    /// <summary>True = leitura no mínimo (com a tolerância) indica falha.</summary>
    public bool MinimoIndicaFalha { get; set; }

    /// <summary>True = leitura no máximo (com a tolerância) indica falha.</summary>
    public bool MaximoIndicaFalha { get; set; } = true;

    /// <summary>Distância, na unidade da tag, para considerar a leitura "no limite".</summary>
    public double Tolerancia { get; set; }

    /// <summary>
    /// Minutos em que a regra continua em alarme depois da última leitura
    /// fora da faixa. Nulo = padrão da chave <c>AnomalyDetection:FaixaValida</c>.
    /// </summary>
    public int? RetencaoMinutos { get; set; }

    /// <summary>Origem do valor ou pendência (por exemplo, "a confirmar").</summary>
    public string? Observacao { get; set; }

    public DateTime DataCriacao { get; set; } = DateTime.UtcNow;

    public DateTime? DataAtualizacao { get; set; }
}
