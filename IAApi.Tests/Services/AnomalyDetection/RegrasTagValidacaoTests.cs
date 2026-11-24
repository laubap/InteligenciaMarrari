using System.Text.RegularExpressions;
using IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 43, G0 parte 1: validação das linhas, lista de estados anômalos e
/// arquivo JSON de cadastro. Só objetos em memória; nomes fictícios.
/// </summary>
public class RegrasTagValidacaoTests
{
    // ------------------------------------------------------------------
    // EstadosAnomalosMapa
    // ------------------------------------------------------------------

    [Fact]
    public void Estados_Parse_LeValoresERotulos_NaOrdem_EFormataCanonico()
    {
        var mapa = EstadosAnomalosMapa.Parse(" 7 = Parado por defeito ; 2.5=Alarme;-1=Sem sinal ");

        Assert.Equal(new[] { 7, 2.5, -1 }, mapa.Estados.Select(e => e.Valor));
        Assert.Equal(new[] { "Parado por defeito", "Alarme", "Sem sinal" }, mapa.Estados.Select(e => e.Rotulo));
        Assert.Equal("7=Parado por defeito;2.5=Alarme;-1=Sem sinal", mapa.Formatar());
        Assert.Equal(3.5, mapa.MenorDistanciaEntreValores);
        Assert.Equal(mapa.Formatar(), EstadosAnomalosMapa.Parse(mapa.Formatar()).Formatar());
    }

    [Theory]
    [InlineData(null, "vazia")]
    [InlineData("  ", "vazia")]
    [InlineData("1=A;", "Entrada vazia")]
    [InlineData("1", "sem '='")]
    [InlineData("x=A", "inválido")]
    [InlineData("1,5=A", "inválido")]
    [InlineData("NaN=A", "inválido")]
    [InlineData("1=", "Rótulo vazio")]
    [InlineData("1=A;1.0=B", "repetido")]
    public void Estados_Parse_Recusa(string? texto, string trecho)
    {
        Assert.False(EstadosAnomalosMapa.TryParse(texto, out var mapa, out var erro));
        Assert.Null(mapa);
        Assert.Contains(trecho, erro);
        Assert.Throws<FormatException>(() => EstadosAnomalosMapa.Parse(texto));
    }

    [Fact]
    public void Estados_Parse_RecusaRotuloLongo()
    {
        var texto = "1=" + new string('a', EstadosAnomalosMapa.TamanhoMaximoRotulo + 1);
        Assert.False(EstadosAnomalosMapa.TryParse(texto, out _, out var erro));
        Assert.Contains("caracteres", erro);
    }

    [Fact]
    public void Estados_Encontrar_ComTolerancia_ENaoFinito()
    {
        var mapa = EstadosAnomalosMapa.Parse("4=Falha;5=Manutencao");

        Assert.Equal("Falha", mapa.Encontrar(4.0004, 0.001)?.Rotulo);
        Assert.Equal("Manutencao", mapa.Encontrar(5, 0)?.Rotulo);
        Assert.Null(mapa.Encontrar(4.01, 0.001));
        Assert.Null(mapa.Encontrar(2, 0.001));
        Assert.Null(mapa.Encontrar(double.NaN, 0.001));
    }

    // ------------------------------------------------------------------
    // Validação das linhas
    // ------------------------------------------------------------------

    [Fact]
    public void Validar_LinhasValidas_SemErros()
    {
        Assert.Empty(RegrasTagValidacao.Validar(new TagContadorVidaIa
            { ClienteId = "C", TagName = "T", AvancoEsperadoPorMinuto = 0.5, ValorMaximo = 9, ToleranciaPercentual = 25, JanelaMinutos = 5 }));
        Assert.Empty(RegrasTagValidacao.Validar(new TagEstadoEquipamentoIa
            { ClienteId = "C", TagName = "T", EquipamentoIaId = 1, EstadosAnomalos = "1=A;2=B", ToleranciaEstado = 0.4 }));
        Assert.Empty(RegrasTagValidacao.Validar(new TagFaixaValidaIa
            { ClienteId = "C", TagName = "T", Minimo = -10, Maximo = 10, Tolerancia = 9.9, RetencaoMinutos = 0 }));
        Assert.Empty(RegrasTagValidacao.Validar(new TagValorCongeladoIa
            { ClienteId = "C", TagName = "T", MinimoMinutos = 15, ToleranciaIgualdade = 0 }));
        Assert.Empty(RegrasTagValidacao.Validar(new TagValorCongeladoIa { ClienteId = "C", TagName = "T", Ativo = false }));
    }

