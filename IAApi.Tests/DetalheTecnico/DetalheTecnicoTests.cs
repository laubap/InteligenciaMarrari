using System.Text.Json;
using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Interpretation;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.Presentation;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.AnomalyDetection.Runtime;
using IAApi.Services.DependencyInjection;
using IAApi.Services.DetalheTecnico;
using IAApi.Services.Unidades;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace IAApi.Tests.DetalheTecnico;

/// <summary>
/// Detalhe técnico (Docs/CONTRATO_TELAS_DEMO.md, C): captura depois da decisão
/// e consulta. Offline: SQLite em memória com as migrations reais, histórico e
/// catálogo falsos; nada de Bridge nem banco real; nomes fictícios.
/// </summary>
public sealed class DetalheTecnicoTests
{
    private const string Cli = "CLI";
    private static readonly DateTime T = new(2026, 12, 7, 10, 32, 0);

    // ------------------------------------------------------------------
    // Captura (PredictionService e detectores reais)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Captura_LeituraAnomala_GravaOQueADeteccaoUsou()
    {
        await using var amb = await Ambiente.CriarAsync();

        var resposta = await amb.DetectarAsync(1050);

        Assert.True(resposta.EhAnomalia);
        var linha = await amb.Contexto.AnomaliasDetalhesTecnicosIa.AsNoTracking().SingleAsync();
        var anomalia = await amb.Contexto.AnomaliasDetectadas.AsNoTracking().SingleAsync();
        Assert.Equal((anomalia.Id, Cli, "CLI.VAZAO", T), (linha.AnomaliaDetectadaId, linha.ClienteId, linha.TagName, linha.DataHoraLeitura));
        var g = DetalheTecnicoGravado.Ler(linha.DetalheJson)!;
        Assert.Equal((1050.0, 100.0, 60.0), (g.Valor, g.Nota, g.NotaMinima));
        Assert.NotNull(g.NotaMedia);
        Assert.Equal("perfil", g.Faixa!.Origem);
        Assert.True(g.Faixa.Minimo < g.Faixa.Media && g.Faixa.Media < g.Faixa.Maximo);
        Assert.Equal(["Z-Score", "Faixa válida", "Relação entre tags"], g.Detectores.Select(d => d.Nome));
        Assert.True(g.Detectores[2].Disparou);
        var relacao = Assert.Single(g.Relacoes);
        Assert.Equal(("Vazão pela potência", true), (relacao.Nome, relacao.Decisiva));
        Assert.Equal(new ValorGravado("CLI.POT", 250), Assert.Single(relacao.Entradas));
        Assert.Equal(new ValorGravado("CLI.BOMBA", 2), Assert.Single(relacao.Condicao));
    }

    [Fact]
    public async Task Captura_NaoMudaRespostaNemAnomalia_ELeituraNormalNaoGrava()
    {
        foreach (var valor in new[] { 1050f, 1180f })
        {
            await using var com = await Ambiente.CriarAsync();
            await using var sem = await Ambiente.CriarAsync();

            var a = await com.DetectarAsync(valor);
            var b = await sem.DetectarAsync(valor, captura: false);

            // Só as horas de geração (agora) podem diferir.
            string Json(AnomaliaResponse r) => System.Text.RegularExpressions.Regex.Replace(JsonSerializer.Serialize(r), @"""\d{4}-\d\d-\d\dT[^""]*""", "0");
            Assert.Equal(Json(b), Json(a));
            string Linha(AnomaliaDetectada x) => JsonSerializer.Serialize(new { x.EhAnomalia, x.Score, x.Mensagem, x.ValorRecebido, x.TipoTag, x.ClassificacaoRisco });
            Assert.Equal(Linha(await sem.Contexto.AnomaliasDetectadas.SingleAsync()), Linha(await com.Contexto.AnomaliasDetectadas.SingleAsync()));
            Assert.Equal(a.EhAnomalia ? 1 : 0, await com.Contexto.AnomaliasDetalhesTecnicosIa.CountAsync());
            Assert.DoesNotContain("Risco", a.Mensagem);
        }
    }

    [Fact]
    public async Task Captura_BancoSemAMigration_DeteccaoSegueIgual()
    {
        await using var amb = await Ambiente.CriarAsync();
        await amb.Contexto.Database.ExecuteSqlRawAsync("DROP TABLE AnomaliasDetalhesTecnicosIa;");

        Assert.True((await amb.DetectarAsync(1050)).EhAnomalia);
        // A linha recusada não fica presa no contexto.
        Assert.True((await amb.DetectarAsync(1050)).EhAnomalia);
        Assert.Equal(2, await amb.Contexto.AnomaliasDetectadas.CountAsync());

        var d = await amb.ObterAsync((await amb.Contexto.AnomaliasDetectadas.FirstAsync()).Id);
        Assert.False(d!.DetalheDisponivel);
    }

