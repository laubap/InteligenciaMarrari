/// <summary>
/// BACKLOG 44: balanço de massa de um reservatório. A tag da linha é o nível;
/// as vazões que entram e saem ficam em <see cref="Fluxos"/>.
///
/// Por minuto, o nível previsto varia
/// <c>Coeficiente × Σ(fator × vazão) + Vies</c>. Quando o nível cai mais do
/// que isso, em média, por mais de <see cref="ToleranciaDeficit"/> durante
/// <see cref="PersistenciaMinutos"/> avaliações seguidas, o detector (atrás da
/// chave <c>AnomalyDetection:BalancoMassa:Habilitado</c>, desligada por
/// padrão) confirma a anomalia.
///
/// Cadastro genérico, no estilo das tabelas da BACKLOG 43: uma linha por
/// cliente + tag. Os valores vêm da documentação do equipamento (área do
/// reservatório, escalas dos instrumentos) e do ruído de um período normal
/// aprovado, nunca de presets de teste.
/// </summary>
public class TagBalancoMassaIa
{
    public int Id { get; set; }

    /// <summary>Cliente/tenant dono da configuração.</summary>
    public string ClienteId { get; set; } = "";

    /// <summary>Tag do nível, com a grafia de <see cref="TagIaConfig.TagName"/>.</summary>
    public string TagName { get; set; } = "";

    /// <summary>False = a linha fica guardada, mas a regra não se aplica.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>
    /// Vazões do balanço na sintaxe <c>tag=fator;tag=fator</c> (ver
    /// <c>FluxosBalancoMapa</c>): fator + para entrada, − para saída.
    /// </summary>
    public string Fluxos { get; set; } = "";

    /// <summary>
    /// Unidades de nível por (unidade de vazão × minuto). Obrigatório, &gt; 0.
    /// Vem da física (área do reservatório e escalas) e é conferido com dados.
    /// </summary>
    public double Coeficiente { get; set; }

    /// <summary>Unidades de nível por minuto somadas ao previsto (padrão 0).</summary>
    public double Vies { get; set; }

    /// <summary>
    /// Quanto o nível pode cair além do previsto, em média por minuto na
    /// janela, antes de contar como déficit (unidades de nível/min, &gt; 0).
    /// </summary>
    public double ToleranciaDeficit { get; set; }

    /// <summary>
    /// Maior |real − previsto| aceito num passo de 1 minuto. Acima disso a
    /// leitura é tratada como descontinuidade de medição e o detector fica
    /// não aplicável enquanto o passo estiver na janela. Nulo = sem a regra.
    /// </summary>
    public double? SaltoMaximoPorMinuto { get; set; }

    /// <summary>Janela da média do déficit, em minutos. Nulo = padrão da chave.</summary>
    public int? JanelaMinutos { get; set; }

    /// <summary>Avaliações seguidas com déficit para confirmar. Nulo = padrão da chave.</summary>
    public int? PersistenciaMinutos { get; set; }

    /// <summary>Nível abaixo do qual o balanço não é avaliado (unidade da tag). Nulo = sem limite.</summary>
    public double? NivelMinimoAplicavel { get; set; }

    /// <summary>
    /// Nível acima do qual o balanço não é avaliado (por exemplo, o extravasor),
    /// na unidade da tag. Nulo = sem limite.
    /// </summary>
    public double? NivelMaximoAplicavel { get; set; }

    /// <summary>Reservatório (mesmo cliente), opcional: o nome vai para a mensagem.</summary>
    public int? EquipamentoIaId { get; set; }

    public EquipamentoIa? EquipamentoIa { get; set; }

    /// <summary>Origem dos valores ou pendência (por exemplo, "a confirmar").</summary>
    public string? Observacao { get; set; }

    public DateTime DataCriacao { get; set; } = DateTime.UtcNow;

    public DateTime? DataAtualizacao { get; set; }
}