    [Theory]
    [InlineData(0, null, null, null, "AvancoEsperadoPorMinuto")]
    [InlineData(double.NaN, null, null, null, "AvancoEsperadoPorMinuto")]
    [InlineData(10, 10.0, null, null, "maior que AvancoEsperadoPorMinuto")]
    [InlineData(10, -1.0, null, null, "ValorMaximo deve ser finito")]
    [InlineData(10, null, 0.0, null, "ToleranciaPercentual")]
    [InlineData(10, null, 100.0, null, "ToleranciaPercentual")]
    [InlineData(10, null, null, 0, "JanelaMinutos")]
    [InlineData(10, null, null, 1441, "JanelaMinutos")]
    public void Validar_ContadorVida_Recusa(double avanco, double? maximo, double? tolerancia, int? janela, string trecho)
    {
        var erros = RegrasTagValidacao.Validar(new TagContadorVidaIa
        {
            ClienteId = "C", TagName = "T", AvancoEsperadoPorMinuto = avanco,
            ValorMaximo = maximo, ToleranciaPercentual = tolerancia, JanelaMinutos = janela
        });
        Assert.Contains(erros, e => e.Contains(trecho));
    }

    [Theory]
    [InlineData(0, "1=A", 0.001, true, "EquipamentoIaId")]
    [InlineData(1, "", 0.001, true, "EstadosAnomalos")]
    [InlineData(1, "1=A;2=B", 0.5, true, "metade da distância")]
    [InlineData(1, "1=A", -0.1, true, "ToleranciaEstado")]
    public void Validar_EstadoEquipamento_Recusa(int equipamentoId, string estados, double tolerancia, bool exigir, string trecho)
    {
        var erros = RegrasTagValidacao.Validar(new TagEstadoEquipamentoIa
        {
            ClienteId = "C", TagName = "T", EquipamentoIaId = equipamentoId,
            EstadosAnomalos = estados, ToleranciaEstado = tolerancia
        }, exigir);
        Assert.Contains(erros, e => e.Contains(trecho));
    }

    [Fact]
    public void Validar_EstadoEquipamento_SemExigirEquipamento_AceitaIdZero()
    {
        Assert.Empty(RegrasTagValidacao.Validar(
            new TagEstadoEquipamentoIa { ClienteId = "C", TagName = "T", EstadosAnomalos = "1=A" },
            exigirEquipamento: false));
    }

    [Theory]
    [InlineData(5, 5, 0, null, "Maximo deve ser maior")]
    [InlineData(5, 1, 0, null, "Maximo deve ser maior")]
    [InlineData(double.NaN, 1, 0, null, "finitos")]
    [InlineData(0, 10, 5, null, "metade da faixa")]
    [InlineData(0, 10, -1, null, "Tolerancia deve ser finita")]
    [InlineData(0, 10, 0, -1, "RetencaoMinutos")]
    [InlineData(0, 10, 0, 1441, "RetencaoMinutos")]
    public void Validar_FaixaValida_Recusa(double minimo, double maximo, double tolerancia, int? retencao, string trecho)
    {
        var erros = RegrasTagValidacao.Validar(new TagFaixaValidaIa
        {
            ClienteId = "C", TagName = "T", Minimo = minimo, Maximo = maximo,
            Tolerancia = tolerancia, RetencaoMinutos = retencao
        });
        Assert.Contains(erros, e => e.Contains(trecho));
    }

    [Fact]
    public void Validar_ValorCongelado_RecusaParametrosForaDaFaixaELinhaAtivaVazia()
    {
        var erros = RegrasTagValidacao.Validar(new TagValorCongeladoIa
        {
            ClienteId = "C", TagName = "T", MinimoPontos = 2, MinimoMinutos = 0, ToleranciaIgualdade = -1,
            MinutosRepouso = double.PositiveInfinity, JanelaAnteriorPontos = 1, TaxaMaximaPassosIguaisAntes = 1.5
        });
        Assert.Equal(6, erros.Count);

        Assert.Contains(RegrasTagValidacao.Validar(new TagValorCongeladoIa { ClienteId = "C", TagName = "T" }),
            e => e.Contains("sem nenhum parâmetro"));
    }

    [Fact]
    public void Validar_Comuns_ClienteTagEObservacao()
    {
        var erros = RegrasTagValidacao.Validar(new TagFaixaValidaIa
        {
            ClienteId = " ", TagName = new string('t', RegrasTagValidacao.TamanhoMaximoTag + 1), Minimo = 0, Maximo = 1,
            Observacao = new string('o', RegrasTagValidacao.TamanhoMaximoObservacao + 1)
        });
        Assert.Contains(erros, e => e.Contains("ClienteId"));
        Assert.Contains(erros, e => e.Contains("TagName"));
        Assert.Contains(erros, e => e.Contains("Observacao"));
    }

