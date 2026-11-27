using System.Globalization;
using System.Text.Json;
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
        bool aplicavel = true,
        string? explicacaoCliente = null) => new()
        {
            Nome = "RegraTeste",
            Aplicavel = aplicavel,
            VotouAnomalia = votou,
            Explicacao = explicacao,
            ExplicacaoCliente = explicacaoCliente,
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
    // ------------------------------------------------------------------
    // Números em pt-BR na frase (a Explicacao técnica não muda)
    // ------------------------------------------------------------------

    [Fact]
    public void FraseComNumerosPtBr_VaiParaAMensagem_NoLugarDaTecnica()
    {
        var mensagem = PredictionResponseFormatter.MontarMensagemRegraConfirmada(
            Request,
            new TagContextoIa { Descricao = "Sinal X" },
            ehAnomalia: true,
            new[]
            {
                Regra(
                    "Leitura 48210 acima da escala cadastrada (0 a 0.42).",
                    explicacaoCliente: "Leitura 48.210 acima da escala cadastrada (0 a 0,42).")
            });

        Assert.Equal("Sinal X: Leitura 48.210 acima da escala cadastrada (0 a 0,42).", mensagem);
    }

    [Fact]
    public void SemFrasePtBr_UsaAExplicacaoTecnica()
    {
        var mensagem = PredictionResponseFormatter.MontarMensagemRegraConfirmada(
            Request,
            new TagContextoIa { Descricao = "Sinal X" },
            ehAnomalia: true,
            new[] { Regra("Frase A.", explicacaoCliente: "  "), Regra("Frase B.", explicacaoCliente: "Frase B pt.") });

        Assert.Equal("Sinal X: Frase A. Frase B pt.", mensagem);
    }

    [Fact]
    public void FrasePtBr_ForaDoJsonDosDetalhes()
    {
        var item = Regra("Leitura 0.42.", explicacaoCliente: "Leitura 0,42.");

        var json = JsonSerializer.Serialize(item);

        Assert.DoesNotContain("ExplicacaoCliente", json);
        Assert.DoesNotContain("0,42", json);
        Assert.Contains("\"Explicacao\":\"Leitura 0.42.\"", json);

        var resultadoJson = JsonSerializer.Serialize(new DetectorResult
        {
            Explicacao = "Leitura 0.42.",
            ExplicacaoCliente = "Leitura 0,42."
        });
        Assert.DoesNotContain("ExplicacaoCliente", resultadoJson);
    }

    [Theory]
    [InlineData(0.42, "0,42")]
    [InlineData(48210, "48.210")]
    [InlineData(1250, "1.250")]
    [InlineData(1234567.89, "1.234.567,9")]
    [InlineData(1000.5, "1.000,5")]
    [InlineData(612.37, "612,4")]
    [InlineData(2.95, "2,95")]
    [InlineData(-2.5, "-2,5")]
    [InlineData(30, "30")]
    [InlineData(0.03333, "0,0333")]
    [InlineData(-0.0004, "-0,0004")]
    [InlineData(0, "0")]
    [InlineData(-0.0, "0")]
    public void NumeroPtBr_VirgulaDecimal_PontoDeMilhar_CasasPelaGrandeza(double valor, string esperado)
    {
        // Independe da cultura da máquina.
        foreach (var cultura in new[] { "en-US", "pt-BR", "" })
        {
            var anterior = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultura);
                Assert.Equal(esperado, NumeroPtBr.Formatar(valor));
            }
            finally
            {
                CultureInfo.CurrentCulture = anterior;
            }
        }
    }

    [Fact]
    public void NumeroPtBr_NaoFinitoEPorcentagem()
    {
        Assert.Equal("NaN", NumeroPtBr.Formatar(double.NaN));
        Assert.Equal("46 %", NumeroPtBr.Porcentagem(0.456));
        Assert.Equal("0 %", NumeroPtBr.Porcentagem(0));
    }
}
