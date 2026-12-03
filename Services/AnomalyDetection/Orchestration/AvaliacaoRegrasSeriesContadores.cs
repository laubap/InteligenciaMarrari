using System.Collections.Concurrent;
using System.Globalization;
using IAApi.Services.AnomalyDetection.RegrasTag;

namespace IAApi.Services.AnomalyDetection.Orchestration;

/// <summary>
/// Situação de uma regra que depende de séries de outras tags (relação entre
/// tags ou balanço de massa) numa tag, desde que a API subiu.
/// </summary>
/// <param name="Detector">Nome do detector ("Relação entre tags" ou "Balanço de massa").</param>
/// <param name="Avaliadas">Leituras em que o detector foi aplicável (a regra rodou).</param>
/// <param name="NaoAvaliaveis">Leituras em que a tag tinha a regra e o detector não foi aplicável.</param>
/// <param name="UltimaLeitura">Hora da última leitura que passou pelo contador.</param>
/// <param name="UltimaFoiAvaliada">Se a última leitura foi avaliada.</param>
/// <param name="UltimaAvaliacao">Hora da última leitura avaliada (nula se nunca).</param>
/// <param name="UltimaNaoAvaliavel">Hora da última leitura não avaliável (nula se nunca).</param>
/// <param name="UltimoMotivo">Código do motivo da última não avaliável (<c>DetectorDiagnosticReasonCodes</c>).</param>
/// <param name="UltimoDetalhe">Explicação do detector na última não avaliável.</param>
/// <param name="RelacoesCadastradas">Relações da tag (só relação; balanço = nulo).</param>
/// <param name="RelacoesAplicaveisNaUltima">Relações aplicáveis na última avaliada (só relação).</param>
public sealed record AvaliacaoRegraSeriesSituacao(
    string ClienteId,
    string TagName,
    string Detector,
    long Avaliadas,
    long NaoAvaliaveis,
    DateTime UltimaLeitura,
    bool UltimaFoiAvaliada,
    DateTime? UltimaAvaliacao,
    DateTime? UltimaNaoAvaliavel,
    string? UltimoMotivo,
    string? UltimoDetalhe,
    int? RelacoesCadastradas,
    int? RelacoesAplicaveisNaUltima);

/// <summary>Corpo do GET api/relacoes-tags/{cliente}/status (contrato da tela).</summary>
public sealed record StatusRegrasSeries(string Desde, IReadOnlyList<ItemStatusRegraSeries> Itens);

/// <summary>Um item do status: uma tag prevista com relação, ou o nível de um balanço.</summary>
public sealed record ItemStatusRegraSeries(
    string Tipo,
    string TagPrevista,
    long Avaliadas,
    long NaoAvaliaveis,
    string? UltimaAvaliacao,
    string? UltimoResultado,
    string? UltimoMotivo,
    string? UltimoDetalhe,
    int RelacoesAplicaveis,
    int RelacoesTotal);

/// <summary>
/// BACKLOG 41.B: contadores em memória e log de "avaliada / não avaliável
/// (motivo)" das regras de relação entre tags e de balanço de massa, por
/// cliente, tag e detector — para confirmar ao vivo que elas rodam (com o
/// fim exclusivo do Bridge, a série das outras tags não tem o minuto da
/// leitura e a regra nunca é avaliada).
///
/// Só lê o resultado dos detectores depois da decisão: não muda a decisão.
/// Só conta tags que têm a regra cadastrada. Uma relação por detector: a
/// tag com várias relações (TAG25) é contada uma vez por leitura, como o
/// detector responde (aplicável se alguma relação foi), com o número de
/// relações aplicáveis.
///
/// Singleton; zera quando a API reinicia.
/// </summary>
public sealed class AvaliacaoRegrasSeriesContadores
{
    public const string DetectorRelacao = RelacaoTagsDetector.NomeDetector;
    public const string DetectorBalanco = BalancoMassaDetector.NomeDetector;

    /// <summary>Motivo quando a tag tem a regra mas o detector não aparece no resultado.</summary>
    public const string MotivoDetectorAusente = "DetectorAusenteDoResultado";

