using IAApi.IntelligenceLab.Observability;
using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 46 (T46.2): relação dinâmica no <see cref="RelacaoTagsDetector"/>
/// (previsto com τ, aquecimento sem memória, descontinuidade com sentido), a
/// leitura das colunas da T46 no <see cref="PredictionContextLoader"/> (e o
/// banco sem a T46) e o trecho do aquecimento no <see cref="SeriesRegrasService"/>.
/// Séries sintéticas; SQLite em memória; nomes fictícios.
///
/// Cenário: entrada U = 10 até o minuto 149 e 14 depois; equilíbrio
/// Eq = 5 + 0,5 × U²; a prevista segue exatamente P(i) = P(i−1) + [Eq(i) − P(i−1)] / 20,
/// começando no equilíbrio, mais um desvio por minuto. Relação: U^2=0.5,
/// intercepto 5, τ 20 (aquecimento de 100 min), tolerância 2, janela 10,
/// persistência 3, descontinuidade por queda com limite 3.
/// </summary>
public class RelacaoDinamicaDetectorTests
{
    private const string Cliente = "C1";
    private const string Prevista = "PREV";
    private const int N = 300;
    private const double Tau = 20;
    private static readonly DateTime Inicio = new(2026, 10, 1, 0, 0, 0);

    // ------------------------------------------------------------------
    // Detector
    // ------------------------------------------------------------------

    [Fact]
    public void SemDesvio_AplicavelSemAlarme_PrevistoIgualAoReal_ComAsMetricasDaDinamica()
    {
        var resultado = Detector().Detectar(Entrada(Desvios()));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(resultado.Metricas["valorLido"], resultado.Metricas["previsto"], 9);
        Assert.Equal(0, resultado.Metricas["desvioMedio"], 9);
        Assert.Equal(Tau, resultado.Metricas["tauMinutos"]);
        Assert.Equal(100, resultado.Metricas["minutosAquecimento"]);
        Assert.Equal(3, resultado.Metricas["limiteDescontinuidade"]);
        Assert.Equal(0, resultado.Metricas["passoAtual"], 9);
        Assert.Contains("previsto por U^2 com resposta lenta (τ 20 min) nos últimos 10 min", resultado.Explicacao);
    }

    [Fact]
    public void Transitorio_RelacaoEstaticaComOsMesmosDados_Alarmaria_ADinamicaNao()
    {
        // t no meio do transitório (minuto 160, 10 min depois do degrau de U).
        var dinamica = Detector().Detectar(Entrada(Desvios(160), n: 160));
        var estatica = Detector().Detectar(Entrada(Desvios(160), n: 160, regra: Regra() with { TauMinutos = null, SentidoDescontinuidade = null, LimiteDescontinuidade = null }));

        Assert.False(dinamica.EhAnomalia);
        Assert.True(estatica.EhAnomalia);
    }