    [Fact]
    public async Task PontaAPonta_RelacaoNaEscalaDeEngenharia()
    {
        await using var amb = await Ambiente.CriarAsync();
        await amb.DetectarAsync(1050);
        var id = (await amb.Contexto.AnomaliasDetectadas.SingleAsync()).Id;

        var d = (await amb.ObterAsync(id))!;

        Assert.True(d.DetalheDisponivel);
        Assert.Equal(new TagDetalhe("CLI.VAZAO", "Vazao de Recalque", null, "m3/h", "m3/h x10", null), d.Tag);
        Assert.Equal("regra_e_media", d.OrigemDecisao);
        Assert.Equal((T, true), (d.DataHoraLeitura, d.EhAnomalia));
        Assert.Equal(new Medida(105, "m3/h", "105 m3/h", 1050), d.Medido);
        Assert.Equal("Vazao de Recalque: 105 m3/h, em média 13 m3/h abaixo do esperado por Potencia (tolerância 6 m3/h).", d.Mensagem);
        var r = Assert.Single(d.Relacoes);
        Assert.Equal((118.0, 105.0, -13.0, 6.0), (r.Esperado!.Valor, r.Medido.Valor, r.DesvioMedio!.Valor, r.Tolerancia.Valor));
        Assert.Equal((10, 3, true, true), (r.JanelaMinutos, r.PersistenciaMinutos, r.Decisiva, r.Confirmada));
        Assert.NotNull(r.RelacaoId);
        Assert.Equal("25 kW", Assert.Single(r.Entradas).Medido!.Texto);
        Assert.Equal(new CondicaoRelacaoDetalhe("CLI.BOMBA", "Bomba 1", "Operando", 2), Assert.Single(r.Condicao));
        Assert.Equal("Com Potencia em 25 kW, o esperado é 118 m3/h (± 6 m3/h); foi medido 105 m3/h.", r.Frase);
        Assert.Equal("relacaoTags", d.Detectores[0].Id);
        Assert.Equal("Medido 13 m3/h abaixo do esperado (média de 10 min); a tolerância é 6 m3/h.", d.Detectores[0].Frase);
        var faixa = Assert.Single(d.Regras);
        Assert.Equal(("faixaValida", false), (faixa.Regra, faixa.Disparou));
        Assert.Equal(["0 m3/h", "150 m3/h"], faixa.Limites.Select(l => l.Texto));
        Assert.DoesNotContain("Risco", d.Mensagem);
    }

    // ------------------------------------------------------------------
    // Episódio, outras tags, série
    // ------------------------------------------------------------------

    [Fact]
    public async Task Episodio_MesmaRegraDoIAFront_EDetectoresSomados()
    {
        await using var amb = await Ambiente.CriarAsync();
        // 10:30, 10:31 e 10:36 (5 min: mesmo episódio); 10:42 (6 min: outro); outra tag e leitura normal não entram.
        var a = amb.Anomalia("CLI.VAZAO", T.AddMinutes(-2), Gravado(nota: 70, zDisparou: true));
        var b = amb.Anomalia("CLI.VAZAO", T.AddMinutes(-1), Gravado(nota: 90, zDisparou: false));
        var c = amb.Anomalia("CLI.VAZAO", T.AddMinutes(4), Gravado(nota: 80, zDisparou: true));
        amb.Anomalia("CLI.VAZAO", T.AddMinutes(10), Gravado(nota: 60, zDisparou: true));
        await amb.SalvarAsync();

        var d = (await amb.ObterAsync(b.Id, agora: T.AddHours(1)))!;

        Assert.Equal(new EpisodioDetalhe(T.AddMinutes(-2), T.AddMinutes(4), false, 3, a.Id, c.Id, 90), d.Episodio);
        var z = d.Detectores.Single(x => x.Id == "zScore");
        Assert.Equal((true, 2, T.AddMinutes(-2)), (z.Disparou, z.LeiturasQueDisparou, z.PrimeiroDisparo!.Value));
        Assert.True((await amb.ObterAsync(b.Id, agora: T.AddMinutes(6)))!.Episodio!.EmAndamento);
        Assert.Equal(4, (await amb.ObterAsync(b.Id, intervaloMin: 6))!.Episodio!.Leituras);

        var leitura = (await amb.ObterAsync(b.Id, episodio: false))!;
        Assert.Null(leitura.Episodio);
        Assert.Equal("leitura", leitura.Escopo);
        Assert.False(leitura.Detectores.Single(x => x.Id == "zScore").Disparou);
    }

