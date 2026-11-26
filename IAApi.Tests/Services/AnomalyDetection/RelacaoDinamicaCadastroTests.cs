using IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 46 (T46.1): expoente na entrada (<see cref="EntradasRelacaoMapa"/>),
/// validação de τ, do sentido e do multiplicador da descontinuidade
/// (<see cref="RegrasTagValidacao"/>) e os campos novos da seção
/// <c>relacoesTags</c> do arquivo de cadastro. Só objetos em memória; nomes
/// fictícios.
/// </summary>
public class RelacaoDinamicaCadastroTests
{
    // ------------------------------------------------------------------
    // Expoente na entrada
    // ------------------------------------------------------------------

    [Fact]
    public void Expoente_LidoESeparadoDaTag_FormatoCanonicoSemExpoente1()
    {
        var mapa = EntradasRelacaoMapa.Parse(" CORRENTE ^ 2 = 0.0088 ; VAZAO^0.5=3 ; PRESSAO^1=-1 ; X=2 ");

        Assert.Equal(new[] { "CORRENTE", "VAZAO", "PRESSAO", "X" }, mapa.Entradas.Select(e => e.Tag));
        Assert.Equal(new[] { 2.0, 0.5, 1.0, 1.0 }, mapa.Entradas.Select(e => e.Expoente));
        Assert.Equal(new[] { 0.0088, 3.0, -1.0, 2.0 }, mapa.Entradas.Select(e => e.Coeficiente));
        Assert.Equal("CORRENTE^2=0.0088;VAZAO^0.5=3;PRESSAO=-1;X=2", mapa.Formatar());
        Assert.Equal(mapa.Formatar(), EntradasRelacaoMapa.Parse(mapa.Formatar()).Formatar());
        Assert.True(mapa.Contem("corrente"));
        Assert.False(mapa.Contem("CORRENTE^2"));
    }

    [Fact]
    public void Expoente_SemCircunflexo_TudoComoAntes()
    {
        var mapa = EntradasRelacaoMapa.Parse("POT.1=4.209214;PRESSAO=0.98");

        Assert.All(mapa.Entradas, e => Assert.Equal(1.0, e.Expoente));
        Assert.Equal("POT.1=4.209214;PRESSAO=0.98", mapa.Formatar());
        Assert.Equal(new EntradaRelacao("POT.1", 4.209214), mapa.Entradas[0]);
    }

    [Fact]
    public void Expoente_MesmaTagComExpoentesDiferentes_Polinomio_Aceito()
    {
        var mapa = EntradasRelacaoMapa.Parse("I=1.5;I^2=0.01");

        Assert.Equal(new[] { ("I", 1.0), ("I", 2.0) }, mapa.Entradas.Select(e => (e.Tag, e.Expoente)));
    }

    [Theory]
    [InlineData("^2=1", "Tag vazia antes de '^' em '^2'.")]
    [InlineData("I^=1", "Expoente '' inválido em 'I^' (número com ponto decimal, de 0.5 a 3).")]
    [InlineData("I^2,5=1", "Expoente '2,5' inválido em 'I^2,5' (número com ponto decimal, de 0.5 a 3).")]
    [InlineData("I^2^3=1", "Expoente '2^3' inválido em 'I^2^3' (número com ponto decimal, de 0.5 a 3).")]
    [InlineData("I^NaN=1", "Expoente 'NaN' inválido em 'I^NaN' (número com ponto decimal, de 0.5 a 3).")]
    [InlineData("I^0.25=1", "Expoente 0.25 fora do intervalo de 0.5 a 3 em 'I^0.25'.")]
    [InlineData("I^4=1", "Expoente 4 fora do intervalo de 0.5 a 3 em 'I^4'.")]
    [InlineData("I^-1=1", "Expoente -1 fora do intervalo de 0.5 a 3 em 'I^-1'.")]
    [InlineData("I=1;i^1=2", "Entrada i repetida em 'I=1;i^1=2' (a mesma tag com o mesmo expoente).")]
    [InlineData("I^2=1;I^2.0=2", "Entrada I^2 repetida em 'I^2=1;I^2.0=2' (a mesma tag com o mesmo expoente).")]
    [InlineData("I^2=1;i^2=2", "Tag i^2 repetida em 'I^2=1;i^2=2'.")]
    [InlineData("I^2=0", "Coeficiente zero em 'I^2=0' (a entrada não contribui; retire-a da lista).")]
    public void Expoente_Invalido_RecusaComAMensagem(string texto, string esperado)
    {
        Assert.False(EntradasRelacaoMapa.TryParse(texto, out var mapa, out var erro));
        Assert.Null(mapa);
        Assert.Equal(esperado, erro);
    }

