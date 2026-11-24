using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using IAApi.Services.AnomalyDetection.Interpretation;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.Presentation;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.AnomalyDetection.Runtime;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 43, G0 parte 2: leitura das regras por tag (PredictionContextLoader
/// → DetectorInput.Regras), chaves novas e registro comum na DI. SQLite em
/// memória; clientes, tags e equipamentos fictícios.
/// </summary>
public class RegrasTagLeituraTests
{
    private const string Cliente = "C1";

    // ------------------------------------------------------------------
    // PredictionContextLoader.CarregarRegras
    // ------------------------------------------------------------------

    [Fact]
    public void ChavesDesligadas_NenhumaConsulta_Nulo()
    {
        using var connection = M.AbrirConexao();
        using var db = BancoComRegras(connection);
        // Sem as tabelas, qualquer consulta falharia: prova que nada é lido.
        ApagarTabelasDeRegra(connection);

        Assert.Null(new PredictionContextLoader(db, new ProcessoAnaliseService(db)).CarregarRegras(Cliente, "T1"));
        Assert.Null(Loader(db, RegrasTagChaves.Desligadas).CarregarRegras(Cliente, "T1"));
        // Chave ligada para outro cliente: também nenhuma consulta.
        Assert.Null(Loader(db, TodasLigadas("OUTRO")).CarregarRegras(Cliente, "T1"));
    }

    [Fact]
    public void TodasLigadas_TrazAs4RegrasDaTag()
    {
        using var connection = M.AbrirConexao();
        using var db = BancoComRegras(connection);

        var regras = Loader(db, TodasLigadas(Cliente)).CarregarRegras(Cliente, "T1");

        Assert.NotNull(regras);
        Assert.Equal(new RegraContadorVida(30, 999, 5, 4), regras.ContadorVida);
        Assert.Equal("Motor 1", regras.EstadoEquipamento!.Equipamento);
        Assert.Equal("3=Defeito;9=Bloqueado", regras.EstadoEquipamento.Estados.Formatar());
        Assert.Equal(0.01, regras.EstadoEquipamento.ToleranciaEstado);
        Assert.Equal(new RegraFaixaValida(-5, 50, true, false, 0.5, 2), regras.FaixaValida);
        Assert.Equal(new AjusteValorCongelado(true, null, 20, 0.1, null, null, null), regras.ValorCongelado);
        Assert.False(regras.Vazia);
    }

    [Fact]
    public void SoUmaChaveLigada_SoAquelaRegraELida()
    {
        using var connection = M.AbrirConexao();
        using var db = BancoComRegras(connection);
        var chaves = new RegrasTagChaves(
            faixaValida: new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

        var regras = Loader(db, chaves).CarregarRegras(Cliente, "T1");

        Assert.NotNull(regras!.FaixaValida);
        Assert.Null(regras.ContadorVida);
        Assert.Null(regras.EstadoEquipamento);
        Assert.Null(regras.ValorCongelado);
    }

    [Fact]
    public void LinhaInativa_NaoVem_MasAjusteDoCongeladoInativoVem()
    {
        using var connection = M.AbrirConexao();
        using var db = BancoComRegras(connection);
        foreach (var l in db.TagsContadoresVidaIa) l.Ativo = false;
        foreach (var l in db.TagsEstadosEquipamentoIa) l.Ativo = false;
        foreach (var l in db.TagsFaixasValidasIa) l.Ativo = false;
        foreach (var l in db.TagsValoresCongeladosIa) l.Ativo = false;
        db.SaveChanges();

        var regras = Loader(db, TodasLigadas(Cliente)).CarregarRegras(Cliente, "T1");

        // Ativo = false no congelado desliga o detector na tag: a linha precisa chegar.
        Assert.NotNull(regras);
        Assert.Null(regras.ContadorVida);
        Assert.Null(regras.EstadoEquipamento);
        Assert.Null(regras.FaixaValida);
        Assert.False(regras.ValorCongelado!.Ativo);
    }

    [Fact]
    public void OutraTag_OutroCliente_EUmaTagSemRegra_DaoNulo()
    {
        using var connection = M.AbrirConexao();
        using var db = BancoComRegras(connection);
        var loader = Loader(db, new RegrasTagChaves(
            new ValorCongeladoOptions { Habilitado = true, ClientesHabilitados = [Cliente, "OUTRO"] },
            new ContadorVidaOptions { Habilitado = true, ClientesHabilitados = [Cliente, "OUTRO"] },
            new EstadoEquipamentoOptions { Habilitado = true, ClientesHabilitados = [Cliente, "OUTRO"] },
            new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cliente, "OUTRO"] }));

        Assert.Null(loader.CarregarRegras(Cliente, "SEM-REGRA"));
        Assert.Null(loader.CarregarRegras("OUTRO", "T1"));
        Assert.NotNull(loader.CarregarRegras(Cliente, "T1"));
    }

    [Fact]
    public void TagProibidaNoCliente_Nulo()
    {
        using var connection = M.AbrirConexao();
        using var db = BancoComRegras(connection);
        var chaves = new RegrasTagChaves(
            contadorVida: new ContadorVidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] },
            proibidas: new OperationalRegimeForbiddenTagsOptions
            {
                TagsProibidasPorCliente = new() { [Cliente] = ["T1"] }
            });

        Assert.Null(Loader(db, chaves).CarregarRegras(Cliente, "T1"));
    }

    [Fact]
    public void EstadosInvalidosNoBanco_RegraDeEstadoNaoAplicada()
    {
        using var connection = M.AbrirConexao();
        using var db = BancoComRegras(connection);
        // Linha gravada por fora do cadastro (que validaria).
        M.EscalarBruto(connection, "UPDATE TagsEstadosEquipamentoIa SET EstadosAnomalos = '3'");

        var regras = Loader(db, TodasLigadas(Cliente)).CarregarRegras(Cliente, "T1");

        Assert.Null(regras!.EstadoEquipamento);
        Assert.NotNull(regras.ContadorVida);
    }

    [Fact]
    public void FalhaAoLer_RegraNaoAplicada_SemDerrubarAAvaliacao()
    {
        using var connection = M.AbrirConexao();
        using var db = BancoComRegras(connection);
        ApagarTabelasDeRegra(connection);

        Assert.Null(Loader(db, TodasLigadas(Cliente)).CarregarRegras(Cliente, "T1"));
    }

    // ------------------------------------------------------------------
    // PredictionService: a regra chega ao detector
    // ------------------------------------------------------------------

    [Fact]
    public async Task PredictionService_ChaveLigada_RegraChegaAoDetector_DesligadaNao()
    {
        var desligada = await Detectar(RegrasTagChaves.Desligadas);
        var ligada = await Detectar(new RegrasTagChaves(
            contadorVida: new ContadorVidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] }));

        Assert.False(desligada.Resposta.EhAnomalia);
        Assert.Null(desligada.RegrasRecebidas);
        Assert.True(ligada.Resposta.EhAnomalia);
        Assert.Equal(new RegraContadorVida(30, 999, 5, 4), ligada.RegrasRecebidas!.ContadorVida);
    }

    // ------------------------------------------------------------------
    // Chaves novas e DI
    // ------------------------------------------------------------------

    [Fact]
    public void Chaves_PadraoDesligadas_ComPadroesGenericos_ESemSecaoNoAppsettings()
    {
        using var provider = Provider(new Dictionary<string, string?>());

        var contador = provider.GetRequiredService<IOptions<ContadorVidaOptions>>().Value;
        var estado = provider.GetRequiredService<IOptions<EstadoEquipamentoOptions>>().Value;
        var faixa = provider.GetRequiredService<IOptions<FaixaValidaOptions>>().Value;
        Assert.False(contador.Habilitado);
        Assert.False(estado.Habilitado);
        Assert.False(faixa.Habilitado);
        Assert.Equal(10, contador.ToleranciaPercentualPadrao);
        Assert.Equal(3, contador.JanelaMinutosPadrao);
        Assert.Equal(0, faixa.RetencaoMinutosPadrao);
        Assert.False(provider.GetRequiredService<RegrasTagChaves>().AlgumaPara(Cliente));
        Assert.Equal("AnomalyDetection:ContadorVida", ContadorVidaOptions.SectionName);
        Assert.Equal("AnomalyDetection:EstadoEquipamento", EstadoEquipamentoOptions.SectionName);
        Assert.Equal("AnomalyDetection:FaixaValida", FaixaValidaOptions.SectionName);
    }

    [Fact]
    public void Chaves_LigadasPelaSecao_ChegamAoRegrasTagChaves_EAoLoaderPelaDi()
    {
        using var provider = Provider(new Dictionary<string, string?>
        {
            ["AnomalyDetection:FaixaValida:Habilitado"] = "true",
            ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente:C1:0"] = "GAB"
        });

        var chaves = provider.GetRequiredService<RegrasTagChaves>();

        Assert.True(chaves.FaixaValidaPara(Cliente));
        Assert.False(chaves.ContadorVidaPara(Cliente));
        Assert.False(chaves.FaixaValidaPara("OUTRO"));
        Assert.True(chaves.TagProibida(Cliente, "GAB"));
    }

    [Theory]
    [InlineData("AnomalyDetection:ContadorVida:ToleranciaPercentualPadrao", "100")]
    [InlineData("AnomalyDetection:ContadorVida:JanelaMinutosPadrao", "0")]
    [InlineData("AnomalyDetection:FaixaValida:RetencaoMinutosPadrao", "-1")]
    public void Chaves_ParametroInvalido_ValidadorRecusa_ERegrasTratamComoDesligada(string chave, string valor)
    {
        var secao = chave[..chave.LastIndexOf(':')];
        using var provider = Provider(new Dictionary<string, string?>
        {
            [secao + ":Habilitado"] = "true",
            [secao + ":ClientesHabilitados:0"] = Cliente,
            [chave] = valor
        });

        Assert.ThrowsAny<OptionsValidationException>(() =>
            secao.EndsWith("ContadorVida")
                ? (object)provider.GetRequiredService<IOptions<ContadorVidaOptions>>().Value
                : provider.GetRequiredService<IOptions<FaixaValidaOptions>>().Value);
        Assert.False(provider.GetRequiredService<RegrasTagChaves>().AlgumaPara(Cliente));
    }

    [Fact]
    public void AddEvidenciaIndependente_ChaveDesligada_NaoRegistra_Ligada_RegistraComValidacaoNoInicio()
    {
        static ServiceCollection Servicos(Dictionary<string, string?> valores, out IConfiguration configuration)
        {
            configuration = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
            var services = new ServiceCollection();
            services.AddAnomalyDetectionConfiguration(configuration);
            services.AddAnomalyDetectionValidation();
            return services;
        }

        var desligada = Servicos(new(), out var c1);
        desligada.AddEvidenciaIndependente<FaixaValidaOptions>(c1, FaixaValidaOptions.SectionName,
            (_, _) => throw new InvalidOperationException("não deveria criar"));
        Assert.DoesNotContain(desligada, d => d.ServiceType == typeof(IAnomalyDetector));

        var ligada = Servicos(new()
        {
            ["AnomalyDetection:FaixaValida:Habilitado"] = "true",
            ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = Cliente
        }, out var c2);
        FaixaValidaOptions? recebida = null;
        ligada.AddEvidenciaIndependente<FaixaValidaOptions>(c2, FaixaValidaOptions.SectionName, (_, o) =>
        {
            recebida = o;
            return new StatisticalDetector(new AnomalyDetectionOptions());
        });
        using var provider = ligada.BuildServiceProvider();
        Assert.Single(provider.GetServices<IAnomalyDetector>());
        Assert.True(recebida!.Habilitado);
        Assert.Contains(ligada, d => d.ServiceType == typeof(IStartupValidator));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static PredictionContextLoader Loader(AppDbContext db, RegrasTagChaves chaves) =>
        new(db, new ProcessoAnaliseService(db), chaves);

    private static RegrasTagChaves TodasLigadas(string cliente) => new(
        new ValorCongeladoOptions { Habilitado = true, ClientesHabilitados = [cliente] },
        new ContadorVidaOptions { Habilitado = true, ClientesHabilitados = [cliente] },
        new EstadoEquipamentoOptions { Habilitado = true, ClientesHabilitados = [cliente] },
        new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [cliente] });

    private static AppDbContext BancoComRegras(SqliteConnection connection)
    {
        var db = M.CriarContexto(connection);
        db.Database.Migrate();
        var equipamento = new EquipamentoIa { ClienteId = Cliente, Nome = "Motor 1" };
        db.EquipamentosIa.Add(equipamento);
        db.SaveChanges();
        db.TagsContadoresVidaIa.Add(new TagContadorVidaIa
            { ClienteId = Cliente, TagName = "T1", AvancoEsperadoPorMinuto = 30, ValorMaximo = 999, ToleranciaPercentual = 5, JanelaMinutos = 4 });
        db.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
            { ClienteId = Cliente, TagName = "T1", EquipamentoIaId = equipamento.Id, EstadosAnomalos = "3=Defeito;9=Bloqueado", ToleranciaEstado = 0.01 });
        db.TagsFaixasValidasIa.Add(new TagFaixaValidaIa
            { ClienteId = Cliente, TagName = "T1", Minimo = -5, Maximo = 50, MinimoIndicaFalha = true, MaximoIndicaFalha = false, Tolerancia = 0.5, RetencaoMinutos = 2 });
        db.TagsValoresCongeladosIa.Add(new TagValorCongeladoIa
            { ClienteId = Cliente, TagName = "T1", MinimoMinutos = 20, ToleranciaIgualdade = 0.1 });
        // Mesma tag em outro cliente: nunca pode aparecer para C1.
        db.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = "OUTRO", TagName = "T2", Minimo = 0, Maximo = 1 });
        db.SaveChanges();
        db.ChangeTracker.Clear();
        return db;
    }

    private static void ApagarTabelasDeRegra(SqliteConnection connection)
    {
        foreach (var tabela in new[] { "TagsContadoresVidaIa", "TagsEstadosEquipamentoIa", "TagsFaixasValidasIa", "TagsValoresCongeladosIa" })
            M.EscalarBruto(connection, $"DROP TABLE \"{tabela}\"");
    }

    private static ServiceProvider Provider(Dictionary<string, string?> valores)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
        var services = new ServiceCollection();
        services.AddAnomalyDetectionConfiguration(configuration);
        services.AddAnomalyDetectionValidation();
        return services.BuildServiceProvider();
    }

    private sealed record Execucao(AnomaliaResponse Resposta, RegrasTagEntrada? RegrasRecebidas);

    /// <summary>
    /// PredictionService real com o histórico em memória e um ensemble com o
    /// detector Z-Score mais um detector de regra de teste, que confirma só se a
    /// regra de contador de vida chegar no DetectorInput.
    /// </summary>
    private static async Task<Execucao> Detectar(RegrasTagChaves chaves)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = BancoComRegras(connection);
        var leitura = new DateTime(2026, 11, 24, 12, 0, 0);
        db.TagsIaConfig.Add(new TagIaConfig { ClienteId = Cliente, TagName = "T1", IaAtiva = true });
        db.PerfisIa.Add(new TagPerfilIa
        {
            ClienteId = Cliente, TagName = "T1", Media = 100, DesvioPadrao = 5, VariacaoMinimaRelevante = 1,
            DeadbandSugerido = 1, ConfiancaDeadband = 75, VariacaoMinimaCalculadaAutomaticamente = true,
            DataTreinamento = leitura.AddDays(-1)
        });
        await db.SaveChangesAsync();

        var options = new AnomalyDetectionOptions();
        var regra = new RegraCapturada();
        var ensemble = new EnsembleDetectionService(
            [new StatisticalDetector(options), regra], Options.Create(options),
            new TagBehaviorProfileResolver(), new DetectorApplicabilityPolicy());
        var history = new HistoricoFixo(leitura);
        var decision = new PredictionDecisionOrchestrationService(
            ensemble,
            new PredictionInterpretationService(
                new AnomalyInterpretationContextBuilder(new TagContextoIaService(db)), new InterpretacaoFixa()),
            new RuntimeFunctionalDecisionContextProvider(new RuntimeFunctionalDecisionStateStore(), Options.Create(options)),
            new PredictionRuntimeDecisionService(
                new RuntimeFunctionalDecisionCandidateFactory(), new RuntimeAnomalyDecisionResolver(),
                new RuntimeAnomalyDecisionOptions { Enabled = false }, new RuntimeDecisionMetrics()));
        var postDecision = new PredictionPostDecisionAnalysisService(
            new AnaliseRelacionadasService(db, null!),
            new PredictionRiskAnalysisService(new RiskScoreService(), new ExplicacaoRiscoService()),
            new PredictionTrendAnalysisService(new TendenciaRiscoService(db), new TendenciaValorService(history)),
            new FeedbackAnomaliaAnaliseService(db));
        var finalization = new PredictionFinalizationService(
            new AnomaliaHistoricoService(db),
            new PredictionResponseBuilder(new PredictionDependencyMapper(new InterpretacaoDependenciasService())));
        var prediction = new PredictionService(
            new PredictionContextLoader(db, new ProcessoAnaliseService(db), chaves),
            postDecision, finalization, decision,
            new PredictionDetectionPreparationService(history),
            multivariateShadowRuntimeCoordinator: null);

        var resposta = await prediction.Detectar(new AnomaliaRequest
        {
            ClienteId = Cliente, TagName = "T1", Valor = 100, DataHora = leitura
        });
        return new Execucao(resposta, regra.Recebidas);
    }

    private sealed class RegraCapturada : IDetectorDeRegraCadastrada
    {
        public RegrasTagEntrada? Recebidas { get; private set; }

        public string Nome => "Regra capturada";

        public double Peso => 0;

        public bool TemCadastroPara(DetectorInput input) => input.Regras?.ContadorVida is not null;

        public DetectorResult Detectar(DetectorInput input)
        {
            Recebidas = input.Regras;
            var confirma = TemCadastroPara(input);
            return new DetectorResult
            {
                Detector = Nome, Aplicavel = true, EhAnomalia = confirma, Score = confirma ? 5 : 0,
                ScoreNormalizado = confirma ? 100 : 0, Peso = 0,
                EvidenceRole = DetectorEvidenceRole.IndependentEvidence, Explicacao = "teste"
            };
        }
    }

    /// <summary>60 leituras de 1 min antes da leitura, em torno de 100.</summary>
    private sealed class HistoricoFixo(DateTime leitura) : IHistoricoService
    {
        private List<LeituraBruta> Serie() =>
            Enumerable.Range(1, 60)
                .Select(i => new LeituraBruta { DataHora = leitura.AddMinutes(-i), Valor = 100 + (i % 5) - 2 })
                .OrderBy(p => p.DataHora)
                .ToList();

        public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) => Serie();

        public List<LeituraBruta> BuscarHistoricoPorPeriodo(string clienteId, string tagName, DateTime inicio, DateTime fim) =>
            Serie().Where(p => p.DataHora >= inicio && p.DataHora < fim).ToList();
    }

    private sealed class InterpretacaoFixa : IAnomalyInterpretationService
    {
        public Task<AnomalyInterpretationResult> InterpretarAsync(
            AnomalyInterpretationContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AnomalyInterpretationResult
            {
                Resumo = "Teste", InterpretacaoTecnica = "Teste", Severidade = "Normal", ModeloUtilizado = "Teste"
            });
    }
}
