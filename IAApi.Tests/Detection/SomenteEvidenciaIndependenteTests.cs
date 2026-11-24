using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Extensions.Options;

/// <summary>
/// BACKLOG 43 (A5): opção "só evidência independente" por tag
/// (<see cref="RegrasTagEntrada.SomenteEvidenciaIndependente"/>, gravada em
/// <c>TagsIaConfig</c>). Com ela, os 6 detectores da média ficam bloqueados
/// pela política; os de evidência independente (valor congelado e regras
/// cadastradas) seguem a regra de sempre. Ensemble real, nomes fictícios,
/// nenhum banco.
/// </summary>
public class SomenteEvidenciaIndependenteTests
{
    private const string Cliente = "CLIENTE-TESTE";

    private static RegrasTagEntrada SoEvidencia(RegraFaixaValida? faixa = null) =>
        new(null, null, faixa, null) { SomenteEvidenciaIndependente = true };

    private static RegraFaixaValida Faixa(double minimo = 0, double maximo = 1000) =>
        new(minimo, maximo, true, true, 0, null);

    // ------------------------------------------------------------------
    // Política, direto
    // ------------------------------------------------------------------

    [Fact]
    public void Politica_ComAOpcao_BloqueiaOsSeisDaMedia()
    {
        var entrada = Entrada(pico: false, SoEvidencia(Faixa()));
        var perfil = new TagBehaviorProfileResolver().Resolve(entrada);
        var politica = new DetectorApplicabilityPolicy();

        Assert.All(Legados(), d =>
        {
            var decisao = politica.Evaluate(d, perfil, entrada);
            Assert.False(decisao.IsAllowed, d.Nome);
            Assert.Contains("evidência independente", decisao.Reason);
        });
    }

    [Fact]
    public void Politica_ComAOpcao_LiberaCongeladoERegraNaTagContinua()
    {
        var entrada = Entrada(pico: false, SoEvidencia(Faixa()));
        var perfil = new TagBehaviorProfileResolver().Resolve(entrada);
        var politica = new DetectorApplicabilityPolicy();

        Assert.True(politica.Evaluate(CongeladoLigado(), perfil, entrada).IsAllowed);
        Assert.True(politica.Evaluate(new RegraDeTeste(), perfil, entrada).IsAllowed);
    }

    [Fact]
    public void Politica_SemAOpcao_IgualAntes()
    {
        var comRegra = Entrada(pico: false, new RegrasTagEntrada(null, null, Faixa(), null));
        var semRegra = Entrada(pico: false, regras: null);
        var politica = new DetectorApplicabilityPolicy();

        foreach (var d in Legados().Append(CongeladoLigado()))
        {
            var a = politica.Evaluate(d, new TagBehaviorProfileResolver().Resolve(semRegra), semRegra);
            var b = politica.Evaluate(d, new TagBehaviorProfileResolver().Resolve(comRegra), comRegra);
            Assert.Equal(a, b);
            Assert.True(b.IsAllowed, d.Nome);
        }
    }

    [Fact]
    public void Politica_ComAOpcaoNumaTagDigital_CongeladoContinuaBloqueado()
    {
        // A opção só tira os da média; não libera o congelado numa tag discreta.
        var entrada = Entrada(pico: false, SoEvidencia(), tipo: "digital");
        var perfil = new TagBehaviorProfileResolver().Resolve(entrada);
        Assert.True(perfil.IsHighConfidence(DetectorApplicabilityPolicy.MinimumRoutingConfidence));

        Assert.False(new DetectorApplicabilityPolicy().Evaluate(CongeladoLigado(), perfil, entrada).IsAllowed);
    }

    [Fact]
    public void RegraCadastrada_EhEvidenciaIndependente_ECongeladoTambem()
    {
        Assert.True(typeof(IDetectorDeEvidenciaIndependente).IsAssignableFrom(typeof(IDetectorDeRegraCadastrada)));
        Assert.True(typeof(IDetectorDeEvidenciaIndependente).IsAssignableFrom(typeof(ValorCongeladoDetector)));
        Assert.True(typeof(IDetectorDeEvidenciaIndependente).IsAssignableFrom(typeof(FaixaValidaDetector)));
        Assert.True(typeof(IDetectorDeEvidenciaIndependente).IsAssignableFrom(typeof(EstadoEquipamentoDetector)));
        Assert.True(typeof(IDetectorDeEvidenciaIndependente).IsAssignableFrom(typeof(ContadorVidaDetector)));
        Assert.All(Legados(), d => Assert.False(d is IDetectorDeEvidenciaIndependente, d.Nome));
    }

    // ------------------------------------------------------------------
    // Ensemble
    // ------------------------------------------------------------------

