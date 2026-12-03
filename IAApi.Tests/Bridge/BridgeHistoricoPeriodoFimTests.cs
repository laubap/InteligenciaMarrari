using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.Json;
using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Extensions.Configuration;

namespace IAApi.Tests.Bridge;

/// <summary>
/// BACKLOG 41.B: chave <c>Bridge:HistoricoPeriodoIncluiFim</c> no
/// <see cref="BridgeHistoricoService"/>. O Bridge falso responde como o real
/// (confirmado com GETs em 02/12/2026): <c>/historico?inicio&amp;fim</c>
/// devolve [inicio, fim). Desligada (padrão), a consulta é a de antes e o
/// minuto do fim não vem; ligada, pede fim + 1 min e devolve [inicio, fim].
/// Tudo offline: transporte falso em memória, nenhuma requisição sai do
/// processo.
/// </summary>
public sealed class BridgeHistoricoPeriodoFimTests
{
    private const string Cliente = "C1";
    private static readonly DateTime Inicio = new(2026, 12, 2, 10, 0, 0);
    private static readonly DateTime Fim = new(2026, 12, 2, 10, 30, 0);

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    [InlineData("")]
    [InlineData("sim")]
    public void ChaveDesligadaOuInvalida_PedeOProprioFim_ESemOMinutoDoFim_ComoHoje(string? valor)
    {
        var handler = BridgeFimExclusivo(Minutos(Inicio, 60));

        var pontos = Bridge(handler, valor).BuscarHistoricoPorPeriodo(Cliente, "TAG", Inicio, Fim);

        Assert.Equal(Fim, FimDaConsulta(Assert.Single(handler.Requests).Uri));
        Assert.Equal(Fim.AddMinutes(-1), pontos[^1].DataHora);
        Assert.Equal(30, pontos.Count);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("True")]
    public void ChaveLigada_PedeFimMais1Min_EDevolveAteOMinutoDoFim(string valor)
    {
        var handler = BridgeFimExclusivo(Minutos(Inicio, 60));

        var pontos = Bridge(handler, valor).BuscarHistoricoPorPeriodo(Cliente, "TAG", Inicio, Fim);

        Assert.Equal(Fim.AddMinutes(1), FimDaConsulta(Assert.Single(handler.Requests).Uri));
        Assert.Equal(Fim, pontos[^1].DataHora);
        Assert.Equal(31, pontos.Count);
        Assert.Equal(Inicio, pontos[0].DataHora);
    }

    [Fact]
    public void ChaveLigada_BridgeQueDevolveAlemDoFim_NenhumPontoDepoisDoFim()
    {
        // Pior caso: o Bridge ignora o período e devolve tudo, com segundos.
        var leituras = Minutos(Inicio, 60).Concat(Minutos(Inicio.AddSeconds(30), 60)).ToList();
        var handler = new FakeBridgeHandler(_ => Responder(leituras));

        var pontos = Bridge(handler, "true").BuscarHistoricoPorPeriodo(Cliente, "TAG", Inicio, Fim);

        Assert.All(pontos, p => Assert.InRange(p.DataHora, Inicio, Fim));
        Assert.Equal(Fim, pontos.Max(p => p.DataHora));
        Assert.DoesNotContain(pontos, p => p.DataHora == Fim.AddSeconds(30));
    }

    [Fact]
    public void ChaveLigada_ConsultaPorHoras_NaoMuda()
    {
        var handler = BridgeFimExclusivo(Minutos(Inicio, 60));

        Bridge(handler, "true").BuscarHistorico(Cliente, "TAG", "Analógica");

        Assert.Equal("?tagName=TAG&horas=24", Assert.Single(handler.Requests).Uri.Query);
    }

    [Fact]
    public void FimPedidoAoBridge_SoMudaComAChave_ESemEstourarNoMaximo()
    {
        Assert.Equal(Fim, BridgeHistoricoService.FimPedidoAoBridge(Fim, incluiFim: false));
        Assert.Equal(Fim.AddMinutes(1), BridgeHistoricoService.FimPedidoAoBridge(Fim, incluiFim: true));
        Assert.Equal(DateTime.MaxValue, BridgeHistoricoService.FimPedidoAoBridge(DateTime.MaxValue, incluiFim: true));
        Assert.True(BridgeHistoricoService.DentroDoPeriodo(Fim, Inicio, Fim));
        Assert.False(BridgeHistoricoService.DentroDoPeriodo(Fim.AddTicks(1), Inicio, Fim));
        Assert.False(BridgeHistoricoService.DentroDoPeriodo(Inicio.AddTicks(-1), Inicio, Fim));
    }

