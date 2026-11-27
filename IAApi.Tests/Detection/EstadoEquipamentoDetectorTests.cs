using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace IAApi.Tests.Detection;

/// <summary>
/// BACKLOG 43, A3: estado do equipamento como evidência independente. A
/// regra vem toda do cadastro (<see cref="DetectorInput.Regras"/>); aqui só
/// nomes e estados fictícios ("Equipamento X", "7=Defeito"), nada de planta.
/// </summary>
public class EstadoEquipamentoDetectorTests
{
    private const string Cliente = "CLIENTE-TESTE";
    private static readonly DateTime Inicio = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Unspecified);

    // ------------------------------------------------------------------
    // Detector, direto
    // ------------------------------------------------------------------

    [Fact]
    public void EstadoCadastrado_Confirma_MensagemSoComOCadastro()
    {
        var resultado = Detector().Detectar(Entrada(valorAtual: 7, Regra("Equipamento X", "7=Defeito")));

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(100, resultado.ScoreNormalizado);
        Assert.Equal(5, resultado.Score);
        Assert.Equal(0, resultado.Peso);
        Assert.Equal(EstadoEquipamentoDetector.NomeDetector, resultado.Detector);
        Assert.Equal(DetectorEvidenceRole.IndependentEvidence, resultado.EvidenceRole);
        Assert.Equal("Equipamento X em Defeito (estado 7).", resultado.Explicacao);
        Assert.Equal(7, resultado.Metricas["valorEstado"]);
        Assert.Equal(1, resultado.Metricas["estadoAnomalo"]);
        Assert.Equal(7, resultado.Metricas["valorEstadoCadastrado"]);
        Assert.Equal(1, resultado.Metricas["estadosAnomalosCadastrados"]);
    }

    [Fact]
    public void OutroCadastro_OutraMensagem_NadaFixoNoCodigo()
    {
        var resultado = Detector().Detectar(
            Entrada(valorAtual: 13, Regra("Compressor Y", "9=Bloqueio;13=Sobretemperatura")));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal("Compressor Y em Sobretemperatura (estado 13).", resultado.Explicacao);
        Assert.Equal(2, resultado.Metricas["estadosAnomalosCadastrados"]);
    }

    [Fact]
    public void G1_FraseDaMensagemComNumerosPtBr_ExplicacaoTecnicaIgual()
    {
        var resultado = Detector().Detectar(Entrada(valorAtual: 1500, Regra("Equipamento X", "1500=Defeito")));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal("Equipamento X em Defeito (estado 1500).", resultado.Explicacao);
        Assert.Equal("Equipamento X em Defeito (estado 1.500).", resultado.ExplicacaoCliente);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(6.99)]
    [InlineData(-7)]
    public void EstadoForaDaLista_AplicavelSemAlarme(double valor)
    {
        var resultado = Detector().Detectar(Entrada(valor, Regra("Equipamento X", "7=Defeito")));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.ScoreNormalizado);
        Assert.Equal(0, resultado.Metricas["estadoAnomalo"]);
        Assert.False(resultado.Metricas.ContainsKey("valorEstadoCadastrado"));
        Assert.StartsWith("Equipamento X: estado ", resultado.Explicacao);
    }

    [Theory]
    [InlineData(7.0005, true)]
    [InlineData(6.9991, true)]
    [InlineData(7.002, false)]
    public void ToleranciaDoCadastro(double valor, bool confirma)
    {
        var resultado = Detector().Detectar(Entrada(valor, Regra("Equipamento X", "7=Defeito", tolerancia: 0.001)));

        Assert.Equal(confirma, resultado.EhAnomalia);
        Assert.Equal(0.001, resultado.Metricas["toleranciaEstado"]);
    }

    [Fact]
    public void SemCadastroDeEstado_NaoAplicavel()
    {
        var detector = Detector();
        var semRegras = Entrada(7, regras: null);
        var outraRegra = Entrada(7, new RegrasTagEntrada(new RegraContadorVida(60, null, null, null), null, null, null));

        foreach (var entrada in new[] { semRegras, outraRegra })
        {
            Assert.False(detector.TemCadastroPara(entrada));
            var resultado = detector.Detectar(entrada);
            Assert.False(resultado.Aplicavel);
            Assert.False(resultado.EhAnomalia);
            Assert.Equal(DetectorDiagnosticReasonCodes.NoRegisteredRule, resultado.NonApplicabilityReasonCode);
        }

        Assert.True(detector.TemCadastroPara(Entrada(7, Regras(Regra("Equipamento X", "7=Defeito")))));
    }

    [Theory]
    [InlineData(false, "CLIENTE-TESTE")]
    [InlineData(true, "OUTRO-CLIENTE")]
    [InlineData(true, null)]
    public void ChaveDesligadaOuClienteFora_NaoAplicavel(bool habilitado, string? clienteHabilitado)
    {
        var options = new EstadoEquipamentoOptions
        {
            Habilitado = habilitado,
            ClientesHabilitados = clienteHabilitado is null ? [] : [clienteHabilitado]
        };

        var resultado = new EstadoEquipamentoDetector(options)
            .Detectar(Entrada(7, Regras(Regra("Equipamento X", "7=Defeito"))));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector, resultado.NonApplicabilityReasonCode);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void LeituraNaoFinita_NaoAplicavel(double valor)
    {
        var resultado = Detector().Detectar(Entrada(valor, Regras(Regra("Equipamento X", "7=Defeito"))));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Ensemble real: tag discreta (tipo cadastrado "digital")
    // ------------------------------------------------------------------

    [Fact]
    public void TagDigitalComCadastro_SoOEstadoRoda_OsSeisDaMediaContinuamBloqueados()
    {
        var anomalo = Ensemble(ComEstado: true).Detectar(Entrada(7, Regras(Regra("Equipamento X", "7=Defeito")), "digital"));
        var normal = Ensemble(ComEstado: true).Detectar(Entrada(0, Regras(Regra("Equipamento X", "7=Defeito")), "digital"));

        Assert.True(anomalo.EhAnomalia);
        Assert.Equal(100, anomalo.ScoreNormalizado, precision: 10);
        Assert.Equal("IndependentEvidenceOnly", anomalo.AggregationPolicy);
        Assert.False(normal.EhAnomalia);

        foreach (var resultado in new[] { anomalo, normal })
        {
            Assert.Equal(7, resultado.DetalhesDetectores.Count);
            Assert.All(resultado.DetalhesDetectores.Where(d => d.Nome != EstadoEquipamentoDetector.NomeDetector), d =>
                Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
            Assert.Equal(DetectorDiagnosticReasonCodes.ExcludedIndependentEvidence,
                resultado.DetalhesDetectores.Single(d => d.Nome == EstadoEquipamentoDetector.NomeDetector)
                    .AggregationExclusionReasonCode);
        }
    }

    [Fact]
    public void TagDigitalSemCadastro_TudoBloqueadoComoHoje()
    {
        var hoje = Ensemble(ComEstado: false).Detectar(Entrada(7, regras: null, "digital"));
        var agora = Ensemble(ComEstado: true).Detectar(Entrada(7, regras: null, "digital"));

        Assert.False(agora.EhAnomalia);
        Assert.Equal(hoje.EhAnomalia, agora.EhAnomalia);
        Assert.Equal(hoje.Aplicavel, agora.Aplicavel);
        Assert.Equal(hoje.ScoreNormalizado, agora.ScoreNormalizado);
        Assert.Equal(hoje.AggregationPolicy, agora.AggregationPolicy);
        Assert.All(agora.DetalhesDetectores, d =>
            Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
    }

    // ------------------------------------------------------------------
    // Só acrescenta alarmes: nenhum minuto 1 -> 0, média idêntica
    // ------------------------------------------------------------------

    [Fact]
    public void TagContinua_VarreduraDeLeituras_NenhumUmParaZero_MediaIdentica()
    {
        // Tag contínua com cadastro de estado (caso artificial) e leituras de
        // normais a muito fora: a média decide como antes; o estado só soma.
        var regras = Regras(Regra("Equipamento X", "100=Defeito;250=Parado"));
        var sem = Ensemble(ComEstado: false);
        var com = Ensemble(ComEstado: true);
        var ganhos = 0;

        foreach (var valor in new[] { 80.0, 95, 100, 100.0004, 103, 110, 130, 180, 250, 400 })
        {
            var antes = sem.Detectar(Entrada(valor, regras, "continuo"));
            var depois = com.Detectar(Entrada(valor, regras, "continuo"));

            Assert.False(antes.EhAnomalia && !depois.EhAnomalia, $"1 -> 0 em {valor}");
            Assert.Equal(antes.Metricas["somaPesosAplicaveis"], depois.Metricas["somaPesosAplicaveis"]);
            var mediaDepois = depois.Metricas.TryGetValue("scoreMediaPonderada", out var m) ? m : depois.ScoreNormalizado;
            Assert.Equal(antes.ScoreNormalizado, mediaDepois, precision: 10);
            if (!antes.EhAnomalia && depois.EhAnomalia)
                ganhos++;
        }

        // 100, 100.0004 e 250 estão na lista; pelo menos um deles fica abaixo do limiar da média.
        Assert.True(ganhos >= 1);
    }

    // ------------------------------------------------------------------
    // DI: só com a chave ligada, depois do valor congelado
    // ------------------------------------------------------------------

    [Fact]
    public void DI_ChaveDesligada_NaoRegistra()
    {
        Assert.DoesNotContain(EstadoEquipamentoDetector.NomeDetector, DetectoresRegistrados(new()));
        Assert.DoesNotContain(EstadoEquipamentoDetector.NomeDetector, DetectoresRegistrados(new()
        {
            ["AnomalyDetection:EstadoEquipamento:Habilitado"] = "false",
            ["AnomalyDetection:EstadoEquipamento:ClientesHabilitados:0"] = Cliente
        }));
    }

    [Fact]
    public void DI_ChaveLigada_RegistraDepoisDoCongelado()
    {
        var nomes = DetectoresRegistrados(new()
        {
            ["AnomalyDetection:ValorCongelado:Habilitado"] = "true",
            ["AnomalyDetection:ValorCongelado:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:EstadoEquipamento:Habilitado"] = "true",
            ["AnomalyDetection:EstadoEquipamento:ClientesHabilitados:0"] = Cliente
        });

        Assert.Equal(8, nomes.Count);
        Assert.Equal(ValorCongeladoDetector.NomeDetector, nomes[6]);
        Assert.Equal(EstadoEquipamentoDetector.NomeDetector, nomes[7]);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static EstadoEquipamentoDetector Detector() =>
        new(new EstadoEquipamentoOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

    private static RegraEstadoEquipamento Regra(string equipamento, string estados, double tolerancia = 0.001) =>
        new(equipamento, EstadosAnomalosMapa.Parse(estados), tolerancia);

    private static RegrasTagEntrada Regras(RegraEstadoEquipamento estado) =>
        new(null, estado, null, null);

    private static DetectorInput Entrada(double valorAtual, RegraEstadoEquipamento regra) =>
        Entrada(valorAtual, Regras(regra));

    private static EnsembleDetectionService Ensemble(bool ComEstado)
    {
        var options = new AnomalyDetectionOptions();
        IAnomalyDetector[] legados =
        [
            new StatisticalDetector(options),
            new MadDetector(options),
            new EwmaDetector(options),
            new RateOfChangeDetector(options),
            new PersistenceDetector(options),
            new LevelShiftDetector(options)
        ];
        return new EnsembleDetectionService(
            ComEstado ? [.. legados, Detector()] : legados,
            Options.Create(options),
            new TagBehaviorProfileResolver(),
            new DetectorApplicabilityPolicy());
    }

    /// <summary>
    /// 120 leituras de 1 min. "digital": estado alternando entre 0 e 2 com o
    /// tipo cadastrado; "continuo": série contínua em torno de 100, sem tipo.
    /// </summary>
    private static DetectorInput Entrada(double valorAtual, RegrasTagEntrada? regras, string tipo = "continuo")
    {
        var digital = tipo == "digital";
        double Valor(int i) =>
            digital ? ((i / 15) % 2 == 0 ? 2 : 0) : 100 + 3 * Math.Sin(0.7 * i) + Math.Sin(1.9 * i);

        return new DetectorInput
        {
            ClienteId = Cliente,
            TagName = "TAG-TESTE",
            TipoTag = digital ? "digital" : "",
            ValorAtual = valorAtual,
            DataHoraAtual = Inicio.AddMinutes(120),
            MediaHistorica = digital ? 1 : 100,
            DesvioPadraoHistorico = digital ? 1 : 2.2,
            Regras = regras,
            Historico = Enumerable.Range(0, 120)
                .Select(i => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i), Valor = Valor(i) })
                .ToArray()
        };
    }

    private static List<string> DetectoresRegistrados(Dictionary<string, string?> valores)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
        var services = new ServiceCollection();
        services.AddAnomalyDetectionConfiguration(configuration);
        services.AddAnomalyDetectionCoreServices();
        services.AddLegacyAnomalyDetectionServices(configuration);
        services.AddAnomalyDetectionValidation();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetServices<IAnomalyDetector>().Select(d => d.Nome).ToList();
    }
}
