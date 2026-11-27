using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace IAApi.Tests.Detection;

/// <summary>
/// BACKLOG 43, A4: faixa válida como evidência independente. A escala vem
/// toda do cadastro (<see cref="DetectorInput.Regras"/>); aqui só escalas
/// fictícias (0 a 100, 20 a 80, 4 a 20), nada de planta.
/// </summary>
public class FaixaValidaDetectorTests
{
    private const string Cliente = "CLIENTE-TESTE";
    private static readonly DateTime Inicio = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Unspecified);

    // ------------------------------------------------------------------
    // Detector, direto: classificação da leitura
    // ------------------------------------------------------------------

    [Fact]
    public void NoMaximo_ComMaximoIndicandoFalha_Confirma_MensagemSoComOCadastro()
    {
        var resultado = Detector().Detectar(Entrada(100, Regra(0, 100)));

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(100, resultado.ScoreNormalizado);
        Assert.Equal(5, resultado.Score);
        Assert.Equal(0, resultado.Peso);
        Assert.Equal(FaixaValidaDetector.NomeDetector, resultado.Detector);
        Assert.Equal(DetectorEvidenceRole.IndependentEvidence, resultado.EvidenceRole);
        Assert.Equal(
            "Leitura 100 no máximo da escala cadastrada (0 a 100): indica falha do instrumento ou do sinal.",
            resultado.Explicacao);
        Assert.Equal(100, resultado.Metricas["valorLido"]);
        Assert.Equal(0, resultado.Metricas["minimoCadastrado"]);
        Assert.Equal(100, resultado.Metricas["maximoCadastrado"]);
        Assert.Equal((int)FaixaValidaDetector.PosicaoNaFaixa.NoMaximo, resultado.Metricas["posicaoNaFaixa"]);
        Assert.Equal(1, resultado.Metricas["leituraInvalida"]);
        Assert.Equal(1, resultado.Metricas["faixaInvalida"]);
        Assert.Equal(0, resultado.Metricas["retencaoMinutos"]);
    }

    [Fact]
    public void OutroCadastro_OutraMensagem_NadaFixoNoCodigo()
    {
        var resultado = Detector().Detectar(Entrada(4, Regra(4, 20, minimoIndicaFalha: true)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(
            "Leitura 4 no mínimo da escala cadastrada (4 a 20): indica falha do instrumento ou do sinal.",
            resultado.Explicacao);
    }

    [Fact]
    public void G1_FraseDaMensagemComNumerosPtBr_ExplicacaoTecnicaIgual()
    {
        var resultado = Detector().Detectar(Entrada(-0.42, Regra(0, 48210)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(
            "Leitura -0.42 abaixo da escala cadastrada (0 a 48210): indica falha do instrumento ou do sinal.",
            resultado.Explicacao);
        Assert.Equal(
            "Leitura -0,42 abaixo da escala cadastrada (0 a 48.210): indica falha do instrumento ou do sinal.",
            resultado.ExplicacaoCliente);
    }

    [Theory]
    [InlineData(0, false, false)]   // no mínimo, mínimo não indica falha (zero legítimo)
    [InlineData(0, true, true)]     // no mínimo, mínimo indica falha
    [InlineData(100, false, false)] // no máximo, com a flag desligada
    [InlineData(100, true, true)]   // no máximo, com a flag ligada
    public void NoLimite_SoComAFlagDoLado(double valor, bool flagDoLado, bool confirma)
    {
        var regra = valor == 0
            ? Regra(0, 100, minimoIndicaFalha: flagDoLado)
            : Regra(0, 100, maximoIndicaFalha: flagDoLado);

        var resultado = Detector().Detectar(Entrada(valor, regra));

        Assert.True(resultado.Aplicavel);
        Assert.Equal(confirma, resultado.EhAnomalia);
    }

    [Theory]
    [InlineData(-0.5, "abaixo")]
    [InlineData(100.5, "acima")]
    public void ForaDaEscala_SempreFalha_MesmoComAsFlagsDesligadas(double valor, string lado)
    {
        var resultado = Detector().Detectar(
            Entrada(valor, Regra(0, 100, minimoIndicaFalha: false, maximoIndicaFalha: false)));

        Assert.True(resultado.EhAnomalia);
        Assert.Contains($" {lado} da escala cadastrada (0 a 100)", resultado.Explicacao);
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(50)]
    [InlineData(99.99)]
    public void DentroDaFaixa_AplicavelSemAlarme(double valor)
    {
        var resultado = Detector().Detectar(Entrada(valor, Regra(0, 100, minimoIndicaFalha: true)));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.ScoreNormalizado);
        Assert.Equal(0, resultado.Metricas["faixaInvalida"]);
        Assert.Equal((int)FaixaValidaDetector.PosicaoNaFaixa.Dentro, resultado.Metricas["posicaoNaFaixa"]);
        Assert.StartsWith("Leitura ", resultado.Explicacao);
        Assert.Contains("válida pela escala cadastrada (0 a 100)", resultado.Explicacao);
    }

    [Theory]
    [InlineData(20.4, true)]    // no mínimo (dentro da tolerância)
    [InlineData(20.6, false)]   // dentro
    [InlineData(79.6, true)]    // no máximo (dentro da tolerância)
    [InlineData(79.4, false)]
    [InlineData(19.6, true)]    // abaixo do mínimo, mas na tolerância: "no mínimo"
    public void ToleranciaDoCadastro(double valor, bool confirma)
    {
        var regra = Regra(20, 80, minimoIndicaFalha: true, tolerancia: 0.5);
        var resultado = Detector().Detectar(Entrada(valor, regra));

        Assert.Equal(confirma, resultado.EhAnomalia);
        Assert.Equal(0.5, resultado.Metricas["toleranciaFaixa"]);
    }

    [Fact]
    public void Classificar_FronteirasExatas()
    {
        var regra = Regra(20, 80, tolerancia: 0.5);

        Assert.Equal(FaixaValidaDetector.PosicaoNaFaixa.AbaixoDaEscala, FaixaValidaDetector.Classificar(19.49, regra));
        Assert.Equal(FaixaValidaDetector.PosicaoNaFaixa.NoMinimo, FaixaValidaDetector.Classificar(19.5, regra));
        Assert.Equal(FaixaValidaDetector.PosicaoNaFaixa.NoMinimo, FaixaValidaDetector.Classificar(20.5, regra));
        Assert.Equal(FaixaValidaDetector.PosicaoNaFaixa.Dentro, FaixaValidaDetector.Classificar(20.51, regra));
        Assert.Equal(FaixaValidaDetector.PosicaoNaFaixa.Dentro, FaixaValidaDetector.Classificar(79.49, regra));
        Assert.Equal(FaixaValidaDetector.PosicaoNaFaixa.NoMaximo, FaixaValidaDetector.Classificar(79.5, regra));
        Assert.Equal(FaixaValidaDetector.PosicaoNaFaixa.NoMaximo, FaixaValidaDetector.Classificar(80.5, regra));
        Assert.Equal(FaixaValidaDetector.PosicaoNaFaixa.AcimaDaEscala, FaixaValidaDetector.Classificar(80.51, regra));
    }

    // ------------------------------------------------------------------
    // Retenção
    // ------------------------------------------------------------------

    [Fact]
    public void RetencaoZero_PadraoDaChave_SoALeituraAtualConta()
    {
        // Histórico com a leitura inválida 1 min antes; retenção padrão = 0.
        var entrada = Entrada(50, Regra(0, 200), invalidaHaMinutos: 1);

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.Metricas["retencaoMinutos"]);
        Assert.False(resultado.Metricas.ContainsKey("valorRetido"));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void RetencaoDaLinha_ConfirmaAteNMinutosDepoisDaUltimaInvalida(int minutosAtras, bool confirma)
    {
        var entrada = Entrada(50, Regra(0, 200, retencaoMinutos: 3), invalidaHaMinutos: minutosAtras);

        var resultado = Detector().Detectar(entrada);

        Assert.Equal(confirma, resultado.EhAnomalia);
        Assert.Equal(3, resultado.Metricas["retencaoMinutos"]);
        Assert.Equal((int)FaixaValidaDetector.PosicaoNaFaixa.Dentro, resultado.Metricas["posicaoNaFaixa"]);
        Assert.Equal(0, resultado.Metricas["leituraInvalida"]);
        if (confirma)
        {
            Assert.Equal(200, resultado.Metricas["valorRetido"]);
            Assert.Equal(minutosAtras, resultado.Metricas["minutosDesdeLeituraInvalida"]);
            Assert.Contains("retenção de 3 min", resultado.Explicacao);
        }
    }

    [Fact]
    public void RetencaoNula_UsaOPadraoDaChave()
    {
        var detector = new FaixaValidaDetector(new FaixaValidaOptions
        {
            Habilitado = true,
            ClientesHabilitados = [Cliente],
            RetencaoMinutosPadrao = 5
        });

        Assert.True(detector.Detectar(Entrada(50, Regra(0, 200), invalidaHaMinutos: 5)).EhAnomalia);
        Assert.False(detector.Detectar(Entrada(50, Regra(0, 200), invalidaHaMinutos: 6)).EhAnomalia);
        Assert.False(detector.Detectar(Entrada(50, Regra(0, 200, retencaoMinutos: 0), invalidaHaMinutos: 1)).EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Sem cadastro, chave, leitura inválida
    // ------------------------------------------------------------------

    [Fact]
    public void SemCadastroDeFaixa_NaoAplicavel()
    {
        var detector = Detector();
        var semRegras = Entrada(100, regras: null);
        var outraRegra = Entrada(100, new RegrasTagEntrada(new RegraContadorVida(60, null, null, null), null, null, null));

        foreach (var entrada in new[] { semRegras, outraRegra })
        {
            Assert.False(detector.TemCadastroPara(entrada));
            var resultado = detector.Detectar(entrada);
            Assert.False(resultado.Aplicavel);
            Assert.False(resultado.EhAnomalia);
            Assert.Equal(DetectorDiagnosticReasonCodes.NoRegisteredRule, resultado.NonApplicabilityReasonCode);
        }

        Assert.True(detector.TemCadastroPara(Entrada(100, Regra(0, 100))));
    }

    [Theory]
    [InlineData(false, "CLIENTE-TESTE")]
    [InlineData(true, "OUTRO-CLIENTE")]
    [InlineData(true, null)]
    public void ChaveDesligadaOuClienteFora_NaoAplicavel(bool habilitado, string? clienteHabilitado)
    {
        var options = new FaixaValidaOptions
        {
            Habilitado = habilitado,
            ClientesHabilitados = clienteHabilitado is null ? [] : [clienteHabilitado]
        };

        var resultado = new FaixaValidaDetector(options).Detectar(Entrada(100, Regra(0, 100)));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector, resultado.NonApplicabilityReasonCode);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void LeituraNaoFinita_NaoAplicavel(double valor)
    {
        var resultado = Detector().Detectar(Entrada(valor, Regra(0, 100)));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Ensemble real
    // ------------------------------------------------------------------

    [Fact]
    public void TagDigitalComCadastro_SoAFaixaRoda_OsSeisDaMediaContinuamBloqueados()
    {
        // Caso artificial: a faixa é genérica; numa tag declarada digital, só ela é liberada.
        var regras = Regras(Regra(0, 2, minimoIndicaFalha: false, maximoIndicaFalha: false));
        var fora = Ensemble(comFaixa: true).Detectar(Entrada(7, regras, "digital"));
        var dentro = Ensemble(comFaixa: true).Detectar(Entrada(2, regras, "digital"));

        Assert.True(fora.EhAnomalia);
        Assert.Equal(100, fora.ScoreNormalizado, precision: 10);
        Assert.Equal("IndependentEvidenceOnly", fora.AggregationPolicy);
        Assert.False(dentro.EhAnomalia);

        foreach (var resultado in new[] { fora, dentro })
        {
            Assert.Equal(7, resultado.DetalhesDetectores.Count);
            Assert.All(resultado.DetalhesDetectores.Where(d => d.Nome != FaixaValidaDetector.NomeDetector), d =>
                Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
            Assert.Equal(DetectorDiagnosticReasonCodes.ExcludedIndependentEvidence,
                resultado.DetalhesDetectores.Single(d => d.Nome == FaixaValidaDetector.NomeDetector)
                    .AggregationExclusionReasonCode);
        }
    }

    [Fact]
    public void TagDigitalSemCadastro_TudoBloqueadoComoHoje()
    {
        var hoje = Ensemble(comFaixa: false).Detectar(Entrada(7, regras: null, "digital"));
        var agora = Ensemble(comFaixa: true).Detectar(Entrada(7, regras: null, "digital"));

        Assert.False(agora.EhAnomalia);
        Assert.Equal(hoje.EhAnomalia, agora.EhAnomalia);
        Assert.Equal(hoje.Aplicavel, agora.Aplicavel);
        Assert.Equal(hoje.ScoreNormalizado, agora.ScoreNormalizado);
        Assert.Equal(hoje.AggregationPolicy, agora.AggregationPolicy);
        Assert.All(agora.DetalhesDetectores, d =>
            Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
    }

    [Fact]
    public void TagContinua_VarreduraDeLeituras_NenhumUmParaZero_MediaIdentica()
    {
        // Escala 90 a 110 (fictícia), com o mínimo indicando falha: leituras de
        // normais a muito fora. A média decide como antes; a faixa só soma.
        var regras = Regras(Regra(90, 110, minimoIndicaFalha: true));
        var sem = Ensemble(comFaixa: false);
        var com = Ensemble(comFaixa: true);
        var ganhos = 0;

        foreach (var valor in new[] { 80.0, 90, 95, 100, 103, 105, 109.9, 110, 115, 400 })
        {
            var antes = sem.Detectar(Entrada(valor, regras, "continuo"));
            var depois = com.Detectar(Entrada(valor, regras, "continuo"));

            Assert.False(antes.EhAnomalia && !depois.EhAnomalia, $"1 -> 0 em {valor}");
            Assert.Equal(antes.Metricas["somaPesosAplicaveis"], depois.Metricas["somaPesosAplicaveis"]);
            var mediaDepois = depois.Metricas.TryGetValue("scoreMediaPonderada", out var m) ? m : depois.ScoreNormalizado;
            Assert.Equal(antes.ScoreNormalizado, mediaDepois, precision: 10);

            var invalida = valor <= 90 || valor >= 110;
            Assert.Equal(antes.EhAnomalia || invalida, depois.EhAnomalia);
            if (!antes.EhAnomalia && depois.EhAnomalia)
                ganhos++;
        }

        // 90 e 110 ficam abaixo do limiar da média (o histórico oscila entre ~96 e ~104).
        Assert.True(ganhos >= 1);
    }

    // ------------------------------------------------------------------
    // DI: só com a chave ligada, depois do estado
    // ------------------------------------------------------------------

    [Fact]
    public void DI_ChaveDesligada_NaoRegistra()
    {
        Assert.DoesNotContain(FaixaValidaDetector.NomeDetector, DetectoresRegistrados(new()));
        Assert.DoesNotContain(FaixaValidaDetector.NomeDetector, DetectoresRegistrados(new()
        {
            ["AnomalyDetection:FaixaValida:Habilitado"] = "false",
            ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = Cliente
        }));
    }

    [Fact]
    public void DI_ChaveLigada_RegistraDepoisDoEstado()
    {
        var nomes = DetectoresRegistrados(new()
        {
            ["AnomalyDetection:ValorCongelado:Habilitado"] = "true",
            ["AnomalyDetection:ValorCongelado:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:EstadoEquipamento:Habilitado"] = "true",
            ["AnomalyDetection:EstadoEquipamento:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:FaixaValida:Habilitado"] = "true",
            ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = Cliente
        });

        Assert.Equal(9, nomes.Count);
        Assert.Equal(ValorCongeladoDetector.NomeDetector, nomes[6]);
        Assert.Equal(EstadoEquipamentoDetector.NomeDetector, nomes[7]);
        Assert.Equal(FaixaValidaDetector.NomeDetector, nomes[8]);
    }

    [Fact]
    public void DI_SoAFaixaLigada_RegistraDepoisDosLegados()
    {
        var nomes = DetectoresRegistrados(new()
        {
            ["AnomalyDetection:FaixaValida:Habilitado"] = "true",
            ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = Cliente
        });

        Assert.Equal(7, nomes.Count);
        Assert.Equal(FaixaValidaDetector.NomeDetector, nomes[6]);
    }

    [Fact]
    public void DI_ChaveLigadaComRetencaoInvalida_DerrubaAInicializacao()
    {
        Assert.ThrowsAny<OptionsValidationException>(() => DetectoresRegistrados(new()
        {
            ["AnomalyDetection:FaixaValida:Habilitado"] = "true",
            ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:FaixaValida:RetencaoMinutosPadrao"] = "-1"
        }));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static FaixaValidaDetector Detector() =>
        new(new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

    private static RegraFaixaValida Regra(
        double minimo,
        double maximo,
        bool minimoIndicaFalha = false,
        bool maximoIndicaFalha = true,
        double tolerancia = 0,
        int? retencaoMinutos = null) =>
        new(minimo, maximo, minimoIndicaFalha, maximoIndicaFalha, tolerancia, retencaoMinutos);

    private static RegrasTagEntrada Regras(RegraFaixaValida faixa) =>
        new(null, null, faixa, null);

    private static DetectorInput Entrada(double valorAtual, RegraFaixaValida regra, int? invalidaHaMinutos = null)
    {
        var entrada = Entrada(valorAtual, Regras(regra));
        if (invalidaHaMinutos is { } minutos)
        {
            // Troca o ponto de "minutos" antes da leitura atual por uma leitura no máximo (200)
            // da escala de teste 0 a 200 (o histórico oscila em torno de 100).
            var historico = entrada.Historico.ToArray();
            var alvo = entrada.DataHoraAtual.AddMinutes(-minutos);
            for (var i = 0; i < historico.Length; i++)
            {
                if (historico[i].DataHora == alvo)
                    historico[i] = new HistoricoDetectorPoint { DataHora = alvo, Valor = 200 };
            }

            entrada.Historico = historico;
        }

        return entrada;
    }

    private static EnsembleDetectionService Ensemble(bool comFaixa)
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
            comFaixa ? [.. legados, Detector()] : legados,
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
