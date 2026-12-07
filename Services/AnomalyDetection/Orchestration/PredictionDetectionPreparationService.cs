using IAApi.Services.Diagnostics;
using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection.BehaviorProfiles.Runtime;
using Microsoft.Extensions.Options;

namespace IAApi.Services.AnomalyDetection.Orchestration;

public sealed class PredictionDetectionPreparationService
{
    private readonly PerformanceDiagnostics? _performanceDiagnostics;
    private readonly PredictionHistoryReuseOptions? _historyReuse;

    private readonly IHistoricoService _servicoHistorico;

    private readonly OperationalRegimeBaselineProvider?
        _operationalRegimeBaselineProvider;

    private readonly BehaviorRuntimeBaselineProvider?
        _behaviorRuntimeBaselineProvider;

    // P31: null ou Habilitado = false mantém o histórico como chegou.
    private readonly HistoricoCausalOptions? _historicoCausal;

    // Passo 0: só observa quando o regime cai no perfil global; null = sem contagem.
    private readonly RegimeBaselineContadores? _regimeContadores;

    public PredictionDetectionPreparationService(
        IHistoricoService servicoHistorico,
        OperationalRegimeBaselineProvider?
            operationalRegimeBaselineProvider = null,
        BehaviorRuntimeBaselineProvider?
            behaviorRuntimeBaselineProvider = null,
        PerformanceDiagnostics? performanceDiagnostics = null,
        PredictionHistoryReuseOptions? historyReuse = null,
        IOptions<HistoricoCausalOptions>? historicoCausal = null,
        RegimeBaselineContadores? regimeContadores = null)
    {
        _performanceDiagnostics = performanceDiagnostics;
        _regimeContadores = regimeContadores;
        _historyReuse = historyReuse;
        _historicoCausal = historicoCausal?.Value;

        _servicoHistorico =
            servicoHistorico;

        _operationalRegimeBaselineProvider =
            operationalRegimeBaselineProvider;

        _behaviorRuntimeBaselineProvider =
            behaviorRuntimeBaselineProvider;
    }