    [Fact]
    public void Chave_LidaDaSecaoBridge_PadraoDesligada()
    {
        Assert.Equal("Bridge:HistoricoPeriodoIncluiFim", BridgeHistoricoService.ChaveHistoricoPeriodoIncluiFim);
        Assert.False(BridgeHistoricoService.LerHistoricoPeriodoIncluiFim(Config(null)));
        Assert.True(BridgeHistoricoService.LerHistoricoPeriodoIncluiFim(Config("true")));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("true", true)]
    public void Relacao_ComOBridgeDeFimExclusivo_SoEAvaliadaComAChave(string? valor, bool avaliada)
    {
        // A relação exige a entrada no minuto da leitura (12:30). Com o Bridge de
        // fim exclusivo, a série da entrada para em 12:29 e a relação nunca é
        // avaliada; com a chave, a série chega a 12:30.
        var agora = new DateTime(2026, 12, 2, 12, 30, 0);
        var leituras = Minutos(agora.AddMinutes(-30), 31);
        var handler = BridgeFimExclusivo(leituras);
        var regra = new RegraRelacaoTags("R", EntradasRelacaoMapa.Parse("POT=1"), 0, 1, null, 3, 1, null);
        var regras = new RegrasTagEntrada(null, null, null, null) { Relacoes = [regra] };

        var completas = new SeriesRegrasService(Bridge(handler, valor)).Completar(regras, Cliente, "PREV", agora)!;
        var resultado = new RelacaoTagsDetector(new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [Cliente] })
            .Detectar(new DetectorInput
            {
                ClienteId = Cliente,
                TagName = "PREV",
                ValorAtual = 30,
                DataHoraAtual = agora,
                Historico = Minutos(agora.AddMinutes(-30), 30)
                    .Select(p => new HistoricoDetectorPoint { DataHora = p.DataHora, Valor = p.Valor })
                    .ToList(),
                Regras = completas
            });

        Assert.Equal(avaliada, resultado.Aplicavel);
        if (!avaliada)
        {
            Assert.Contains("Sem leitura de POT em 2026-12-02 12:30", resultado.Explicacao);
            Assert.Equal(DetectorDiagnosticReasonCodes.NoContiguousHistory, resultado.NonApplicabilityReasonCode);
        }
    }

    // ---- Apoio -------------------------------------------------------------

    /// <summary>Uma leitura por minuto a partir de <paramref name="inicio"/>, valor = minuto.</summary>
    private static List<LeituraBruta> Minutos(DateTime inicio, int quantidade) =>
        Enumerable.Range(0, quantidade)
            .Select(i => new LeituraBruta { DataHora = inicio.AddMinutes(i), Valor = i })
            .ToList();

    /// <summary>Bridge HTTP falso com o fim exclusivo do Bridge real.</summary>
    private static FakeBridgeHandler BridgeFimExclusivo(List<LeituraBruta> leituras) =>
        new(request =>
        {
            var consulta = Consulta(request.RequestUri!);
            if (!consulta.TryGetValue("inicio", out var inicio))
                return Responder(leituras);
            var de = Data(inicio);
            var ate = Data(consulta["fim"]);
            return Responder(leituras.Where(x => x.DataHora >= de && x.DataHora < ate).ToList());
        });

    private static HttpResponseMessage Responder(List<LeituraBruta> leituras) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(leituras.Select(x => new
            {
                dataHora = x.DataHora.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture),
                tagName = "TAG",
                valor = x.Valor
            })))
        };

    private static DateTime FimDaConsulta(Uri uri) => Data(Consulta(uri)["fim"]);

    private static Dictionary<string, string> Consulta(Uri uri) =>
        uri.Query.TrimStart('?').Split('&')
            .Select(par => par.Split('=', 2))
            .ToDictionary(par => Uri.UnescapeDataString(par[0]), par => Uri.UnescapeDataString(par[1]));

    private static DateTime Data(string texto) =>
        DateTime.Parse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private static IConfiguration Config(string? incluiFim) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Bridge:BaseUrl"] = "http://bridge.test",
                [BridgeHistoricoService.ChaveHistoricoPeriodoIncluiFim] = incluiFim
            })
            .Build();

    private static BridgeHistoricoService Bridge(FakeBridgeHandler handler, string? incluiFim)
    {
        var bridge = new BridgeHistoricoService(Config(incluiFim));
        var campo = typeof(BridgeHistoricoService).GetField("_httpClient", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((HttpClient)campo.GetValue(bridge)!).Dispose();
        campo.SetValue(bridge, new HttpClient(handler)); // Só o transporte do teste; a construção de produção fica igual.
        return bridge;
    }
}
