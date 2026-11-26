using System.Globalization;
using System.Text.Json;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Xunit.Abstractions;
using S = RelacaoTagsCalibracaoService;

namespace IAApi.Tests.RelacaoTags;

/// <summary>
/// BACKLOG 46 (T46.4): relação dinâmica na API. A prévia (<c>simular</c>)
/// aceita τ fixo, sentido e multiplicador da descontinuidade e entradas com
/// expoente (<c>tag^p</c>); o aplicar grava as colunas novas e as versões as
/// guardam. Offline: SQLite em memória e histórico falso; nomes fictícios.
/// </summary>
public sealed class RelacaoDinamicaApiTests
{
    private static readonly DateTime Inicio = new(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified);
    private const int Minutos = 1440;
    private static readonly DateTime Fim = Inicio.AddMinutes(Minutos);
    private static readonly DateTime Agora = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Unspecified);
    private const string Cliente = RelacaoTagsAmbiente.Cliente;
    private const string Prevista = "PREV";
    private const string Entrada = "ENT";
    private const double Tau = 30;
    private const int MinutoDaQueda = 700;

    // ------------------------------------------------------------------
    // Estática sem mudança
    // ------------------------------------------------------------------

    [Fact]
    public async Task Estatica_SemOsCamposNovos_JsonIgualAoDa45_3()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb);

        var r = amb.Servico.Simular(Pedido([Entrada]), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.Null(r.Descontinuidades);
        var json = JsonSerializer.SerializeToElement(r, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.False(json.TryGetProperty("descontinuidades", out _));
        Assert.Equal(
            ["tagPrevista", "nome", "intercepto", "coeficientes", "entradas", "condicaoEstado", "sigma1Minuto", "sigmaJanela",
             "toleranciaDesvio", "multiplicador", "janelaMinutos", "persistenciaMinutos", "r2", "pontos", "janelasAvaliaveis",
             "periodoInicio", "periodoFim"],
            json.GetProperty("candidato").EnumerateObject().Select(p => p.Name));
        Assert.Equal(["tag", "coeficiente"],
            json.GetProperty("candidato").GetProperty("coeficientes")[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal(["dataHora", "real", "previsto", "residuo", "desvio", "naCondicao"],
            json.GetProperty("serie")[5].EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Estatica_ComExpoente_CoeficienteDoQuadrado_TextoTagElevado()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        var (x, y) = Preencher(amb);

        var r = amb.Servico.Simular(Pedido([Entrada + "^2"]), Agora);

        Assert.Empty(r.Bloqueios);
        var c = r.Candidato!;
        Assert.Null(c.TauMinutos);
        var coef = Assert.Single(c.Coeficientes);
        Assert.Equal(2, coef.Expoente);
        Assert.Equal($"{Entrada}^2={coef.Coeficiente.ToString("R", CultureInfo.InvariantCulture)}", c.Entradas);
        // Mínimos quadrados de y sobre x² (referência independente, fórmula fechada de 1 variável).
        var (a0, b0) = RetaPorMinimosQuadrados(x.Select(v => v * v).ToArray(), y);
        Assert.True(Relativa(c.Intercepto, a0) <= 1e-9, $"{c.Intercepto:R} contra {a0:R}");
        Assert.True(Relativa(coef.Coeficiente, b0) <= 1e-9, $"{coef.Coeficiente:R} contra {b0:R}");
        // Sem τ, a série continua sem passo.
        Assert.All(r.Serie, p => Assert.Null(p.Passo));
    }

    // ------------------------------------------------------------------
    // Com τ
    // ------------------------------------------------------------------

    [Fact]
    public async Task ComTau_CoeficientesDaMalhaAberta_IguaisAoAjusteDaConferencia()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        var (x, y) = Preencher(amb);

        var r = amb.Servico.Simular(Pedido([Entrada + "^2"], tau: Tau), Agora);

        Assert.Empty(r.Bloqueios);
        var c = r.Candidato!;
        var (a, b, n) = AjusteDaConferencia(x, y, Tau);
        Assert.True(Relativa(c.Intercepto, a) <= 1e-9, $"{c.Intercepto:R} contra {a:R}");
        Assert.True(Relativa(c.Coeficientes[0].Coeficiente, b) <= 1e-9, $"{c.Coeficientes[0].Coeficiente:R} contra {b:R}");
        Assert.Equal(n, c.Pontos);
        // O modelo que gerou os dados (a 200, b 0,01) é recuperado.
        Assert.InRange(c.Intercepto, 195, 205);
        Assert.InRange(c.Coeficientes[0].Coeficiente, 0.0098, 0.0102);
        Assert.Equal(Tau, c.TauMinutos);
        Assert.Null(c.SentidoDescontinuidade);
        Assert.Null(c.LimiteDescontinuidade);

        // σ do passo de 1 min com os coeficientes ajustados.
        var passos = Enumerable.Range(1, Minutos - 1)
            .Select(m => (y[m] - y[m - 1]) - (c.Intercepto + c.Coeficientes[0].Coeficiente * x[m] * x[m] - y[m - 1]) / Tau)
            .ToList();
        Assert.True(Relativa(c.Sigma1Minuto, CalibracaoRelacaoTags.SigmaRobusto(passos).Sigma) <= 1e-12);

        // Série: o previsto começa no real; depois, com passo e resíduo.
        Assert.Equal(r.Serie[0].Real, r.Serie[0].Previsto);
        Assert.Null(r.Serie[0].Residuo);
        Assert.Null(r.Serie[0].Passo);
        Assert.NotNull(r.Serie[1].Passo);
        Assert.NotNull(r.Serie[1].Residuo);
        Assert.Empty(r.Descontinuidades!);
        Assert.Equal(0, amb.Contexto.TagsRelacoesIa.Count());
    }

    [Theory]
    [InlineData("queda", new[] { MinutoDaQueda })]
    [InlineData("subida", new[] { MinutoDaQueda + 1 })]
    [InlineData("ambos", new[] { MinutoDaQueda, MinutoDaQueda + 1 })]
    public async Task Descontinuidade_SoNoSentidoPedido_PrevistoRecomecaNoReal(string sentido, int[] esperados)
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb, queda: true);

        var r = amb.Servico.Simular(Pedido([Entrada + "^2"], tau: Tau, sentido: " " + sentido.ToUpperInvariant() + " "), Agora);

        Assert.Empty(r.Bloqueios);
        var c = r.Candidato!;
        Assert.Equal(sentido, c.SentidoDescontinuidade);
        Assert.Null(c.MultiplicadorDescontinuidade);
        Assert.True(Relativa(c.LimiteDescontinuidade!.Value, 8 * c.Sigma1Minuto) <= 1e-12);
        Assert.Equal(esperados.Select(m => Inicio.AddMinutes(m)), r.Descontinuidades!.Select(d => d.DataHora));
        foreach (var m in esperados)
        {
            var ponto = r.Serie.Single(p => p.DataHora == Inicio.AddMinutes(m));
            Assert.True(ponto.Descontinuidade);
            Assert.Equal(ponto.Real, ponto.Previsto);
            Assert.Null(ponto.Residuo);
        }

        Assert.Equal(esperados.Length, r.Serie.Count(p => p.Descontinuidade == true));
    }

    [Fact]
    public async Task Multiplicador_DoPedido_MudaOLimite()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb, queda: true);

        var r = amb.Servico.Simular(Pedido([Entrada + "^2"], tau: Tau, sentido: "queda", multiplicador: 3), Agora);

        var c = r.Candidato!;
        Assert.Equal(3, c.MultiplicadorDescontinuidade);
        Assert.True(Relativa(c.LimiteDescontinuidade!.Value, 3 * c.Sigma1Minuto) <= 1e-12);
    }

    [Fact]
    public async Task MesmaTagComDoisExpoentes_Aceita()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb);

        var r = amb.Servico.Simular(Pedido([Entrada, Entrada + "^2"], tau: Tau), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.Equal([null, 2.0], r.Candidato!.Coeficientes.Select(k => k.Expoente));
        Assert.StartsWith(Entrada + "=", r.Candidato.Entradas);
        Assert.Contains(";" + Entrada + "^2=", r.Candidato.Entradas);
        Assert.Equal([Prevista, Entrada], amb.Historico.Buscas);
    }

    // ------------------------------------------------------------------
    // Bloqueios (antes de qualquer busca)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(0.5, null, null, null)]
    [InlineData(2500.0, null, null, null)]
    [InlineData(null, "queda", null, null)]
    [InlineData(30.0, "lado", null, null)]
    [InlineData(30.0, null, 6.0, null)]
    [InlineData(30.0, "queda", -1.0, null)]
    [InlineData(30.0, null, null, "^5")]
    [InlineData(30.0, null, null, "^x")]
    public async Task PedidoInvalido_CadastroInvalido_SemBuscarNoBridge(
        double? tau, string? sentido, double? multiplicador, string? expoente)
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb);

        var r = amb.Servico.Simular(Pedido([Entrada + (expoente ?? "")], tau, sentido, multiplicador), Agora);

        Assert.Contains(r.Bloqueios, b => b.Codigo == S.BloqueioCadastroInvalido);
        Assert.Null(r.Candidato);
        Assert.Equal(0, amb.Historico.Chamadas);
    }

    [Fact]
    public async Task MesmaTagComOMesmoExpoente_TagRepetida()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();

        var r = amb.Servico.Simular(Pedido([Entrada + "^2", Entrada + " ^ 2.0"], tau: Tau), Agora);

        var b = Assert.Single(r.Bloqueios);
        Assert.Equal(S.BloqueioTagRepetida, b.Codigo);
        Assert.Equal(0, amb.Historico.Chamadas);
    }

    [Fact]
    public async Task EntradaSemExpoenteRepetida_MensagemDeAntes()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();

        var r = amb.Servico.Simular(Pedido([Entrada, Entrada]), Agora);

        var b = Assert.Single(r.Bloqueios);
        Assert.Equal(S.BloqueioTagRepetida, b.Codigo);
        Assert.Equal($"A tag {Entrada} aparece mais de uma vez nas entradas.", b.Mensagem);
    }

    // ------------------------------------------------------------------
    // Aplicar e versões
    // ------------------------------------------------------------------

    [Fact]
    public async Task Aplicar_GravaAsColunasNovas_VersaoGuardaEVoltarRestaura()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb, queda: true);

        // 1. Relação nova dinâmica.
        var previa = amb.Servico.Simular(Pedido([Entrada + "^2"], tau: Tau, sentido: "queda", multiplicador: 6), Agora);
        Assert.Equal(GravacaoRelacaoStatus.Gravado, amb.Gravacao.Aplicar(Cliente, Guid.Parse(previa.SimulacaoId!), Agora).Status);
        amb.Contexto.ChangeTracker.Clear();
        var linha = amb.Contexto.TagsRelacoesIa.Single();
        Assert.Equal(Tau, linha.TauMinutos);
        Assert.Equal("queda", linha.SentidoDescontinuidade);
        Assert.Equal(6, linha.MultiplicadorDescontinuidade);
        Assert.Equal(previa.Candidato!.Entradas, linha.Entradas);
        Assert.Equal(previa.Candidato.Sigma1Minuto, linha.Sigma1Minuto);
        Assert.Empty(RegrasTagValidacao.Validar(linha));

        // 2. Recalibrada como estática: a versão guarda as colunas da dinâmica.
        var estatica = amb.Servico.Simular(Pedido([Entrada], relacaoId: linha.Id), Agora);
        Assert.Equal(GravacaoRelacaoStatus.Gravado, amb.Gravacao.Aplicar(Cliente, Guid.Parse(estatica.SimulacaoId!), Agora).Status);
        amb.Contexto.ChangeTracker.Clear();
        linha = amb.Contexto.TagsRelacoesIa.Single();
        Assert.Null(linha.TauMinutos);
        Assert.Null(linha.SentidoDescontinuidade);
        Assert.Null(linha.MultiplicadorDescontinuidade);
        var versao = amb.Contexto.TagsRelacoesVersoesIa.Single();
        Assert.Equal(Tau, versao.TauMinutos);
        Assert.Equal("queda", versao.SentidoDescontinuidade);
        Assert.Equal(6, versao.MultiplicadorDescontinuidade);

        // 3. Voltar: a dinâmica volta inteira.
        var voltou = amb.Gravacao.RestaurarAnterior(Cliente, linha.Id, S.CalcularCarimbo(linha), Agora);
        Assert.Equal(GravacaoRelacaoStatus.Gravado, voltou.Status);
        amb.Contexto.ChangeTracker.Clear();
        linha = amb.Contexto.TagsRelacoesIa.Single();
        Assert.Equal(Tau, linha.TauMinutos);
        Assert.Equal("queda", linha.SentidoDescontinuidade);
        Assert.Equal(6, linha.MultiplicadorDescontinuidade);
        Assert.Equal(previa.Candidato.Entradas, linha.Entradas);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static SimularRelacaoRequest Pedido(
        List<string> entradas,
        double? tau = null,
        string? sentido = null,
        double? multiplicador = null,
        int? relacaoId = null) =>
        new()
        {
            ClienteId = Cliente,
            RelacaoId = relacaoId,
            Nome = "relação de teste",
            TagPrevista = Prevista,
            Entradas = entradas,
            Inicio = Inicio,
            Fim = Fim,
            TauMinutos = tau,
            SentidoDescontinuidade = sentido,
            MultiplicadorDescontinuidade = multiplicador
        };

    /// <summary>
    /// Entrada em degraus com ruído e prevista de 1ª ordem (a 200, b 0,01 por
    /// entrada², τ 30) com ruído de medida. Com <paramref name="queda"/>, um
    /// minuto isolado 80 abaixo (passo de queda e, no minuto seguinte, de subida).
    /// Devolve os valores como o histórico falso os serve (float).
    /// </summary>
    private static (double[] X, double[] Y) Preencher(RelacaoTagsAmbiente amb, bool queda = false)
    {
        var rnd = new Random(46);
        double[] niveis = [100, 180, 60, 150, 120, 200, 80, 170];
        var x = new double[Minutos];
        var y = new double[Minutos];
        var verdadeiro = 0.0;
        for (var m = 0; m < Minutos; m++)
        {
            x[m] = (float)(niveis[m / 90 % niveis.Length] + (rnd.NextDouble() - 0.5) * 4);
            var equilibrio = 200 + 0.01 * x[m] * x[m];
            verdadeiro = m == 0 ? equilibrio : verdadeiro + (equilibrio - verdadeiro) / Tau;
            y[m] = (float)(verdadeiro + (rnd.NextDouble() - 0.5) * 2 - (queda && m == MinutoDaQueda ? 80 : 0));
        }

        amb.Historico.Definir(Entrada, Inicio, x.Select(v => (double?)v).ToList());
        amb.Historico.Definir(Prevista, Inicio, y.Select(v => (double?)v).ToList());
        return (x, y);
    }

    /// <summary>
    /// O ajuste do <c>aprender.py</c> da conferência (46), com 1 entrada ao
    /// quadrado: malha aberta, previsto começando no real, a e b pela regra de
    /// Cramer sobre (c0, c1). Todos os minutos válidos.
    /// </summary>
    private static (double A, double B, int N) AjusteDaConferencia(double[] x, double[] y, double tau)
    {
        var al = 1 / tau;
        double saa = 0, sab = 0, sbb = 0, sza = 0, szb = 0;
        double off = y[0], ca = 0, cb = 0;
        var n = 0;
        for (var m = 1; m < x.Length; m++)
        {
            off *= 1 - al;
            ca = ca * (1 - al) + al;
            cb = cb * (1 - al) + al * x[m] * x[m];
            var z = y[m] - off;
            saa += ca * ca;
            sab += ca * cb;
            sbb += cb * cb;
            sza += z * ca;
            szb += z * cb;
            n++;
        }

        var det = saa * sbb - sab * sab;
        return ((sza * sbb - szb * sab) / det, (szb * saa - sza * sab) / det, n);
    }

    private static (double A, double B) RetaPorMinimosQuadrados(double[] x, double[] y)
    {
        var mx = x.Average();
        var my = y.Average();
        var sxy = x.Zip(y, (a, b) => (a - mx) * (b - my)).Sum();
        var sxx = x.Sum(a => (a - mx) * (a - mx));
        var b1 = sxy / sxx;
        return (my - b1 * mx, b1);
    }

    private static double Relativa(double calculado, double referencia) =>
        Math.Abs(calculado - referencia) / Math.Abs(referencia);
}