    public async Task<PredictionDetectionPreparationResult>
        PrepararAsync(
            AnomaliaRequest request,
            TagPerfilIa perfil,
            string tipoTag,
            DateTime dataHoraAtual,
            CancellationToken cancellationToken = default)
    {
        var historyStartedUtc = _historyReuse?.Enabled == true || _performanceDiagnostics?.Enabled == true
            ? DateTimeOffset.UtcNow : (DateTimeOffset?)null;
        DateTimeOffset? historyCompletedUtc = null;
        var historicoBruto =
            PerformanceDiagnostics.Measure(
            _performanceDiagnostics, request.ClienteId, request.TagName, "Preparation.History",
            () =>
            {
                var history = _servicoHistorico.BuscarHistorico(request.ClienteId, request.TagName, tipoTag);
                historyCompletedUtc = historyStartedUtc is not null ? DateTimeOffset.UtcNow : null;
                _performanceDiagnostics?.HistoryAcquisition("Fetched", historyStartedUtc,
                    historyCompletedUtc, history, dataHoraAtual);
                return history;
            });

        if (historicoBruto == null)
        {
            throw new Exception(
                $"O serviço de histórico retornou uma resposta nula " +
                $"para a tag '{request.TagName}'."
            );
        }

        cancellationToken.ThrowIfCancellationRequested();

        // P31: com a chave ligada, só os pontos anteriores à leitura seguem
        // para a detecção, o regime e o comportamento. O snapshot abaixo
        // continua com o histórico bruto (só alimenta a tendência pós-decisão).
        var historicoCausal =
            RecortarAteLeitura(
                historicoBruto,
                request,
                dataHoraAtual);

        // Capture the service's original values before any preparation or baseline selection.
        var rawSnapshot = _historyReuse?.Enabled == true
            ? PerformanceDiagnostics.Measure(_performanceDiagnostics, request.ClienteId, request.TagName,
                "Preparation.RawHistorySnapshot", () => new PredictionRawHistorySnapshot(
                    _servicoHistorico, request.ClienteId, request.TagName, tipoTag, historicoBruto,
                    historyStartedUtc!.Value, historyCompletedUtc!.Value, dataHoraAtual))
            : null;

        var historicoRecebido =
            PerformanceDiagnostics.Measure(
            _performanceDiagnostics, request.ClienteId, request.TagName, "Preparation.ConvertRecords",
            () => historicoCausal
                .Where(leitura =>
                    leitura != null)
                .Select(leitura =>
                    new HistoricoDetectorPoint
                    {
                        DataHora =
                            leitura.DataHora,

                        Valor =
                            leitura.Valor
                    })
                .ToList());

        var mediaHistoricaDetector =
            perfil.Media;

        var desvioPadraoHistoricoDetector =
            perfil.DesvioPadrao;

        var variacaoMinimaRelevanteDetector =
            perfil.VariacaoMinimaRelevante;

        var confiancaVariacaoMinimaDetector =
            perfil.ConfiancaDeadband;

        var baselineRegimeAplicado =
            false;

        var baselineComportamentalAplicado =
            false;

        var baselineRegimeNaoAplicado =
            false;

        var baselineRegimeFalhou =
            false;

        var baselineComportamentalNaoAplicado =
            false;

        var baselineComportamentalFalhou =
            false;

        var comportamentoReconhecido =
            false;

        string? codigoComportamentoReconhecido =
            null;

        string? classificacaoComportamentoReconhecido =
            null;

        string? comportamentoAplicado =
            null;

        int? snapshotComportamentalAplicado =
            null;

        double? valorRegimeOperacional =
            null;

        // RC-9: chave do regime combinado; nula no caminho atual.
        string? chaveRegimeOperacional =
            null;

        if (_operationalRegimeBaselineProvider is not null)
        {
            try
            {
                var regimeBaseline =
                    PerformanceDiagnostics.Measure(
            _performanceDiagnostics, request.ClienteId, request.TagName, "Preparation.RegimeBaseline",
            () => _operationalRegimeBaselineProvider.Resolve(
                        request.ClienteId,
                        request.TagName,
                        historicoCausal,
                        dataHoraAtual));

                if (regimeBaseline.Applied &&
                    regimeBaseline.Statistics is not null)
                {
                    historicoRecebido =
                        regimeBaseline.History
                            .ToList();

                    mediaHistoricaDetector =
                        regimeBaseline.Statistics.Media;

                    desvioPadraoHistoricoDetector =
                        regimeBaseline.Statistics.DesvioPadrao;

                    variacaoMinimaRelevanteDetector =
                        regimeBaseline.Statistics.DeadbandRecomendado;

                    confiancaVariacaoMinimaDetector =
                        regimeBaseline.Statistics.ConfiancaDeadband;

                    baselineRegimeAplicado =
                        true;

                    valorRegimeOperacional =
                        regimeBaseline.CurrentRegimeValue;

                    chaveRegimeOperacional =
                        regimeBaseline.CurrentRegimeKey;

                    // RC-9: "Chave=" só aparece com regime combinado; sem
                    // chave, a linha é a mesma de antes.
                    Console.WriteLine(
                        $"BASELINE POR REGIME APLICADO " +
                        $"Cliente={request.ClienteId} " +
                        $"Tag={request.TagName} " +
                        $"Regime={valorRegimeOperacional?.ToString("G6") ?? "-"} " +
                        (chaveRegimeOperacional is null
                            ? ""
                            : $"Chave={chaveRegimeOperacional} ") +
                        $"Amostras={regimeBaseline.SelectedSamples} " +
                        $"Media={mediaHistoricaDetector:G6} " +
                        $"Desvio={desvioPadraoHistoricoDetector:G6} " +
                        $"Deadband={variacaoMinimaRelevanteDetector:G6} " +
                        $"Confianca={confiancaVariacaoMinimaDetector:F1}");

                    _regimeContadores?.RegistrarAplicado(
                        request.ClienteId,
                        request.TagName,
                        dataHoraAtual);
                }
                else
                {
                    baselineRegimeNaoAplicado =
                        true;

                    // Passo 0: só observa. A decisão segue com o perfil
                    // global, como antes; tags sem regime ativo não logam.
                    if (regimeBaseline.RegimeConfiguradoNaoAplicado)
                    {
                        RegistrarRegimeNaoAplicado(
                            request,
                            dataHoraAtual,
                            regimeBaseline);
                    }
                }
            }
            catch (Exception ex)
            {
                baselineRegimeFalhou =
                    true;

                Console.WriteLine(
                    $"BASELINE POR REGIME FAIL-OPEN " +
                    $"Cliente={request.ClienteId} " +
                    $"Tag={request.TagName} " +
                    $"Erro={ex.Message}");

                _regimeContadores?.RegistrarFalha(
                    request.ClienteId,
                    request.TagName,
                    dataHoraAtual,
                    ex.Message);
            }
        }

        if (!baselineRegimeAplicado &&
            _behaviorRuntimeBaselineProvider is not null)
        {
            try
            {
                var behaviorShadow =
                    await PerformanceDiagnostics.MeasureAsync(
            _performanceDiagnostics, request.ClienteId, request.TagName, "Preparation.BehaviorBaseline",
            () => _behaviorRuntimeBaselineProvider.ResolveAsync(
                        request.ClienteId,
                        request.TagName,
                        historicoCausal,
                        dataHoraAtual,
                        cancellationToken));

                comportamentoReconhecido =
                    behaviorShadow.Recognized;

                codigoComportamentoReconhecido =
                    behaviorShadow.BehaviorCode;

                classificacaoComportamentoReconhecido =
                    behaviorShadow.BehaviorClassification;

                Console.WriteLine(
                    $"B3.25 BEHAVIOR SHADOW " +
                    $"Cliente={request.ClienteId} " +
                    $"Tag={request.TagName} " +
                    $"Recognized={behaviorShadow.Recognized} " +
                    $"Behavior={behaviorShadow.BehaviorCode ?? "-"} " +
                    $"Classification={behaviorShadow.BehaviorClassification ?? "-"} " +
                    $"CanApplyBaseline={behaviorShadow.CanApplyBaseline} " +
                    $"Snapshot={behaviorShadow.SnapshotVersion?.ToString() ?? "-"} " +
                    $"Compatibility=" +
                    $"{behaviorShadow.CompatibilityConfidence?.ToString("F4") ?? "-"} " +
                    $"Reason={behaviorShadow.Reason}");

                if (behaviorShadow.Recognized &&
                    behaviorShadow.CanApplyBaseline &&
                    behaviorShadow.Media is double behaviorMedia &&
                    behaviorShadow.DesvioPadrao is double behaviorDesvio &&
                    behaviorShadow.DeadbandRecomendado is double behaviorDeadband &&
                    behaviorShadow.ConfiancaDeadband is double behaviorConfianca &&
                    double.IsFinite(behaviorMedia) &&
                    double.IsFinite(behaviorDesvio) &&
                    double.IsFinite(behaviorDeadband) &&
                    double.IsFinite(behaviorConfianca) &&
                    behaviorDesvio >= 0 &&
                    behaviorDeadband >= 0 &&
                    behaviorShadow.History.Count > 0)
                {
                    var behaviorHistory =
                        behaviorShadow.History.ToList();

                    historicoRecebido =
                        behaviorHistory;

                    mediaHistoricaDetector =
                        behaviorMedia;

                    desvioPadraoHistoricoDetector =
                        behaviorDesvio;

                    variacaoMinimaRelevanteDetector =
                        behaviorDeadband;

                    confiancaVariacaoMinimaDetector =
                        behaviorConfianca;

                    baselineComportamentalAplicado =
                        true;

                    comportamentoAplicado =
                        behaviorShadow.BehaviorCode;

                    snapshotComportamentalAplicado =
                        behaviorShadow.SnapshotVersion;

                    Console.WriteLine(
                        $"B3.25 BEHAVIOR BASELINE APPLIED " +
                        $"Cliente={request.ClienteId} " +
                        $"Tag={request.TagName} " +
                        $"Behavior={comportamentoAplicado ?? "-"} " +
                        $"Snapshot={snapshotComportamentalAplicado?.ToString() ?? "-"} " +
                        $"Media={mediaHistoricaDetector:G6} " +
                        $"Desvio={desvioPadraoHistoricoDetector:G6} " +
                        $"Deadband={variacaoMinimaRelevanteDetector:G6} " +
                        $"Confianca={confiancaVariacaoMinimaDetector:F1} " +
                        $"Amostras={behaviorHistory.Count}");
                }
                else
                {
                    baselineComportamentalNaoAplicado =
                        true;
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                baselineComportamentalFalhou =
                    true;

                Console.WriteLine(
                    $"B3.25 BEHAVIOR SHADOW FAIL-OPEN " +
                    $"Cliente={request.ClienteId} " +
                    $"Tag={request.TagName} " +
                    $"Erro={ex.Message}");
            }
        }

        var entradaDetector =
            PerformanceDiagnostics.Measure(
            _performanceDiagnostics, request.ClienteId, request.TagName, "Preparation.DetectorInput",
            () => new DetectorInput
            {
                ClienteId =
                    request.ClienteId,

                TagName =
                    request.TagName,

                TipoTag =
                    tipoTag,

                ValorAtual =
                    request.Valor,

                DataHoraAtual =
                    dataHoraAtual,

                MediaHistorica =
                    mediaHistoricaDetector,

                DesvioPadraoHistorico =
                    desvioPadraoHistoricoDetector,

                VariacaoMinimaRelevante =
                    variacaoMinimaRelevanteDetector,

                ConfiancaVariacaoMinima =
                    confiancaVariacaoMinimaDetector,

                VariacaoMinimaDefinidaPeloCliente =
                    false,

                Historico =
                    historicoRecebido
            });

        var historicoDetector =
            entradaDetector.Historico;

        var qualidadeHistorico =
            entradaDetector.QualidadeHistorico;

        Console.WriteLine("================================");
        Console.WriteLine("HISTÓRICO PREPARADO PARA DETECÇÃO");
        Console.WriteLine($"Cliente: {request.ClienteId}");
        Console.WriteLine($"Tag: {request.TagName}");
        Console.WriteLine($"Tipo: {tipoTag}");

        var origemBaselineDetector =
            baselineRegimeAplicado
                ? "regime operacional"
                : baselineComportamentalAplicado
                    ? "comportamento aprendido"
                    : "global";

        Console.WriteLine(
            $"Baseline estatístico: {origemBaselineDetector}");

        if (baselineComportamentalAplicado)
        {
            Console.WriteLine(
                $"Comportamento aplicado: " +
                $"{comportamentoAplicado ?? "-"} " +
                $"Snapshot={snapshotComportamentalAplicado?.ToString() ?? "-"}");
        }

        if (baselineRegimeAplicado)
        {
            Console.WriteLine(
                $"Valor do regime operacional: " +
                $"{valorRegimeOperacional?.ToString("G6") ?? "-"}");
        }

        Console.WriteLine(
            $"Registros recebidos: " +
            $"{qualidadeHistorico.OriginalPoints}");

        Console.WriteLine(
            $"Registros válidos: " +
            $"{qualidadeHistorico.ValidPoints}");

        Console.WriteLine(
            $"Valores inválidos removidos: " +
            $"{qualidadeHistorico.InvalidValues}");

        Console.WriteLine(
            $"Timestamps inválidos removidos: " +
            $"{qualidadeHistorico.InvalidTimestamps}");

        Console.WriteLine(
            $"Timestamps duplicados: " +
            $"{qualidadeHistorico.DuplicateTimestamps}");

        Console.WriteLine(
            $"Transições fora de ordem: " +
            $"{qualidadeHistorico.OutOfOrderTransitions}");

        Console.WriteLine(
            $"Cadência mediana: " +
            $"{qualidadeHistorico.MedianIntervalMinutes:F3} min");

        Console.WriteLine(
            $"Maior gap: " +
            $"{qualidadeHistorico.LargestGapMinutes:F3} min");

        Console.WriteLine(
            $"Gap crítico: " +
            $"{qualidadeHistorico.HasCriticalGap}");

        if (historicoDetector.Count > 0)
        {
            Console.WriteLine(
                $"Primeiro registro: " +
                $"{historicoDetector.First().DataHora:yyyy-MM-dd HH:mm:ss}"
            );

            Console.WriteLine(
                $"Último registro: " +
                $"{historicoDetector.Last().DataHora:yyyy-MM-dd HH:mm:ss}"
            );
        }

        Console.WriteLine("================================");

        if (historicoDetector.Count < 10)
        {
            throw new Exception(
                $"Histórico insuficiente para analisar a tag " +
                $"'{request.TagName}'. Foram encontrados apenas " +
                $"{historicoDetector.Count} pontos válidos."
            );
        }

        cancellationToken.ThrowIfCancellationRequested();

        var baselineEfetivo =
            PerformanceDiagnostics.Measure(
            _performanceDiagnostics, request.ClienteId, request.TagName, "Preparation.BaselineSnapshot",
            () => CriarBaselineEfetivo(
                entradaDetector,
                baselineRegimeAplicado,
                baselineComportamentalAplicado,
                valorRegimeOperacional,
                comportamentoAplicado,
                snapshotComportamentalAplicado,
                baselineRegimeNaoAplicado,
                baselineRegimeFalhou,
                baselineComportamentalNaoAplicado,
                baselineComportamentalFalhou,
                chaveRegimeOperacional));

        return new PredictionDetectionPreparationResult(
            entradaDetector,
            baselineComportamentalAplicado,
            comportamentoReconhecido,
            codigoComportamentoReconhecido,
            classificacaoComportamentoReconhecido,
            mediaHistoricaDetector,
            baselineEfetivo) { RawHistorySnapshot = rawSnapshot };
    }

    /// <summary>
    /// Passo 0: uma linha de log e o contador por tag quando a tag tem regime
    /// ativo e a leitura cai no perfil global. Não lança e não muda a decisão.
    /// </summary>
    private void RegistrarRegimeNaoAplicado(
        AnomaliaRequest request,
        DateTime dataHoraAtual,
        OperationalRegimeBaselineResolution regimeBaseline)
    {
        try
        {
            var situacao =
                _regimeContadores?.RegistrarNaoAplicado(
                    request.ClienteId,
                    request.TagName,
                    dataHoraAtual,
                    regimeBaseline.Reason,
                    regimeBaseline.CurrentRegimeValue,
                    regimeBaseline.CurrentRegimeKey,
                    regimeBaseline.SelectedSamples);

            Console.WriteLine(
                $"BASELINE POR REGIME NAO APLICADO " +
                $"Cliente={request.ClienteId} " +
                $"Tag={request.TagName} " +
                $"Regime={regimeBaseline.CurrentRegimeValue?.ToString("G6") ?? "-"} " +
                (regimeBaseline.CurrentRegimeKey is null
                    ? ""
                    : $"Chave={regimeBaseline.CurrentRegimeKey} ") +
                $"Amostras={regimeBaseline.SelectedSamples} " +
                $"Alinhadas={regimeBaseline.AlignedSamples} " +
                "Usado=perfil global " +
                (situacao is null
                    ? ""
                    : $"Seguidas={situacao.QuedasSeguidas} " +
                      $"NaoAplicadas={situacao.NaoAplicadas} " +
                      $"Aplicadas={situacao.Aplicadas} ") +
                $"Motivo=\"{regimeBaseline.Reason}\"");
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"BASELINE POR REGIME NAO APLICADO " +
                $"Cliente={request.ClienteId} " +
                $"Tag={request.TagName} " +
                $"Erro ao registrar: {ex.Message}");
        }
    }