    [Fact]
    public async Task OutrasTags_MesmoMinutoDaLeitura_SoDoCliente()
    {
        await using var amb = await Ambiente.CriarAsync();
        var a = amb.Anomalia("CLI.VAZAO", T, Gravado());
        amb.Anomalia("CLI.VAZAO", T.AddMinutes(1), Gravado());
        // A detecção da outra tag veio no minuto seguinte, mas a leitura é do mesmo minuto.
        var mesma = amb.Anomalia("CLI.POT", T, Gravado(valor: 300), deteccao: T.AddSeconds(75));
        var depois = amb.Anomalia("CLI.NIVEL", T.AddMinutes(1), Gravado(valor: 5));
        amb.Anomalia("CLI.LONGE", T.AddMinutes(30), Gravado());
        amb.Anomalia("CLI2.VAZAO", T, Gravado(), cliente: "CLI2");
        amb.Anomalia("CLI.NORMAL", T, Gravado(), ehAnomalia: false);
        await amb.SalvarAsync();

        var leitura = (await amb.ObterAsync(a.Id, episodio: false))!;
        var o = Assert.Single(leitura.OutrasTags);
        Assert.Equal(("CLI.POT", mesma.Id, true, T), (o.TagName, o.IdAnomalia, o.MesmoMinuto, o.Inicio));
        Assert.Equal("Potencia em 30 kW, acima da faixa normal (0 a 20 kW).", o.Mensagem);

        var episodio = (await amb.ObterAsync(a.Id))!;
        Assert.Equal([("CLI.POT", true), ("CLI.NIVEL", false)], episodio.OutrasTags.Select(x => (x.TagName, x.MesmoMinuto)));
        Assert.Equal(depois.Id, episodio.OutrasTags[1].IdAnomalia);
    }

    [Fact]
    public async Task Serie_ComFaixaConvertida_EMinutosAnomalosMarcados()
    {
        await using var amb = await Ambiente.CriarAsync();
        var a = amb.Anomalia("CLI.VAZAO", T, Gravado(valor: 1050, min: 990, max: 1310));
        amb.Anomalia("CLI.VAZAO", T.AddMinutes(1), Gravado(valor: 1050, min: 1000, max: 1300));
        await amb.SalvarAsync();

        var s = (await amb.ObterAsync(a.Id, agora: T.AddMinutes(5)))!.Serie;

        Assert.True(s.Disponivel);
        Assert.Equal(("m3/h", T.AddMinutes(-60), T.AddMinutes(5)), (s.Unidade, s.Inicio, s.Fim));
        Assert.Equal([T, T.AddMinutes(1)], s.Pontos.Where(p => p.Anomalia).Select(p => p.DataHora));
        Assert.Equal((118.32, 1183.2), (s.Pontos[0].Valor, s.Pontos[0].Leitura));
        Assert.Equal([(99.0, 131.0), (100.0, 130.0), (99.0, 131.0)], s.Faixas.Select(f => (f.Minimo, f.Maximo)));
        Assert.Equal((s.Inicio, s.Fim), (s.Faixas[0].Inicio, s.Faixas[^1].Fim));
        Assert.Equal(T.AddMinutes(1), s.Faixas[0].Fim);
        Assert.Empty(s.Esperado);
    }

    [Fact]
    public async Task Equipamentos_EstadoNoMinutoDaLeitura()
    {
        await using var amb = await Ambiente.CriarAsync();
        var a = amb.Anomalia("CLI.VAZAO", T, Gravado());
        await amb.SalvarAsync();

        var e = (await amb.ObterAsync(a.Id))!.Equipamentos;

        Assert.Equal(
            [new EquipamentoDetalhe("CLI.BOMBA", "Bomba 1", 2, "Operando", false, T),
             new EquipamentoDetalhe("CLI.SEM_LEITURA", "Bomba 2", null, null, null, null)], e);
    }

    [Fact]
    public async Task EquipamentoDaTag_ContextoDepoisVinculoDepoisRegraDeEstado()
    {
        await using var amb = await Ambiente.CriarAsync();
        var vazao = amb.AnomaliaSalva("CLI.VAZAO", T, Gravado());
        var bomba = amb.AnomaliaSalva("CLI.BOMBA", T, Gravado());
        async Task<string?> De(AnomaliaDetectada a) => (await amb.ObterAsync(a.Id))!.Tag.Equipamento;

        Assert.Null(await De(vazao));
        Assert.Equal("Bomba 1", await De(bomba));

        var estacao = new EquipamentoIa { ClienteId = Cli, Nome = "Estação" };
        var alheio = new EquipamentoIa { ClienteId = "CLI2", Nome = "Alheio" };
        amb.Contexto.AddRange(alheio, estacao);
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.AddRange(
            new EquipamentoTagIa { EquipamentoIaId = alheio.Id, ClienteId = "CLI2", TagName = "CLI.VAZAO" },
            new EquipamentoTagIa { EquipamentoIaId = estacao.Id, ClienteId = Cli, TagName = "CLI.VAZAO" });
        await amb.SalvarAsync();
        Assert.Equal("Estação", await De(vazao));

        amb.Contexto.Add(new TagContextoIa { ClienteId = Cli, TagName = "CLI.VAZAO", Equipamento = " Recalque " });
        amb.Contexto.Add(new TagContextoIa { ClienteId = Cli, TagName = "CLI.BOMBA", Equipamento = " " });
        await amb.SalvarAsync();
        Assert.Equal("Recalque", await De(vazao));
        Assert.Equal("Bomba 1", await De(bomba));
    }