/// <summary>Teste que precisa dos dados da conferência da 46 (pasta <c>dados/</c>, fora do git); sem eles, ignorado.</summary>
public sealed class DadosConferenciaDinamicaFactAttribute : FactAttribute
{
    public DadosConferenciaDinamicaFactAttribute()
    {
        var raiz = RelacaoTagsCalibracaoCsvTests.Raiz();
        var faltando = raiz is null
            ? "raiz do repositório"
            : new[] { RelacaoDinamicaCsvTests.Csv, RelacaoDinamicaCsvTests.Aprendido }
                .FirstOrDefault(a => !File.Exists(Path.Combine(raiz, a)));
        if (faltando is not null)
            Skip = $"Arquivo de dados ausente: {faltando} (a pasta dados/ não é versionada).";
    }
}

// BACKLOG 46, aceite da E4: com o histórico falso servindo o
// cp300_09a13nov.csv e o τ fixo do aprendido_P2.json (conferência,
// aprender.py, período P2 = [12/11 15:00, 13/11 15:00)), a prévia dá o
// intercepto a e o coeficiente b/100 (o script usa a corrente em A, valor da
// tag / 10, e o cadastro usa a tag^2) com diferença relativa <= 1e-6. As
// tags vêm do próprio JSON. Offline; nada gravado.
public sealed class RelacaoDinamicaCsvTests
{
    internal const string Csv = "dados/cp300_09a13nov.csv";
    internal const string Aprendido = "dados/27_2/temperatura_carga/aprendido_P2.json";

