using IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 45 (etapa 45.1): entradas (<see cref="EntradasRelacaoMapa"/>) e
/// condição (<see cref="CondicaoEstadoMapa"/>) da relação entre tags,
/// validação da linha, seção <c>relacoesTags</c> do arquivo de cadastro e
/// cópia para a versão. Só objetos em memória; nomes fictícios.
/// </summary>
public class RelacaoTagsValidacaoTests
{
    // ------------------------------------------------------------------
    // EntradasRelacaoMapa
    // ------------------------------------------------------------------

    [Fact]
    public void Entradas_Parse_LeTagsECoeficientes_NaOrdem_EFormataCanonico()
    {
        var mapa = EntradasRelacaoMapa.Parse(" POT.1 = 4.209214 ; PRESSAO=+0.98 ;X=-1e-3 ");

        Assert.Equal(new[] { "POT.1", "PRESSAO", "X" }, mapa.Entradas.Select(e => e.Tag));
        Assert.Equal(new[] { 4.209214, 0.98, -0.001 }, mapa.Entradas.Select(e => e.Coeficiente));
        Assert.Equal("POT.1=4.209214;PRESSAO=0.98;X=-0.001", mapa.Formatar());
        Assert.Equal(mapa.Formatar(), EntradasRelacaoMapa.Parse(mapa.Formatar()).Formatar());
    }

    [Theory]
    [InlineData(null, "A lista de entradas está vazia.")]
    [InlineData("A=1;;B=2", "Entrada vazia em 'A=1;;B=2'.")]
    [InlineData("A=1;B", "Entrada 'B' sem '=' (use tag=coeficiente, com ponto decimal).")]
    [InlineData("=1", "Tag vazia em '=1'.")]
    [InlineData("A=1,5", "Coeficiente '1,5' inválido em 'A=1,5' (número finito com ponto decimal).")]
    [InlineData("A=Infinity", "Coeficiente 'Infinity' inválido em 'A=Infinity' (número finito com ponto decimal).")]
    [InlineData("A=0", "Coeficiente zero em 'A=0' (a entrada não contribui; retire-a da lista).")]
    [InlineData("A=-0", "Coeficiente zero em 'A=-0' (a entrada não contribui; retire-a da lista).")]
    [InlineData("A=1;a=2", "Tag a repetida em 'A=1;a=2'.")]
    public void Entradas_TextoInvalido_RecusaComAMensagem(string? texto, string esperado)
    {
        Assert.False(EntradasRelacaoMapa.TryParse(texto, out var mapa, out var erro));
        Assert.Null(mapa);
        Assert.Equal(esperado, erro);
        Assert.Throws<FormatException>(() => EntradasRelacaoMapa.Parse(texto));
    }

    [Fact]
    public void Entradas_Renomear_EContemSemDiferenciarCaixa_ETagLonga()
    {
        var mapa = EntradasRelacaoMapa.Parse("A=1;B=-2");

        Assert.Equal("P.A=1;P.B=-2", mapa.Renomear(t => "P." + t).Formatar());
        Assert.Equal("A=1;B=-2", mapa.Formatar());
        Assert.True(mapa.Contem(" b "));
        Assert.False(mapa.Contem("P.B"));
        Assert.False(EntradasRelacaoMapa.TryParse(new string('x', 257) + "=1", out _, out var erro));
        Assert.Contains("mais de 256 caracteres", erro);
    }

    // ------------------------------------------------------------------
    // CondicaoEstadoMapa
    // ------------------------------------------------------------------

    [Fact]
    public void Condicao_Parse_AceitaZero_EFormataCanonico()
    {
        var mapa = CondicaoEstadoMapa.Parse(" EST.1 = 2 ; EST.2=0;EST.3=-0 ");

        Assert.Equal(new[] { "EST.1", "EST.2", "EST.3" }, mapa.Condicoes.Select(c => c.Tag));
        Assert.Equal(new[] { 2.0, 0, 0 }, mapa.Condicoes.Select(c => c.Valor));
        // -0 vira 0 (sem sinal no zero).
        Assert.Equal("EST.1=2;EST.2=0;EST.3=0", mapa.Formatar());
        Assert.Equal("P.EST.1=2;P.EST.2=0;P.EST.3=0", mapa.Renomear(t => "P." + t).Formatar());
        Assert.True(mapa.Contem("est.2"));
    }

