using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Extensions.Options;

/// <summary>
/// BACKLOG 43, G0 parte 2: liberação de tipo de sinal para detectores de
/// regra cadastrada. Critério de aceite: uma tag de contador ou de estado
/// SEM linha de cadastro continua bloqueada para tudo, como antes. Ensemble
/// real (6 detectores legados + valor congelado ligado) e um detector de
/// regra de teste; nenhum banco, nada de planta.
/// </summary>
public class RegraCadastradaAplicabilidadeTests
{
    private const string Cliente = "CLIENTE-TESTE";

    // ------------------------------------------------------------------
    // Critério de aceite: sem cadastro, tudo bloqueado como hoje
    // ------------------------------------------------------------------

    public static TheoryData<string, string> TagsDeEstadoOuContador => new()
    {
        { "estado (tipo cadastrado)", "digital" },
        { "contador (tipo cadastrado)", "contador" },
        { "estado (classificação estatística)", "estatistico-estado" },
        { "contador (classificação estatística)", "estatistico-contador" }
    };

    [Theory]
    [MemberData(nameof(TagsDeEstadoOuContador))]
    public void SemLinhaDeCadastro_TagContinuaBloqueadaParaTudo_ComoHoje(string caso, string tipo)
    {
        var entrada = Entrada(tipo, regras: null);
        AssertAltaConfiancaBloqueante(entrada, caso);
        var regra = new RegraDeTeste(r => r.ContadorVida is not null);

        var hoje = Ensemble(Legados()).Detectar(Entrada(tipo, regras: null));
        var agora = Ensemble([.. Legados(), CongeladoLigado(), regra]).Detectar(entrada);

        Assert.Equal(0, regra.Chamadas);
        Assert.All(agora.DetalhesDetectores, d =>
            Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
        Assert.Equal(8, agora.DetalhesDetectores.Count);
        Assert.Equal(hoje.EhAnomalia, agora.EhAnomalia);
        Assert.False(agora.EhAnomalia);
        Assert.Equal(hoje.Aplicavel, agora.Aplicavel);
        Assert.Equal(hoje.ScoreNormalizado, agora.ScoreNormalizado);
        Assert.Equal(hoje.AggregationPolicy, agora.AggregationPolicy);
    }

    [Theory]
    [MemberData(nameof(TagsDeEstadoOuContador))]
    public void CadastroDeOutraRegra_NaoLiberaEstaRegra(string caso, string tipo)
    {
        // A tag tem estado cadastrado, mas a regra de teste é de contador.
        var entrada = Entrada(tipo, new RegrasTagEntrada(null, Estado(), null, null));
        AssertAltaConfiancaBloqueante(entrada, caso);
        var regra = new RegraDeTeste(r => r.ContadorVida is not null);

        var resultado = Ensemble([.. Legados(), regra]).Detectar(entrada);

        Assert.Equal(0, regra.Chamadas);
        Assert.False(resultado.EhAnomalia);
        Assert.All(resultado.DetalhesDetectores, d =>
            Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
    }

    [Theory]
    [MemberData(nameof(TagsDeEstadoOuContador))]
    public void ComALinhaDaRegra_SoARegraELiberada_OsOutrosContinuamBloqueados(string caso, string tipo)
    {
        var entrada = Entrada(tipo, new RegrasTagEntrada(new RegraContadorVida(60, null, null, null), null, null, null));
        AssertAltaConfiancaBloqueante(entrada, caso);
        var regra = new RegraDeTeste(r => r.ContadorVida is not null);

        var resultado = Ensemble([.. Legados(), CongeladoLigado(), regra]).Detectar(entrada);

        Assert.Equal(1, regra.Chamadas);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal("IndependentEvidenceOnly", resultado.AggregationPolicy);
        Assert.All(resultado.DetalhesDetectores.Where(d => d.Nome != RegraDeTeste.NomeDetector), d =>
            Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
        Assert.NotEqual(
            DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy,
            resultado.DetalhesDetectores.Single(d => d.Nome == RegraDeTeste.NomeDetector).ExecutionReasonCode);
    }

    // ------------------------------------------------------------------
    // Política, direto
    // ------------------------------------------------------------------

    [Fact]
    public void Politica_SemEntrada_ComportamentoAnterior()
    {
        var perfil = new TagBehaviorProfileResolver().Resolve(Entrada("digital", regras: null));
        var politica = new DetectorApplicabilityPolicy();
        var regra = new RegraDeTeste(_ => true);

        Assert.False(politica.Evaluate(regra, perfil).IsAllowed);
        Assert.False(politica.Evaluate(new StatisticalDetector(new AnomalyDetectionOptions()), perfil).IsAllowed);
    }

    [Fact]
    public void Politica_DetectorComumComCadastro_ContinuaBloqueado()
    {
        var entrada = Entrada("digital", new RegrasTagEntrada(new RegraContadorVida(60, null, null, null), null, null, null));
        var perfil = new TagBehaviorProfileResolver().Resolve(entrada);
        var politica = new DetectorApplicabilityPolicy();

        Assert.False(politica.Evaluate(new StatisticalDetector(new AnomalyDetectionOptions()), perfil, entrada).IsAllowed);
        Assert.False(politica.Evaluate(CongeladoLigado(), perfil, entrada).IsAllowed);
        Assert.True(politica.Evaluate(new RegraDeTeste(r => r.ContadorVida is not null), perfil, entrada).IsAllowed);
    }

    [Fact]
    public void TagContinua_SemCadastro_RegraDecideSozinhaComoQualquerDetector()
    {
        // Tag contínua: nada é bloqueado, com ou sem cadastro (a liberação só
        // importa em tag discreta/contador/set-point de alta confiança).
        var entrada = Entrada("continuo", regras: null);
        var regra = new RegraDeTeste(r => r.ContadorVida is not null);

        var resultado = Ensemble([.. Legados(), regra]).Detectar(entrada);

        Assert.Equal(1, regra.Chamadas);
        Assert.DoesNotContain(resultado.DetalhesDetectores,
            d => d.ExecutionReasonCode == DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static void AssertAltaConfiancaBloqueante(DetectorInput entrada, string caso)
    {
        var perfil = new TagBehaviorProfileResolver().Resolve(entrada);
        Assert.True(
            perfil.Type is TagBehaviorType.Discrete or TagBehaviorType.Counter &&
            perfil.IsHighConfidence(DetectorApplicabilityPolicy.MinimumRoutingConfidence),
            $"{caso}: esperado estado/contador de alta confiança, veio {perfil.Type} ({perfil.Confidence}).");
    }

    private static RegraEstadoEquipamento Estado() =>
        new("Equipamento X", EstadosAnomalosMapa.Parse("7=Defeito"), 0.001);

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

    private static EnsembleDetectionService Ensemble(IAnomalyDetector[] detectores) =>
        new(detectores, Options.Create(new AnomalyDetectionOptions()),
            new TagBehaviorProfileResolver(), new DetectorApplicabilityPolicy());

    /// <summary>
    /// 120 leituras de 1 min. "digital"/"contador": tipo cadastrado (TipoTag) com
    /// série compatível; "estatistico-*": sem tipo cadastrado, só a série
    /// (estado alternando entre dois valores; contador subindo sempre).
    /// "continuo": série contínua sem tipo.
    /// </summary>
    private static DetectorInput Entrada(string tipo, RegrasTagEntrada? regras)
    {
        var inicio = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        var contador = tipo.Contains("contador");
        var estado = tipo.Contains("estado") || tipo == "digital";
        double Valor(int i) =>
            contador ? 1000 + 60.0 * i
            : estado ? ((i / 15) % 2 == 0 ? 2 : 0)
            : 100 + 3 * Math.Sin(0.7 * i) + Math.Sin(1.9 * i);

        return new DetectorInput
        {
            ClienteId = Cliente,
            TagName = "TAG-TESTE",
            TipoTag = tipo switch { "digital" => "digital", "contador" => "contador", _ => "" },
            ValorAtual = Valor(120),
            DataHoraAtual = inicio.AddMinutes(120),
            MediaHistorica = 100,
            DesvioPadraoHistorico = 2,
            Regras = regras,
            Historico = Enumerable.Range(0, 120)
                .Select(i => new HistoricoDetectorPoint { DataHora = inicio.AddMinutes(i), Valor = Valor(i) })
                .ToArray()
        };
    }

    private sealed class RegraDeTeste(Func<RegrasTagEntrada, bool> temCadastro) : IDetectorDeRegraCadastrada
    {
        public const string NomeDetector = "Regra de teste";

        public int Chamadas { get; private set; }

        public string Nome => NomeDetector;

        public double Peso => 0;

        public bool TemCadastroPara(DetectorInput input) =>
            input.Regras is { } regras && temCadastro(regras);

        public DetectorResult Detectar(DetectorInput input)
        {
            Chamadas++;
            var confirma = TemCadastroPara(input);
            return new DetectorResult
            {
                Detector = Nome,
                Aplicavel = confirma,
                EhAnomalia = confirma,
                Score = confirma ? 5 : 0,
                ScoreNormalizado = confirma ? 100 : 0,
                Peso = 0,
                EvidenceRole = DetectorEvidenceRole.IndependentEvidence,
                Explicacao = confirma ? "Regra cadastrada confirmou." : "Sem cadastro."
            };
        }
    }
}