    [Fact]
    public async Task BridgeForaDoAr_RestoDaRespostaVemNormal_ESoEsperaUmaVez()
    {
        await using var amb = await Ambiente.CriarAsync();
        var a = amb.Anomalia("CLI.VAZAO", T, Gravado());
        await amb.SalvarAsync();
        amb.Historico.Fora = true;

        var d = (await amb.ObterAsync(a.Id, semCatalogo: true))!;

        Assert.False(d.Serie.Disponivel);
        Assert.Empty(d.Serie.Pontos);
        Assert.Empty(d.Serie.Faixas);
        Assert.All(d.Equipamentos, e => Assert.Null(e.Leitura));
        Assert.Equal(1, amb.Historico.Buscas);
        Assert.False(d.UnidadesDisponiveis);
        Assert.Equal(new Medida(1050, "", "1.050", 1050), d.Medido);
        Assert.NotEmpty(d.Detectores);
    }

    // ------------------------------------------------------------------
    // Faixa e regime
    // ------------------------------------------------------------------

    [Fact]
    public async Task FaixaPorRegime_TextoPeloMapa_SemInventarEstado()
    {
        await using var amb = await Ambiente.CriarAsync();
        var regime = new TagRegimeOperacionalIa { ClienteId = Cli, TagName = "CLI.VAZAO", TagRegime = "CLI.BOMBA", MapaEstados = "2:2;*:0" };
        amb.Contexto.Add(regime);
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.Add(new TagRegimeComponenteIa { ConfiguracaoId = regime.Id, Ordem = 2, TagRegime = "CLI.SP", MapaEstados = "380:380;*:450" });
        var faixa = new FaixaGravada(169, 187, 178, "regime", "CLI.BOMBA=0|CLI.SP=380", null, 412);
        var a = amb.Anomalia("CLI.VAZAO", T, Gravado(valor: 196) with { Faixa = faixa });
        var b = amb.Anomalia("CLI.POT", T, Gravado(valor: 10) with { Faixa = faixa with { RegimeChave = null, RegimeValor = 2 } });
        await amb.SalvarAsync();

        var f = (await amb.ObterAsync(a.Id))!.FaixaNormal!;

        Assert.Equal(("regime", "acima"), (f.Origem, f.Posicao));
        Assert.Equal(new EstadoRegimeDetalhe("CLI.BOMBA=0|CLI.SP=380", "Bomba 1 diferente de Operando; SP = 380", 412), f.Estado);
        Assert.Equal("19,6 m3/h está acima da faixa normal com Bomba 1 diferente de Operando; SP = 380 (16,9 a 18,7 m3/h).", f.Frase);
        // Um componente só, sem chave gravada e sem cadastro: origem regime, sem estado inventado.
        Assert.Null((await amb.ObterAsync(b.Id))!.FaixaNormal!.Estado);
        Assert.Null((await amb.ObterAsync(amb.AnomaliaSalva("CLI.X", T, Gravado() with { Faixa = null }).Id))!.FaixaNormal);
    }

    // ------------------------------------------------------------------
    // Anomalia antiga, isolamento, controller
    // ------------------------------------------------------------------

    [Fact]
    public async Task AnomaliaAntiga_SemDetalhe_MensagemSemRisco_ESerieVem()
    {
        await using var amb = await Ambiente.CriarAsync();
        var a = amb.AnomaliaSalva("CLI.VAZAO", T, null,
            mensagem: "Vazão apresentou comportamento fora do padrão esperado. Risco: alto. Recomenda-se verificar a condição operacional da tag.");

        var d = (await amb.ObterAsync(a.Id))!;

        Assert.False(d.DetalheDisponivel);
        Assert.Equal("Vazão apresentou comportamento fora do padrão esperado. Recomenda-se verificar a condição operacional da tag.", d.Mensagem);
        Assert.Null(d.DataHoraLeitura);
        Assert.Null(d.FaixaNormal);
        Assert.Null(d.OrigemDecisao);
        Assert.Null(d.NotaMedia);
        Assert.Empty(d.Detectores);
        Assert.Equal(80, d.Nota); // Score 4 (de 0 a 5)
        Assert.True(d.Serie.Disponivel);
        Assert.Empty(d.Serie.Faixas);
        Assert.Equal(2, d.Equipamentos.Count);
    }