    // ------------------------------------------------------------------
    // Arquivo JSON
    // ------------------------------------------------------------------

    private const string ArquivoCompleto = """
        // comentário aceito
        {
          "cliente": "Cliente A",
          "contadorVida": [
            { "tag": "CLP.VIDA", "avancoEsperadoPorMinuto": 120, "valorMaximo": 32767, "observacao": "manual do CLP" }
          ],
          "estadoEquipamento": [
            { "tag": "M1.ESTADO", "equipamento": "Motor 1", "estadosAnomalos": "3 = Defeito ; 9=Bloqueado" },
            { "tag": "V1.ESTADO", "equipamento": "Valvula 1", "estadosAnomalos": "1=Travada", "toleranciaEstado": 0.1, "ativo": false }
          ],
          "faixaValida": [
            { "tag": "NIVEL", "minimo": 0, "maximo": 500, "minimoIndicaFalha": true, "observacao": "a confirmar" },
            { "tag": "VAZAO", "minimo": -20, "maximo": 80, "maximoIndicaFalha": false, "tolerancia": 0.5, "retencaoMinutos": 2 },
          ],
          "valorCongelado": [
            { "tag": "NIVEL", "minimoMinutos": 20 },
            { "tag": "VAZAO", "ativo": false }
          ]
        }
        """;

    [Fact]
    public void Arquivo_Completo_PlanoComTodasAsLinhasEPadroes()
    {
        var plano = RegrasTagArquivo.Ler(ArquivoCompleto, "cliente a");

        Assert.Equal("cliente a", plano.ClienteId);
        var contador = Assert.Single(plano.ContadoresVida);
        Assert.Equal(("cliente a", "CLP.VIDA", 120.0, 32767.0, "manual do CLP"),
            (contador.ClienteId, contador.TagName, contador.AvancoEsperadoPorMinuto, contador.ValorMaximo!.Value, contador.Observacao!));
        Assert.True(contador.Ativo);
        Assert.Null(contador.ToleranciaPercentual);

        Assert.Equal(2, plano.EstadosEquipamento.Count);
        var motor = plano.EstadosEquipamento[0];
        Assert.Equal("Motor 1", motor.Equipamento);
        Assert.Equal("3=Defeito;9=Bloqueado", motor.Linha.EstadosAnomalos);
        Assert.Equal(0.001, motor.Linha.ToleranciaEstado);
        Assert.Equal(0, motor.Linha.EquipamentoIaId);
        Assert.False(plano.EstadosEquipamento[1].Linha.Ativo);

        var nivel = plano.FaixasValidas.Single(f => f.TagName == "NIVEL");
        Assert.True(nivel.MinimoIndicaFalha);
        Assert.True(nivel.MaximoIndicaFalha);
        Assert.Equal("a confirmar", nivel.Observacao);
        var vazao = plano.FaixasValidas.Single(f => f.TagName == "VAZAO");
        Assert.False(vazao.MinimoIndicaFalha);
        Assert.False(vazao.MaximoIndicaFalha);
        Assert.Equal((0.5, 2), (vazao.Tolerancia, vazao.RetencaoMinutos!.Value));

        Assert.Equal(20, plano.ValoresCongelados.Single(v => v.TagName == "NIVEL").MinimoMinutos);
        Assert.False(plano.ValoresCongelados.Single(v => v.TagName == "VAZAO").Ativo);
        Assert.Equal(7, plano.Tags.Count());
    }