    [Fact]
    public void Ensemble_PicoQueAMediaAlarma_ComAOpcao_NaoAlarma()
    {
        var sem = Ensemble().Detectar(Entrada(pico: true, new RegrasTagEntrada(null, null, Faixa(), null)));
        var com = Ensemble().Detectar(Entrada(pico: true, SoEvidencia(Faixa())));

        Assert.True(sem.EhAnomalia, "pré-condição: a média alarma o pico");
        Assert.False(com.EhAnomalia);
        Assert.Equal(0, com.ScoreNormalizado);
        Assert.Equal(6, com.DetalhesDetectores.Count(d =>
            d.ExecutionReasonCode == DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy));
    }

    [Fact]
    public void Ensemble_ComAOpcao_EvidenciaConfirma_Alarma()
    {
        var regra = new RegraDeTeste(confirma: true);
        var resultado = Ensemble(regra).Detectar(Entrada(pico: false, SoEvidencia(Faixa())));

        Assert.Equal(1, regra.Chamadas);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(100, resultado.ScoreNormalizado);
    }

    [Fact]
    public void Ensemble_ComAOpcao_CongeladoExecuta()
    {
        var resultado = Ensemble().Detectar(Entrada(pico: false, SoEvidencia(Faixa())));
        var congelado = resultado.DetalhesDetectores.Single(d => d.Nome == CongeladoLigado().Nome);

        Assert.NotEqual(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, congelado.ExecutionReasonCode);
    }

    [Fact]
    public void Ensemble_SemAOpcao_ResultadoIgualAoSemRegras()
    {
        for (var pico = 0; pico < 2; pico++)
        {
            var antes = Ensemble().Detectar(Entrada(pico == 1, regras: null));
            var agora = Ensemble().Detectar(Entrada(pico == 1, new RegrasTagEntrada(null, null, null, null)));

            Assert.Equal(antes.EhAnomalia, agora.EhAnomalia);
            Assert.Equal(antes.ScoreNormalizado, agora.ScoreNormalizado);
            Assert.Equal(
                antes.DetalhesDetectores.Select(d => (d.Nome, d.ExecutionReasonCode)),
                agora.DetalhesDetectores.Select(d => (d.Nome, d.ExecutionReasonCode)));
        }
    }

    [Fact]
    public void Vazia_ConsideraAOpcao()
    {
        Assert.True(new RegrasTagEntrada(null, null, null, null).Vazia);
        Assert.False(new RegrasTagEntrada(null, null, null, null) { SomenteEvidenciaIndependente = true }.Vazia);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static IAnomalyDetector[] Legados()
    {
        var options = new AnomalyDetectionOptions();
        return
        [
            new StatisticalDetector(options),
            new MadDetector(options),
            new EwmaDetector(options),
            new RateOfChangeDetector(options),
            new PersistenceDetector(options),
            new LevelShiftDetector(options)
        ];
    }

    private static ValorCongeladoDetector CongeladoLigado() =>
        new(new ValorCongeladoOptions { Habilitado = true, ClientesHabilitados = [Cliente] }, new TagBehaviorProfileResolver());

    private static EnsembleDetectionService Ensemble(params IAnomalyDetector[] extras) =>
        new([.. Legados(), CongeladoLigado(), .. extras], Options.Create(new AnomalyDetectionOptions()),
            new TagBehaviorProfileResolver(), new DetectorApplicabilityPolicy());

    /// <summary>120 leituras de 1 min; "pico" = leitura atual muito acima da série.</summary>
    private static DetectorInput Entrada(bool pico, RegrasTagEntrada? regras, string tipo = "continuo")
    {
        var inicio = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        var estado = tipo == "digital";
        double Valor(int i) =>
            estado ? ((i / 15) % 2 == 0 ? 2 : 0)
            : 100 + 3 * Math.Sin(0.7 * i) + Math.Sin(1.9 * i);

        return new DetectorInput
        {
            ClienteId = Cliente,
            TagName = "TAG-TESTE",
            TipoTag = estado ? "digital" : "",
            ValorAtual = pico ? 400 : Valor(120),
            DataHoraAtual = inicio.AddMinutes(120),
            MediaHistorica = 100,
            DesvioPadraoHistorico = 2,
            Regras = regras,
            Historico = Enumerable.Range(0, 120)
                .Select(i => new HistoricoDetectorPoint { DataHora = inicio.AddMinutes(i), Valor = Valor(i) })
                .ToArray()
        };
    }

    private sealed class RegraDeTeste(bool confirma = false) : IDetectorDeRegraCadastrada
    {
        public int Chamadas { get; private set; }

        public string Nome => "Regra de teste";

        public double Peso => 0;

        public bool TemCadastroPara(DetectorInput input) => input.Regras?.FaixaValida is not null;

        public DetectorResult Detectar(DetectorInput input)
        {
            Chamadas++;
            return new DetectorResult
            {
                Detector = Nome,
                Aplicavel = true,
                EhAnomalia = confirma,
                Score = confirma ? 5 : 0,
                ScoreNormalizado = confirma ? 100 : 0,
                Peso = 0,
                EvidenceRole = DetectorEvidenceRole.IndependentEvidence,
                Explicacao = confirma ? "Confirmou." : "Normal."
            };
        }
    }
}
