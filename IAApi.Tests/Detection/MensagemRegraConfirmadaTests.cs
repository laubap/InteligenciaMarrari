using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Presentation;
using Xunit;

namespace IAApi.Tests.Detection;

/// <summary>
/// BACKLOG 43, G1: com uma regra cadastrada confirmada (evidência
/// independente), o campo <c>Mensagem</c> passa a ser
/// "{descrição}: {frase da regra}" + ações recomendadas. Sem regra
/// confirmada, a mensagem continua a de hoje. Nomes fictícios.
/// </summary>
public class MensagemRegraConfirmadaTests
{
    private static readonly AnomaliaRequest Request = new()
    {
        ClienteId = "CLIENTE-TESTE",
        TagName = "CLIENTE-TESTE.SINAL-X",
        Valor = 4
    };

    private static DetectorDebugItem Regra(
        string explicacao,
        bool votou = true,
        bool aplicavel = true) => new()
        {
            Nome = "RegraTeste",
            Aplicavel = aplicavel,
            VotouAnomalia = votou,
            Explicacao = explicacao,
            EvidenceRole = DetectorEvidenceRole.IndependentEvidence
        };

    private static DetectorDebugItem Estatistico(bool votou = true) => new()
    {
        Nome = "Estatistico",
        Aplicavel = true,
        VotouAnomalia = votou,
        Explicacao = "Valor fora do perfil.",
        EvidenceRole = DetectorEvidenceRole.StatisticalEvidence
    };

    [Fact]
    public void RegraConfirmada_MensagemComDescricaoFraseEAcoes()
    {
        var contexto = new TagContextoIa
        {
            Descricao = "Equipamento X",
            AcoesRecomendadas = "[\"Verificar o painel\",\"Avisar a manutenção\"]"
        };

        var mensagem = PredictionResponseFormatter.MontarMensagemRegraConfirmada(
            Request,
            contexto,
            ehAnomalia: true,
            new[] { Estatistico(), Regra("Equipamento X em Defeito (estado 7).") });

        Assert.Equal(
            "Equipamento X: Equipamento X em Defeito (estado 7). " +
            "Ações recomendadas: Verificar o painel; Avisar a manutenção.",
            mensagem);
    }

    [Fact]
    public void RegraConfirmada_SemAcoes_SoDescricaoEFrase()
    {
        var mensagem = PredictionResponseFormatter.MontarMensagemRegraConfirmada(
            Request,
            new TagContextoIa { Descricao = "Sinal X" },
            ehAnomalia: true,
            new[] { Regra("Leitura 2000 no máximo da escala.") });

        Assert.Equal("Sinal X: Leitura 2000 no máximo da escala.", mensagem);
    }

    [Fact]
    public void RegraConfirmada_SemContexto_UsaONomeDaTag()
    {
        var mensagem = PredictionResponseFormatter.MontarMensagemRegraConfirmada(
            Request,
            contexto: null,
            ehAnomalia: true,
            new[] { Regra("Contador parado.") });

        Assert.Equal("CLIENTE-TESTE.SINAL-X: Contador parado.", mensagem);
    }

    [Fact]
    public void DuasRegrasConfirmadas_JuntaAsFrasesNaOrdem()
    {
        var mensagem = PredictionResponseFormatter.MontarMensagemRegraConfirmada(
            Request,
            new TagContextoIa { Descricao = "Sinal X" },
            ehAnomalia: true,
            new[] { Regra("Frase A."), Regra("Frase B."), Regra("Frase A.") });

        Assert.Equal("Sinal X: Frase A. Frase B.", mensagem);
    }

    [Fact]
    public void AcoesEmTextoSeparado_TambemSaoLidas()
    {
        var mensagem = PredictionResponseFormatter.MontarMensagemRegraConfirmada(
            Request,
            new TagContextoIa { Descricao = "Sinal X", AcoesRecomendadas = "Ação 1; Ação 2" },
            ehAnomalia: true,
            new[] { Regra("Frase.") });

        Assert.Equal("Sinal X: Frase. Ações recomendadas: Ação 1; Ação 2.", mensagem);
    }

    public static TheoryData<string, bool, DetectorDebugItem[]?> SemRegraConfirmada => new()
    {
        { "leitura normal", false, new[] { Regra("Frase.") } },
        { "sem detalhes", true, null },
        { "só estatístico", true, new[] { Estatistico() } },
        { "regra não votou", true, new[] { Estatistico(), Regra("Frase.", votou: false) } },
        { "regra não aplicável", true, new[] { Regra("Frase.", aplicavel: false) } },
        { "regra sem frase", true, new[] { Regra("  ") } }
    };

    [Theory]
    [MemberData(nameof(SemRegraConfirmada))]
    public void SemRegraConfirmada_DevolveNulo_EAMensagemDeHojeContinua(
        string caso,
        bool ehAnomalia,
        DetectorDebugItem[]? detalhes)
    {
        Assert.NotNull(caso);

        var contexto = new TagContextoIa { Descricao = "Sinal X", AcoesRecomendadas = "[\"A\"]" };

        var mensagem = PredictionResponseFormatter.MontarMensagemRegraConfirmada(
            Request, contexto, ehAnomalia, detalhes);

        Assert.Null(mensagem);
    }
}
