namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 43 (G0 parte 2): quais regras por tag estão ligadas para cada
/// cliente, e quais tags nunca podem ser entrada da IA no cliente.
///
/// Junta as chaves <c>AnomalyDetection:ValorCongelado</c>, <c>:ContadorVida</c>,
/// <c>:EstadoEquipamento</c>, <c>:FaixaValida</c> e, pela BACKLOG 44,
/// <c>:BalancoMassa</c> e, pela BACKLOG 45, <c>:RelacaoTags</c> (todas desligadas por padrão) e a lista <c>AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente</c>.
/// Com tudo desligado, o <c>PredictionContextLoader</c> não faz nenhuma
/// consulta às tabelas de regra.
/// </summary>
public sealed class RegrasTagChaves
{
    private readonly ValorCongeladoOptions _valorCongelado;
    private readonly ContadorVidaOptions _contadorVida;
    private readonly EstadoEquipamentoOptions _estadoEquipamento;
    private readonly FaixaValidaOptions _faixaValida;
    private readonly BalancoMassaOptions _balancoMassa;
    private readonly RelacaoTagsOptions _relacaoTags;
    private readonly OperationalRegimeForbiddenTagsOptions _proibidas;

    public RegrasTagChaves(
        ValorCongeladoOptions? valorCongelado = null,
        ContadorVidaOptions? contadorVida = null,
        EstadoEquipamentoOptions? estadoEquipamento = null,
        FaixaValidaOptions? faixaValida = null,
        OperationalRegimeForbiddenTagsOptions? proibidas = null,
        BalancoMassaOptions? balancoMassa = null,
        RelacaoTagsOptions? relacaoTags = null)
    {
        _valorCongelado = valorCongelado ?? new ValorCongeladoOptions();
        _contadorVida = contadorVida ?? new ContadorVidaOptions();
        _estadoEquipamento = estadoEquipamento ?? new EstadoEquipamentoOptions();
        _faixaValida = faixaValida ?? new FaixaValidaOptions();
        _proibidas = proibidas ?? new OperationalRegimeForbiddenTagsOptions();
        _balancoMassa = balancoMassa ?? new BalancoMassaOptions();
        _relacaoTags = relacaoTags ?? new RelacaoTagsOptions();
    }

    /// <summary>Todas as chaves desligadas (o padrão).</summary>
    public static RegrasTagChaves Desligadas { get; } = new();

    public bool ValorCongeladoPara(string? clienteId) => _valorCongelado.EstaHabilitadoPara(clienteId);

    /// <summary>Opções do valor congelado (padrões que valem quando o ajuste da tag é nulo).</summary>
    public ValorCongeladoOptions ValorCongelado => _valorCongelado;

    public bool ContadorVidaPara(string? clienteId) => _contadorVida.EstaHabilitadoPara(clienteId);

    /// <summary>Opções do contador de vida, do estado e da faixa (para o painel da IA).</summary>
    public ContadorVidaOptions ContadorVida => _contadorVida;

    public EstadoEquipamentoOptions EstadoEquipamento => _estadoEquipamento;

    public FaixaValidaOptions FaixaValida => _faixaValida;

    public bool EstadoEquipamentoPara(string? clienteId) => _estadoEquipamento.EstaHabilitadoPara(clienteId);

    public bool FaixaValidaPara(string? clienteId) => _faixaValida.EstaHabilitadoPara(clienteId);

    /// <summary>BACKLOG 44.</summary>
    public bool BalancoMassaPara(string? clienteId) => _balancoMassa.EstaHabilitadoPara(clienteId);

    /// <summary>Opções do balanço de massa (padrões de janela e persistência para a busca das vazões).</summary>
    public BalancoMassaOptions BalancoMassa => _balancoMassa;

    /// <summary>BACKLOG 45.</summary>
    public bool RelacaoTagsPara(string? clienteId) => _relacaoTags.EstaHabilitadoPara(clienteId);

    /// <summary>Opções da relação entre tags (padrões de janela e persistência para a busca das séries).</summary>
    public RelacaoTagsOptions RelacaoTags => _relacaoTags;

    public bool AlgumaPara(string? clienteId) =>
        ValorCongeladoPara(clienteId) || ContadorVidaPara(clienteId) ||
        EstadoEquipamentoPara(clienteId) || FaixaValidaPara(clienteId) ||
        BalancoMassaPara(clienteId) || RelacaoTagsPara(clienteId);

    public bool TagProibida(string? clienteId, string? tagName) =>
        _proibidas.IsForbidden(clienteId, tagName);
}