    private readonly ConcurrentDictionary<(string Cliente, string Tag, string Detector), Estado> _estados = new();

    /// <summary>
    /// Uma linha de log por leitura (padrão). O replay desliga e imprime só o
    /// resumo.
    /// </summary>
    public bool LogarCadaAvaliacao { get; init; } = true;

    /// <summary>Quando os contadores começaram (a API ligou). Horário local.</summary>
    public DateTime Desde { get; init; } = DateTime.Now;

    /// <summary>
    /// GET api/relacoes-tags/{cliente}/status: um item por tag e regra
    /// (relação ou balanço) do cliente, no contrato da tela (datas locais,
    /// sem fuso). Motivo e detalhe só quando a última leitura foi não
    /// avaliável. Balanço: 1 de 1 aplicável quando avaliado.
    /// </summary>
    public StatusRegrasSeries Status(string clienteId) =>
        new(
            Texto(Desde)!,
            Situacoes()
                .Where(s => string.Equals(s.ClienteId, clienteId, StringComparison.OrdinalIgnoreCase))
                .Select(s =>
                {
                    var balanco = s.Detector == DetectorBalanco;
                    var total = balanco ? 1 : s.RelacoesCadastradas ?? 0;
                    var aplicaveis = !s.UltimaFoiAvaliada ? 0 : balanco ? 1 : s.RelacoesAplicaveisNaUltima ?? total;
                    return new ItemStatusRegraSeries(
                        balanco ? "balanco" : "relacao",
                        s.TagName,
                        s.Avaliadas,
                        s.NaoAvaliaveis,
                        Texto(s.UltimaLeitura),
                        s.UltimaFoiAvaliada ? "avaliada" : "nao_avaliavel",
                        s.UltimaFoiAvaliada ? null : s.UltimoMotivo,
                        s.UltimaFoiAvaliada ? null : s.UltimoDetalhe,
                        aplicaveis,
                        total);
                })
                .ToList());

    private static string? Texto(DateTime? instante) =>
        instante?.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>
    /// Registra a leitura para cada regra de séries que a tag tem. Não lança.
    /// </summary>
    public void Registrar(
        string clienteId,
        string tagName,
        DateTime dataHoraLeitura,
        RegrasTagEntrada? regras,
        IReadOnlyCollection<DetectorDebugItem>? detalhes)
    {
        if (regras is null)
            return;

        if (regras.Relacoes.Count > 0)
            Registrar(clienteId, tagName, dataHoraLeitura, DetectorRelacao, regras.Relacoes.Count, detalhes);
        if (regras.BalancoMassa is not null)
            Registrar(clienteId, tagName, dataHoraLeitura, DetectorBalanco, null, detalhes);
    }

    /// <summary>Fotografia dos contadores, ordenada por cliente, tag e detector.</summary>
    public IReadOnlyList<AvaliacaoRegraSeriesSituacao> Situacoes() =>
        _estados
            .Select(par => par.Value.Fotografia(par.Key.Cliente, par.Key.Tag, par.Key.Detector))
            .OrderBy(s => s.ClienteId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.TagName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Detector, StringComparer.Ordinal)
            .ToList();

    /// <summary>Uma linha por situação, no formato do log.</summary>
    public static string Resumo(AvaliacaoRegraSeriesSituacao s) =>
        $"{Prefixo(s.Detector)}: RESUMO Cliente={s.ClienteId} Tag={s.TagName} " +
        $"avaliadas={s.Avaliadas} nao_avaliaveis={s.NaoAvaliaveis} " +
        $"ultima_avaliada={Hora(s.UltimaAvaliacao)} ultima_nao_avaliavel={Hora(s.UltimaNaoAvaliavel)} " +
        $"ultimo_motivo={s.UltimoMotivo ?? "-"}" +
        (s.UltimoDetalhe is null ? "" : $" ultimo_detalhe=\"{s.UltimoDetalhe}\"");

