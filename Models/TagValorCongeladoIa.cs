/// <summary>
/// BACKLOG 43 (G0): ajuste por tag do detector de valor congelado (BACKLOG 33.C).
///
/// Sem linha, a tag usa os padrões da chave <c>AnomalyDetection:ValorCongelado</c>.
/// Com linha, cada campo preenchido vence o padrão e cada campo nulo mantém o
/// padrão. <see cref="Ativo"/> = false desliga o detector só nesta tag.
///
/// Cadastro genérico, no estilo de <see cref="TagRegimeOperacionalIa"/>: uma
/// linha por cliente + tag. Nada aqui executa detecção; a leitura desta
/// tabela pelo detector entra na parte 2 da G0. Os valores vêm do
/// instrumento (resolução, atualização) ou de operação normal, nunca das
/// janelas de falha.
/// </summary>
public class TagValorCongeladoIa
{
    public int Id { get; set; }

    /// <summary>Cliente/tenant dono da configuração.</summary>
    public string ClienteId { get; set; } = "";

    /// <summary>Tag ajustada, com a grafia de <see cref="TagIaConfig.TagName"/>.</summary>
    public string TagName { get; set; } = "";

    /// <summary>False = o detector de valor congelado não se aplica a esta tag.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>Mínimo de leituras idênticas seguidas. Nulo = padrão.</summary>
    public int? MinimoPontos { get; set; }

    /// <summary>Duração mínima da sequência idêntica, em minutos. Nulo = padrão.</summary>
    public double? MinimoMinutos { get; set; }

    /// <summary>Diferença máxima para duas leituras contarem como iguais. Nulo = padrão.</summary>
    public double? ToleranciaIgualdade { get; set; }

    /// <summary>Guarda de "repouso conhecido", em minutos. Nulo = padrão.</summary>
    public double? MinutosRepouso { get; set; }

    /// <summary>Leituras antes da sequência usadas para ver se a tag variava. Nulo = padrão.</summary>
    public int? JanelaAnteriorPontos { get; set; }

    /// <summary>Fração máxima de passos iguais antes da sequência (0–1). Nulo = padrão.</summary>
    public double? TaxaMaximaPassosIguaisAntes { get; set; }

    /// <summary>Origem do valor ou pendência.</summary>
    public string? Observacao { get; set; }

    public DateTime DataCriacao { get; set; } = DateTime.UtcNow;

    public DateTime? DataAtualizacao { get; set; }
}