    /// <summary>
    /// P31 (BACKLOG 25). O monitor lê o valor atual em lote no início do
    /// ciclo e só busca o histórico na vez da tag; o histórico pode então
    /// trazer pontos posteriores à leitura, e o validador recusa a entrada
    /// (nota 0). Com <c>AnomalyDetection:HistoricoCausal:Habilitado</c>,
    /// ficam só os pontos com <c>DataHora &lt; dataHoraAtual</c>: a janela
    /// do replay CP300. Mesmo critério de causalidade do
    /// <c>BehaviorRuntimeBaselineProvider</c>, aplicado uma vez, antes de tudo,
    /// e sem o ponto do próprio minuto.
    ///
    /// Devolve a MESMA lista quando a chave está desligada, quando não há
    /// ponto a partir da leitura, ou quando esses pontos avançam mais que
    /// <c>ToleranciaMinutos</c> (relógio ou fuso errado: o validador recusa,
    /// como antes). O validador não muda.
    /// </summary>
    private List<LeituraBruta> RecortarAteLeitura(
        List<LeituraBruta> historico,
        AnomaliaRequest request,
        DateTime dataHoraAtual)
    {
        var opcoes =
            _historicoCausal;

        if (opcoes is null ||
            !opcoes.Habilitado)
        {
            return historico;
        }

        var removidos = 0;
        DateTime? maisNovo = null;

        foreach (var leitura in historico)
        {
            if (leitura is null ||
                leitura.DataHora < dataHoraAtual)
            {
                continue;
            }

            removidos++;

            if (maisNovo is null ||
                leitura.DataHora > maisNovo)
            {
                maisNovo = leitura.DataHora;
            }
        }

        if (removidos == 0)
        {
            return historico;
        }

        var avancoMinutos =
            (maisNovo!.Value - dataHoraAtual).TotalMinutes;

        if (!double.IsFinite(opcoes.ToleranciaMinutos) ||
            opcoes.ToleranciaMinutos < 0 ||
            avancoMinutos > opcoes.ToleranciaMinutos)
        {
            Console.WriteLine(
                $"HISTÓRICO NÃO RECORTADO (TOLERÂNCIA) " +
                $"Cliente={request.ClienteId} " +
                $"Tag={request.TagName} " +
                $"Leitura={dataHoraAtual:yyyy-MM-dd HH:mm:ss} " +
                $"UltimoPonto={maisNovo:yyyy-MM-dd HH:mm:ss} " +
                $"AvancoMin={avancoMinutos:F1} " +
                $"ToleranciaMin={opcoes.ToleranciaMinutos:G6}");

            return historico;
        }

        Console.WriteLine(
            $"HISTÓRICO RECORTADO NA LEITURA " +
            $"Cliente={request.ClienteId} " +
            $"Tag={request.TagName} " +
            $"Leitura={dataHoraAtual:yyyy-MM-dd HH:mm:ss} " +
            $"Removidos={removidos} " +
            $"UltimoRemovido={maisNovo:yyyy-MM-dd HH:mm:ss} " +
            $"AvancoMin={avancoMinutos:F1}");

        return historico
            .Where(leitura =>
                leitura is null ||
                leitura.DataHora < dataHoraAtual)
            .ToList();
    }

