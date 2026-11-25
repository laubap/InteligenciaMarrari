using IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 44 (etapa 44.1): lista de vazões (<see cref="FluxosBalancoMapa"/>),
/// validação da linha de balanço e seção <c>balancoMassa</c> do arquivo de
/// cadastro. Só objetos em memória; nomes fictícios.
/// </summary>
public class BalancoMassaValidacaoTests
{
    // ------------------------------------------------------------------
    // FluxosBalancoMapa
    // ------------------------------------------------------------------

    [Fact]
    public void Fluxos_Parse_LeTagsEFatores_NaOrdem_EFormataCanonico()
    {
        var mapa = FluxosBalancoMapa.Parse(" ENTRA.A = 1 ; SAI-1=-0.5;ENTRA.B=+2.25 ");

        Assert.Equal(new[] { "ENTRA.A", "SAI-1", "ENTRA.B" }, mapa.Fluxos.Select(f => f.Tag));
        Assert.Equal(new[] { 1, -0.5, 2.25 }, mapa.Fluxos.Select(f => f.Fator));
        Assert.Equal("ENTRA.A=+1;SAI-1=-0.5;ENTRA.B=+2.25", mapa.Formatar());
        Assert.Equal(mapa.Formatar(), FluxosBalancoMapa.Parse(mapa.Formatar()).Formatar());
    }

    [Theory]
    [InlineData(null, "vazia")]
    [InlineData("  ", "vazia")]
    [InlineData("A=1;;B=-1", "Entrada vazia")]
    [InlineData("A=1;B", "sem '='")]
    [InlineData("=1", "Tag vazia")]
    [InlineData("A=x", "inválido")]
    [InlineData("A=1,5", "inválido")]
    [InlineData("A=NaN", "inválido")]
    [InlineData("A=Infinity", "inválido")]
    [InlineData("A=0", "zero")]
    [InlineData("A=-0", "zero")]
    [InlineData("A=1;a=-1", "repetida")]
    public void Fluxos_TextoInvalido_Recusa(string? texto, string trecho)
    {
        Assert.False(FluxosBalancoMapa.TryParse(texto, out var mapa, out var erro));
        Assert.Null(mapa);
        Assert.Contains(trecho, erro);
        Assert.Throws<FormatException>(() => FluxosBalancoMapa.Parse(texto));
    }

    [Fact]
    public void Fluxos_TagLonga_Recusa()
    {
        var tag = new string('x', FluxosBalancoMapa.TamanhoMaximoTag + 1);
        Assert.False(FluxosBalancoMapa.TryParse(tag + "=1", out _, out var erro));
        Assert.Contains("caracteres", erro);
    }

    [Fact]
    public void Fluxos_Renomear_MantemFatoresEOrdem_EContemSemDiferenciarCaixa()
    {
        var mapa = FluxosBalancoMapa.Parse("ENTRA=1;SAI=-1");

        var renomeado = mapa.Renomear(t => "P." + t);

        Assert.Equal("P.ENTRA=+1;P.SAI=-1", renomeado.Formatar());
        Assert.Equal("ENTRA=+1;SAI=-1", mapa.Formatar());
        Assert.True(mapa.Contem("sai"));
        Assert.False(mapa.Contem("P.SAI"));
    }

    // ------------------------------------------------------------------
    // Validação da linha
    // ------------------------------------------------------------------

    [Fact]
    public void Linha_Valida_SemErros()
    {
        Assert.Empty(RegrasTagValidacao.Validar(Linha()));
        Assert.Empty(RegrasTagValidacao.Validar(Linha(l =>
        {
            l.Vies = -0.2;
            l.SaltoMaximoPorMinuto = 3;
            l.JanelaMinutos = 1;
            l.PersistenciaMinutos = RegrasTagValidacao.MinutosMaximos;
            l.NivelMinimoAplicavel = -5;
            l.NivelMaximoAplicavel = 95;
            l.EquipamentoIaId = 4;
        })));
    }

