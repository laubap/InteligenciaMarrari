/// <summary>
/// BACKLOG 43 (G0): declara que uma tag é um contador de vida (heartbeat) do
/// equipamento ou da publicação, e quanto ele deve avançar por minuto.
///
/// Cadastro genérico, no estilo de <see cref="TagRegimeOperacionalIa"/>: uma
/// linha por cliente + tag. Nada aqui executa detecção; o detector que lê
/// esta tabela entra na parte 2 da G0, atrás da chave
/// <c>AnomalyDetection:ContadorVida:Habilitado</c> (desligada por padrão).
///
/// Os valores vêm da documentação do equipamento (por exemplo, "+1 por
/// segundo, volta a 0 depois de N"), nunca de presets de teste.
/// </summary>
public class TagContadorVidaIa
{
    public int Id { get; set; }

    /// <summary>Cliente/tenant dono da configuração.</summary>
    public string ClienteId { get; set; } = "";

    /// <summary>Tag do contador, com a grafia de <see cref="TagIaConfig.TagName"/>.</summary>
    public string TagName { get; set; } = "";

    /// <summary>False = a linha fica guardada, mas a regra não se aplica.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>Avanço esperado do contador em 1 minuto (obrigatório, &gt; 0).</summary>
    public double AvancoEsperadoPorMinuto { get; set; }

    /// <summary>
    /// Maior valor do contador antes de voltar a 0. Nulo = o contador não
    /// volta. Com valor, o avanço é medido módulo (ValorMaximo + 1).
    /// </summary>
    public double? ValorMaximo { get; set; }

    /// <summary>
    /// Quanto o avanço pode ficar abaixo do esperado, em % (0–100, exclusivo).
    /// Nulo = padrão da chave <c>AnomalyDetection:ContadorVida</c>.
    /// </summary>
    public double? ToleranciaPercentual { get; set; }

    /// <summary>Janela da média do avanço, em minutos. Nulo = padrão da chave.</summary>
    public int? JanelaMinutos { get; set; }

    /// <summary>Origem do valor ou pendência (por exemplo, "a confirmar").</summary>
    public string? Observacao { get; set; }

    public DateTime DataCriacao { get; set; } = DateTime.UtcNow;

    public DateTime? DataAtualizacao { get; set; }
}