    [Fact]
    public void DesvioPersistenteAcima_Confirma_MensagemComTau()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(ultimos: (12, 5))));

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(5, resultado.Metricas["desvioMedio"], 9);
        Assert.Equal(
            "Relação \"Dinâmica\" fora do normal: PREV ficou em média 5 acima do previsto por U^2 com resposta lenta (τ 20 min) " +
            "nos últimos 10 min, em 3 avaliação(ões) seguida(s) (tolerância ±2, janela de 10 min, 3 avaliação(ões) seguida(s)). " +
            "Possível erro de medição de uma das tags ou mudança no processo.",
            resultado.Explicacao);
    }

    [Fact]
    public void QuedaAlemDoLimite_NaoAplicavelPeloBloqueio_ComAMensagem()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(ultimos: (5, -50))));   // queda no minuto 295

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable, resultado.NonApplicabilityReasonCode);
        Assert.Equal(
            $"Descontinuidade em PREV às {Inicio.AddMinutes(295):HH:mm}: variação de -50 em 1 min além do limite de 3 que a " +
            $"relação permite (sentido: queda). Previsto recomeçado no valor real; relação não aplicável até {Inicio.AddMinutes(306):HH:mm}.",
            resultado.Explicacao);
    }

    [Fact]
    public void QuedaDepoisDoBloqueio_PrevistoRecomecadoNoReal_SemAlarme_SemARegraAlarmaria()
    {
        // Reinício do estado no minuto 280 (−50) e, depois, a prevista volta a seguir o modelo a partir do novo valor
        // (como o reinício térmico do simulador). t = 299, 19 min depois.
        var reinicio = (Minuto: 280, Salto: -50.0);

        var comRegra = Detector().Detectar(Entrada(Desvios(), reinicio: reinicio));
        var semRegra = Detector().Detectar(Entrada(Desvios(), reinicio: reinicio,
            regra: Regra() with { SentidoDescontinuidade = null, LimiteDescontinuidade = null }));

        Assert.True(comRegra.Aplicavel);
        Assert.False(comRegra.EhAnomalia);
        Assert.Equal(0, comRegra.Metricas["desvioMedio"], 9);
        Assert.True(semRegra.EhAnomalia);
    }

    [Theory]
    [InlineData("queda", true)]     // subida não dispara a queda: a falha que sobe rápido continua visível
    [InlineData("ambos", false)]
    [InlineData("subida", false)]
    public void SubidaRapida_ConformeOSentido(string sentido, bool confirma)
    {
        var resultado = Detector().Detectar(Entrada(Desvios(ultimos: (12, 50)), regra: Regra() with { SentidoDescontinuidade = sentido }));

        Assert.Equal(confirma, resultado.EhAnomalia);
        Assert.Equal(confirma, resultado.Aplicavel);
    }

    [Fact]
    public void SemMemoria_HistoricoAntigoDiferente_MesmoResultado()
    {
        // Desvio enorme nos minutos 0..100, antes do aquecimento (t − 113 = 186): não muda nada.
        var antigo = Desvios();
        for (var i = 0; i <= 100; i++)
            antigo[i] = 30;

        var a = Detector().Detectar(Entrada(Desvios()));
        var b = Detector().Detectar(Entrada(antigo));

        Assert.Equal(a.Metricas, b.Metricas);
        Assert.Equal(a.Explicacao, b.Explicacao);
    }

    [Fact]
    public void Aquecimento_LimitadoPeloMaximo_EMenorComHistoricoCurto()
    {
        var limitado = new RelacaoTagsDetector(new RelacaoTagsOptions
        {
            Habilitado = true, ClientesHabilitados = [Cliente], AquecimentoMaximoMinutos = 30
        }).Detectar(Entrada(Desvios()));
        var curto = Detector().Detectar(Entrada(Desvios(60), n: 60));

        Assert.Equal(30, limitado.Metricas["minutosAquecimento"]);
        Assert.True(curto.Aplicavel);
        Assert.Equal(60 - 1 - 10 - 3, curto.Metricas["minutosAquecimento"]);
    }

    [Fact]
    public void HistoricoMenorQueAJanela_NaoAplicavel_InicioDoHistorico()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(10), n: 10));

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.InsufficientHistory, resultado.NonApplicabilityReasonCode);
        Assert.Contains("início do histórico", resultado.Explicacao);
    }

    [Fact]
    public void Opcoes_AquecimentoEDescontinuidade_PadroesEValidacao()
    {
        var padrao = new RelacaoTagsOptions();
        Assert.Equal((5.0, 1440, 8.0, 10), (padrao.AquecimentoTaus, padrao.AquecimentoMaximoMinutos,
            padrao.MultiplicadorDescontinuidadePadrao, padrao.BloqueioDescontinuidadeMinutos));
        Assert.Equal(224, padrao.MinutosAquecimento(44.78643859881629));
        Assert.Equal(5, padrao.MinutosAquecimento(1));
        Assert.Equal(1440, padrao.MinutosAquecimento(2000));
        Assert.Empty(padrao.ValidarParametros());
        Assert.Equal(4, new RelacaoTagsOptions
        {
            AquecimentoTaus = 0, AquecimentoMaximoMinutos = 0, MultiplicadorDescontinuidadePadrao = 0, BloqueioDescontinuidadeMinutos = 0
        }.ValidarParametros().Count());
    }

    // ------------------------------------------------------------------
    // Carregador e séries
    // ------------------------------------------------------------------

    [Fact]
    public void Carregador_ComAT46_LeTauSentidoELimite_EstaticaSemNada()
    {
        using var connection = M.AbrirConexao();
        using var db = M.CriarContexto(connection);
        db.Database.Migrate();
        db.TagsRelacoesIa.AddRange(
            Linha("A estatica"),
            Linha("B queda padrao", l => { l.TauMinutos = 20; l.SentidoDescontinuidade = "queda"; }),
            Linha("C ambos 5", l => { l.TauMinutos = 30; l.SentidoDescontinuidade = "ambos"; l.MultiplicadorDescontinuidade = 5; }),
            Linha("D so tau", l => l.TauMinutos = 40));
        db.SaveChanges();

        var relacoes = Loader(db).CarregarRegras(Cliente, Prevista)!.Relacoes;

        Assert.Equal(new[] { "A estatica", "B queda padrao", "C ambos 5", "D so tau" }, relacoes.Select(r => r.Nome));
        Assert.Equal((null, null, null), (relacoes[0].TauMinutos, relacoes[0].SentidoDescontinuidade, relacoes[0].LimiteDescontinuidade));
        Assert.Equal((20.0, "queda", 16.0), (relacoes[1].TauMinutos!.Value, relacoes[1].SentidoDescontinuidade, relacoes[1].LimiteDescontinuidade!.Value));
        Assert.Equal((30.0, "ambos", 10.0), (relacoes[2].TauMinutos!.Value, relacoes[2].SentidoDescontinuidade, relacoes[2].LimiteDescontinuidade!.Value));
        Assert.Equal((40.0, null, null), (relacoes[3].TauMinutos!.Value, relacoes[3].SentidoDescontinuidade, relacoes[3].LimiteDescontinuidade));
    }

    [Theory]
    [InlineData("UPDATE \"TagsRelacoesIa\" SET \"SentidoDescontinuidade\" = 'queda'")]                           // sentido sem τ
    [InlineData("UPDATE \"TagsRelacoesIa\" SET \"TauMinutos\" = 20, \"SentidoDescontinuidade\" = 'descida'")]   // sentido inválido
    [InlineData("UPDATE \"TagsRelacoesIa\" SET \"TauMinutos\" = 0.5")]                                          // τ fora
    [InlineData("UPDATE \"TagsRelacoesIa\" SET \"TauMinutos\" = 20, \"MultiplicadorDescontinuidade\" = 8")]     // multiplicador sem sentido
    public void Carregador_LinhaDinamicaInvalidaNoBanco_SoElaFicaDeFora(string sql)
    {
        using var connection = M.AbrirConexao();
        using var db = M.CriarContexto(connection);
        db.Database.Migrate();
        db.TagsRelacoesIa.Add(Linha("Invalida"));
        db.SaveChanges();
        M.EscalarBruto(connection, sql);

        Assert.Null(Loader(db).CarregarRegras(Cliente, Prevista));
    }

    [Fact]
    public void Carregador_BancoComAT45SemAT46_RelacaoLidaComoEstatica()
    {
        using var connection = M.AbrirConexao();
        using var db = M.CriarContexto(connection);
        db.GetService<IMigrator>().Migrate("20261126145232_T45_5_RotulosEstados");
        M.EscalarBruto(connection,
            "INSERT INTO \"TagsRelacoesIa\" (\"ClienteId\", \"TagName\", \"Nome\", \"Ativo\", \"Entradas\", \"Intercepto\", " +
            "\"Sigma1Minuto\", \"ToleranciaDesvio\", \"Multiplicador\", \"DataCriacao\") " +
            "VALUES ('C1', 'PREV', 'Sem T46', 1, 'U=1', 0, 1, 2, 6, '2026-11-26 00:00:00')");

        var relacoes = Loader(db).CarregarRegras(Cliente, Prevista)!.Relacoes;

        var unica = Assert.Single(relacoes);
        Assert.Equal(("Sem T46", "U=1"), (unica.Nome, unica.Entradas.Formatar()));
        Assert.Null(unica.TauMinutos);
        Assert.Null(unica.SentidoDescontinuidade);
    }

    [Fact]
    public void Series_RelacaoDinamica_BuscaOAquecimentoEUmMinutoAntes()
    {
        var historico = new HistoricoFalso();
        var agora = new DateTime(2026, 10, 1, 12, 30, 0);
        var regras = new RegrasTagEntrada(null, null, null, null)
        {
            Relacoes = [Regra() with { Series = null }, Regra() with { Series = null, Nome = "Estática", TauMinutos = null }]
        };

        new SeriesRegrasService(historico).Completar(regras, Cliente, Prevista, agora);

        // max(10 + 3 + 100 + 1, 10 + 3) = 114 min antes.
        Assert.Equal(new[] { ("U", agora.AddMinutes(-114), agora) }, historico.Consultas);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static RelacaoTagsDetector Detector() =>
        new(new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

    private static RegraRelacaoTags Regra() =>
        new("Dinâmica", EntradasRelacaoMapa.Parse("U^2=0.5"), 5, 2, null, 10, 3, null)
        {
            TauMinutos = Tau,
            SentidoDescontinuidade = "queda",
            LimiteDescontinuidade = 3
        };

    private static double U(int i) => i < 150 ? 10 : 14;

    private static double[] Desvios(int n = N, (int Minutos, double Valor) ultimos = default)
    {
        var d = new double[n];
        for (var i = Math.Max(0, n - ultimos.Minutos); i < n; i++)
            d[i] = ultimos.Valor;
        return d;
    }

    private static DetectorInput Entrada(
        double[] desvios, int n = N, RegraRelacaoTags? regra = null, (int Minuto, double Salto)? reinicio = null)
    {
        var p = new double[n];
        p[0] = 5 + 0.5 * U(0) * U(0);
        for (var i = 1; i < n; i++)
        {
            p[i] = p[i - 1] + (5 + 0.5 * U(i) * U(i) - p[i - 1]) / Tau;
            if (reinicio is { } r && i == r.Minuto)
                p[i] += r.Salto;   // o estado muda de uma vez; daqui em diante segue o modelo a partir dele
        }
        var real = p.Select((v, i) => v + desvios[i]).ToArray();

        var series = new Dictionary<string, IReadOnlyList<HistoricoDetectorPoint>>(StringComparer.OrdinalIgnoreCase)
        {
            ["U"] = Enumerable.Range(0, n).Select(i => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i), Valor = U(i) }).ToList()
        };
        return new DetectorInput
        {
            ClienteId = Cliente,
            TagName = Prevista,
            TipoTag = "",
            ValorAtual = real[^1],
            DataHoraAtual = Inicio.AddMinutes(n - 1),
            Historico = Enumerable.Range(0, n - 1)
                .Select(i => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i), Valor = real[i] })
                .ToArray(),
            Regras = new RegrasTagEntrada(null, null, null, null) { Relacoes = [(regra ?? Regra()) with { Series = series }] }
        };
    }

    private static TagRelacaoIa Linha(string nome, Action<TagRelacaoIa>? ajustar = null)
    {
        var linha = new TagRelacaoIa
        {
            ClienteId = Cliente, TagName = Prevista, Nome = nome, Entradas = "U^2=0.5", Intercepto = 5,
            Sigma1Minuto = 2, ToleranciaDesvio = 2, Multiplicador = 6
        };
        ajustar?.Invoke(linha);
        return linha;
    }

    private static PredictionContextLoader Loader(AppDbContext db) =>
        new(db, new ProcessoAnaliseService(db), new RegrasTagChaves(
            relacaoTags: new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [Cliente] }));

    private sealed class HistoricoFalso : IHistoricoService
    {
        public List<(string Tag, DateTime Inicio, DateTime Fim)> Consultas { get; } = [];

        public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) =>
            throw new InvalidOperationException("As regras só consultam por período.");

        public List<LeituraBruta> BuscarHistoricoPorPeriodo(string clienteId, string tagName, DateTime inicio, DateTime fim)
        {
            Consultas.Add((tagName, inicio, fim));
            return [new LeituraBruta { DataHora = fim, Valor = 1 }];
        }
    }
}
