using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 41.B: contadores em memória de relação entre tags e balanço de
/// massa avaliados / não avaliáveis (motivo). Só leem o resultado dos
/// detectores. Nomes fictícios; nada de banco nem Bridge.
/// </summary>
public class AvaliacaoRegrasSeriesContadoresTests
{
    private const string Cliente = "C1";
    private static readonly DateTime T = new(2026, 12, 2, 12, 30, 0);

    [Fact]
    public void Relacao_ContaAvaliadasENaoAvaliaveis_ComUltimoMotivoEUltimaAvaliacao()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false };
        var regras = ComRelacoes(2);

        contadores.Registrar(Cliente, "PREV", T, regras, [NaoAplicavel(RelacaoTagsDetector.NomeDetector, "NoContiguousHistory", "Sem leitura de POT")]);
        contadores.Registrar(Cliente, "PREV", T.AddMinutes(1), regras, [Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 1)]);
        contadores.Registrar(Cliente, "PREV", T.AddMinutes(2), regras, [Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 2)]);

        var s = Assert.Single(contadores.Situacoes());
        Assert.Equal(RelacaoTagsDetector.NomeDetector, s.Detector);
        Assert.Equal(2, s.Avaliadas);
        Assert.Equal(1, s.NaoAvaliaveis);
        Assert.Equal(T.AddMinutes(2), s.UltimaLeitura);
        Assert.True(s.UltimaFoiAvaliada);
        Assert.Equal(T.AddMinutes(2), s.UltimaAvaliacao);
        Assert.Equal(T, s.UltimaNaoAvaliavel);
        Assert.Equal("NoContiguousHistory", s.UltimoMotivo);
        Assert.Equal("Sem leitura de POT", s.UltimoDetalhe);
        Assert.Equal(2, s.RelacoesCadastradas);
        Assert.Equal(2, s.RelacoesAplicaveisNaUltima);
    }

    [Fact]
    public void BalancoERelacaoNaMesmaTag_DuasSituacoes()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false };
        var regras = ComRelacoes(1) with { BalancoMassa = Balanco() };

        contadores.Registrar(Cliente, "NIVEL", T, regras,
        [
            Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 1),
            NaoAplicavel(BalancoMassaDetector.NomeDetector, "NoContiguousHistory", "Vazões incompletas")
        ]);

        var situacoes = contadores.Situacoes();
        Assert.Equal(2, situacoes.Count);
        var balanco = Assert.Single(situacoes, s => s.Detector == BalancoMassaDetector.NomeDetector);
        Assert.Equal((0, 1), (balanco.Avaliadas, balanco.NaoAvaliaveis));
        Assert.Null(balanco.RelacoesCadastradas);
        var relacao = Assert.Single(situacoes, s => s.Detector == RelacaoTagsDetector.NomeDetector);
        Assert.Equal((1, 0), (relacao.Avaliadas, relacao.NaoAvaliaveis));
        Assert.Null(relacao.UltimoMotivo);
    }

    [Fact]
    public void TagSemRegraDeSeries_NadaContado()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false };

        contadores.Registrar(Cliente, "X", T, null, [Aplicavel(RelacaoTagsDetector.NomeDetector, 1)]);
        contadores.Registrar(Cliente, "X", T, new RegrasTagEntrada(null, null, null, null), [Aplicavel(RelacaoTagsDetector.NomeDetector, 1)]);

        Assert.Empty(contadores.Situacoes());
    }

    [Fact]
    public void DetectorAusenteDoResultado_NaoAvaliavelComMotivoProprio()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false };

        contadores.Registrar(Cliente, "PREV", T, ComRelacoes(1), null);
        contadores.Registrar(Cliente, "PREV", T.AddMinutes(1), ComRelacoes(1), []);

        var s = Assert.Single(contadores.Situacoes());
        Assert.Equal(2, s.NaoAvaliaveis);
        Assert.Equal(AvaliacaoRegrasSeriesContadores.MotivoDetectorAusente, s.UltimoMotivo);
        Assert.Null(s.UltimaAvaliacao);
    }

    [Fact]
    public void Resumo_UmaLinhaComOsContadores()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false };
        contadores.Registrar(Cliente, "PREV", T, ComRelacoes(1), [NaoAplicavel(RelacaoTagsDetector.NomeDetector, "NoContiguousHistory", "Sem leitura")]);

        var linha = AvaliacaoRegrasSeriesContadores.Resumo(Assert.Single(contadores.Situacoes()));

        Assert.Equal(
            "RELACAO ENTRE TAGS: RESUMO Cliente=C1 Tag=PREV avaliadas=0 nao_avaliaveis=1 ultima_avaliada=- " +
            "ultima_nao_avaliavel=2026-12-02 12:30:00 ultimo_motivo=NoContiguousHistory ultimo_detalhe=\"Sem leitura\"",
            linha);
    }

    [Fact]
    public void Registrar_NaoAlteraOsDetalhesDosDetectores()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false };
        var item = Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 1);
        var antes = System.Text.Json.JsonSerializer.Serialize(item);

        contadores.Registrar(Cliente, "PREV", T, ComRelacoes(1), [item]);

        Assert.Equal(antes, System.Text.Json.JsonSerializer.Serialize(item));
    }

    [Fact]
    public void Status_ItensDoCliente_NoContratoDaTela()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false, Desde = T.AddHours(-2) };
        contadores.Registrar(Cliente, "C1.TAG25", T, ComRelacoes(3), [Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 2)]);
        contadores.Registrar(Cliente, "C1.TAG38", T.AddMinutes(-1), ComRelacoes(1), [Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 1)]);
        contadores.Registrar(Cliente, "C1.TAG38", T, ComRelacoes(1), [NaoAplicavel(RelacaoTagsDetector.NomeDetector, "NoContiguousHistory", "Sem leitura de C1.TAG27")]);
        contadores.Registrar(Cliente, "C1.TAG22", T, new RegrasTagEntrada(null, null, null, null) { BalancoMassa = Balanco() },
            [new DetectorDebugItem { Nome = BalancoMassaDetector.NomeDetector, Aplicavel = true }]);
        contadores.Registrar("OUTRO", "OUTRO.TAG25", T, ComRelacoes(1), [Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 1)]);

        var status = contadores.Status("c1");

        Assert.Equal("2026-12-02T10:30:00", status.Desde);
        Assert.Equal(new[] { "C1.TAG22", "C1.TAG25", "C1.TAG38" }, status.Itens.Select(i => i.TagPrevista));
        Assert.Equal(new ItemStatusRegraSeries("balanco", "C1.TAG22", 1, 0, "2026-12-02T12:30:00", "avaliada", null, null, 1, 1), status.Itens[0]);
        Assert.Equal(new ItemStatusRegraSeries("relacao", "C1.TAG25", 1, 0, "2026-12-02T12:30:00", "avaliada", null, null, 2, 3), status.Itens[1]);
        Assert.Equal(new ItemStatusRegraSeries("relacao", "C1.TAG38", 1, 1, "2026-12-02T12:30:00", "nao_avaliavel",
            "NoContiguousHistory", "Sem leitura de C1.TAG27", 0, 1), status.Itens[2]);
    }

    [Fact]
    public void Status_DepoisDeVoltarAAvaliar_SemMotivoNemDetalhe()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false };
        contadores.Registrar(Cliente, "PREV", T, ComRelacoes(1), [NaoAplicavel(RelacaoTagsDetector.NomeDetector, "NoContiguousHistory", "Sem leitura")]);
        contadores.Registrar(Cliente, "PREV", T.AddMinutes(1), ComRelacoes(1), [Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 1)]);

        var item = Assert.Single(contadores.Status(Cliente).Itens);

        Assert.Equal("avaliada", item.UltimoResultado);
        Assert.Null(item.UltimoMotivo);
        Assert.Null(item.UltimoDetalhe);
        Assert.Equal("2026-12-02T12:31:00", item.UltimaAvaliacao);
    }

    [Fact]
    public void Controller_GetStatus_JsonComOsCamposDoFront()
    {
        var contadores = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false, Desde = T };
        contadores.Registrar(Cliente, "C1.TAG25", T, ComRelacoes(1), [Aplicavel(RelacaoTagsDetector.NomeDetector, aplicaveis: 1)]);
        var controller = new RelacoesTagsController(null!, null!, contadores);

        var ok = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(controller.Status(Cliente));
        using var json = System.Text.Json.JsonDocument.Parse(
            System.Text.Json.JsonSerializer.Serialize(ok.Value, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));

        Assert.Equal(new[] { "desde", "itens" }, json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            new[] { "tipo", "tagPrevista", "avaliadas", "naoAvaliaveis", "ultimaAvaliacao", "ultimoResultado",
                    "ultimoMotivo", "ultimoDetalhe", "relacoesAplicaveis", "relacoesTotal" },
            json.RootElement.GetProperty("itens")[0].EnumerateObject().Select(p => p.Name));
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(controller.Status(" "));
        var semContadores = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(new RelacoesTagsController(null!, null!).Status(Cliente));
        Assert.Empty(((StatusRegrasSeries)semContadores.Value!).Itens);
    }

    // ---- Apoio -------------------------------------------------------------

    private static RegrasTagEntrada ComRelacoes(int quantidade) =>
        new(null, null, null, null)
        {
            Relacoes = Enumerable.Range(1, quantidade)
                .Select(i => new RegraRelacaoTags($"R{i}", EntradasRelacaoMapa.Parse("POT=1"), 0, 1, null, 3, 1, null))
                .ToList()
        };

    private static RegraBalancoMassa Balanco() =>
        new(FluxosBalancoMapa.Parse("ENTRA=+1"), 0.5, 0, 1, null, 5, 3, null, null, null);

    private static DetectorDebugItem Aplicavel(string nome, int aplicaveis) => new()
    {
        Nome = nome,
        Aplicavel = true,
        Explicacao = "ok",
        Metricas = new Dictionary<string, double> { ["relacoesAplicaveis"] = aplicaveis }
    };

    private static DetectorDebugItem NaoAplicavel(string nome, string motivo, string explicacao) => new()
    {
        Nome = nome,
        Aplicavel = false,
        Explicacao = explicacao,
        NonApplicabilityReasonCode = motivo
    };
}
