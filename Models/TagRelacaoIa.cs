/// <summary>
/// BACKLOG 45: relação entre tags. A tag da linha é a tag PREVISTA; as tags
/// de entrada e os coeficientes ficam em <see cref="Entradas"/>.
///
/// Por minuto, <c>previsto = Intercepto + Σ coeficiente × entrada</c>. O
/// desvio é a média de (real − previsto) em <see cref="JanelaMinutos"/>
/// minutos, todos com as tags presentes e na <see cref="CondicaoEstado"/>.
/// Quando |desvio| passa de <see cref="ToleranciaDesvio"/> em
/// <see cref="PersistenciaMinutos"/> avaliações seguidas, o detector (atrás da
/// chave <c>AnomalyDetection:RelacaoTags</c>, desligada por padrão) confirma.
///
/// Cadastro genérico, no estilo das tabelas da BACKLOG 43/44, mas com várias
/// linhas por tag (uma por condição de estado): único por cliente + tag +
/// <see cref="Nome"/>. Os valores vêm da calibração num período normal
/// aprovado (API, <c>api/relacoes-tags</c>), nunca de presets de teste. Toda
/// alteração guarda a linha anterior em <c>TagsRelacoesVersoesIa</c>
/// (<see cref="TagRelacaoVersaoIa"/>).
/// </summary>
public class TagRelacaoIa
{
    public int Id { get; set; }

    /// <summary>Cliente/tenant dono da configuração.</summary>
    public string ClienteId { get; set; } = "";

    /// <summary>Tag prevista, com a grafia de <see cref="TagIaConfig.TagName"/>.</summary>
    public string TagName { get; set; } = "";

    /// <summary>Nome da relação (único por cliente + tag), vai para a tela e para a mensagem.</summary>
    public string Nome { get; set; } = "";

    /// <summary>False = a linha fica guardada, mas a regra não se aplica.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>
    /// Entradas na sintaxe <c>tag=coeficiente;...</c>, com expoente opcional
    /// por entrada (<c>tag^2=coeficiente</c>, BACKLOG 46; ver
    /// <c>EntradasRelacaoMapa</c>).
    /// </summary>
    public string Entradas { get; set; } = "";

    /// <summary>Termo constante do previsto, na unidade da tag prevista.</summary>
    public double Intercepto { get; set; }

    /// <summary>σ robusto do resíduo de 1 minuto no período de calibração (&gt; 0).</summary>
    public double Sigma1Minuto { get; set; }

    /// <summary>
    /// Maior |desvio| médio aceito na janela, na unidade da tag prevista (&gt; 0):
    /// <see cref="Multiplicador"/> × σ robusto do desvio no período de calibração.
    /// </summary>
    public double ToleranciaDesvio { get; set; }

    /// <summary>Multiplicador de σ usado na calibração (&gt; 0; padrão genérico 6).</summary>
    public double Multiplicador { get; set; }

    /// <summary>
    /// Condição de estado na sintaxe <c>tag=valor;...</c> (ver
    /// <c>CondicaoEstadoMapa</c>). Nula = a relação vale em qualquer estado.
    /// </summary>
    public string? CondicaoEstado { get; set; }

    /// <summary>Janela da média do desvio, em minutos. Nulo = padrão da chave.</summary>
    public int? JanelaMinutos { get; set; }

    /// <summary>Avaliações seguidas fora da tolerância para confirmar. Nulo = padrão da chave.</summary>
    public int? PersistenciaMinutos { get; set; }

    /// <summary>Período normal usado na calibração (horário local, recorte [início, fim)).</summary>
    public DateTime? PeriodoInicio { get; set; }

    public DateTime? PeriodoFim { get; set; }

    /// <summary>Minutos usados na calibração.</summary>
    public int? Pontos { get; set; }

    /// <summary>R² do ajuste no período de calibração.</summary>
    public double? R2 { get; set; }

    /// <summary>Simulação (prévia) aplicada; nula quando a linha veio de outro caminho.</summary>
    public string? SimulacaoId { get; set; }

    /// <summary>
    /// BACKLOG 46 (T46.1): constante de tempo da resposta, em minutos (1 a 2000).
    /// Com valor, o previsto anda <c>1/τ</c> do caminho até o equilíbrio a cada
    /// minuto (relação dinâmica, avaliada a partir da T46.2). Nula = relação
    /// estática (o previsto é o próprio equilíbrio), como na BACKLOG 45.
    /// </summary>
    public double? TauMinutos { get; set; }

    /// <summary>
    /// BACKLOG 46: sentido da regra de descontinuidade do dado (um dos valores
    /// de <see cref="SentidoDescontinuidadeRelacao"/>; validado no código, sem
    /// CHECK). Só com <see cref="TauMinutos"/>. Nulo = regra desligada.
    /// </summary>
    public string? SentidoDescontinuidade { get; set; }

    /// <summary>
    /// BACKLOG 46: passo de 1 min além de <c>MultiplicadorDescontinuidade ×
    /// Sigma1Minuto</c>, no sentido cadastrado, é descontinuidade (&gt; 0).
    /// Só com <see cref="SentidoDescontinuidade"/>. Nulo = padrão da chave.
    /// </summary>
    public double? MultiplicadorDescontinuidade { get; set; }

    /// <summary>Equipamento (mesmo cliente), opcional: o nome vai para a mensagem.</summary>
    public int? EquipamentoIaId { get; set; }

    public EquipamentoIa? EquipamentoIa { get; set; }

    /// <summary>Origem dos valores ou pendência.</summary>
    public string? Observacao { get; set; }

    public DateTime DataCriacao { get; set; } = DateTime.UtcNow;

    public DateTime? DataAtualizacao { get; set; }
}

/// <summary>
/// BACKLOG 46: valores de <see cref="TagRelacaoIa.SentidoDescontinuidade"/>
/// (forma canônica em minúsculas). Validados no código, sem CHECK no banco
/// (como em <see cref="OrigemVersaoRelacao"/>).
/// </summary>
public static class SentidoDescontinuidadeRelacao
{
    /// <summary>Só a queda dispara (o processo não consegue cair tão rápido; ex.: temperatura).</summary>
    public const string Queda = "queda";

    /// <summary>Só a subida dispara.</summary>
    public const string Subida = "subida";

    /// <summary>Os dois sentidos disparam.</summary>
    public const string Ambos = "ambos";

    public static bool EhValido(string? sentido) =>
        sentido is Queda or Subida or Ambos;
}
