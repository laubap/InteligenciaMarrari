using IAApi.Services.AnomalyDetection.RegrasTag;

namespace IAApi.Services.AnomalyDetection.Orchestration;

/// <summary>
/// Busca, para a leitura que está sendo avaliada, o histórico das outras tags
/// que as regras da tag usam:
/// <list type="bullet">
///   <item>BACKLOG 44: as vazões do balanço de massa (a tag é o nível);</item>
///   <item>BACKLOG 45: as entradas e as tags da condição de cada relação entre
///   tags (a tag é a prevista). Cada tag é buscada uma vez, mesmo que várias
///   relações a usem.</item>
/// </list>
/// (Chamado <c>BalancoMassaVazoesService</c> até a BACKLOG 45; o caminho do
/// balanço não mudou.)
///
/// Uma consulta <see cref="IHistoricoService.BuscarHistoricoPorPeriodo"/> por
/// tag, só no trecho que o detector usa: de <c>agora − (janela + persistência
/// + 1) min</c> (balanço) ou <c>agora − (janela + persistência) min</c>
/// (relação, maior janela e persistência entre as relações) até <c>agora</c>.
///
/// Causalidade: nenhum ponto depois da hora da leitura entra, com ou sem
/// <c>AnomalyDetection:HistoricoCausal</c>. O trecho termina em <c>agora</c>
/// e os pontos posteriores são descartados aqui (defesa extra). O ponto do
/// próprio minuto da leitura entra, como a leitura da tag entra pelo valor
/// atual da requisição.
///
/// Falha na busca ⇒ a regra segue sem as séries, com o motivo
/// (<see cref="RegraBalancoMassa.FalhaVazoes"/>,
/// <see cref="RegraRelacaoTags.FalhaSeries"/>), e o detector fica não
/// aplicável. A avaliação da tag nunca é derrubada.
/// </summary>
public sealed class SeriesRegrasService
{
    private readonly IHistoricoService _historico;
    private readonly BalancoMassaOptions _padroesBalanco;
    private readonly RelacaoTagsOptions _padroesRelacao;

    public SeriesRegrasService(
        IHistoricoService historico,
        RegrasTagChaves? chaves = null)
    {
        ArgumentNullException.ThrowIfNull(historico);
        _historico = historico;
        var regras = chaves ?? RegrasTagChaves.Desligadas;
        _padroesBalanco = regras.BalancoMassa;
        _padroesRelacao = regras.RelacaoTags;
    }

    /// <summary>True se as regras têm balanço ou relação (há séries a buscar).</summary>
    public static bool PrecisaDeSeries(RegrasTagEntrada? regras) =>
        regras is not null && (regras.BalancoMassa is not null || regras.Relacoes.Count > 0);

    /// <summary>
    /// Devolve as mesmas regras com as séries preenchidas. Sem balanço nem
    /// relação nas regras, devolve o mesmo objeto sem nenhuma consulta.
    /// </summary>
    public RegrasTagEntrada? Completar(
        RegrasTagEntrada? regras,
        string clienteId,
        string tagName,
        DateTime agora)
    {
        if (!PrecisaDeSeries(regras))
            return regras;

        var resultado = regras!;
        if (resultado.BalancoMassa is not null)
            resultado = CompletarBalanco(resultado, clienteId, tagName, agora);
        if (resultado.Relacoes.Count > 0)
            resultado = CompletarRelacoes(resultado, clienteId, tagName, agora);
        return resultado;
    }

    /// <summary>BACKLOG 44: igual ao <c>BalancoMassaVazoesService.Completar</c> de antes.</summary>
    private RegrasTagEntrada CompletarBalanco(
        RegrasTagEntrada regras,
        string clienteId,
        string tagName,
        DateTime agora)
    {
        var balanco = regras.BalancoMassa!;
        var janela = balanco.JanelaMinutos ?? _padroesBalanco.JanelaMinutosPadrao;
        var persistencia = balanco.PersistenciaMinutos ?? _padroesBalanco.PersistenciaMinutosPadrao;
        var inicio = agora.AddMinutes(-(janela + persistencia + 1));

        try
        {
            var vazoes = Buscar(clienteId, balanco.Fluxos.Fluxos.Select(f => f.Tag), inicio, agora, "a vazão");
            return regras with { BalancoMassa = balanco with { Vazoes = vazoes, FalhaVazoes = null } };
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"BALANCO DE MASSA: VAZOES NAO LIDAS (regra nao aplicada) Cliente={clienteId} Tag={tagName} Erro={ex.Message}");
            return regras with { BalancoMassa = balanco with { Vazoes = null, FalhaVazoes = ex.Message } };
        }
    }

    /// <summary>BACKLOG 45: entradas e condição de todas as relações da tag, cada tag uma vez.</summary>
    private RegrasTagEntrada CompletarRelacoes(
        RegrasTagEntrada regras,
        string clienteId,
        string tagName,
        DateTime agora)
    {
        // BACKLOG 46 (T46.2): relação dinâmica busca também o aquecimento do
        // previsto (e 1 minuto antes, para o passo do primeiro minuto).
        var minutos = regras.Relacoes.Max(r =>
            (r.JanelaMinutos ?? _padroesRelacao.JanelaMinutosPadrao) +
            (r.PersistenciaMinutos ?? _padroesRelacao.PersistenciaMinutosPadrao) +
            (r.TauMinutos is { } tau ? _padroesRelacao.MinutosAquecimento(tau) + 1 : 0));
        var inicio = agora.AddMinutes(-minutos);
        var tags = regras.Relacoes.SelectMany(r => r.TagsAuxiliares).Distinct(StringComparer.OrdinalIgnoreCase);

        try
        {
            var series = Buscar(clienteId, tags, inicio, agora, "a tag");
            return regras with
            {
                Relacoes = regras.Relacoes
                    .Select(r => r with
                    {
                        Series = r.TagsAuxiliares.ToDictionary(t => t, t => series[t], StringComparer.OrdinalIgnoreCase),
                        FalhaSeries = null
                    })
                    .ToList()
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"RELACAO ENTRE TAGS: SERIES NAO LIDAS (regra nao aplicada) Cliente={clienteId} Tag={tagName} Erro={ex.Message}");
            return regras with
            {
                Relacoes = regras.Relacoes.Select(r => r with { Series = null, FalhaSeries = ex.Message }).ToList()
            };
        }
    }

    private Dictionary<string, IReadOnlyList<HistoricoDetectorPoint>> Buscar(
        string clienteId,
        IEnumerable<string> tags,
        DateTime inicio,
        DateTime agora,
        string papel)
    {
        var series = new Dictionary<string, IReadOnlyList<HistoricoDetectorPoint>>(StringComparer.OrdinalIgnoreCase);
        foreach (var tag in tags)
        {
            if (series.ContainsKey(tag))
                continue;
            var pontos = _historico.BuscarHistoricoPorPeriodo(clienteId, tag, inicio, agora)
                         ?? throw new InvalidOperationException($"histórico nulo para {papel} {tag}.");
            series[tag] = pontos
                .Where(p => p is not null && p.DataHora >= inicio && p.DataHora <= agora)
                .OrderBy(p => p.DataHora)
                .Select(p => new HistoricoDetectorPoint { DataHora = p.DataHora, Valor = p.Valor })
                .ToList();
        }

        return series;
    }
}
