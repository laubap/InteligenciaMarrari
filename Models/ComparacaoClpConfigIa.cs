/// <summary>
/// Comparação IA × alarmes do CLP de um cliente (seção <c>comparacaoClp</c> do arquivo técnico): tags de
/// alarme do CLP, janela do par, tabela de códigos e limites do CLP por tag. Uma linha por cliente, gravada
/// pela importação técnica. Só a tela IA × CLP lê; a detecção não lê esta tabela.
/// </summary>
public class ComparacaoClpConfigIa
{
    public int Id { get; set; }

    public string ClienteId { get; set; } = "";

    /// <summary>JSON de <c>ComparacaoClpConfig</c>, com as tags na grafia do banco.</summary>
    public string Conteudo { get; set; } = "";

    public DateTime DataAtualizacao { get; set; }
}
