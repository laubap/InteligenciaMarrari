using IAApi.Services.Diagnostics;
using System.Diagnostics;
using IAApi.Infrastructure.Observability;
using IAApi.IntelligenceLab.Observability;
using IAApi.IntelligenceLab.Observability.Application;
using IAApi.Services.AnomalyDetection.Observability;
using Microsoft.Extensions.Options;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Interpretation;
using IAApi.Services.AnomalyDetection.Runtime;
using IAApi.Services.AnomalyDetection.Multivariate;
using IAApi.Services.AnomalyDetection.Presentation;
using IAApi.Services.AnomalyDetection.Orchestration;

public class PredictionService
{
    private readonly PerformanceDiagnostics? _performanceDiagnostics;

    private readonly PredictionContextLoader _predictionContextLoader;

    // BACKLOG 44: vazões do balanço de massa (nulo = não buscadas; o detector
    // fica não aplicável).
    private readonly SeriesRegrasService? _seriesRegras;

    // BACKLOG 41.B: contadores e log de relação/balanço avaliados (nulo = sem
    // contagem). Só lê o resultado dos detectores; não muda a decisão.
    private readonly AvaliacaoRegrasSeriesContadores? _avaliacaoRegrasSeries;

    private readonly IIntelligenceLabDiagnosticCollector? _diagnosticCollector;
    private readonly DiagnosticVersionMetadata? _diagnosticVersion;
    private readonly IntelligenceLabHealthMetrics? _diagnosticHealth;

    private readonly PredictionDetectionPreparationService
        _predictionDetectionPreparationService;

    private readonly PredictionPostDecisionAnalysisService
        _predictionPostDecisionAnalysisService;

    private readonly PredictionDecisionOrchestrationService
        _predictionDecisionOrchestrationService;

    private readonly MultivariateShadowRuntimeCoordinator?
        _multivariateShadowRuntimeCoordinator;

    private readonly PredictionFinalizationService
        _predictionFinalizationService;

    public PredictionService(
        PredictionContextLoader predictionContextLoader,
        PredictionPostDecisionAnalysisService predictionPostDecisionAnalysisService,
        PredictionFinalizationService predictionFinalizationService,
        PredictionDecisionOrchestrationService predictionDecisionOrchestrationService,
        PredictionDetectionPreparationService predictionDetectionPreparationService,
        MultivariateShadowRuntimeCoordinator? multivariateShadowRuntimeCoordinator = null,
        IIntelligenceLabDiagnosticCollector? diagnosticCollector = null,
        DiagnosticVersionMetadata? diagnosticVersion = null,
        IntelligenceLabHealthMetrics? diagnosticHealth = null,
        PerformanceDiagnostics? performanceDiagnostics = null,
        SeriesRegrasService? seriesRegras = null,
        AvaliacaoRegrasSeriesContadores? avaliacaoRegrasSeries = null)
    {
        _performanceDiagnostics = performanceDiagnostics;
        _seriesRegras = seriesRegras;
        _avaliacaoRegrasSeries = avaliacaoRegrasSeries;

        _predictionContextLoader =
            predictionContextLoader;

        _predictionPostDecisionAnalysisService =
            predictionPostDecisionAnalysisService;

        _predictionFinalizationService =
            predictionFinalizationService;

        _predictionDecisionOrchestrationService =
            predictionDecisionOrchestrationService;

        _predictionDetectionPreparationService =
            predictionDetectionPreparationService;

        _multivariateShadowRuntimeCoordinator =
            multivariateShadowRuntimeCoordinator;

        _diagnosticCollector = diagnosticCollector;
        _diagnosticVersion = diagnosticVersion;
        _diagnosticHealth = diagnosticHealth;
    }

