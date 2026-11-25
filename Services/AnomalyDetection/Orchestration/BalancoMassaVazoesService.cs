using IAApi.Services.AnomalyDetection.RegrasTag;

namespace IAApi.Services.AnomalyDetection.Orchestration;

/// <summary>
/// BACKLOG 44: busca o histórico das vazões de um balanço de massa para a
/// leitura do nível que está sendo avaliada.
///
/// Uma consulta <see cref="IHistoricoService.BuscarHistoricoPorPeriodo"/> por
/// vazão, só no trecho que o detector usa: de
/// <c>agora − (janela + persistência + 1) min</c> até <c>agora</c>.
///
/// Causalidade: nenhum ponto depois da hora da leitura entra, com ou sem
/// <c>AnomalyDetection:HistoricoCausal</c>. O trecho termina em <c>agora</c>
/// e os pontos posteriores são descartados aqui (defesa extra). O ponto do
/// próprio minuto da leitura é a vazão daquele minuto e entra, como a leitura
/// do nível entra pelo valor atual da requisição.
///
/// Falha na busca ⇒ a regra segue sem as vazões, com o motivo em
/// <see cref="RegraBalancoMassa.FalhaVazoes"/>, e o detector fica não
/// aplicável. A avaliação da tag nunca é derrubada.
/// </summary>
public sealed class BalancoMassaVazoesService
{
    private readonly IHistoricoService _historico;
    private readonly BalancoMassaOptions _padroes;

    public BalancoMassaVazoesService(
        IHistoricoService historico,
        RegrasTagChaves? chaves = null)
    {
        ArgumentNullException.ThrowIfNull(historico);
        _historico = historico;
        _padroes = (chaves ?? RegrasTagChaves.Desligadas).BalancoMassa;
    }

    /// <summary>
    /// Devolve as mesmas regras com as vazões do balanço preenchidas. Sem
    /// balanço nas regras, devolve o mesmo objeto sem nenhuma consulta.
    /// </summary>
    public RegrasTagEntrada? Completar(
        RegrasTagEntrada? regras,
        string clienteId,
        string tagName,
        DateTime agora)
    {
        if (regras?.BalancoMassa is not { } balanco)
            return regras;

        var janela = balanco.JanelaMinutos ?? _padroes.JanelaMinutosPadrao;
        var persistencia = balanco.PersistenciaMinutos ?? _padroes.PersistenciaMinutosPadrao;
        var inicio = agora.AddMinutes(-(janela + persistencia + 1));

        try
        {
            var vazoes = new Dictionary<string, IReadOnlyList<HistoricoDetectorPoint>>(StringComparer.OrdinalIgnoreCase);
            foreach (var fluxo in balanco.Fluxos.Fluxos)
            {
                var pontos = _historico.BuscarHistoricoPorPeriodo(clienteId, fluxo.Tag, inicio, agora)
                             ?? throw new InvalidOperationException($"histórico nulo para a vazão {fluxo.Tag}.");
                vazoes[fluxo.Tag] = pontos
                    .Where(p => p is not null && p.DataHora >= inicio && p.DataHora <= agora)
                    .OrderBy(p => p.DataHora)
                    .Select(p => new HistoricoDetectorPoint { DataHora = p.DataHora, Valor = p.Valor })
                    .ToList();
            }

            return regras with { BalancoMassa = balanco with { Vazoes = vazoes, FalhaVazoes = null } };
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"BALANCO DE MASSA: VAZOES NAO LIDAS (regra nao aplicada) Cliente={clienteId} Tag={tagName} Erro={ex.Message}");
            return regras with { BalancoMassa = balanco with { Vazoes = null, FalhaVazoes = ex.Message } };
        }
    }
}