    [Theory]
    [InlineData("fluxos-vazio", "Fluxos:")]
    [InlineData("fluxos-invalido", "Fluxos:")]
    [InlineData("nivel-como-vazao", "a tag do nível não pode ser uma das vazões")]
    [InlineData("coeficiente-zero", "Coeficiente deve ser finito e > 0")]
    [InlineData("coeficiente-negativo", "Coeficiente deve ser finito e > 0")]
    [InlineData("coeficiente-nan", "Coeficiente deve ser finito e > 0")]
    [InlineData("vies-infinito", "Vies deve ser finito")]
    [InlineData("tolerancia-zero", "ToleranciaDeficit deve ser finita e > 0")]
    [InlineData("salto-zero", "SaltoMaximoPorMinuto deve ser finito e > 0")]
    [InlineData("salto-menor-que-tolerancia", "SaltoMaximoPorMinuto deve ser maior que ToleranciaDeficit")]
    [InlineData("salto-igual-tolerancia", "SaltoMaximoPorMinuto deve ser maior que ToleranciaDeficit")]
    [InlineData("janela-zero", "JanelaMinutos deve estar entre 1 e")]
    [InlineData("janela-grande", "JanelaMinutos deve estar entre 1 e")]
    [InlineData("persistencia-zero", "PersistenciaMinutos deve estar entre 1 e")]
    [InlineData("nivel-invertido", "NivelMaximoAplicavel deve ser maior que NivelMinimoAplicavel")]
    [InlineData("nivel-igual", "NivelMaximoAplicavel deve ser maior que NivelMinimoAplicavel")]
    [InlineData("nivel-nan", "NivelMinimoAplicavel deve ser finito")]
    [InlineData("equipamento-zero", "EquipamentoIaId deve indicar")]
    [InlineData("sem-cliente", "ClienteId é obrigatório")]
    [InlineData("sem-tag", "TagName é obrigatório")]
    [InlineData("observacao-longa", "Observacao com mais de")]
    public void Linha_Invalida_Recusa(string caso, string trecho)
    {
        var linha = Linha(l =>
        {
            switch (caso)
            {
                case "fluxos-vazio": l.Fluxos = ""; break;
                case "fluxos-invalido": l.Fluxos = "ENTRA=0"; break;
                case "nivel-como-vazao": l.Fluxos = "ENTRA=1;nivel=-1"; break;
                case "coeficiente-zero": l.Coeficiente = 0; break;
                case "coeficiente-negativo": l.Coeficiente = -1; break;
                case "coeficiente-nan": l.Coeficiente = double.NaN; break;
                case "vies-infinito": l.Vies = double.PositiveInfinity; break;
                case "tolerancia-zero": l.ToleranciaDeficit = 0; break;
                case "salto-zero": l.SaltoMaximoPorMinuto = 0; break;
                case "salto-menor-que-tolerancia": l.SaltoMaximoPorMinuto = 0.5; break;
                case "salto-igual-tolerancia": l.SaltoMaximoPorMinuto = 1; break;
                case "janela-zero": l.JanelaMinutos = 0; break;
                case "janela-grande": l.JanelaMinutos = RegrasTagValidacao.MinutosMaximos + 1; break;
                case "persistencia-zero": l.PersistenciaMinutos = 0; break;
                case "nivel-invertido": (l.NivelMinimoAplicavel, l.NivelMaximoAplicavel) = (90, 10); break;
                case "nivel-igual": (l.NivelMinimoAplicavel, l.NivelMaximoAplicavel) = (10, 10); break;
                case "nivel-nan": l.NivelMinimoAplicavel = double.NaN; break;
                case "equipamento-zero": l.EquipamentoIaId = 0; break;
                case "sem-cliente": l.ClienteId = " "; break;
                case "sem-tag": l.TagName = ""; break;
                case "observacao-longa": l.Observacao = new string('o', RegrasTagValidacao.TamanhoMaximoObservacao + 1); break;
                default: throw new ArgumentOutOfRangeException(nameof(caso));
            }
        });

        Assert.Contains(RegrasTagValidacao.Validar(linha), e => e.Contains(trecho, StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------
    // Arquivo (seção balancoMassa)
    // ------------------------------------------------------------------

    private const string Arquivo = """
        {
          "cliente": "PLANTA-A",
          // comentário aceito
          "balancoMassa": [
            { "tag": "NIVEL", "fluxos": " ENTRA = 1 ; SAI = -1 ", "coeficiente": 0.04, "toleranciaDeficit": 2.5,
              "saltoMaximoPorMinuto": 30, "nivelMaximoAplicavel": null, "equipamento": " Tanque X ",
              "observacao": " física; a confirmar " },
          ],
        }
        """;

    [Fact]
    public void Arquivo_LeABalanco_FormaCanonica_EPadroes()
    {
        var plano = RegrasTagArquivo.Ler(Arquivo, "PLANTA-A");

        var (linha, equipamento) = Assert.Single(plano.BalancosMassa);
        Assert.Equal("Tanque X", equipamento);
        Assert.Equal("PLANTA-A", linha.ClienteId);
        Assert.Equal("NIVEL", linha.TagName);
        Assert.True(linha.Ativo);
        Assert.Equal("ENTRA=+1;SAI=-1", linha.Fluxos);
        Assert.Equal(0.04, linha.Coeficiente);
        Assert.Equal(0, linha.Vies);
        Assert.Equal(2.5, linha.ToleranciaDeficit);
        Assert.Equal(30, linha.SaltoMaximoPorMinuto);
        Assert.Null(linha.JanelaMinutos);
        Assert.Null(linha.PersistenciaMinutos);
        Assert.Null(linha.NivelMaximoAplicavel);
        Assert.Equal("física; a confirmar", linha.Observacao);
        // Só o nível entra nas tags que têm de estar em TagsIaConfig; as vazões, não.
        Assert.Equal(new[] { "NIVEL" }, plano.Tags);
    }

    [Fact]
    public void Arquivo_SemEquipamento_FicaNulo()
    {
        const string json = """
            { "cliente": "PLANTA-A",
              "balancoMassa": [ { "tag": "NIVEL", "fluxos": "ENTRA=1", "coeficiente": 1, "toleranciaDeficit": 1 } ] }
            """;

        Assert.Null(Assert.Single(RegrasTagArquivo.Ler(json, "PLANTA-A").BalancosMassa).Equipamento);
    }

    [Fact]
    public void Arquivo_CamposObrigatoriosAusentes_MostraTodos()
    {
        const string json = """
            { "cliente": "PLANTA-A", "balancoMassa": [ { "tag": "NIVEL" } ] }
            """;

        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(json, "PLANTA-A"));

        Assert.Contains("balancoMassa[0] (NIVEL): 'fluxos' é obrigatório", ex.Message);
        Assert.Contains("'coeficiente' é obrigatório", ex.Message);
        Assert.Contains("'toleranciaDeficit' é obrigatória", ex.Message);
    }

    [Fact]
    public void Arquivo_ValoresInvalidos_RepetidaECampoDesconhecido_Recusa()
    {
        const string json = """
            { "cliente": "PLANTA-A",
              "balancoMassa": [
                { "tag": "NIVEL", "fluxos": "ENTRA=1;NIVEL=-1", "coeficiente": -1, "toleranciaDeficit": 2, "saltoMaximoPorMinuto": 1 },
                { "tag": "nivel", "fluxos": "ENTRA=1", "coeficiente": 1, "toleranciaDeficit": 1 } ] }
            """;

        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(json, "PLANTA-A"));

        Assert.Contains("a tag do nível não pode ser uma das vazões", ex.Message);
        Assert.Contains("Coeficiente deve ser finito e > 0", ex.Message);
        Assert.Contains("SaltoMaximoPorMinuto deve ser maior que ToleranciaDeficit", ex.Message);
        Assert.Contains("balancoMassa[1] (nivel): tag repetida", ex.Message);

        Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(
            """{ "cliente": "PLANTA-A", "balancoMassa": [ { "tag": "N", "fluxos": "E=1", "coeficiente": 1, "toleranciaDeficit": 1, "area": 3 } ] }""",
            "PLANTA-A"));
    }