    [Fact]
    public async Task Controller_Status_EIsolamentoPorCliente()
    {
        await using var amb = await Ambiente.CriarAsync();
        var a = amb.AnomaliaSalva("CLI.VAZAO", T, Gravado());
        var normal = amb.AnomaliaSalva("CLI.VAZAO", T.AddHours(-3), null, ehAnomalia: false);
        var controller = new AnomaliaDetalheTecnicoController(amb.Servico());

        Assert.IsType<OkObjectResult>(await controller.Obter(a.Id, "cli"));
        Assert.IsType<OkObjectResult>(await controller.Obter(a.Id, Cli, "LEITURA"));
        Assert.Equal("cliente_obrigatorio", Motivo(Assert.IsType<BadRequestObjectResult>(await controller.Obter(a.Id))));
        Assert.Equal("escopo_invalido", Motivo(Assert.IsType<BadRequestObjectResult>(await controller.Obter(a.Id, Cli, "dia"))));
        Assert.Equal("intervalo_invalido", Motivo(Assert.IsType<BadRequestObjectResult>(await controller.Obter(a.Id, Cli, null, 0))));
        foreach (var (id, cliente) in new[] { (a.Id, "CLI2"), (a.Id, "CL"), (normal.Id, Cli), (999, Cli) })
            Assert.Equal("anomalia_nao_encontrada", Motivo(Assert.IsType<NotFoundObjectResult>(await controller.Obter(id, cliente))));
    }

    [Theory]
    [InlineData("Valor congelado", "valorCongelado=1050;duracaoCongeladaMinutos=12;minimoMinutos=10", "Valor parado em 105 m3/h há 12 min; a tag costuma variar.")]
    [InlineData("Faixa válida", "minimoCadastrado=0;maximoCadastrado=1050;leituraInvalida=1", "105 m3/h no máximo da escala do instrumento (0 a 105 m3/h): indica falha do instrumento ou do sinal.")]
    [InlineData("Contador de vida", "contadorParado=0;avancoMedioPorMinuto=30;avancoEsperadoPorMinuto=60;avancoMinimoPorMinuto=54", "Contador avançou 30 por minuto; o esperado é 60 (mínimo 54).")]
    [InlineData("Balanço de massa", "residuoMedioPorMinuto=-42;toleranciaDeficit=29.5", "O nível caiu 4,2 m3/h por minuto além do que as vazões explicam; a tolerância é 2,95 m3/h por minuto.")]
    [InlineData("Estado do equipamento", "toleranciaEstado=0.001", "Bomba 1 em Falha (estado 1.050).")]
    [InlineData("Detector novo", "", "explicação")]
    public void Mensagem_CadaRegra(string detector, string metricas, string frase)
    {
        var d = new DetectorGravado(detector, true, true, 100, null, null, "explicação", Metricas(metricas));
        var g = new DetalheTecnicoGravado { Valor = 1050, Nota = 100, NotaMinima = 60, Detectores = [d], Estado = new("Bomba 1", "1050=Falha") };

        Assert.Equal("Tag: " + frase, DetalheTecnicoTextos.Mensagem("Tag", g, UnidadeTag.Ler("m3/h x10"), t => t));
    }

    [Theory]
    [InlineData("CLP - Vazao (m3/h x10)", "m3/h x10", "CLP - Vazao")]
    [InlineData("Pressao (mbar abs)", "mbar", "Pressao")]
    [InlineData("Estado B-01 (0=Parada 1=Partindo)", null, "Estado B-01")]
    [InlineData("Nivel (reserva)", "% x10", "Nivel (reserva)")]
    [InlineData(" ", "%", null)]
    public void Descricao_SemUnidadeNemLegenda(string descricao, string? unidade, string? esperado) =>
        Assert.Equal(esperado, DetalheTecnicoTextos.Descricao(descricao, UnidadeTag.Ler(unidade)));