    [Theory]
    [InlineData("  ", "A condição de estado está vazia.")]
    [InlineData("E=2;", "Entrada vazia em 'E=2;'.")]
    [InlineData("E", "Entrada 'E' sem '=' (use tag=valor, com ponto decimal).")]
    [InlineData("E=x", "Valor 'x' inválido em 'E=x' (número finito com ponto decimal).")]
    [InlineData("E=NaN", "Valor 'NaN' inválido em 'E=NaN' (número finito com ponto decimal).")]
    [InlineData("E=1;e=2", "Tag e repetida em 'E=1;e=2'.")]
    public void Condicao_TextoInvalido_RecusaComAMensagem(string texto, string esperado)
    {
        Assert.False(CondicaoEstadoMapa.TryParse(texto, out var mapa, out var erro));
        Assert.Null(mapa);
        Assert.Equal(esperado, erro);
        Assert.Throws<FormatException>(() => CondicaoEstadoMapa.Parse(texto));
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
            l.Intercepto = -309.04;
            l.CondicaoEstado = "EST.1=2;EST.2=0";
            l.JanelaMinutos = 1;
            l.PersistenciaMinutos = RegrasTagValidacao.MinutosMaximos;
            l.PeriodoInicio = new DateTime(2026, 11, 12, 15, 0, 0);
            l.PeriodoFim = new DateTime(2026, 11, 13, 15, 0, 0);
            l.Pontos = 383;
            l.R2 = -0.5; // fora da amostra o R² pode ser negativo; só > 1 é impossível
            l.SimulacaoId = "abc";
            l.EquipamentoIaId = 4;
            l.Nome = new string('n', RegrasTagValidacao.TamanhoMaximoNome);
        })));
    }

    [Theory]
    [InlineData("sem-nome", "Nome é obrigatório")]
    [InlineData("nome-longo", "Nome com mais de 100 caracteres")]
    [InlineData("entradas-vazias", "Entradas: A lista de entradas está vazia.")]
    [InlineData("entradas-invalidas", "Entradas: Coeficiente zero")]
    [InlineData("prevista-como-entrada", "Entradas: a tag prevista não pode ser uma das próprias entradas.")]
    [InlineData("condicao-vazia", "CondicaoEstado: A condição de estado está vazia. (deixe vazia")]
    [InlineData("condicao-invalida", "CondicaoEstado: Valor 'x' inválido")]
    [InlineData("prevista-na-condicao", "CondicaoEstado: a tag prevista não pode fazer parte da condição.")]
    [InlineData("entrada-na-condicao", "CondicaoEstado: a tag pot está na condição e nas entradas")]
    [InlineData("intercepto-nan", "Intercepto deve ser finito.")]
    [InlineData("sigma-zero", "Sigma1Minuto deve ser finito e > 0.")]
    [InlineData("tolerancia-negativa", "ToleranciaDesvio deve ser finita e > 0.")]
    [InlineData("tolerancia-infinita", "ToleranciaDesvio deve ser finita e > 0.")]
    [InlineData("multiplicador-zero", "Multiplicador deve ser finito e > 0.")]
    [InlineData("janela-zero", "JanelaMinutos deve estar entre 1 e")]
    [InlineData("persistencia-grande", "PersistenciaMinutos deve estar entre 1 e")]
    [InlineData("periodo-so-inicio", "PeriodoInicio e PeriodoFim vêm juntos")]
    [InlineData("periodo-invertido", "PeriodoFim deve ser depois de PeriodoInicio.")]
    [InlineData("pontos-zero", "Pontos deve ser >= 1")]
    [InlineData("r2-acima-de-1", "R2 deve ser finito e <= 1")]
    [InlineData("r2-nan", "R2 deve ser finito e <= 1")]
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
                case "sem-nome": l.Nome = " "; break;
                case "nome-longo": l.Nome = new string('n', RegrasTagValidacao.TamanhoMaximoNome + 1); break;
                case "entradas-vazias": l.Entradas = ""; break;
                case "entradas-invalidas": l.Entradas = "POT=0"; break;
                case "prevista-como-entrada": l.Entradas = "POT=1;prevista=2"; break;
                case "condicao-vazia": l.CondicaoEstado = " "; break;
                case "condicao-invalida": l.CondicaoEstado = "EST=x"; break;
                case "prevista-na-condicao": l.CondicaoEstado = "EST=2;Prevista=1"; break;
                case "entrada-na-condicao": l.CondicaoEstado = "pot=0"; break;
                case "intercepto-nan": l.Intercepto = double.NaN; break;
                case "sigma-zero": l.Sigma1Minuto = 0; break;
                case "tolerancia-negativa": l.ToleranciaDesvio = -1; break;
                case "tolerancia-infinita": l.ToleranciaDesvio = double.PositiveInfinity; break;
                case "multiplicador-zero": l.Multiplicador = 0; break;
                case "janela-zero": l.JanelaMinutos = 0; break;
                case "persistencia-grande": l.PersistenciaMinutos = RegrasTagValidacao.MinutosMaximos + 1; break;
                case "periodo-so-inicio": l.PeriodoInicio = new DateTime(2026, 11, 12); break;
                case "periodo-invertido":
                    l.PeriodoInicio = new DateTime(2026, 11, 13);
                    l.PeriodoFim = new DateTime(2026, 11, 13);
                    break;
                case "pontos-zero": l.Pontos = 0; break;
                case "r2-acima-de-1": l.R2 = 1.0001; break;
                case "r2-nan": l.R2 = double.NaN; break;
                case "equipamento-zero": l.EquipamentoIaId = 0; break;
                case "sem-cliente": l.ClienteId = ""; break;
                case "sem-tag": l.TagName = " "; break;
                case "observacao-longa": l.Observacao = new string('o', RegrasTagValidacao.TamanhoMaximoObservacao + 1); break;
            }
        });

        Assert.Contains(RegrasTagValidacao.Validar(linha), e => e.Contains(trecho, StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------
    // Arquivo de cadastro: seção relacoesTags
    // ------------------------------------------------------------------

    private const string Arquivo = """
        {
          "cliente": "PLANTA-A",
          // duas linhas da mesma tag prevista, uma por condição de estado
          "relacoesTags": [
            { "tag": "PREVISTA", "nome": "Motor sozinho", "entradas": " POT = 4.2 ; PRESSAO=0.98 ", "intercepto": -309.04,
              "sigma1Minuto": 15.58, "toleranciaDesvio": 61.5, "multiplicador": 6, "condicaoEstado": "EST.1 = 2 ; EST.2=-0",
              "periodoInicio": "2026-11-12T15:00:00", "periodoFim": "2026-11-13T15:00:00", "pontos": 383, "r2": 0.994,
              "janelaMinutos": 10, "persistenciaMinutos": 3, "equipamento": "Motor 1", "observacao": "exemplo" },
            { "tag": "PREVISTA", "nome": "Dois motores", "entradas": "POT=5.9", "intercepto": 1,
              "sigma1Minuto": 1, "toleranciaDesvio": 2, "multiplicador": 6, "ativo": false },
          ],
        }
        """;

    [Fact]
    public void Arquivo_Relacoes_LidasValidadas_NaFormaCanonica()
    {
        var plano = RegrasTagArquivo.Ler(Arquivo, "PLANTA-A");

        Assert.Equal(2, plano.Relacoes.Count);
        var (linha, equipamento) = plano.Relacoes[0];
        Assert.Equal(("PLANTA-A", "PREVISTA", "Motor sozinho"), (linha.ClienteId, linha.TagName, linha.Nome));
        Assert.Equal("POT=4.2;PRESSAO=0.98", linha.Entradas);
        Assert.Equal("EST.1=2;EST.2=0", linha.CondicaoEstado);
        Assert.Equal((-309.04, 15.58, 61.5, 6.0), (linha.Intercepto, linha.Sigma1Minuto, linha.ToleranciaDesvio, linha.Multiplicador));
        Assert.Equal((10, 3, 383, 0.994), (linha.JanelaMinutos!.Value, linha.PersistenciaMinutos!.Value, linha.Pontos!.Value, linha.R2!.Value));
        Assert.Equal(new DateTime(2026, 11, 12, 15, 0, 0), linha.PeriodoInicio);
        Assert.Equal(new DateTime(2026, 11, 13, 15, 0, 0), linha.PeriodoFim);
        Assert.Equal("Motor 1", equipamento);
        Assert.Equal("exemplo", linha.Observacao);
        Assert.True(linha.Ativo);

        var (segunda, semEquipamento) = plano.Relacoes[1];
        Assert.Null(segunda.CondicaoEstado);
        Assert.Null(semEquipamento);
        Assert.False(segunda.Ativo);

        // As relações não entram em Tags (não são gravadas pelo cadastrar-regras; o replay é a 45.2).
        Assert.Empty(plano.Tags);
    }

    [Fact]
    public void Arquivo_SoComRelacoes_EhValido_ESomenteEvidenciaContaARelacao()
    {
        const string json = """
            { "cliente": "PLANTA-A",
              "relacoesTags": [ { "tag": "PREVISTA", "nome": "R", "entradas": "POT=1", "intercepto": 0,
                                  "sigma1Minuto": 1, "toleranciaDesvio": 1, "multiplicador": 6 } ],
              "somenteEvidenciaIndependente": [ { "tag": "PREVISTA" } ] }
            """;

        var plano = RegrasTagArquivo.Ler(json, "PLANTA-A");

        Assert.Single(plano.Relacoes);
        Assert.Equal("PREVISTA", Assert.Single(plano.SomenteEvidenciaIndependente).TagName);
    }

    [Fact]
    public void Arquivo_CamposObrigatorios_TodosOsErrosDeUmaVez()
    {
        const string json = """
            { "cliente": "PLANTA-A", "relacoesTags": [ { "tag": "PREVISTA" } ] }
            """;

        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(json, "PLANTA-A"));

        foreach (var campo in new[] { "'nome'", "'entradas'", "'intercepto'", "'sigma1Minuto'", "'toleranciaDesvio'", "'multiplicador'" })
            Assert.Contains("relacoesTags[0] (PREVISTA): " + campo, ex.Message);
    }

    [Fact]
    public void Arquivo_TagENomeRepetidos_Recusa_SemDiferenciarCaixa()
    {
        const string json = """
            { "cliente": "PLANTA-A",
              "relacoesTags": [
                { "tag": "PREVISTA", "nome": "Motor sozinho", "entradas": "POT=1", "intercepto": 0,
                  "sigma1Minuto": 1, "toleranciaDesvio": 1, "multiplicador": 6 },
                { "tag": "prevista", "nome": " motor SOZINHO ", "entradas": "POT=2", "intercepto": 0,
                  "sigma1Minuto": 1, "toleranciaDesvio": 1, "multiplicador": 6 } ] }
            """;

        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(json, "PLANTA-A"));

        Assert.Contains("relacoesTags[1] (prevista): tag e nome repetidos nesta seção", ex.Message);
    }

    [Theory]
    [InlineData("PREVISTA", "relacoesTags[0] (PREVISTA): a tag está na lista de tags proibidas")]
    [InlineData("PRESSAO", "a entrada PRESSAO está na lista de tags proibidas do cliente PLANTA-A")]
    [InlineData("EST.2", "a tag EST.2 da condição está na lista de tags proibidas do cliente PLANTA-A")]
    public void Arquivo_TagProibida_NaPrevistaNasEntradasOuNaCondicao_Recusa(string proibida, string trecho)
    {
        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(Arquivo, "PLANTA-A", t => t == proibida));

        Assert.Contains(trecho, ex.Message);
    }

    [Fact]
    public void Arquivo_LinhaInvalida_EhRecusadaComOPrefixo_ECampoDesconhecidoRecusado()
    {
        var invalida = Arquivo.Replace("\"entradas\": \"POT=5.9\"", "\"entradas\": \"POT=5.9;PREVISTA=1\"");
        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(invalida, "PLANTA-A"));
        Assert.Contains("relacoesTags[1] (PREVISTA): Entradas: a tag prevista não pode ser uma das próprias entradas.", ex.Message);

        var desconhecido = Arquivo.Replace("\"multiplicador\": 6, \"ativo\"", "\"multiplicadr\": 6, \"ativo\"");
        Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(desconhecido, "PLANTA-A"));
    }

    [Fact]
    public void Arquivo_SemNenhumaRegra_MensagemCitaRelacoes()
    {
        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler("""{ "cliente": "PLANTA-A" }""", "PLANTA-A"));

        Assert.Contains("balancoMassa ou relacoesTags", ex.Message);
    }

    // ------------------------------------------------------------------
    // Versão: cópia completa
    // ------------------------------------------------------------------

    [Fact]
    public void Versao_TodaColunaDaRelacao_ExisteNaVersaoComOMesmoTipo()
    {
        var versao = typeof(TagRelacaoVersaoIa).GetProperties().ToDictionary(p => p.Name);
        foreach (var propriedade in typeof(TagRelacaoIa).GetProperties())
        {
            if (propriedade.Name is nameof(TagRelacaoIa.Id) or nameof(TagRelacaoIa.EquipamentoIa))
                continue;
            Assert.True(versao.TryGetValue(propriedade.Name, out var copia), $"A versão não tem a coluna {propriedade.Name}.");
            Assert.Equal(propriedade.PropertyType, copia!.PropertyType);
        }
    }

    [Fact]
    public void Versao_CopiarDe_EParaRelacao_IdaEVoltaIgualEmTodasAsColunas()
    {
        var relacao = Linha(l =>
        {
            l.Id = 42;
            l.Ativo = false;
            l.CondicaoEstado = "EST=2";
            l.JanelaMinutos = 7;
            l.PersistenciaMinutos = 4;
            l.PeriodoInicio = new DateTime(2026, 11, 12, 15, 0, 0);
            l.PeriodoFim = new DateTime(2026, 11, 13, 15, 0, 0);
            l.Pontos = 383;
            l.R2 = 0.99;
            l.SimulacaoId = "sim-1";
            l.TauMinutos = 44.8;                                        // BACKLOG 46
            l.SentidoDescontinuidade = SentidoDescontinuidadeRelacao.Queda;
            l.MultiplicadorDescontinuidade = 8;
            l.EquipamentoIaId = 3;
            l.Observacao = "obs";
            l.DataCriacao = new DateTime(2026, 11, 25, 1, 2, 3);
            l.DataAtualizacao = new DateTime(2026, 11, 25, 4, 5, 6);
        });
        var quando = new DateTime(2026, 11, 25, 16, 0, 0);

        var versao = TagRelacaoVersaoIa.CopiarDe(relacao, OrigemVersaoRelacao.Calibracao, quando);
        var volta = versao.ParaRelacao();

        Assert.Equal((42, OrigemVersaoRelacao.Calibracao, quando), (versao.RelacaoIaId, versao.Origem, versao.DataVersao));
        foreach (var propriedade in typeof(TagRelacaoIa).GetProperties().Where(p => p.Name != nameof(TagRelacaoIa.EquipamentoIa)))
            Assert.Equal(propriedade.GetValue(relacao), propriedade.GetValue(volta));
    }

    [Theory]
    [InlineData(OrigemVersaoRelacao.Calibracao, true)]
    [InlineData(OrigemVersaoRelacao.Restauracao, true)]
    [InlineData(OrigemVersaoRelacao.Ativacao, true)]
    [InlineData(OrigemVersaoRelacao.Desativacao, true)]
    [InlineData("gravacao", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Versao_Origens(string? origem, bool valida)
    {
        Assert.Equal(valida, OrigemVersaoRelacao.EhValida(origem));
        if (!valida)
            Assert.Throws<ArgumentException>(() => TagRelacaoVersaoIa.CopiarDe(Linha(), origem!, DateTime.Now));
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