    public async Task<AnomaliaResponse> Detectar(
        AnomaliaRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        return await PerformanceDiagnostics.MeasureAsync(
            _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.Total",
            async () =>
            {
                // Nenhum cronometro ou coleta na configuracao padrao.
                var diagnosticTimer =
                    _diagnosticCollector is not null && _diagnosticVersion is not null
                        ? Stopwatch.StartNew()
                        : null;
                var diagnosticReceivedAtUtc = diagnosticTimer is not null
                    ? DateTimeOffset.UtcNow
                    : (DateTimeOffset?)null;

                // A mesma identidade é transportada para a leitura do buffer shadow.
                // O vetor pode fechar em outra requisição e, por isso, a correlação não
                // depende da disponibilidade do resultado na resposta atual.
                var diagnosticCorrelationId = diagnosticTimer is not null
                    ? Guid.NewGuid().ToString("N")
                    : null;

                var config =
                    PerformanceDiagnostics.Measure(
                    _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.ActiveConfiguration",
                    () => _predictionContextLoader.BuscarConfiguracaoAtiva(
                        request.ClienteId,
                        request.TagName));

                if (config == null)
                {
                    throw new Exception(
                        $"IA nÃ£o configurada para a tag " +
                        $"{request.TagName} do cliente " +
                        $"{request.ClienteId}."
                    );
                }

                var dataHoraAtual =
                    request.DataHora == default
                        ? DateTime.Now
                        : request.DataHora;

                IReadOnlyList<MultivariateDetectionResult>
                    multivariateShadowResults =
                        Array.Empty<MultivariateDetectionResult>();

                if (_multivariateShadowRuntimeCoordinator is not null)
                {
                    multivariateShadowResults =
                        await PerformanceDiagnostics.MeasureAsync(
                    _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.MultivariateShadow",
                    () => _multivariateShadowRuntimeCoordinator
                            .ProcessarLeituraAsync(
                                request.ClienteId,
                                request.TagName,
                                dataHoraAtual,
                                request.Valor,
                                diagnosticCorrelationId,
                                cancellationToken));
                }

                cancellationToken.ThrowIfCancellationRequested();

                var perfil =
                    PerformanceDiagnostics.Measure(
                    _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.TrainedProfile",
                    () => _predictionContextLoader.BuscarPerfil(
                        request.ClienteId,
                        request.TagName));

                if (perfil == null)
                {
                    throw new Exception(
                        $"Perfil da tag {request.TagName} " +
                        "ainda nÃ£o foi treinado. Execute o " +
                        "treinamento de perfil antes da detecÃ§Ã£o."
                    );
                }

                var contextoOperacional =
                    PerformanceDiagnostics.Measure(
                    _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.OperationalContext",
                    () => _predictionContextLoader.CarregarContextoOperacional(
                        request.ClienteId,
                        request.TagName));

                var contexto =
                    contextoOperacional.Contexto;

                var processo =
                    contextoOperacional.Processo;

                var tipoTag =
                    contexto?.TipoRepresentacao
                    ?? "";

                var preparation =
                    await PerformanceDiagnostics.MeasureAsync(
                    _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.Preparation",
                    () => _predictionDetectionPreparationService.PrepararAsync(
                        request,
                        perfil,
                        tipoTag,
                        dataHoraAtual,
                        cancellationToken));

                var entradaDetector =
                    preparation.EntradaDetector;

                // BACKLOG 43 (G0 parte 2): regras cadastradas para a tag. Com
                // as chaves desligadas (padrão), nenhuma consulta e fica nulo.
                entradaDetector.Regras =
                    _predictionContextLoader.CarregarRegras(
                        request.ClienteId,
                        request.TagName);

                // BACKLOG 44 e 45: séries das regras (vazões do balanço, entradas
                // e condição da relação), só quando a tag tem a regra (chave
                // ligada para o cliente). Nunca depois da leitura.
                if (_seriesRegras is not null &&
                    SeriesRegrasService.PrecisaDeSeries(entradaDetector.Regras))
                {
                    entradaDetector.Regras =
                        PerformanceDiagnostics.Measure(
                        _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.SeriesRegras",
                        () => _seriesRegras.Completar(
                            entradaDetector.Regras,
                            request.ClienteId,
                            request.TagName,
                            dataHoraAtual));
                }

                var baselineComportamentalAplicado =
                    preparation.BaselineComportamentalAplicado;

                var comportamentoReconhecido =
                    preparation.ComportamentoReconhecido;

                var codigoComportamentoReconhecido =
                    preparation.CodigoComportamentoReconhecido;

                var classificacaoComportamentoReconhecido =
                    preparation.ClassificacaoComportamentoReconhecido;

                var mediaHistoricaDetector =
                    preparation.MediaHistoricaDetector;

                var decisionOrchestration =
                    await PerformanceDiagnostics.MeasureAsync(
                            _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.Decision",
                            () => _predictionDecisionOrchestrationService.ExecutarAsync(
                        request,
                        entradaDetector,
                        dataHoraAtual,
                        multivariateShadowResults,
                        baselineComportamentalAplicado,
                        comportamentoReconhecido,
                        codigoComportamentoReconhecido,
                        classificacaoComportamentoReconhecido,
                        _predictionPostDecisionAnalysisService,
                        cancellationToken));

                var resultadoDetector =
                    decisionOrchestration.ResultadoDetector;

                // BACKLOG 41.B: relação/balanço avaliados ou não (motivo), por
                // tag. Depois da decisão e só leitura; uma falha aqui não
                // derruba a avaliação.
                if (_avaliacaoRegrasSeries is not null &&
                    SeriesRegrasService.PrecisaDeSeries(entradaDetector.Regras))
                {
                    try
                    {
                        _avaliacaoRegrasSeries.Registrar(
                            request.ClienteId,
                            request.TagName,
                            dataHoraAtual,
                            entradaDetector.Regras,
                            resultadoDetector.DetalhesDetectores);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(
                            $"CONTADORES DE RELACAO/BALANCO: FALHA (decisao nao afetada) " +
                            $"Cliente={request.ClienteId} Tag={request.TagName} Erro={ex.Message}");
                    }
                }

                var runtimeDecision =
                    decisionOrchestration.RuntimeDecision;

                var runtimeAudit =
                    decisionOrchestration.RuntimeAudit;

                var resultadoInterpretacao =
                    decisionOrchestration.ResultadoInterpretacao;

                var multivariatePromotionApplied =
                    decisionOrchestration.MultivariatePromotionApplied;

                var multivariateOperationalEvidence =
                    decisionOrchestration.MultivariateOperationalEvidence;

                var limiteInferior =
                    resultadoDetector.LimiteInferior;

                var limiteSuperior =
                    resultadoDetector.LimiteSuperior;

                var ehAnomalia =
                    runtimeDecision.EmitAnomaly;

                var score =
                    resultadoDetector.Score;

                cancellationToken.ThrowIfCancellationRequested();

                var postDecisionAnalysis =
                    await PerformanceDiagnostics.MeasureAsync(
                    _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.PostDecision",
                    () => _predictionPostDecisionAnalysisService.AnalisarAsync(
                        request,
                        tipoTag,
                        ehAnomalia,
                        score,
                        contexto,
                        resultadoInterpretacao,
                        multivariatePromotionApplied,
                        multivariateOperationalEvidence,
                        preparation.RawHistorySnapshot,
                        resultadoDetector));

                cancellationToken.ThrowIfCancellationRequested();

                _performanceDiagnostics?.PredictionOutcome(resultadoDetector,
                    postDecisionAnalysis.TendenciaValor.Tendencia, dataHoraAtual);

                var response = PerformanceDiagnostics.Measure(
                    _performanceDiagnostics, request.ClienteId, request.TagName, "Prediction.Finalization",
                    () => _predictionFinalizationService.Finalizar(
                    new PredictionFinalizationInput(
                        request,
                        tipoTag,
                        ehAnomalia,
                        score,
                        comportamentoReconhecido,
                        classificacaoComportamentoReconhecido,
                        mediaHistoricaDetector,
                        limiteInferior,
                        limiteSuperior,
                        contexto,
                        processo,
                        postDecisionAnalysis,
                        multivariatePromotionApplied,
                        multivariateOperationalEvidence,
                        runtimeDecision.Source,
                        resultadoDetector,
                        runtimeAudit,
                        entradaDetector,
                        preparation.BaselineEfetivo)));

                // A decisao e a persistencia operacional ja foram finalizadas.
                // Uma falha na telemetria nunca pode alterar o retorno HTTP.
                if (diagnosticTimer is not null)
                {
                    diagnosticTimer.Stop();
                    PredictionDiagnosticCapture.TryCapture(
                        _diagnosticCollector,
                        _diagnosticVersion,
                        request,
                        dataHoraAtual,
                        preparation.BaselineEfetivo,
                        resultadoDetector,
                        runtimeDecision,
                        diagnosticTimer.Elapsed,
                        diagnosticReceivedAtUtc!.Value,
                        _diagnosticHealth,
                        multivariateShadowResults: _multivariateShadowRuntimeCoordinator is null
                            ? null
                            : multivariateShadowResults,
                        correlationId: diagnosticCorrelationId);
                }

                return response;
            });
    }
}
