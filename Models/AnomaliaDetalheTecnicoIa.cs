/// <summary>
/// Detalhe técnico de uma leitura anômala, como a detecção a viu (detectores,
/// faixa, regras e relações), gravado depois da decisão. Uma linha por
/// anomalia; a detecção não lê esta tabela.
/// </summary>
public class AnomaliaDetalheTecnicoIa
{
    public int Id { get; set; }

    public int AnomaliaDetectadaId { get; set; }

    public string ClienteId { get; set; } = "";

    public string TagName { get; set; } = "";

    /// <summary>Hora da leitura (a <c>DataDeteccao</c> da anomalia é a hora do processamento).</summary>
    public DateTime DataHoraLeitura { get; set; }

    /// <summary>JSON de <c>DetalheTecnicoGravado</c>.</summary>
    public string DetalheJson { get; set; } = "";
}