    [Fact]
    public void Arquivo_NivelOuVazaoProibidos_Recusa()
    {
        bool Proibida(string tag) => tag.StartsWith("GAB", StringComparison.Ordinal);
        const string json = """
            { "cliente": "PLANTA-A",
              "balancoMassa": [
                { "tag": "NIVEL", "fluxos": "ENTRA=1;GAB.SAI=-1", "coeficiente": 1, "toleranciaDeficit": 1 },
                { "tag": "GAB.NIVEL", "fluxos": "ENTRA=1", "coeficiente": 1, "toleranciaDeficit": 1 } ] }
            """;

        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(json, "PLANTA-A", Proibida));

        Assert.Contains("balancoMassa[0] (NIVEL): a vazão GAB.SAI está na lista de tags proibidas", ex.Message);
        Assert.Contains("balancoMassa[1] (GAB.NIVEL): a tag está na lista de tags proibidas", ex.Message);
    }

    [Fact]
    public void Arquivo_SoBalanco_ContaComoRegra_EServeASomenteEvidencia()
    {
        const string json = """
            { "cliente": "PLANTA-A",
              "balancoMassa": [ { "tag": "NIVEL", "fluxos": "ENTRA=1", "coeficiente": 1, "toleranciaDeficit": 1 } ],
              "somenteEvidenciaIndependente": [ { "tag": "NIVEL" } ] }
            """;

        var plano = RegrasTagArquivo.Ler(json, "PLANTA-A");

        Assert.Single(plano.BalancosMassa);
        Assert.Single(plano.SomenteEvidenciaIndependente);
        Assert.Empty(plano.ContadoresVida);
    }

    [Fact]
    public void Arquivo_SemNenhumaRegra_MensagemCitaOBalanco()
    {
        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler("""{ "cliente": "PLANTA-A" }""", "PLANTA-A"));
        Assert.Contains("balancoMassa", ex.Message);
    }

    private static TagBalancoMassaIa Linha(Action<TagBalancoMassaIa>? ajustar = null)
    {
        var linha = new TagBalancoMassaIa
        {
            ClienteId = "PLANTA-A",
            TagName = "NIVEL",
            Fluxos = "ENTRA=1;SAI=-1",
            Coeficiente = 0.04,
            ToleranciaDeficit = 1
        };
        ajustar?.Invoke(linha);
        return linha;
    }
}
