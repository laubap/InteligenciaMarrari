namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 43 (G0 parte 2): quais regras por tag estão ligadas para cada
/// cliente, e quais tags nunca podem ser entrada da IA no cliente.
///
/// Junta as chaves <c>AnomalyDetection:ValorCongelado</c>, <c>:ContadorVida</c>,
/// <c>:EstadoEquipamento</c>, <c>:FaixaValida</c> e, pela BACKLOG 44,
/// <c>:BalancoMassa</c> (todas desligadas por padrão) e a lista <c>AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente</c>.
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
    private readonly OperationalRegimeForbiddenTagsOptions _proibidas;

    public RegrasTagChaves(
        ValorCongeladoOptions? valorCongelado = null,
        ContadorVidaOptions? contadorVida = null,
        EstadoEquipamentoOptions? estadoEquipamento = null,
        FaixaValidaOptions? faixaValida = null,
        OperationalRegimeForbiddenTagsOptions? proibidas = null,
        BalancoMassaOptions? balancoMassa = null)
    {
        _valorCongelado = valorCongelado ?? new ValorCongeladoOptions();
        _contadorVida = contadorVida ?? new ContadorVidaOptions();
        _estadoEquipamento = estadoEquipamento ?? new EstadoEquipamentoOptions();
        _faixaValida = faixaValida ?? new FaixaValidaOptions();
        _proibidas = proibidas ?? new OperationalRegimeForbiddenTagsOptions();
        _balancoMassa = balancoMassa ?? new BalancoMassaOptions();
    }

    /// <summary>Todas as chaves desligadas (o padrão).</summary>
    public static RegrasTagChaves Desligadas { get; } = new();

    public bool ValorCongeladoPara(string? clienteId) => _valorCongelado.EstaHabilitadoPara(clienteId);

    public bool ContadorVidaPara(string? clienteId) => _contadorVida.EstaHabilitadoPara(clienteId);

    public bool EstadoEquipamentoPara(string? clienteId) => _estadoEquipamento.EstaHabilitadoPara(clienteId);

    public bool FaixaValidaPara(string? clienteId) => _faixaValida.EstaHabilitadoPara(clienteId);

    /// <summary>BACKLOG 44.</summary>
    public bool BalancoMassaPara(string? clienteId) => _balancoMassa.EstaHabilitadoPara(clienteId);

    /// <summary>Opções do balanço de massa (padrões de janela e persistência para a busca das vazões).</summary>
    public BalancoMassaOptions BalancoMassa => _balancoMassa;

    public bool AlgumaPara(string? clienteId) =>
        ValorCongeladoPara(clienteId) || ContadorVidaPara(clienteId) ||
        EstadoEquipamentoPara(clienteId) || FaixaValidaPara(clienteId) ||
        BalancoMassaPara(clienteId);

    public bool TagProibida(string? clienteId, string? tagName) =>
        _proibidas.IsForbidden(clienteId, tagName);
}