    [Theory]
    [InlineData("""{ "cliente": "X", "faixaValida": [ { "tag": "T", "minimo": 0, "maximo": 1, "maxmo": 2 } ] }""", "JSON inválido")]
    [InlineData("""{ "cliente": "X", "faixaValida": [ { "tag": "T", "minimo": "0", "maximo": 1 } ] }""", "JSON inválido")]
    [InlineData("""{ "cliente": "X", "outraSecao": [] }""", "JSON inválido")]
    [InlineData("{", "JSON inválido")]
    [InlineData("null", "JSON vazio")]
    [InlineData("""{ "faixaValida": [ { "tag": "T", "minimo": 0, "maximo": 1 } ] }""", "'cliente' é obrigatório")]
    [InlineData("""{ "cliente": "Y", "faixaValida": [ { "tag": "T", "minimo": 0, "maximo": 1 } ] }""", "não de 'X'")]
    [InlineData("""{ "cliente": "X" }""", "nenhuma regra")]
    [InlineData("""{ "cliente": "X", "faixaValida": [ null ] }""", "entrada vazia")]
    [InlineData("""{ "cliente": "X", "faixaValida": [ { "minimo": 0, "maximo": 1 } ] }""", "'tag' é obrigatória")]
    [InlineData("""{ "cliente": "X", "faixaValida": [ { "tag": "T", "minimo": 0, "maximo": 1 }, { "tag": " t ", "minimo": 0, "maximo": 2 } ] }""", "tag repetida")]
    [InlineData("""{ "cliente": "X", "faixaValida": [ { "tag": "T", "minimo": 0 } ] }""", "'minimo' e 'maximo' são obrigatórios")]
    [InlineData("""{ "cliente": "X", "faixaValida": [ { "tag": "T", "minimo": 3, "maximo": 1 } ] }""", "faixaValida[0] (T): Maximo deve ser maior")]
    [InlineData("""{ "cliente": "X", "contadorVida": [ { "tag": "T" } ] }""", "'avancoEsperadoPorMinuto' é obrigatório")]
    [InlineData("""{ "cliente": "X", "estadoEquipamento": [ { "tag": "T", "estadosAnomalos": "1=A" } ] }""", "'equipamento' é obrigatório")]
    [InlineData("""{ "cliente": "X", "estadoEquipamento": [ { "tag": "T", "equipamento": "E" } ] }""", "'estadosAnomalos' é obrigatório")]
    [InlineData("""{ "cliente": "X", "estadoEquipamento": [ { "tag": "T", "equipamento": "E", "estadosAnomalos": "1=A;1=B" } ] }""", "repetido")]
    [InlineData("""{ "cliente": "X", "valorCongelado": [ { "tag": "T" } ] }""", "sem nenhum parâmetro")]
    public void Arquivo_Recusa(string json, string trecho)
    {
        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(json, "X"));
        Assert.Contains(trecho, ex.Message);
    }

    [Fact]
    public void Arquivo_MostraTodosOsErrosDeUmaVez()
    {
        const string json = """
            { "cliente": "X",
              "contadorVida": [ { "tag": "A", "avancoEsperadoPorMinuto": -1 } ],
              "faixaValida": [ { "tag": "B", "minimo": 2, "maximo": 1 } ] }
            """;
        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(json, "X"));
        Assert.Contains("contadorVida[0] (A)", ex.Message);
        Assert.Contains("faixaValida[0] (B)", ex.Message);
    }

    [Fact]
    public void Arquivo_TagProibidaDoCliente_Recusada()
    {
        const string json = """{ "cliente": "X", "faixaValida": [ { "tag": "GAB.1", "minimo": 0, "maximo": 1 } ] }""";

        var ex = Assert.Throws<FormatException>(() =>
            RegrasTagArquivo.Ler(json, "X", tag => tag == "GAB.1"));
        Assert.Contains("lista de tags proibidas do cliente X", ex.Message);

        // Sem a lista, a mesma tag passa: nada é proibido por nome no código.
        Assert.Single(RegrasTagArquivo.Ler(json, "X").FaixasValidas);
    }

    [Fact]
    public void Arquivo_Inexistente_FileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() =>
            RegrasTagArquivo.LerArquivo(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"), "X"));
    }

    // ------------------------------------------------------------------
    // Requisito da tarefa 43: nenhum nome de tag no código da IA
    // ------------------------------------------------------------------

    [Fact]
    public void CodigoDaIaEDoCadastro_SemNomeDeTagFixo()
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "IAApi.csproj")))
            raiz = raiz.Parent;
        Assert.NotNull(raiz);

        // Mesma busca do aceite da tarefa 43 ("TAGnn" entre aspas) nas pastas da
        // IA, mais os arquivos novos do cadastro na ferramenta.
        var arquivos = new[] { "Services", "src", "Controllers", "Models", "Configuration", "Data" }
            .Select(p => Path.Combine(raiz!.FullName, p))
            .Where(Directory.Exists)
            .SelectMany(p => Directory.EnumerateFiles(p, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                        !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Concat(new[] { "CadastroRegrasTag.cs", "CadastroBanco.cs" }
                .Select(f => Path.Combine(raiz!.FullName, "tools", "Cp300OfflineReplay", f)))
            .ToList();
        Assert.True(arquivos.Count > 50);

        var literal = new Regex("\"TAG[0-9]+", RegexOptions.IgnoreCase);
        var achados = arquivos
            .SelectMany(f => File.ReadLines(f).Select((linha, i) => (f, i, linha)))
            .Where(x => literal.IsMatch(x.linha))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}")
            .ToList();
        Assert.Empty(achados);
    }
}