    private static BaselineDiagnostic? CriarBaselineEfetivo(
        DetectorInput entradaDetector,
        bool baselineRegimeAplicado,
        bool baselineComportamentalAplicado,
        double? valorRegimeOperacional,
        string? comportamentoAplicado,
        int? snapshotComportamentalAplicado,
        bool baselineRegimeNaoAplicado,
        bool baselineRegimeFalhou,
        bool baselineComportamentalNaoAplicado,
        bool baselineComportamentalFalhou,
        string? chaveRegimeOperacional = null)
    {
        var kind =
            baselineRegimeAplicado
                ? BaselineDiagnosticKind.OperationalRegime
                : baselineComportamentalAplicado
                    ? BaselineDiagnosticKind.BehaviorMemory
                    : BaselineDiagnosticKind.Global;

        var reason =
            CriarMotivoBaselineEfetivo(
                kind,
                baselineRegimeNaoAplicado,
                baselineRegimeFalhou,
                baselineComportamentalNaoAplicado,
                baselineComportamentalFalhou);

        try
        {
            return new BaselineDiagnostic(
                kind,
                true,
                reason,
                entradaDetector.MediaHistorica,
                entradaDetector.DesvioPadraoHistorico,
                entradaDetector.VariacaoMinimaRelevante,
                entradaDetector.ConfiancaVariacaoMinima,
                entradaDetector.Historico.Count,
                baselineRegimeAplicado
                    ? valorRegimeOperacional
                    : null,
                baselineComportamentalAplicado
                    ? comportamentoAplicado
                    : null,
                baselineComportamentalAplicado
                    ? snapshotComportamentalAplicado
                    : null,
                baselineRegimeAplicado
                    ? chaveRegimeOperacional
                    : null);
        }
        catch (ArgumentException)
        {
            /*
             * O contrato diagnóstico possui invariantes mais restritivas
             * do que o DetectorInput legado. A indisponibilidade de um
             * snapshot jamais pode interferir na detecção operacional.
             */
            return null;
        }
    }