    [Fact]
    public void Expoente_Aplicar_ExpoenteUmDevolveOProprioValor_NaoInteiroComNegativoDaNaN()
    {
        Assert.Equal(-7.25, new EntradaRelacao("A", 1).Aplicar(-7.25));
        Assert.Equal(16.0, new EntradaRelacao("A", 1, 2).Aplicar(4));
        Assert.Equal(-8.0, new EntradaRelacao("A", 1, 3).Aplicar(-2));
        Assert.Equal(3.0, new EntradaRelacao("A", 1, 0.5).Aplicar(9));
        Assert.True(double.IsNaN(new EntradaRelacao("A", 1, 0.5).Aplicar(-1)));
        Assert.Equal("A^0.5", new EntradaRelacao("A", 1, 0.5).Termo());
        Assert.Equal("A", new EntradaRelacao("A", 1).Termo());
    }

    [Fact]
    public void Expoente_Renomear_PreservaOExpoente()
    {
        var mapa = EntradasRelacaoMapa.Parse("I^2=0.5").Renomear(t => "PK2." + t);

        Assert.Equal("PK2.I^2=0.5", mapa.Formatar());
    }

    // ------------------------------------------------------------------
    // Validação da linha
    // ------------------------------------------------------------------

    [Fact]
    public void Validar_SemOsCamposNovos_SemErro_ComOsTresValidos_SemErro()
    {
        Assert.Empty(RegrasTagValidacao.Validar(Linha()));
        Assert.Empty(RegrasTagValidacao.Validar(Linha(l =>
        {
            l.Entradas = "CORRENTE^2=0.0088";
            l.TauMinutos = 44.8;
            l.SentidoDescontinuidade = SentidoDescontinuidadeRelacao.Queda;
            l.MultiplicadorDescontinuidade = 8;
        })));
        Assert.Empty(RegrasTagValidacao.Validar(Linha(l => l.TauMinutos = 1)));
        Assert.Empty(RegrasTagValidacao.Validar(Linha(l => l.TauMinutos = 2000)));
        Assert.Empty(RegrasTagValidacao.Validar(Linha(l =>
        {
            l.TauMinutos = 30;
            l.SentidoDescontinuidade = SentidoDescontinuidadeRelacao.Ambos;
        })));
    }

    [Theory]
    [InlineData("tau-zero", "TauMinutos deve estar entre 1 e 2000 (ou vazio: relação estática).")]
    [InlineData("tau-acima", "TauMinutos deve estar entre 1 e 2000 (ou vazio: relação estática).")]
    [InlineData("tau-nan", "TauMinutos deve estar entre 1 e 2000 (ou vazio: relação estática).")]
    [InlineData("sentido-invalido", "SentidoDescontinuidade deve ser 'queda', 'subida' ou 'ambos' (ou vazio: regra desligada).")]
    [InlineData("sentido-maiusculo", "SentidoDescontinuidade deve ser 'queda', 'subida' ou 'ambos' (ou vazio: regra desligada).")]
    [InlineData("sentido-sem-tau", "SentidoDescontinuidade exige TauMinutos (a descontinuidade só vale na relação dinâmica).")]
    [InlineData("multiplicador-zero", "MultiplicadorDescontinuidade deve ser finito e > 0 (ou vazio: padrão da chave).")]
    [InlineData("multiplicador-infinito", "MultiplicadorDescontinuidade deve ser finito e > 0 (ou vazio: padrão da chave).")]
    [InlineData("multiplicador-sem-sentido", "MultiplicadorDescontinuidade exige SentidoDescontinuidade.")]
    [InlineData("expoente-fora", "Entradas: Expoente 5 fora do intervalo de 0.5 a 3 em 'POT^5'.")]
    public void Validar_CamposNovosInvalidos_ComAMensagem(string caso, string esperado)
    {
        var linha = Linha(l =>
        {
            switch (caso)
            {
                case "tau-zero": l.TauMinutos = 0; break;
                case "tau-acima": l.TauMinutos = 2000.5; break;
                case "tau-nan": l.TauMinutos = double.NaN; break;
                case "sentido-invalido": l.TauMinutos = 10; l.SentidoDescontinuidade = "descida"; break;
                case "sentido-maiusculo": l.TauMinutos = 10; l.SentidoDescontinuidade = "Queda"; break;
                case "sentido-sem-tau": l.SentidoDescontinuidade = SentidoDescontinuidadeRelacao.Queda; break;
                case "multiplicador-zero":
                    l.TauMinutos = 10; l.SentidoDescontinuidade = "queda"; l.MultiplicadorDescontinuidade = 0; break;
                case "multiplicador-infinito":
                    l.TauMinutos = 10; l.SentidoDescontinuidade = "queda"; l.MultiplicadorDescontinuidade = double.PositiveInfinity; break;
                case "multiplicador-sem-sentido": l.TauMinutos = 10; l.MultiplicadorDescontinuidade = 8; break;
                case "expoente-fora": l.Entradas = "POT^5=1"; break;
            }
        });

        Assert.Contains(esperado, RegrasTagValidacao.Validar(linha));
    }