    [Fact]
    public void Di_ApiMontaOsServicosDasTelas_EACapturaChegaAFinalizacao()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Bridge:BaseUrl"] = "http://bridge.test"
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IWebHostEnvironment>(new AmbienteWeb());
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new AmbienteWeb());
        services.AddLogging();
        services.AddIAApiApplicationServices(configuration, useBenchmarkMultivariateGroups: false);
        // Nenhum serviço em segundo plano é iniciado, e nenhum banco é aberto.
        services.AddDbContext<AppDbContext>(o => o.UseSqlite("Data Source=:memory:"));
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var escopo = provider.CreateScope();

        Assert.NotNull(escopo.ServiceProvider.GetRequiredService<IAApi.Services.ImportacaoTecnica.ImportacaoTecnicaService>());
        Assert.NotNull(escopo.ServiceProvider.GetRequiredService<IAApi.Services.PainelIa.PainelIaService>());
        Assert.NotNull(escopo.ServiceProvider.GetRequiredService<DetalheTecnicoService>());
        var finalizacao = escopo.ServiceProvider.GetRequiredService<PredictionFinalizationService>();
        var campo = typeof(PredictionFinalizationService).GetField("_detalheTecnicoCaptura",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(campo!.GetValue(finalizacao));
    }

    [Fact]
    public void Di_Passo0_PreparacaoRecebeOContadorDoRegime_UmaInstanciaPorApi()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Bridge:BaseUrl"] = "http://bridge.test"
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IWebHostEnvironment>(new AmbienteWeb());
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new AmbienteWeb());
        services.AddLogging();
        services.AddIAApiApplicationServices(configuration, useBenchmarkMultivariateGroups: false);
        // Nenhum serviço em segundo plano é iniciado, e nenhum banco é aberto.
        services.AddDbContext<AppDbContext>(o => o.UseSqlite("Data Source=:memory:"));
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var escopo1 = provider.CreateScope();
        using var escopo2 = provider.CreateScope();

        var campo = typeof(IAApi.Services.AnomalyDetection.Orchestration.PredictionDetectionPreparationService)
            .GetField("_regimeContadores", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var c1 = campo!.GetValue(escopo1.ServiceProvider
            .GetRequiredService<IAApi.Services.AnomalyDetection.Orchestration.PredictionDetectionPreparationService>());
        var c2 = campo.GetValue(escopo2.ServiceProvider
            .GetRequiredService<IAApi.Services.AnomalyDetection.Orchestration.PredictionDetectionPreparationService>());

        Assert.NotNull(c1);
        Assert.Same(c1, c2);
    }

    private sealed class AmbienteWeb : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "teste";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Test";
    }

    // ------------------------------------------------------------------
    // Migration
    // ------------------------------------------------------------------

    [Fact]
    public async Task Migration_SoCriaATabela_EApagarAAnomaliaApagaODetalhe()
    {
        await using var conexao = new SqliteConnection("Data Source=:memory:");
        await conexao.OpenAsync();
        await using var c = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexao).Options);
        var migracoes = c.Database.GetMigrations().ToList();
        var i = migracoes.FindIndex(m => m.EndsWith("_T47_DetalheTecnico", StringComparison.Ordinal));
        Assert.True(i > 0);
        await c.GetService<IMigrator>().MigrateAsync(migracoes[i - 1]);
        var antes = await TabelasAsync(conexao);

        await c.GetService<IMigrator>().MigrateAsync(migracoes[i]);

        Assert.Equal(["AnomaliasDetalhesTecnicosIa"], (await TabelasAsync(conexao)).Except(antes));
        Assert.False(c.Database.HasPendingModelChanges());
        var anomalia = new AnomaliaDetectada { ClienteId = Cli, TagName = "A", EhAnomalia = true };
        c.Add(anomalia);
        await c.SaveChangesAsync();
        c.Add(new AnomaliaDetalheTecnicoIa { AnomaliaDetectadaId = anomalia.Id, ClienteId = Cli, TagName = "A", DetalheJson = "{}" });
        await c.SaveChangesAsync();
        c.Remove(anomalia);
        await c.SaveChangesAsync();
        Assert.Equal(0, await c.AnomaliasDetalhesTecnicosIa.CountAsync());

        await c.GetService<IMigrator>().MigrateAsync(migracoes[i - 1]);
        Assert.Equal(antes, await TabelasAsync(conexao));
    }

    private static async Task<List<string>> TabelasAsync(SqliteConnection conexao)
    {
        await using var comando = conexao.CreateCommand();
        comando.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        await using var leitor = await comando.ExecuteReaderAsync();
        var nomes = new List<string>();
        while (await leitor.ReadAsync())
            nomes.Add(leitor.GetString(0));
        return nomes;
    }

    // ------------------------------------------------------------------

    private static string Motivo(ObjectResult r) =>
        JsonSerializer.SerializeToElement(r.Value).GetProperty("motivo").GetString()!;

    private static Dictionary<string, double> Metricas(string texto) =>
        texto.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('='))
            .ToDictionary(p => p[0], p => double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));

    private static DetalheTecnicoGravado Gravado(
        double valor = 1050, double nota = 70, bool zDisparou = true, double min = 0, double max = 200) => new()
    {
        Valor = valor, Nota = nota, NotaMinima = 60, NotaMedia = nota,
        Faixa = new FaixaGravada(min, max, (min + max) / 2, "perfil", null, null, null),
        Detectores = [new("Z-Score", false, zDisparou, nota, 0.15, 3, "z", new Dictionary<string, double> { ["zScoreEfetivo"] = 4 })]
    };

    /// <summary>
    /// Vazão perto de 1180 (até a leitura), potência 250, bomba operando. A
    /// relação espera 1180 = 4 × 250 + 180; nos últimos minutos a vazão cai.
    /// </summary>
    private sealed class HistoricoFalso : IHistoricoService
    {
        public bool Fora { get; set; }

        public int Buscas { get; private set; }

        private static float? Valor(string tag, DateTime hora, DateTime leitura) => tag switch
        {
            "CLI.VAZAO" => hora > leitura.AddMinutes(-13) && hora < leitura ? 1050 : 1180 + hora.Minute * 0.1f,
            "CLI.POT" => 250,
            "CLI.BOMBA" => 2,
            _ => null
        };

        public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) =>
            BuscarHistoricoPorPeriodo(clienteId, tagName, T.AddHours(-6), T);

        public List<LeituraBruta> BuscarHistoricoPorPeriodo(string clienteId, string tagName, DateTime inicio, DateTime fim)
        {
            Buscas++;
            if (Fora)
                throw new InvalidOperationException("Bridge fora", new HttpRequestException("recusada"));
            var pontos = new List<LeituraBruta>();
            for (var t = RelacaoTagsDetector.MinutoDe(inicio); t <= fim; t = t.AddMinutes(1))
                if (t >= inicio && Valor(tagName, t, T) is { } v)
                    pontos.Add(new LeituraBruta { DataHora = t, Valor = v });
            return pontos.Count > 0 ? pontos : throw new InvalidOperationException("Nenhuma leitura foi encontrada.");
        }
    }

    private sealed class CatalogoFalso(bool fora) : ICatalogoTags
    {
        public Task<IReadOnlyDictionary<string, BridgeTagDto>?> ObterAsync(string clienteId)
        {
            static BridgeTagDto Tag(string nome, string unidade, string descricao) => new() { FullName = nome, Unidade = unidade, Descricao = descricao };
            return Task.FromResult<IReadOnlyDictionary<string, BridgeTagDto>?>(fora
                ? null
                : new[]
                {
                    Tag("CLI.VAZAO", "m3/h x10", "Vazao de Recalque (m3/h x10)"), Tag("CLI.POT", "kW x10", "Potencia (kW x10)"),
                    Tag("CLI.SP", "", "")
                }.ToDictionary(t => t.FullName, StringComparer.OrdinalIgnoreCase));
        }
    }

    private sealed class InterpretacaoFixa : IAnomalyInterpretationService
    {
        public Task<AnomalyInterpretationResult> InterpretarAsync(
            AnomalyInterpretationContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AnomalyInterpretationResult
            {
                Resumo = "Teste", InterpretacaoTecnica = "Teste", Severidade = "Normal", ModeloUtilizado = "Teste",
                DataGeracao = T
            });
    }

    private sealed class Ambiente : IAsyncDisposable
    {
        private SqliteConnection _conexao = null!;

        public AppDbContext Contexto { get; private set; } = null!;

        public HistoricoFalso Historico { get; } = new();

        public static async Task<Ambiente> CriarAsync()
        {
            var amb = new Ambiente { _conexao = new SqliteConnection("Data Source=:memory:") };
            await amb._conexao.OpenAsync();
            var c = amb.Contexto = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(amb._conexao).Options);
            await c.Database.MigrateAsync();
            var bomba1 = new EquipamentoIa { ClienteId = Cli, Nome = "Bomba 1" };
            var bomba2 = new EquipamentoIa { ClienteId = Cli, Nome = "Bomba 2" };
            c.AddRange(bomba1, bomba2);
            await c.SaveChangesAsync();
            c.AddRange(
                new TagIaConfig { ClienteId = Cli, TagName = "CLI.VAZAO" },
                new TagPerfilIa
                {
                    ClienteId = Cli, TagName = "CLI.VAZAO", Media = 1150, DesvioPadrao = 50, VariacaoMinimaRelevante = 1,
                    DeadbandSugerido = 1, ConfiancaDeadband = 75, VariacaoMinimaCalculadaAutomaticamente = true, DataTreinamento = T.AddDays(-1)
                },
                new TagEstadoEquipamentoIa { ClienteId = Cli, TagName = "CLI.BOMBA", EquipamentoIaId = bomba1.Id, EstadosAnomalos = "4=Falha", RotulosEstados = "0=Parada;2=Operando;4=Falha" },
                new TagEstadoEquipamentoIa { ClienteId = Cli, TagName = "CLI.SEM_LEITURA", EquipamentoIaId = bomba2.Id, EstadosAnomalos = "4=Falha" },
                new TagFaixaValidaIa { ClienteId = Cli, TagName = "CLI.VAZAO", Minimo = 0, Maximo = 1500 },
                new TagRelacaoIa
                {
                    ClienteId = Cli, TagName = "CLI.VAZAO", Nome = "Vazão pela potência", Entradas = "CLI.POT=4", Intercepto = 180,
                    Sigma1Minuto = 10, ToleranciaDesvio = 60, Multiplicador = 6, CondicaoEstado = "CLI.BOMBA=2"
                });
            await amb.SalvarAsync();
            return amb;
        }

        public async Task SalvarAsync()
        {
            await Contexto.SaveChangesAsync();
            Contexto.ChangeTracker.Clear();
        }

        /// <summary>PredictionService real: Z-Score, faixa válida e relação entre tags.</summary>
        public async Task<AnomaliaResponse> DetectarAsync(float valor, bool captura = true)
        {
            var db = Contexto;
            var options = new AnomalyDetectionOptions();
            var faixa = new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cli] };
            var relacao = new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [Cli] };
            var chaves = new RegrasTagChaves(faixaValida: faixa, relacaoTags: relacao);
            var ensemble = new EnsembleDetectionService(
                [new StatisticalDetector(options), new FaixaValidaDetector(faixa), new RelacaoTagsDetector(relacao)],
                Options.Create(options), new TagBehaviorProfileResolver(), new DetectorApplicabilityPolicy());
            var decision = new PredictionDecisionOrchestrationService(
                ensemble,
                new PredictionInterpretationService(
                    new AnomalyInterpretationContextBuilder(new TagContextoIaService(db)), new InterpretacaoFixa()),
                new RuntimeFunctionalDecisionContextProvider(new RuntimeFunctionalDecisionStateStore(), Options.Create(options)),
                new PredictionRuntimeDecisionService(
                    new RuntimeFunctionalDecisionCandidateFactory(), new RuntimeAnomalyDecisionResolver(),
                    new RuntimeAnomalyDecisionOptions { Enabled = false }, new RuntimeDecisionMetrics()));
            var postDecision = new PredictionPostDecisionAnalysisService(
                new AnaliseRelacionadasService(db, null!),
                new PredictionRiskAnalysisService(new RiskScoreService(), new ExplicacaoRiscoService()),
                new PredictionTrendAnalysisService(new TendenciaRiscoService(db), new TendenciaValorService(Historico)),
                new FeedbackAnomaliaAnaliseService(db));
            var finalization = new PredictionFinalizationService(
                new AnomaliaHistoricoService(db),
                new PredictionResponseBuilder(new PredictionDependencyMapper(new InterpretacaoDependenciasService())),
                captura ? new DetalheTecnicoCaptura(db, Options.Create(options)) : null);
            var prediction = new PredictionService(
                new PredictionContextLoader(db, new ProcessoAnaliseService(db), chaves),
                postDecision, finalization, decision,
                new PredictionDetectionPreparationService(Historico),
                multivariateShadowRuntimeCoordinator: null,
                seriesRegras: new SeriesRegrasService(Historico, chaves));
            var resposta = await prediction.Detectar(new AnomaliaRequest { ClienteId = Cli, TagName = "CLI.VAZAO", Valor = valor, DataHora = T });
            db.ChangeTracker.Clear();
            return resposta;
        }

        public AnomaliaDetectada Anomalia(
            string tag, DateTime hora, DetalheTecnicoGravado? detalhe, DateTime? deteccao = null, string cliente = Cli,
            bool ehAnomalia = true, string mensagem = "m")
        {
            var a = new AnomaliaDetectada
            {
                ClienteId = cliente, TagName = tag, EhAnomalia = ehAnomalia, Score = 4, Mensagem = mensagem,
                ValorRecebido = detalhe?.Valor ?? 1050, DataDeteccao = deteccao ?? hora
            };
            Contexto.Add(a);
            Contexto.SaveChanges();
            if (detalhe is not null)
                Contexto.Add(new AnomaliaDetalheTecnicoIa
                {
                    AnomaliaDetectadaId = a.Id, ClienteId = cliente, TagName = tag, DataHoraLeitura = hora, DetalheJson = detalhe.Serializar()
                });
            return a;
        }

        public AnomaliaDetectada AnomaliaSalva(
            string tag, DateTime hora, DetalheTecnicoGravado? detalhe, bool ehAnomalia = true, string mensagem = "m")
        {
            var a = Anomalia(tag, hora, detalhe, ehAnomalia: ehAnomalia, mensagem: mensagem);
            Contexto.SaveChanges();
            Contexto.ChangeTracker.Clear();
            return a;
        }

        public DetalheTecnicoService Servico(bool semCatalogo = false) => new(Contexto, Historico, new CatalogoFalso(semCatalogo));

        public Task<DetalheTecnicoAnomalia?> ObterAsync(
            int id, bool episodio = true, int intervaloMin = 5, DateTime? agora = null, bool semCatalogo = false) =>
            Servico(semCatalogo).ObterAsync(id, Cli, episodio, intervaloMin, agora ?? T.AddHours(1));

        public async ValueTask DisposeAsync()
        {
            await Contexto.DisposeAsync();
            await _conexao.DisposeAsync();
        }
    }
}