    private static readonly DateTime Agora = new(2026, 11, 25, 12, 0, 0);

    private readonly ITestOutputHelper _saida;

    public RelacaoDinamicaCsvTests(ITestOutputHelper saida) =>
        _saida = saida;

    [DadosConferenciaDinamicaFact]
    public async Task TauFixo_SobreOCsv_ReproduzOAprendidoP2()
    {
        using var aprendido = JsonDocument.Parse(File.ReadAllText(RelacaoTagsCalibracaoCsvTests.Caminho(Aprendido)));
        var modelos = aprendido.RootElement.EnumerateObject().ToList();
        Assert.Equal(4, modelos.Count);
        var tags = modelos.SelectMany(m => new[] { m.Name, m.Value.GetProperty("corrente").GetString()! })
            .ToHashSet(StringComparer.Ordinal);
        var (cliente, leituras) = RelacaoTagsCalibracaoCsvTests.LerCsv(tags);

        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        foreach (var (tag, lista) in leituras)
            amb.Historico.Definir(tag, lista);

        var maior = 0.0;
        foreach (var modelo in modelos)
        {
            var m = modelo.Value;
            var periodo = m.GetProperty("periodos")[0];
            var pedido = new SimularRelacaoRequest
            {
                ClienteId = cliente,
                Nome = modelo.Name,
                TagPrevista = modelo.Name,
                Entradas = [m.GetProperty("corrente").GetString()! + "^2"],
                TauMinutos = m.GetProperty("tau").GetDouble(),
                Inicio = DateTime.Parse(periodo[0].GetString()!, CultureInfo.InvariantCulture),
                Fim = DateTime.Parse(periodo[1].GetString()!, CultureInfo.InvariantCulture)
            };

            var r = amb.Servico.Simular(pedido, Agora);

            Assert.Empty(r.Bloqueios);
            var c = r.Candidato!;
            var pares = new[]
            {
                ("a", c.Intercepto, m.GetProperty("a").GetDouble()),
                ("b/100", c.Coeficientes[0].Coeficiente, m.GetProperty("b").GetDouble() / 100),
                ("tolerancia", c.ToleranciaDesvio, m.GetProperty("tolerancia").GetDouble())
            };
            foreach (var (nome, calculado, referencia) in pares)
            {
                var relativa = Math.Abs(calculado - referencia) / Math.Abs(referencia);
                maior = Math.Max(maior, relativa);
                _saida.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{modelo.Name} {nome}: {calculado:R} contra {referencia:R} (relativa {relativa:E2})"));
                Assert.True(relativa <= 1e-6, $"{modelo.Name} {nome}: {calculado:R} contra {referencia:R} (relativa {relativa:E2}).");
            }
        }

        _saida.WriteLine(string.Create(CultureInfo.InvariantCulture, $"maior diferença relativa: {maior:E2}"));
        Assert.Equal(0, amb.Contexto.TagsRelacoesIa.Count());
    }
}
