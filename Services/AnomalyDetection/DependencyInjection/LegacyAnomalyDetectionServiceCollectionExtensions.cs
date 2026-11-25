using IAApi.Services.AnomalyDetection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IAApi.Services.AnomalyDetection.DependencyInjection;

public static class LegacyAnomalyDetectionServiceCollectionExtensions
{
    /// <summary>
    /// Detectores legados mais os de evidência independente (BACKLOG 33)
    /// cuja chave estiver ligada na configuração. A chave é lida na
    /// inicialização: com ela desligada (padrão), o detector nem é
    /// registrado e o ensemble fica exatamente como antes. Mudar a chave
    /// exige reiniciar a API.
    /// </summary>
    public static IServiceCollection AddLegacyAnomalyDetectionServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddLegacyAnomalyDetectionServices();

        services.AddEvidenciaIndependente<ValorCongeladoOptions>(
            configuration,
            ValorCongeladoOptions.SectionName,
            (provider, options) =>
                new ValorCongeladoDetector(
                    options,
                    provider.GetRequiredService<TagBehaviorProfileResolver>()));

        // BACKLOG 43 (A3): estado do equipamento, depois do congelado.
        services.AddEvidenciaIndependente<EstadoEquipamentoOptions>(
            configuration,
            EstadoEquipamentoOptions.SectionName,
            (_, options) => new EstadoEquipamentoDetector(options));

        // BACKLOG 43 (A4): faixa válida, depois do estado.
        services.AddEvidenciaIndependente<FaixaValidaOptions>(
            configuration,
            FaixaValidaOptions.SectionName,
            (_, options) => new FaixaValidaDetector(options));

        // BACKLOG 43 (A2): contador de vida, depois da faixa.
        services.AddEvidenciaIndependente<ContadorVidaOptions>(
            configuration,
            ContadorVidaOptions.SectionName,
            (_, options) => new ContadorVidaDetector(options));

        // BACKLOG 44: balanço de massa, depois do contador.
        services.AddEvidenciaIndependente<BalancoMassaOptions>(
            configuration,
            BalancoMassaOptions.SectionName,
            (_, options) => new BalancoMassaDetector(options));

        // BACKLOG 45: relação entre tags, depois do balanço.
        services.AddEvidenciaIndependente<RelacaoTagsOptions>(
            configuration,
            RelacaoTagsOptions.SectionName,
            (_, options) => new RelacaoTagsDetector(options));

        return services;
    }

    /// <summary>
    /// Registro comum dos detectores de evidência independente (BACKLOG 33 e
    /// 43): só com <c>Habilitado = true</c> na seção, lida na inicialização.
    /// Com a chave desligada, o detector nem é registrado e o ensemble fica
    /// exatamente como antes. Configuração inválida derruba a inicialização
    /// (<c>ValidateOnStart</c>), e não cada avaliação de tag. Mudar a chave
    /// exige reiniciar a API.
    /// </summary>
    public static IServiceCollection AddEvidenciaIndependente<TOptions>(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName,
        Func<IServiceProvider, TOptions, IAnomalyDetector> criar)
        where TOptions : EvidenciaIndependenteOptions
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(criar);

        var opcoes =
            configuration
                .GetSection(sectionName)
                .Get<TOptions>();

        if (opcoes?.Habilitado != true)
            return services;

        services.AddOptions<TOptions>()
            .ValidateOnStart();

        services.AddScoped<IAnomalyDetector>(provider =>
            criar(
                provider,
                provider
                    .GetRequiredService<IOptions<TOptions>>()
                    .Value));

        return services;
    }

    public static IServiceCollection AddLegacyAnomalyDetectionServices(
        this IServiceCollection services)
    {
services.AddScoped<IAnomalyDetector>(provider =>
    new StatisticalDetector(
        provider
            .GetRequiredService<IOptions<AnomalyDetectionOptions>>()
            .Value));

services.AddScoped<IAnomalyDetector>(provider =>
    new MadDetector(
        provider
            .GetRequiredService<IOptions<AnomalyDetectionOptions>>()
            .Value));

        services.AddScoped<IAnomalyDetector>(provider =>
            new EwmaDetector(
                provider
                    .GetRequiredService<IOptions<AnomalyDetectionOptions>>()
                    .Value));

        services.AddScoped<IAnomalyDetector>(provider =>
            new RateOfChangeDetector(
                provider
                    .GetRequiredService<IOptions<AnomalyDetectionOptions>>()
                    .Value));

        services.AddScoped<IAnomalyDetector>(provider =>
            new PersistenceDetector(
                provider
                    .GetRequiredService<IOptions<AnomalyDetectionOptions>>()
                    .Value));

              services.AddScoped<IAnomalyDetector>(provider =>
            new LevelShiftDetector(
                provider
                    .GetRequiredService<IOptions<AnomalyDetectionOptions>>()
                    .Value));

        services.AddScoped<
            EnsembleDetectionService>();

        return services;
    }
}