using IAApi.Services.Diagnostics;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Infrastructure.Llm.DependencyInjection;
using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.DependencyInjection.ExperimentalIncidents;
using IAApi.Services.AnomalyDetection.Confidence.DependencyInjection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using IAApi.Services.AnomalyDetection.Interpretation;
using IAApi.Services.AnomalyDetection.Interpretation.DependencyInjection;
using IAApi.Services.AnomalyDetection.Multivariate.DependencyInjection;
using IAApi.Services.AnomalyDetection.Runtime.DependencyInjection;
using IAApi.Services.ModelTraining.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IAApi.Services.DependencyInjection;

public static class IAApiApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddIAApiApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration,
        bool useBenchmarkMultivariateGroups,
        Action<IServiceCollection, IConfiguration>? registerExternalServices = null)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite("Data Source=ia_config.db"));

        services.AddSingleton<PerformanceDiagnostics>(provider => new PerformanceDiagnostics(
            provider.GetService<Microsoft.Extensions.Hosting.IHostEnvironment>()?.EnvironmentName ?? "Production",
            Environment.GetEnvironmentVariable("IAAPI_PERF_DIAGNOSTICS"),
            provider.GetService<ILogger<PerformanceDiagnostics>>()
                ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<PerformanceDiagnostics>.Instance));

        services.AddSingleton<PredictionHistoryReuseOptions>(provider => new PredictionHistoryReuseOptions(
            provider.GetService<Microsoft.Extensions.Hosting.IHostEnvironment>()?.EnvironmentName ?? "Production",
            Environment.GetEnvironmentVariable(PredictionHistoryReuseOptions.EnvironmentVariable)));

        services.AddBridgeServices();

        services.AddTagProfileStatisticsServices();
        services.AddScoped<PerfilTagService>();
        // BACKLOG 37 (D2b-1): simulações guardadas por 15 min para gravar
        // exatamente o simulado. Singleton: simulação e gravação chegam em
        // requisições (escopos) diferentes. A detecção não usa.
        services.AddSingleton<SimulacaoPerfilStore>();
        // BACKLOG 37 (D2a): limites da simulação de treino por período.
        // Fora de AnomalyDetection: a detecção não lê esta seção.
        services.Configure<IAApi.Configuration.TreinoPerfil.TreinoPerfilOptions>(
            configuration.GetSection(
                IAApi.Configuration.TreinoPerfil.TreinoPerfilOptions.SectionName));
        // BACKLOG 45.3: calibração e prévia da relação entre tags. Só lê o
        // banco e o histórico; o store guarda as prévias por 15 min (aplicar
        // é a 45.4). Fora de AnomalyDetection: a detecção não lê esta seção.
        services.AddScoped<RelacaoTagsCalibracaoService>();
        // BACKLOG 45.4: aplicar, voltar, ativar e desativar (versão na mesma
        // transação; lock único do SimulacaoRelacaoStore).
        services.AddScoped<RelacaoTagsGravacaoService>();
        services.AddSingleton<SimulacaoRelacaoStore>();
        services.Configure<IAApi.Configuration.RelacaoTags.RelacaoTagsCalibracaoOptions>(
            configuration.GetSection(
                IAApi.Configuration.RelacaoTags.RelacaoTagsCalibracaoOptions.SectionName));
        // Consulta das regras por tag (GET api/regras-tags/{clienteId}). Só
        // lê o banco; a detecção não usa.
        services.AddScoped<RegrasTagsConsultaService>();
        // Importação técnica pela tela e unidades do catálogo. A detecção não usa.
        services.AddSingleton<IAApi.Services.Unidades.ICatalogoTags, IAApi.Services.Unidades.CatalogoTagsService>();
        services.AddScoped<IAApi.Services.ImportacaoTecnica.ImportacaoTecnicaService>();
        // Painel "Configuração da IA": só leitura.
        services.AddScoped<IAApi.Services.PainelIa.PainelIaService>();
        // Detalhe técnico da anomalia: captura depois da decisão e consulta.
        services.AddScoped<IAApi.Services.DetalheTecnico.DetalheTecnicoCaptura>();
        services.AddScoped<IAApi.Services.DetalheTecnico.DetalheTecnicoService>();
        // Tela IA × alarmes do CLP: só leitura (banco + histórico do Bridge). A detecção não usa.
        services.AddScoped<IAApi.Services.ComparacaoClp.ComparacaoClpService>();
        // Coleta local habilitada apenas quando autorizada explicitamente.
        services.AddIntelligenceLabObservability(configuration);
        services.AddScoped<PredictionService>();
        services.AddScoped<CurrentValuePredictionService>();
        services.AddRiskAnalysisServices();
        services.AddAnomalyContextAnalysisServices();
        services.AddProcessIntelligenceServices();

        services.AddOperationalRegimeServices();
        // Passo 0 (07/12): contadores em memória da queda do regime para o
        // perfil global (só observa). Fica aqui, e não em
        // AddOperationalRegimeServices, enquanto aquele arquivo estiver
        // congelado pelo pré-registro do fds_0412 (BACKLOG 41).
        services.AddSingleton<IAApi.Services.AnomalyDetection.Orchestration.RegimeBaselineContadores>();

        services.AddBehaviorMemoryDiscovery();

        services.AddHostedService<MonitoramentoTagsService>();
        services.AddSingleton<EnsembleV2Simulator>();

        services.AddRuntimeRolloutCoreServices(
            configuration);

        services.AddMultivariateDiagnosticServices();

        services.AddRuntimeRolloutPersistenceServices(
            configuration);

        services.AddAnomalyDetectionConfiguration(
            configuration);

        services.AddRuntimeAnomalyDecisionServices(
            configuration);

        services.AddAnomalyDetectionCoreServices();

        // BACKLOG 33: com a configuração, para registrar os detectores de
        // evidência independente só quando a chave estiver ligada.
        services.AddLegacyAnomalyDetectionServices(
            configuration);

        services.AddAnomalyDetectionValidation();

        services.AddIsolationForestServices(
            configuration);

        services.AddModelTrainingServices();

        services.Configure<OpenAiOptions>(
            configuration.GetSection("OpenAI"));

        services.AddLlmConfiguration(
            configuration);

        registerExternalServices?.Invoke(
            services,
            configuration);

        services.AddExperimentalIncidentApiServices(
            configuration);

        services.AddLmStudioProvider();

        services.AddAnomalyInterpretationServices();

        services.AddScoped<TagContextoIaService>();

        services.AddOperationalMultivariateCoreServices();

        services.AddOperationalMultivariateGovernanceServices(
            configuration);

        services.AddOperationalMultivariateDecisionServices(
            configuration);

        services.AddMultivariateAnalysisProvider(
            useBenchmarkMultivariateGroups);

        services.AddConfidenceEngineServices(
            configuration);

        return services;
    }
}