    private static string CriarMotivoBaselineEfetivo(
        BaselineDiagnosticKind kind,
        bool baselineRegimeNaoAplicado,
        bool baselineRegimeFalhou,
        bool baselineComportamentalNaoAplicado,
        bool baselineComportamentalFalhou)
    {
        return kind switch
        {
            BaselineDiagnosticKind.OperationalRegime =>
                "Baseline de regime operacional aplicado.",

            BaselineDiagnosticKind.BehaviorMemory when baselineRegimeFalhou =>
                "Baseline de memória comportamental aplicado após falha na resolução do regime operacional.",

            BaselineDiagnosticKind.BehaviorMemory when baselineRegimeNaoAplicado =>
                "Baseline de memória comportamental aplicado após o regime operacional não ser aplicado.",

            BaselineDiagnosticKind.BehaviorMemory =>
                "Baseline de memória comportamental aplicado.",

            BaselineDiagnosticKind.Global when baselineRegimeFalhou &&
                baselineComportamentalFalhou =>
                "Baseline global do perfil ativo mantido após falhas nas resoluções de regime operacional e memória comportamental.",

            BaselineDiagnosticKind.Global when baselineRegimeFalhou =>
                "Baseline global do perfil ativo mantido após falha na resolução do regime operacional.",

            BaselineDiagnosticKind.Global when baselineComportamentalFalhou =>
                "Baseline global do perfil ativo mantido após falha na resolução da memória comportamental.",

            BaselineDiagnosticKind.Global when baselineRegimeNaoAplicado &&
                baselineComportamentalNaoAplicado =>
                "Baseline global do perfil ativo mantido porque os baselines de regime operacional e memória comportamental não foram aplicados.",

            BaselineDiagnosticKind.Global when baselineRegimeNaoAplicado =>
                "Baseline global do perfil ativo mantido porque o baseline de regime operacional não foi aplicado.",

            BaselineDiagnosticKind.Global when baselineComportamentalNaoAplicado =>
                "Baseline global do perfil ativo mantido porque o baseline de memória comportamental não foi aplicado.",

            _ =>
                "Baseline global do perfil ativo selecionado."
        };
    }
}

public sealed record PredictionDetectionPreparationResult(
    DetectorInput EntradaDetector,
    bool BaselineComportamentalAplicado,
    bool ComportamentoReconhecido,
    string? CodigoComportamentoReconhecido,
    string? ClassificacaoComportamentoReconhecido,
    double MediaHistoricaDetector,
    BaselineDiagnostic? BaselineEfetivo)
{
    public PredictionRawHistorySnapshot? RawHistorySnapshot { get; init; }
}
