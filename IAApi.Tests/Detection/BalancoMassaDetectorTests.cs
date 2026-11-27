using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

/// <summary>
/// BACKLOG 44 (etapa 44.2): <see cref="BalancoMassaDetector"/>. Séries
/// sintéticas de 1 min; nomes fictícios. Cenário base: entrada 10 e saída 4
/// (unidades de vazão), coeficiente 0,5 ⇒ o nível sobe 3 por minuto; o
/// "déficit" de cada passo é somado a essa subida. Valores escolhidos para
/// as contas serem exatas em ponto flutuante.
/// </summary>
public class BalancoMassaDetectorTests
{
    private const string Cliente = "CLIENTE-TESTE";
    private const string Nivel = "NIVEL-TESTE";
    private static readonly DateTime Inicio = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Unspecified);

    // ------------------------------------------------------------------
    // Conta
    // ------------------------------------------------------------------

    [Fact]
    public void BalancoFecha_AplicavelSemAlarme()
    {
        var resultado = Detector().Detectar(Entrada(Deficits(30)));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.ScoreNormalizado);
        Assert.Equal(DetectorEvidenceRole.IndependentEvidence, resultado.EvidenceRole);
        Assert.Equal(0, resultado.Metricas["residuoMedioPorMinuto"]);
        Assert.Equal(3, resultado.Metricas["variacaoNivelPorMinuto"]);
        Assert.Equal(6, resultado.Metricas["vazaoLiquidaMedia"]);
        Assert.Contains("resíduo médio de 0 unidades", resultado.Explicacao);
    }

    [Fact]
    public void DeficitPersistente_Confirma_MensagemSoComOCadastro()
    {
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2)), Regra(equipamento: "Tanque Fictício 7")));

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(100, resultado.ScoreNormalizado);
        Assert.Equal(-2, resultado.Metricas["residuoMedioPorMinuto"]);
        Assert.Equal(4, resultado.Metricas["deficitEmUnidadesDeVazao"]);
        Assert.Equal(3, resultado.Metricas["janelasSeguidasComDeficit"]);
        Assert.Equal(
            "Balanço de massa de Tanque Fictício 7 não fecha: o nível caiu 2 unidades por minuto além do que as vazões " +
            "explicam nos últimos 5 min, em 3 avaliação(ões) seguida(s) (≈ 4 unidades de vazão; tolerância 1 por minuto, " +
            "janela de 5 min, 3 avaliação(ões) seguida(s)). Possível vazamento ou erro de medição de nível ou vazão.",
            resultado.Explicacao);
    }

    [Fact]
    public void G1_FraseDaMensagemComNumerosPtBr_ExplicacaoTecnicaIgual()
    {
        // Vazão líquida 1500 × 0,002 = 3 por minuto (o nível sobe 3); déficit 2,5 ⇒ 2,5 / 0,002 = 1250 em vazão.
        var resultado = Detector().Detectar(Entrada(
            Deficits(30, ultimos: (12, -2.5)),
            Regra(coeficiente: 0.002, tolerancia: 1.25, equipamento: "Tanque Fictício 7"),
            vazoes: new() { ["ENTRA"] = 2000, ["SAI"] = 500 }));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(
            "Balanço de massa de Tanque Fictício 7 não fecha: o nível caiu 2.5 unidades por minuto além do que as vazões " +
            "explicam nos últimos 5 min, em 3 avaliação(ões) seguida(s) (≈ 1250 unidades de vazão; tolerância 1.25 por minuto, " +
            "janela de 5 min, 3 avaliação(ões) seguida(s)). Possível vazamento ou erro de medição de nível ou vazão.",
            resultado.Explicacao);
        Assert.Equal(
            "Balanço de massa de Tanque Fictício 7 não fecha: o nível caiu 2,5 unidades por minuto além do que as vazões " +
            "explicam nos últimos 5 min, em 3 avaliação(ões) seguida(s) (≈ 1.250 unidades de vazão; tolerância 1,25 por minuto, " +
            "janela de 5 min, 3 avaliação(ões) seguida(s)). Possível vazamento ou erro de medição de nível ou vazão.",
            resultado.ExplicacaoCliente);
    }

    [Fact]
    public void SemEquipamento_MensagemCitaATagDoNivel()
    {
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2))));

        Assert.True(resultado.EhAnomalia);
        Assert.StartsWith($"Balanço de massa do nível {Nivel} não fecha", resultado.Explicacao);
    }

    [Theory]
    // Janela 5, tolerância 1, persistência 3. Com m passos de -2 no fim, a janela
    // que termina k min antes tem min(m - k, 5) passos de -2: precisa de >= 3
    // nas 3 janelas ⇒ m >= 5.
    [InlineData(4, false, 2)]
    [InlineData(5, true, 3)]
    [InlineData(20, true, 3)]
    public void Persistencia_ContaJanelasSeguidas(int passos, bool confirma, int seguidas)
    {
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (passos, -2))));

        Assert.Equal(confirma, resultado.EhAnomalia);
        Assert.Equal(seguidas, resultado.Metricas["janelasSeguidasComDeficit"]);
    }

    [Fact]
    public void DeficitIgualATolerancia_NaoAlarma_LogoAbaixo_Alarma()
    {
        Assert.False(Detector().Detectar(Entrada(Deficits(30, ultimos: (20, -1)))).EhAnomalia);
        Assert.True(Detector().Detectar(Entrada(Deficits(30, ultimos: (20, -1.25)))).EhAnomalia);
    }

    [Fact]
    public void SobraDeNivel_Unilateral_NuncaAlarma()
    {
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (20, 5))));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(5, resultado.Metricas["residuoMedioPorMinuto"]);
    }

    [Fact]
    public void Vies_EntraNoPrevisto()
    {
        // Déficit de 2 por minuto explicado por um viés de -2 cadastrado.
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (30, -2)), Regra(vies: -2)));

        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.Metricas["residuoMedioPorMinuto"]);
    }

    [Fact]
    public void VariasVazoesComFatores_MesmaContaQueUmaSo()
    {
        // Entrada dividida em duas tags de 5 (fator 1) e saída 8 com fator -0,5.
        var regra = Regra(fluxos: "E1=+1;E2=+1;S=-0.5");
        var entrada = Entrada(Deficits(30, ultimos: (12, -2)), regra,
            vazoes: new() { ["E1"] = 5, ["E2"] = 5, ["S"] = 8 });

        var resultado = Detector().Detectar(entrada);

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(-2, resultado.Metricas["residuoMedioPorMinuto"]);
        Assert.Equal(3, resultado.Metricas["vazoes"]);
    }

    // ------------------------------------------------------------------
    // Salto (descontinuidade de medição)
    // ------------------------------------------------------------------

    [Fact]
    public void SaltoNaJanelaAtual_NaoAplicavel()
    {
        var resultado = Detector().Detectar(Entrada(Deficits(30, saltoEm: 27, salto: -40)));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable, resultado.NonApplicabilityReasonCode);
        Assert.Contains("descontinuidade de medição", resultado.Explicacao);
        Assert.Contains("salto máximo cadastrado (10)", resultado.Explicacao);
    }

    [Fact]
    public void SaltoSoNaJanelaAnterior_Aplicavel_MasNaoConfirma()
    {
        // Passo 24 é o primeiro da janela que termina em 28 (T-1) e fica fora da
        // janela que termina em 29 (T): a atual é avaliada, a anterior não conta.
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2), saltoEm: 24, salto: -40)));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(1, resultado.Metricas["janelasSeguidasComDeficit"]);
    }

    [Fact]
    public void SemSaltoCadastrado_SaltoNaoTiraAAplicabilidade()
    {
        var resultado = Detector().Detectar(Entrada(Deficits(30, saltoEm: 27, salto: -40), Regra(salto: null)));

        // Sem a regra, o degrau (passo 27) entra nas 3 janelas e vira déficit
        // confirmado: é o caso que o salto cadastrado existe para evitar.
        Assert.True(resultado.Aplicavel);
        Assert.Equal(-8, resultado.Metricas["residuoMedioPorMinuto"]);
        Assert.True(resultado.EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Dados faltando, faixa de nível, causalidade e alinhamento
    // ------------------------------------------------------------------

    [Fact]
    public void MinutoFaltandoNumaVazao_NaJanelaAtual_NaoAplicavel()
    {
        var entrada = Entrada(Deficits(30, ultimos: (12, -2)), semVazao: ("SAI", 27));

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.NoContiguousHistory, resultado.NonApplicabilityReasonCode);
        Assert.Contains("Sem leitura de SAI em 2026-10-01 00:27", resultado.Explicacao);
    }

    [Fact]
    public void MinutoFaltandoNoNivel_NaJanelaAtual_NaoAplicavel()
    {
        var entrada = Entrada(Deficits(30));
        entrada.Historico = entrada.Historico.Where(p => p.DataHora != Inicio.AddMinutes(26)).ToArray();

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.NoContiguousHistory, resultado.NonApplicabilityReasonCode);
        Assert.Contains("Sem leitura de o nível", resultado.Explicacao);
    }

    [Fact]
    public void MinutoFaltandoSoNaJanelaAnterior_Aplicavel_MasNaoConfirma()
    {
        var entrada = Entrada(Deficits(30, ultimos: (12, -2)), semVazao: ("ENTRA", 23));

        var resultado = Detector().Detectar(entrada);

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(1, resultado.Metricas["janelasSeguidasComDeficit"]);
    }

    [Fact]
    public void HistoricoMaisCurtoQueAJanela_InsufficientHistory()
    {
        var resultado = Detector().Detectar(Entrada(Deficits(4)));

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.InsufficientHistory, resultado.NonApplicabilityReasonCode);
    }

    [Fact]
    public void VazaoSemSerieNoDicionario_NaoAplicavel()
    {
        var entrada = Entrada(Deficits(30), Regra(fluxos: "ENTRA=+1;SAI=-1;OUTRA=-1"));

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.Contains("Sem leitura de OUTRA", resultado.Explicacao);
    }

    [Fact]
    public void VazoesNaoLidas_NaoAplicavel_ComOMotivo()
    {
        var entrada = Entrada(Deficits(30, ultimos: (12, -2)));
        entrada.Regras = entrada.Regras! with
        {
            BalancoMassa = entrada.Regras.BalancoMassa! with { Vazoes = null, FalhaVazoes = "falha simulada" }
        };

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable, resultado.NonApplicabilityReasonCode);
        Assert.Contains("falha simulada", resultado.Explicacao);
    }

    [Theory]
    [InlineData(null, 100.0, false)]   // nível passa de 100 na janela
    [InlineData(5000.0, null, false)]  // nível abaixo do mínimo
    [InlineData(0.0, 5000.0, true)]    // dentro
    public void NivelForaDaFaixaAplicavel_NaoAplicavel(double? minimo, double? maximo, bool aplicavel)
    {
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2)), Regra(nivelMinimo: minimo, nivelMaximo: maximo)));

        Assert.Equal(aplicavel, resultado.Aplicavel);
        Assert.Equal(aplicavel, resultado.EhAnomalia);
        if (!aplicavel)
            Assert.Contains("fora da faixa", resultado.Explicacao);
    }

    [Fact]
    public void PontosDepoisDaLeitura_Ignorados()
    {
        var referencia = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2))));
        var entrada = Entrada(Deficits(30, ultimos: (12, -2)));
        var agora = entrada.DataHoraAtual;
        entrada.Historico = [.. entrada.Historico, new HistoricoDetectorPoint { DataHora = agora.AddMinutes(1), Valor = -9999 }];
        var vazoes = entrada.Regras!.BalancoMassa!.Vazoes!.ToDictionary(
            p => p.Key,
            p => (IReadOnlyList<HistoricoDetectorPoint>)[.. p.Value, new HistoricoDetectorPoint { DataHora = agora.AddMinutes(1), Valor = 9999 }]);
        entrada.Regras = entrada.Regras with { BalancoMassa = entrada.Regras.BalancoMassa with { Vazoes = vazoes } };

        var resultado = Detector().Detectar(entrada);

        Assert.Equal(referencia.EhAnomalia, resultado.EhAnomalia);
        Assert.Equal(referencia.Metricas["residuoMedioPorMinuto"], resultado.Metricas["residuoMedioPorMinuto"]);
    }

    [Fact]
    public void LeituraAtualTambemNoHistorico_MesmoResultado()
    {
        var referencia = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2))));
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2)), historicoIncluiAtual: true));

        Assert.Equal(referencia.EhAnomalia, resultado.EhAnomalia);
        Assert.Equal(referencia.Explicacao, resultado.Explicacao);
    }

    [Fact]
    public void SegundosDiferentesNoMesmoMinuto_AlinhadosPeloMinuto()
    {
        var referencia = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2))));
        var resultado = Detector().Detectar(Entrada(Deficits(30, ultimos: (12, -2)), segundosNivel: 37, segundosVazao: 5));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(referencia.Metricas["residuoMedioPorMinuto"], resultado.Metricas["residuoMedioPorMinuto"]);
    }

    // ------------------------------------------------------------------
    // Padrões, cadastro, chave
    // ------------------------------------------------------------------

    [Fact]
    public void JanelaEPersistenciaNulas_UsamOPadraoDaChave()
    {
        var detector = new BalancoMassaDetector(new BalancoMassaOptions
        {
            Habilitado = true, ClientesHabilitados = [Cliente], JanelaMinutosPadrao = 4, PersistenciaMinutosPadrao = 2
        });

        var resultado = detector.Detectar(Entrada(Deficits(30, ultimos: (5, -2)), Regra(janela: null, persistencia: null)));

        Assert.Equal(4, resultado.Metricas["janelaMinutos"]);
        Assert.Equal(2, resultado.Metricas["persistenciaMinutos"]);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(10, new BalancoMassaOptions().JanelaMinutosPadrao);
        Assert.Equal(3, new BalancoMassaOptions().PersistenciaMinutosPadrao);
    }

    [Fact]
    public void TagSemCadastro_NaoAplicavel()
    {
        var entrada = Entrada(Deficits(30, ultimos: (12, -2)));
        entrada.Regras = null;

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.NoRegisteredRule, resultado.NonApplicabilityReasonCode);
        Assert.False(Detector().TemCadastroPara(entrada));
    }

    [Theory]
    [InlineData(false, Cliente)]
    [InlineData(true, "OUTRO-CLIENTE")]
    [InlineData(true, null)]
    public void ChaveDesligadaOuClienteFora_NaoAplicavel(bool habilitado, string? clienteHabilitado)
    {
        var options = new BalancoMassaOptions
        {
            Habilitado = habilitado,
            ClientesHabilitados = clienteHabilitado is null ? [] : [clienteHabilitado]
        };

        var resultado = new BalancoMassaDetector(options).Detectar(Entrada(Deficits(30, ultimos: (12, -2))));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector, resultado.NonApplicabilityReasonCode);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    public void LeituraNaoFinita_NaoAplicavel(double valor)
    {
        var entrada = Entrada(Deficits(30, ultimos: (12, -2)));
        entrada.ValorAtual = valor;

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Ensemble real e DI
    // ------------------------------------------------------------------

    [Fact]
    public void Ensemble_DeficitConfirmado_DecideAnomaliaPorOU()
    {
        var resultado = Ensemble(comBalanco: true).Detectar(Entrada(Deficits(30, ultimos: (12, -2))));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(100, resultado.ScoreNormalizado, precision: 10);
        Assert.Equal(DetectorDiagnosticReasonCodes.ExcludedIndependentEvidence,
            resultado.DetalhesDetectores.Single(d => d.Nome == BalancoMassaDetector.NomeDetector)
                .AggregationExclusionReasonCode);
    }

    [Fact]
    public void Ensemble_VarreduraDeDeficits_NenhumUmParaZero_MediaIdentica()
    {
        var sem = Ensemble(comBalanco: false);
        var com = Ensemble(comBalanco: true);

        // Todos abaixo do salto cadastrado (10): o balanço é avaliado em todos.
        foreach (var deficit in new[] { -8.0, -5, -2, -1.25, -1, 0, 2, 9 })
        {
            var antes = sem.Detectar(Entrada(Deficits(30, ultimos: (12, deficit))));
            var depois = com.Detectar(Entrada(Deficits(30, ultimos: (12, deficit))));

            Assert.False(antes.EhAnomalia && !depois.EhAnomalia, $"1 -> 0 com déficit {deficit}");
            Assert.Equal(antes.Metricas["somaPesosAplicaveis"], depois.Metricas["somaPesosAplicaveis"]);
            var mediaDepois = depois.Metricas.TryGetValue("scoreMediaPonderada", out var m) ? m : depois.ScoreNormalizado;
            Assert.Equal(antes.ScoreNormalizado, mediaDepois, precision: 10);
            Assert.Equal(antes.EhAnomalia || deficit < -1, depois.EhAnomalia);
        }
    }

    [Fact]
    public void DI_ChaveDesligada_NaoRegistra()
    {
        Assert.DoesNotContain(BalancoMassaDetector.NomeDetector, DetectoresRegistrados(new()));
        Assert.DoesNotContain(BalancoMassaDetector.NomeDetector, DetectoresRegistrados(new()
        {
            ["AnomalyDetection:BalancoMassa:Habilitado"] = "false",
            ["AnomalyDetection:BalancoMassa:ClientesHabilitados:0"] = Cliente
        }));
    }

    [Fact]
    public void DI_ChaveLigada_RegistraDepoisDoContador()
    {
        var nomes = DetectoresRegistrados(new()
        {
            ["AnomalyDetection:ValorCongelado:Habilitado"] = "true",
            ["AnomalyDetection:ValorCongelado:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:EstadoEquipamento:Habilitado"] = "true",
            ["AnomalyDetection:EstadoEquipamento:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:FaixaValida:Habilitado"] = "true",
            ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:ContadorVida:Habilitado"] = "true",
            ["AnomalyDetection:ContadorVida:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:BalancoMassa:Habilitado"] = "true",
            ["AnomalyDetection:BalancoMassa:ClientesHabilitados:0"] = Cliente
        });

        Assert.Equal(11, nomes.Count);
        Assert.Equal(ContadorVidaDetector.NomeDetector, nomes[9]);
        Assert.Equal(BalancoMassaDetector.NomeDetector, nomes[10]);
    }

    [Fact]
    public void DI_ChaveLigadaComJanelaInvalida_DerrubaAInicializacao()
    {
        Assert.ThrowsAny<OptionsValidationException>(() => DetectoresRegistrados(new()
        {
            ["AnomalyDetection:BalancoMassa:Habilitado"] = "true",
            ["AnomalyDetection:BalancoMassa:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:BalancoMassa:JanelaMinutosPadrao"] = "0"
        }));
    }

    [Fact]
    public void DI_ChavesDasRegras_LeemOBalanco()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AnomalyDetection:BalancoMassa:Habilitado"] = "true",
            ["AnomalyDetection:BalancoMassa:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:BalancoMassa:PersistenciaMinutosPadrao"] = "5"
        }).Build();
        var services = new ServiceCollection();
        services.AddAnomalyDetectionConfiguration(configuration);
        services.AddAnomalyDetectionValidation();
        using var provider = services.BuildServiceProvider();

        var chaves = provider.GetRequiredService<RegrasTagChaves>();

        Assert.True(chaves.BalancoMassaPara(Cliente));
        Assert.True(chaves.AlgumaPara(Cliente));
        Assert.False(chaves.BalancoMassaPara("OUTRO"));
        Assert.Equal(5, chaves.BalancoMassa.PersistenciaMinutosPadrao);
        Assert.False(RegrasTagChaves.Desligadas.BalancoMassaPara(Cliente));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static BalancoMassaDetector Detector() =>
        new(new BalancoMassaOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

    private static RegraBalancoMassa Regra(
        string fluxos = "ENTRA=+1;SAI=-1",
        double coeficiente = 0.5,
        double vies = 0,
        double tolerancia = 1,
        double? salto = 10,
        int? janela = 5,
        int? persistencia = 3,
        double? nivelMinimo = null,
        double? nivelMaximo = null,
        string? equipamento = null) =>
        new(FluxosBalancoMapa.Parse(fluxos), coeficiente, vies, tolerancia, salto, janela, persistencia,
            nivelMinimo, nivelMaximo, equipamento);

    /// <summary>
    /// Déficit de cada passo (índice = minuto do fim do passo; o 0 não é usado):
    /// 0 em geral, <c>ultimos.Valor</c> nos <c>ultimos.Passos</c> últimos e
    /// <paramref name="salto"/> somado no passo <paramref name="saltoEm"/>.
    /// </summary>
    private static double[] Deficits(int minutos, (int Passos, double Valor) ultimos = default, int saltoEm = -1, double salto = 0)
    {
        var d = new double[minutos];
        for (var i = minutos - ultimos.Passos; i < minutos; i++)
            if (i > 0)
                d[i] = ultimos.Valor;
        if (saltoEm > 0)
            d[saltoEm] += salto;
        return d;
    }

    /// <summary>
    /// Nível de 1 min a partir de 500 subindo 3 + déficit(i) por minuto; a
    /// última leitura é a atual. Vazões constantes (padrão: ENTRA 10, SAI 4).
    /// </summary>
    private static DetectorInput Entrada(
        double[] deficits,
        RegraBalancoMassa? regra = null,
        Dictionary<string, double>? vazoes = null,
        (string Tag, int Minuto)? semVazao = null,
        bool historicoIncluiAtual = false,
        int segundosNivel = 0,
        int segundosVazao = 0)
    {
        regra ??= Regra();
        vazoes ??= new() { ["ENTRA"] = 10, ["SAI"] = 4 };
        var niveis = new double[deficits.Length];
        niveis[0] = 500;
        for (var i = 1; i < niveis.Length; i++)
            niveis[i] = niveis[i - 1] + 3 + deficits[i];

        var agora = Inicio.AddMinutes(niveis.Length - 1).AddSeconds(segundosNivel);
        var historico = Enumerable.Range(0, niveis.Length - (historicoIncluiAtual ? 0 : 1))
            .Select(i => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i).AddSeconds(segundosNivel), Valor = niveis[i] })
            .ToArray();
        var series = vazoes.ToDictionary(
            p => p.Key,
            p => (IReadOnlyList<HistoricoDetectorPoint>)Enumerable.Range(0, niveis.Length)
                .Where(i => semVazao is not { } s || s.Tag != p.Key || s.Minuto != i)
                .Select(i => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i).AddSeconds(segundosVazao), Valor = p.Value })
                .ToList(),
            StringComparer.OrdinalIgnoreCase);

        return new DetectorInput
        {
            ClienteId = Cliente,
            TagName = Nivel,
            TipoTag = "",
            ValorAtual = niveis[^1],
            DataHoraAtual = agora,
            MediaHistorica = niveis.Average(),
            DesvioPadraoHistorico = 50,
            Regras = new RegrasTagEntrada(null, null, null, null) { BalancoMassa = regra with { Vazoes = series } },
            Historico = historico
        };
    }

    private static EnsembleDetectionService Ensemble(bool comBalanco)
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
            comBalanco ? [.. legados, Detector()] : legados,
            Options.Create(options),
            new TagBehaviorProfileResolver(),
            new DetectorApplicabilityPolicy());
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
