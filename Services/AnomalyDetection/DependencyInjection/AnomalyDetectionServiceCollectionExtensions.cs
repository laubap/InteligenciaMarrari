using IAApi.Services.AnomalyDetection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IAApi.Services.AnomalyDetection.DependencyInjection;

public static class AnomalyDetectionServiceCollectionExtensions
{
    public static IServiceCollection AddAnomalyDetectionConfiguration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AnomalyDetectionOptions>(
            configuration.GetSection("AnomalyDetection"));

        // RC-7: lista vazia se a seção não existir (padrão).
        services.Configure<OperationalRegimeForbiddenTagsOptions>(
            configuration.GetSection(
                OperationalRegimeForbiddenTagsOptions.SectionName));

        // RC-4: chave do regime combinado; Habilitado = false se a seção
        // não existir (padrão). Lida pelo OperationalRegimeBaselineProvider (RC-8).
        services.Configure<RegimeCombinadoOptions>(
            configuration.GetSection(
                RegimeCombinadoOptions.SectionName));

        // P31: recorte causal do histórico; Habilitado = false se a seção
        // não existir (padrão).
        services.Configure<HistoricoCausalOptions>(
            configuration.GetSection(
                HistoricoCausalOptions.SectionName));

        // BACKLOG 33 (passo 1): chaves dos detectores de evidência
        // independente; Habilitado = false e lista vazia se a seção não
        // existir (padrão). Nenhum detector as lê ainda (passos 2 e 4).
        services.Configure<ValorCongeladoOptions>(
            configuration.GetSection(
                ValorCongeladoOptions.SectionName));

        services.Configure<RuidoExcessivoOptions>(
            configuration.GetSection(
                RuidoExcessivoOptions.SectionName));

        // BACKLOG 43 (G0 parte 2): chaves das regras por tag; Habilitado =
        // false e lista vazia se a seção não existir (padrão). Os valores de
        // cada tag vêm do cadastro no banco, nunca daqui.
        services.Configure<ContadorVidaOptions>(
            configuration.GetSection(
                ContadorVidaOptions.SectionName));

        services.Configure<EstadoEquipamentoOptions>(
            configuration.GetSection(
                EstadoEquipamentoOptions.SectionName));

        services.Configure<FaixaValidaOptions>(
            configuration.GetSection(
                FaixaValidaOptions.SectionName));

        // BACKLOG 44: balanço de massa (desligado por padrão).
        services.Configure<BalancoMassaOptions>(
            configuration.GetSection(
                BalancoMassaOptions.SectionName));

        // BACKLOG 45: relação entre tags (desligada por padrão).
        services.Configure<RelacaoTagsOptions>(
            configuration.GetSection(
                RelacaoTagsOptions.SectionName));

        // Lido pelo PredictionContextLoader: com tudo desligado, nenhuma
        // consulta às tabelas de regra.
        services.AddSingleton(provider =>
            new IAApi.Services.AnomalyDetection.RegrasTag.RegrasTagChaves(
                LerChave<ValorCongeladoOptions>(provider),
                LerChave<ContadorVidaOptions>(provider),
                LerChave<EstadoEquipamentoOptions>(provider),
                LerChave<FaixaValidaOptions>(provider),
                provider.GetRequiredService<IOptions<OperationalRegimeForbiddenTagsOptions>>().Value,
                LerChave<BalancoMassaOptions>(provider),
                LerChave<RelacaoTagsOptions>(provider)));

        return services;
    }

    /// <summary>
    /// Chave com parâmetros inválidos fica desligada aqui (com aviso). Com a
    /// chave ligada, o registro do detector (<c>ValidateOnStart</c>) já
    /// derruba a inicialização; com ela desligada, nada muda em relação a antes.
    /// </summary>
    private static TOptions LerChave<TOptions>(IServiceProvider provider)
        where TOptions : EvidenciaIndependenteOptions, new()
    {
        try
        {
            return provider.GetRequiredService<IOptions<TOptions>>().Value;
        }
        catch (OptionsValidationException ex)
        {
            Console.WriteLine(
                $"REGRAS: {typeof(TOptions).Name} invalida, tratada como desligada: {ex.Message}");
            return new TOptions();
        }
    }

    public static IServiceCollection AddAnomalyDetectionValidation(
        this IServiceCollection services)
    {
        services.AddSingleton<
            IValidateOptions<AnomalyDetectionOptions>,
            AnomalyDetectionOptionsValidator>();

        services.AddSingleton<
            IValidateOptions<ValorCongeladoOptions>,
            EvidenciaIndependenteOptionsValidator<ValorCongeladoOptions>>();

        services.AddSingleton<
            IValidateOptions<RuidoExcessivoOptions>,
            EvidenciaIndependenteOptionsValidator<RuidoExcessivoOptions>>();

        services.AddSingleton<
            IValidateOptions<ContadorVidaOptions>,
            EvidenciaIndependenteOptionsValidator<ContadorVidaOptions>>();

        services.AddSingleton<
            IValidateOptions<EstadoEquipamentoOptions>,
            EvidenciaIndependenteOptionsValidator<EstadoEquipamentoOptions>>();

        services.AddSingleton<
            IValidateOptions<FaixaValidaOptions>,
            EvidenciaIndependenteOptionsValidator<FaixaValidaOptions>>();

        services.AddSingleton<
            IValidateOptions<BalancoMassaOptions>,
            EvidenciaIndependenteOptionsValidator<BalancoMassaOptions>>();

        services.AddSingleton<
            IValidateOptions<RelacaoTagsOptions>,
            EvidenciaIndependenteOptionsValidator<RelacaoTagsOptions>>();

        return services;
    }

    public static IServiceCollection AddAnomalyDetectionCoreServices(
    this IServiceCollection services)
{
    services.AddSingleton<
        TagBehaviorProfileResolver>();

    services.AddSingleton<
        DetectorApplicabilityPolicy>();

    return services;
}

public static IServiceCollection AddOperationalRegimeServices(
    this IServiceCollection services)
{
    services.AddScoped<
        OperationalRegimeHistoryResolver>();

    services.AddScoped<
        OperationalRegimeBaselineService>();

    services.AddScoped<
        OperationalRegimeBaselineProvider>();

    services.AddScoped<
    IAApi.Services.AnomalyDetection.Orchestration
        .PredictionDetectionPreparationService>();

    // BACKLOG 44 e 45: séries das regras (vazões do balanço, entradas e
    // condição da relação). Só consulta o histórico quando a tag tem a regra
    // cadastrada e a chave está ligada para o cliente.
    services.AddScoped<
    IAApi.Services.AnomalyDetection.Orchestration
        .SeriesRegrasService>();

    // BACKLOG 41.B: contadores em memória de relação/balanço avaliados (uma
    // instância por API, para a futura consulta da tela).
    services.AddSingleton<
    IAApi.Services.AnomalyDetection.Orchestration
        .AvaliacaoRegrasSeriesContadores>();

    

    return services;
}


}