/// <summary>
/// BACKLOG 43 (G0): declara que uma tag indica o estado de um equipamento
/// (<see cref="EquipamentoIa"/>) e quais valores desse estado são anômalos.
/// Cada equipamento tem a sua própria lista.
///
/// Cadastro genérico, no estilo de <see cref="TagRegimeOperacionalIa"/>: uma
/// linha por cliente + tag. Nada aqui executa detecção; o detector entra na
/// parte 2 da G0, atrás da chave <c>AnomalyDetection:EstadoEquipamento:Habilitado</c>
/// (desligada por padrão).
/// </summary>
public class TagEstadoEquipamentoIa
{
    public int Id { get; set; }

    /// <summary>Cliente/tenant dono da configuração.</summary>
    public string ClienteId { get; set; } = "";

    /// <summary>Tag de estado, com a grafia de <see cref="TagIaConfig.TagName"/>.</summary>
    public string TagName { get; set; } = "";

    /// <summary>False = a linha fica guardada, mas a regra não se aplica.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>Equipamento cujo estado a tag indica (mesmo cliente). O nome vai para a mensagem.</summary>
    public int EquipamentoIaId { get; set; }

    public EquipamentoIa? EquipamentoIa { get; set; }

    /// <summary>
    /// Valores anômalos e o rótulo de cada um, na sintaxe
    /// <c>valor=rótulo;valor=rótulo</c> (ver <c>EstadosAnomalosMapa</c>).
    /// </summary>
    public string EstadosAnomalos { get; set; } = "";

    /// <summary>
    /// T45.5: rótulos de todos os valores do estado (não só os anômalos), na
    /// mesma sintaxe <c>valor=rótulo;valor=rótulo</c>, para a tela mostrar
    /// "equipamento = rótulo" em vez do número. Opcional (nulo = sem rótulos).
    /// Só descritivo: a detecção não lê esta coluna.
    /// </summary>
    public string? RotulosEstados { get; set; }

    /// <summary>Tolerância numérica para casar a leitura com um valor da lista (como no regime).</summary>
    public double ToleranciaEstado { get; set; } = 0.001;

    /// <summary>Origem do valor ou pendência (por exemplo, "a confirmar").</summary>
    public string? Observacao { get; set; }

    public DateTime DataCriacao { get; set; } = DateTime.UtcNow;

    public DateTime? DataAtualizacao { get; set; }
}