    [Theory]
    [InlineData("queda", true)]
    [InlineData("subida", true)]
    [InlineData("ambos", true)]
    [InlineData("Queda", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Sentidos(string? sentido, bool valido) =>
        Assert.Equal(valido, SentidoDescontinuidadeRelacao.EhValido(sentido));

    // ------------------------------------------------------------------
    // Arquivo de cadastro
    // ------------------------------------------------------------------

    [Fact]
    public void Arquivo_CamposNovos_LidosNaFormaCanonica_ESemElesNulos()
    {
        const string json = """
            { "cliente": "PLANTA-A",
              "relacoesTags": [
                { "tag": "TEMP.1", "nome": "Temperatura pela corrente", "entradas": " CORRENTE ^2 = 0.0088 ", "intercepto": 231.6,
                  "sigma1Minuto": 2.12, "toleranciaDesvio": 182, "multiplicador": 6,
                  "tauMinutos": 44.8, "sentidoDescontinuidade": " QUEDA ", "multiplicadorDescontinuidade": 8 },
                { "tag": "TEMP.2", "nome": "Estática", "entradas": "CORRENTE=1", "intercepto": 0,
                  "sigma1Minuto": 1, "toleranciaDesvio": 2, "multiplicador": 6, "sentidoDescontinuidade": "" }
              ] }
            """;

        var plano = RegrasTagArquivo.Ler(json, "PLANTA-A");

        var dinamica = plano.Relacoes[0].Linha;
        Assert.Equal("CORRENTE^2=0.0088", dinamica.Entradas);
        Assert.Equal((44.8, "queda", 8.0), (dinamica.TauMinutos!.Value, dinamica.SentidoDescontinuidade, dinamica.MultiplicadorDescontinuidade!.Value));
        var estatica = plano.Relacoes[1].Linha;
        Assert.Null(estatica.TauMinutos);
        Assert.Null(estatica.SentidoDescontinuidade);
        Assert.Null(estatica.MultiplicadorDescontinuidade);
    }

    [Fact]
    public void Arquivo_SentidoSemTau_Recusado()
    {
        const string json = """
            { "cliente": "PLANTA-A",
              "relacoesTags": [ { "tag": "TEMP.1", "nome": "R", "entradas": "CORRENTE^2=1", "intercepto": 0,
                "sigma1Minuto": 1, "toleranciaDesvio": 2, "multiplicador": 6, "sentidoDescontinuidade": "queda" } ] }
            """;

        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(json, "PLANTA-A"));

        Assert.Contains("relacoesTags[0] (TEMP.1): SentidoDescontinuidade exige TauMinutos", ex.Message);
    }

    private static TagRelacaoIa Linha(Action<TagRelacaoIa>? ajustar = null)
    {
        var linha = new TagRelacaoIa
        {
            ClienteId = "PLANTA-A",
            TagName = "PREVISTA",
            Nome = "Relação de teste",
            Entradas = "POT=4.2;PRESSAO=0.98",
            Intercepto = 3,
            Sigma1Minuto = 2,
            ToleranciaDesvio = 12,
            Multiplicador = 6
        };
        ajustar?.Invoke(linha);
        return linha;
    }
}
