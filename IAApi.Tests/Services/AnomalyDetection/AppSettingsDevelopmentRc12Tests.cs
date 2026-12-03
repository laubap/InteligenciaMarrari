using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

/// <summary>
/// RC-12 (decisao D4, 18/11/2026): regime combinado, HistoricoCausal e a lista
/// TAG60-TAG81 do PK2 ligados por padrao SO em Development
/// (appsettings.Development.json). O appsettings.json (base e Production)
/// continua sem as secoes; ligar em Production fica para a tarefa 21.
/// So le os arquivos do repositorio; nada sobe.
/// </summary>
public class AppSettingsDevelopmentRc12Tests
{
    [Fact]
    public void Development_LigaHistoricoCausalERegimeCombinado_EProibeTag60a81NoPk2()
    {
        using var provider = BuildProvider(Configuracao("Development"));

        Assert.True(provider.GetRequiredService<IOptions<HistoricoCausalOptions>>().Value.Habilitado);
        Assert.Equal(
            HistoricoCausalOptions.ToleranciaMinutosPadrao,
            provider.GetRequiredService<IOptions<HistoricoCausalOptions>>().Value.ToleranciaMinutos);
        Assert.True(provider.GetRequiredService<IOptions<RegimeCombinadoOptions>>().Value.Habilitado);

        var proibidas = provider.GetRequiredService<IOptions<OperationalRegimeForbiddenTagsOptions>>().Value;
        Assert.Equal(new[] { "PK2" }, proibidas.TagsProibidasPorCliente.Keys);
        // As duas grafias: a do banco e do Bridge (PK2.TAGnn, a que o provider recebe
        // no PK2; IsForbidden compara o nome inteiro) e a curta (TAGnn, defesa extra).
        Assert.Equal(
            Enumerable.Range(60, 22).Select(n => $"PK2.TAG{n}").Concat(Enumerable.Range(60, 22).Select(n => $"TAG{n}")),
            proibidas.TagsProibidasPorCliente["PK2"]);
        foreach (var tag in new[] { "PK2.TAG73", "PK2.TAG60", "PK2.TAG81", "TAG73", "TAG60", "TAG81", "pk2.tag73" })
            Assert.True(proibidas.IsForbidden("PK2", tag), tag);
        foreach (var tag in new[] { "PK2.TAG59", "PK2.TAG82", "PK2.TAG42", "TAG59", "TAG82", "TAG42" })
            Assert.False(proibidas.IsForbidden("PK2", tag), tag);
        // So o PK2: a lista nao bloqueia tags de outro cliente.
        Assert.False(proibidas.IsForbidden("PK7", "TAG73"));
        Assert.False(proibidas.IsForbidden("PK7", "PK2.TAG73"));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ForaDeDevelopment_TudoContinuaDesligado(string ambiente)
    {
        using var provider = BuildProvider(Configuracao(ambiente));

        Assert.False(provider.GetRequiredService<IOptions<HistoricoCausalOptions>>().Value.Habilitado);
        Assert.False(provider.GetRequiredService<IOptions<RegimeCombinadoOptions>>().Value.Habilitado);
        Assert.Empty(provider.GetRequiredService<IOptions<OperationalRegimeForbiddenTagsOptions>>().Value.TagsProibidasPorCliente);
    }

    [Fact]
    public void Development_NaoMudaOsPesosNemOLimiarDoAppsettingsBase()
    {
        // O Development so acrescenta as tres secoes; deteccao (pesos, limiar) vem do base.
        var baseConfig = new ConfigurationBuilder().AddJsonFile(Arquivo("appsettings.json"), optional: false).Build();
        var desenvolvimento = Configuracao("Development");

        foreach (var chave in baseConfig.GetSection("AnomalyDetection").AsEnumerable(makePathsRelative: false)
                     .Where(p => p.Value is not null))
        {
            Assert.Equal(chave.Value, desenvolvimento[chave.Key]);
        }

        var acrescentadas = desenvolvimento.GetSection("AnomalyDetection").AsEnumerable(makePathsRelative: false)
            .Where(p => p.Value is not null && baseConfig[p.Key] is null)
            .Select(p => p.Key)
            .ToList();
        Assert.All(acrescentadas, k => Assert.True(
            k.StartsWith("AnomalyDetection:HistoricoCausal:", StringComparison.Ordinal) ||
            k.StartsWith("AnomalyDetection:RegimeCombinado:", StringComparison.Ordinal) ||
            k.StartsWith("AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente:PK2:", StringComparison.Ordinal),
            $"chave inesperada no Development: {k}"));
        Assert.Equal(2 + 44, acrescentadas.Count);
    }

    [Fact]
    public void HistoricoPeriodoIncluiFim_LigadaSoNoDevelopment_ODaDemo()
    {
        // BACKLOG 41.B: o Subir-Demo sobe a API em Development; fora dele, a chave fica desligada.
        var baseConfig = new ConfigurationBuilder().AddJsonFile(Arquivo("appsettings.json"), optional: false).Build();

        Assert.False(BridgeHistoricoService.LerHistoricoPeriodoIncluiFim(baseConfig));
        Assert.True(BridgeHistoricoService.LerHistoricoPeriodoIncluiFim(Configuracao("Development")));
        Assert.Equal(baseConfig["Bridge:BaseUrl"], Configuracao("Development")["Bridge:BaseUrl"]);
    }

    /// <summary>Mesma ordem do host da API: appsettings.json e depois appsettings.{ambiente}.json (opcional).</summary>
    private static IConfiguration Configuracao(string ambiente) =>
        new ConfigurationBuilder()
            .AddJsonFile(Arquivo("appsettings.json"), optional: false)
            .AddJsonFile(Arquivo($"appsettings.{ambiente}.json"), optional: true)
            .Build();

    private static ServiceProvider BuildProvider(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        AnomalyDetectionServiceCollectionExtensions.AddAnomalyDetectionConfiguration(services, configuration);
        return services.BuildServiceProvider();
    }

    private static string Arquivo(string nome)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "IAApi.csproj")))
                return Path.Combine(directory.FullName, nome);
            directory = directory.Parent;
        }

        throw new FileNotFoundException("Raiz da API (IAApi.csproj) nao encontrada.");
    }
}