    private void Registrar(
        string clienteId,
        string tagName,
        DateTime dataHoraLeitura,
        string detector,
        int? relacoesCadastradas,
        IReadOnlyCollection<DetectorDebugItem>? detalhes)
    {
        var item = detalhes?.FirstOrDefault(d => string.Equals(d.Nome, detector, StringComparison.Ordinal));
        var avaliada = item?.Aplicavel == true;
        var motivo = avaliada
            ? null
            : item?.NonApplicabilityReasonCode ?? item?.ExecutionReasonCode ?? MotivoDetectorAusente;
        var detalhe = avaliada ? null : item?.Explicacao;
        int? aplicaveis = relacoesCadastradas is null || !avaliada
            ? null
            : item!.Metricas.TryGetValue("relacoesAplicaveis", out var n) ? (int)n : null;

        var estado = _estados.GetOrAdd((clienteId, tagName, detector), _ => new Estado(relacoesCadastradas));
        long avaliadas, naoAvaliaveis;
        lock (estado)
        {
            estado.UltimaLeitura = dataHoraLeitura;
            estado.UltimaFoiAvaliada = avaliada;
            estado.RelacoesCadastradas = relacoesCadastradas;
            if (avaliada)
            {
                estado.Avaliadas++;
                estado.UltimaAvaliacao = dataHoraLeitura;
                estado.RelacoesAplicaveisNaUltima = aplicaveis;
            }
            else
            {
                estado.NaoAvaliaveis++;
                estado.UltimaNaoAvaliavel = dataHoraLeitura;
                estado.UltimoMotivo = motivo;
                estado.UltimoDetalhe = detalhe;
            }

            avaliadas = estado.Avaliadas;
            naoAvaliaveis = estado.NaoAvaliaveis;
        }

        if (!LogarCadaAvaliacao)
            return;

        var leitura = dataHoraLeitura.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var total = $"Total: avaliadas={avaliadas} nao_avaliaveis={naoAvaliaveis}";
        if (avaliada)
        {
            var relacoes = relacoesCadastradas is null
                ? ""
                : $" Relacoes={(aplicaveis?.ToString(CultureInfo.InvariantCulture) ?? "?")}/{relacoesCadastradas}";
            Console.WriteLine(
                $"{Prefixo(detector)}: AVALIADA Cliente={clienteId} Tag={tagName} Leitura={leitura}{relacoes} " +
                $"Anomalia={(item!.VotouAnomalia ? "sim" : "nao")} {total}");
        }
        else
        {
            Console.WriteLine(
                $"{Prefixo(detector)}: NAO AVALIAVEL Cliente={clienteId} Tag={tagName} Leitura={leitura} " +
                $"Motivo={motivo} Detalhe=\"{detalhe ?? "-"}\" {total}");
        }
    }

    private static string Prefixo(string detector) =>
        detector == DetectorBalanco ? "BALANCO DE MASSA" : "RELACAO ENTRE TAGS";

    private static string Hora(DateTime? instante) =>
        instante?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "-";

    private sealed class Estado(int? relacoesCadastradas)
    {
        public long Avaliadas;
        public long NaoAvaliaveis;
        public DateTime UltimaLeitura;
        public bool UltimaFoiAvaliada;
        public DateTime? UltimaAvaliacao;
        public DateTime? UltimaNaoAvaliavel;
        public string? UltimoMotivo;
        public string? UltimoDetalhe;
        public int? RelacoesCadastradas = relacoesCadastradas;
        public int? RelacoesAplicaveisNaUltima;

        public AvaliacaoRegraSeriesSituacao Fotografia(string cliente, string tag, string detector)
        {
            lock (this)
            {
                return new AvaliacaoRegraSeriesSituacao(
                    cliente, tag, detector, Avaliadas, NaoAvaliaveis, UltimaLeitura, UltimaFoiAvaliada,
                    UltimaAvaliacao, UltimaNaoAvaliavel, UltimoMotivo, UltimoDetalhe,
                    RelacoesCadastradas, RelacoesAplicaveisNaUltima);
            }
        }
    }
}
