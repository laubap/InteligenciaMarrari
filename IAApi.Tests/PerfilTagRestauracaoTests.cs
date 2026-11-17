using System.Reflection;
using System.Text.Json;
using IAApi.Services.AnomalyDetection.Orchestration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.EntityFrameworkCore;
using Ambiente = IAApi.Tests.PerfilTagSimulacaoPorPeriodoTests.Ambiente;
using V = IAApi.Tests.PerfilTagVersaoTests;

namespace IAApi.Tests;

// BACKLOG 37, D3b (27.3b; PLANO_PRODUTO.md §3.4 e §9.2):
// GET /api/tags/perfis/{clienteId}/{tagName} e
// POST /api/tags/perfis/{clienteId}/{tagName}/restaurar-anterior.
// Tudo offline: SQLite em memória e o histórico falso do D2a. Não sobe a API,
// não toca o Bridge nem o banco real.
public sealed class PerfilTagRestauracaoTests
{
    private const string Cliente = "PK2";
    private const string Tag = "TAG24";

    private static readonly string[] ChavesDaConsulta =
    [
        "clienteId", "tagName", "perfil", "carimbo", "versaoAnterior"
    ];

    private static readonly string[] ChavesDoResumo =
    [
        "Id", "Origem", "DataVersao", "PeriodoInicio", "PeriodoFim",
        "SimulacaoId", "DataTreinamento", "TotalRegistrosUsados", "Media",
        "DesvioPadrao", "VariacaoMinimaRelevante", "ConfiancaDeadband"
    ];

    // ---------------------------------------------------------------
    // GET do perfil
    // ---------------------------------------------------------------

    [Fact]
    public async Task Get_SemPerfil_404SemPerfilAtual()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta = Assert.IsType<NotFoundObjectResult>(controller.ObterPerfil(Cliente, Tag));

        Assert.Equal("sem_perfil_atual", Valor(resposta.Value, "motivo").GetString());
    }

    [Fact]
    public async Task Get_ComPerfilSemVersao_TodasAsColunas_CarimboDoBanco_VersaoAnteriorNula()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var (_, carimbo) = await V.GravarPerfilExistenteAsync(ambiente);
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta = Assert.IsType<OkObjectResult>(controller.ObterPerfil(Cliente, Tag));

        Assert.Equal(ChavesDaConsulta, V.Chaves(resposta));
        Assert.Equal(carimbo, Valor(resposta.Value, "carimbo").GetString());
        Assert.Equal(JsonValueKind.Null, Valor(resposta.Value, "versaoAnterior").ValueKind);

        // "Perfil completo": todas as colunas de PerfisIa.
        Assert.Equal(
            typeof(TagPerfilIa).GetProperties().Select(p => p.Name).OrderBy(n => n),
            Valor(resposta.Value, "perfil").EnumerateObject().Select(p => p.Name).OrderBy(n => n));

        // Só leitura.
        Assert.False(ambiente.Contexto.ChangeTracker.HasChanges());
        Assert.Equal(0, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
    }

    [Fact]
    public async Task Get_ComVersoes_ResumoDaUltima_ComOsCamposDecididos()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        await V.GravarPerfilExistenteAsync(ambiente);

        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Servico.TreinarPerfil(Cliente, Tag, OrigemVersaoPerfil.Retreino24h);
        ambiente.Contexto.ChangeTracker.Clear();

        var ultima =
            await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().OrderBy(v => v.Id).LastAsync();

        var consulta = ambiente.Servico.ConsultarPerfil(Cliente, Tag);

        Assert.NotNull(consulta);
        Assert.Equal(await V.CarimboDoBancoAsync(ambiente), consulta.Carimbo);

        var resumo = Assert.IsType<VersaoPerfilResumo>(consulta.VersaoAnterior);
        Assert.Equal(ultima.Id, resumo.Id);
        Assert.Equal(OrigemVersaoPerfil.Retreino24h, resumo.Origem);
        Assert.Equal(ultima.DataVersao, resumo.DataVersao);
        Assert.Equal(ultima.DataTreinamento, resumo.DataTreinamento);
        Assert.Equal(ultima.TotalRegistrosUsados, resumo.TotalRegistrosUsados);
        Assert.Equal(ultima.Media, resumo.Media);
        Assert.Equal(ultima.DesvioPadrao, resumo.DesvioPadrao);
        Assert.Equal(ultima.VariacaoMinimaRelevante, resumo.VariacaoMinimaRelevante);
        Assert.Equal(ultima.ConfiancaDeadband, resumo.ConfiancaDeadband);

        Assert.Equal(
            ChavesDoResumo,
            JsonSerializer.SerializeToElement(resumo).EnumerateObject().Select(p => p.Name));
    }

    // ---------------------------------------------------------------
    // Voltar ao anterior
    // ---------------------------------------------------------------

    [Fact]
    public async Task Voltar_PerfilFicaIgualAVersaoEmTodasAsColunas_EAEmUsoViraVersaoRestauracao()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var (idPerfil, carimboOriginal) = await V.GravarPerfilExistenteAsync(ambiente);

        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();
        var carimboTreinado = await V.CarimboDoBancoAsync(ambiente);

        var resultado = ambiente.Servico.RestaurarAnterior(Cliente, Tag, carimboTreinado, V.Agora);

        Assert.Equal(RestauracaoPerfilStatus.Restaurado, resultado.Status);

        ambiente.Contexto.ChangeTracker.Clear();
        var doBanco = await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync();

        // Todas as colunas iguais às da versão (o carimbo cobre todas as
        // propriedades), e o mesmo Id.
        Assert.Equal(carimboOriginal, PerfilTagService.CalcularCarimbo(doBanco));
        Assert.Equal(idPerfil, doBanco.Id);

        var versoes =
            await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().OrderBy(v => v.Id).ToListAsync();

        Assert.Equal(2, versoes.Count);

        var guardada = versoes[1];
        Assert.Equal(OrigemVersaoPerfil.Restauracao, guardada.Origem);
        Assert.Equal(carimboTreinado, PerfilTagService.CalcularCarimbo(guardada.ParaPerfil()));
        Assert.Equal(idPerfil, guardada.PerfilIaId);
        Assert.Null(guardada.PeriodoInicio);
        Assert.Null(guardada.PeriodoFim);
        Assert.Null(guardada.SimulacaoId);
        Assert.Equal(V.Agora, guardada.DataVersao);

        // A resposta traz o perfil restaurado, o carimbo novo e, como
        // anterior, a linha que estava em uso.
        var consulta = Assert.IsType<PerfilTagConsulta>(resultado.Consulta);
        Assert.Equal(carimboOriginal, consulta.Carimbo);
        Assert.Equal(guardada.Id, consulta.VersaoAnterior!.Id);
    }

    [Fact]
    public async Task Voltar_DuasVezes_VoltaAoEstadoDeAntesDoPrimeiroVoltar()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var (_, carimboOriginal) = await V.GravarPerfilExistenteAsync(ambiente);

        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();
        var carimboTreinado = await V.CarimboDoBancoAsync(ambiente);

        var primeiro = ambiente.Servico.RestaurarAnterior(Cliente, Tag, carimboTreinado, V.Agora);
        Assert.Equal(carimboOriginal, primeiro.Consulta!.Carimbo);

        var segundo =
            ambiente.Servico.RestaurarAnterior(Cliente, Tag, primeiro.Consulta.Carimbo, V.Agora.AddMinutes(1));
        Assert.Equal(RestauracaoPerfilStatus.Restaurado, segundo.Status);

        ambiente.Contexto.ChangeTracker.Clear();
        Assert.Equal(carimboTreinado, await V.CarimboDoBancoAsync(ambiente));
        Assert.Equal(carimboTreinado, segundo.Consulta!.Carimbo);

        // Treino + dois voltar = três versões; a última guarda o original.
        var versoes =
            await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().OrderBy(v => v.Id).ToListAsync();

        Assert.Equal(
            new[] { OrigemVersaoPerfil.Treino24h, OrigemVersaoPerfil.Restauracao, OrigemVersaoPerfil.Restauracao },
            versoes.Select(v => v.Origem));
        Assert.Equal(carimboOriginal, PerfilTagService.CalcularCarimbo(versoes[2].ParaPerfil()));
    }

    [Fact]
    public async Task Voltar_Controller200_MesmoFormatoDoGet_EBateComOGetSeguinte()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        await V.GravarPerfilExistenteAsync(ambiente);
        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();

        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var carimbo =
            Valor(Assert.IsType<OkObjectResult>(controller.ObterPerfil(Cliente, Tag)).Value, "carimbo")
                .GetString();

        var resposta =
            Assert.IsType<OkObjectResult>(
                controller.RestaurarAnterior(
                    Cliente, Tag, new RestaurarPerfilAnteriorRequest { CarimboAtual = carimbo }));

        Assert.Equal(new[] { "mensagem", "restaurado" }.Concat(ChavesDaConsulta), V.Chaves(resposta));
        Assert.True(Valor(resposta.Value, "restaurado").GetBoolean());
        Assert.Equal(
            OrigemVersaoPerfil.Restauracao,
            Valor(resposta.Value, "versaoAnterior").GetProperty("Origem").GetString());

        ambiente.Contexto.ChangeTracker.Clear();
        var get = Assert.IsType<OkObjectResult>(controller.ObterPerfil(Cliente, Tag));

        foreach (var chave in ChavesDaConsulta)
        {
            Assert.Equal(
                Valor(get.Value, chave).GetRawText(),
                Valor(resposta.Value, chave).GetRawText());
        }
    }

    [Fact]
    public async Task Voltar_CarimboQueNaoBate_409_NadaMuda()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var (_, carimboOriginal) = await V.GravarPerfilExistenteAsync(ambiente);
        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();
        var carimboTreinado = await V.CarimboDoBancoAsync(ambiente);

        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        // A tela ainda mostra o perfil de antes do treino.
        var resposta =
            Assert.IsType<ConflictObjectResult>(
                controller.RestaurarAnterior(
                    Cliente, Tag, new RestaurarPerfilAnteriorRequest { CarimboAtual = carimboOriginal }));

        Assert.Equal("perfil_atual_mudou", Valor(resposta.Value, "motivo").GetString());
        AssertNadaMudou(ambiente, carimboTreinado, versoes: 1);
    }

    [Fact]
    public async Task Voltar_SemPerfil_404SemPerfilAtual()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta =
            Assert.IsType<NotFoundObjectResult>(
                controller.RestaurarAnterior(
                    Cliente, Tag,
                    new RestaurarPerfilAnteriorRequest { CarimboAtual = PerfilTagService.CarimboSemPerfil }));

        Assert.Equal("sem_perfil_atual", Valor(resposta.Value, "motivo").GetString());
        Assert.Equal(0, await ambiente.Contexto.PerfisIa.CountAsync());
        Assert.Equal(0, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
    }

    [Fact]
    public async Task Voltar_SemVersao_404SemVersaoAnterior_NadaMuda()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var (_, carimbo) = await V.GravarPerfilExistenteAsync(ambiente);
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta =
            Assert.IsType<NotFoundObjectResult>(
                controller.RestaurarAnterior(
                    Cliente, Tag, new RestaurarPerfilAnteriorRequest { CarimboAtual = carimbo }));

        Assert.Equal("sem_versao_anterior", Valor(resposta.Value, "motivo").GetString());
        AssertNadaMudou(ambiente, carimbo, versoes: 0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Voltar_SemCarimboAtual_400_NadaMuda(string? carimbo)
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var (_, carimboDoBanco) = await V.GravarPerfilExistenteAsync(ambiente);
        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();
        carimboDoBanco = await V.CarimboDoBancoAsync(ambiente);

        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        Assert.IsType<BadRequestObjectResult>(
            controller.RestaurarAnterior(
                Cliente, Tag, new RestaurarPerfilAnteriorRequest { CarimboAtual = carimbo }));

        // Corpo ausente (fora do filtro do [ApiController], que já dá 400).
        Assert.IsType<BadRequestObjectResult>(
            controller.RestaurarAnterior(Cliente, Tag, null!));

        AssertNadaMudou(ambiente, carimboDoBanco, versoes: 1);
    }

    [Fact]
    public async Task Voltar_UsaAVersaoDeMaiorId_DaMesmaTagECliente_SemOlharPerfilIaIdNemDataVersao()
    {
        await using var ambiente = await V.AmbienteComSerieAsync();
        var (idPerfil, carimbo) = await V.GravarPerfilExistenteAsync(ambiente);

        var escolhida = V.PerfilComTodasAsColunasDistintas();
        escolhida.ClienteId = Cliente;
        escolhida.TagName = Tag;
        escolhida.Id = idPerfil + 500; // como depois do reset do DevController

        var maisAntiga = PerfilTagSimulacaoPorPeriodoTests.PerfilExistente();
        maisAntiga.Media = 1;

        var deOutroCliente = V.PerfilComTodasAsColunasDistintas();
        deOutroCliente.ClienteId = "PK7";
        deOutroCliente.TagName = Tag;

        var deOutraTag = V.PerfilComTodasAsColunasDistintas();
        deOutraTag.ClienteId = Cliente;
        deOutraTag.TagName = "TAG25";

        // A escolhida tem o maior Id da (PK2, TAG24), mas DataVersao mais
        // antiga que a outra versão da mesma tag. As de outra tag e de outro
        // cliente vêm depois.
        ambiente.Contexto.PerfisVersoesIa.Add(
            TagPerfilVersaoIa.CopiarDe(maisAntiga, OrigemVersaoPerfil.Treino24h, null, null, null, V.Agora));
        await ambiente.Contexto.SaveChangesAsync();
        ambiente.Contexto.PerfisVersoesIa.Add(
            TagPerfilVersaoIa.CopiarDe(escolhida, OrigemVersaoPerfil.Gravacao, V.Inicio, V.Fim, "x", V.Agora.AddDays(-1)));
        await ambiente.Contexto.SaveChangesAsync();
        ambiente.Contexto.PerfisVersoesIa.AddRange(
            TagPerfilVersaoIa.CopiarDe(deOutroCliente, OrigemVersaoPerfil.Gravacao, null, null, null, V.Agora),
            TagPerfilVersaoIa.CopiarDe(deOutraTag, OrigemVersaoPerfil.Gravacao, null, null, null, V.Agora));
        await ambiente.Contexto.SaveChangesAsync();
        ambiente.Contexto.ChangeTracker.Clear();

        Assert.Equal(
            RestauracaoPerfilStatus.Restaurado,
            ambiente.Servico.RestaurarAnterior(Cliente, Tag, carimbo, V.Agora).Status);

        ambiente.Contexto.ChangeTracker.Clear();
        var doBanco = await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync();

        var esperado = escolhida;
        esperado.Id = idPerfil; // o Id de PerfisIa não muda
        Assert.Equal(PerfilTagService.CalcularCarimbo(esperado), PerfilTagService.CalcularCarimbo(doBanco));
    }

    [Fact]
    public async Task Voltar_NoMeioDeUmaSimulacao_AGravacaoSimuladaDa409()
    {
        // §3.3: "um 'voltar' no meio" invalida a prévia.
        await using var ambiente = await V.AmbienteComSerieAsync();
        await V.GravarPerfilExistenteAsync(ambiente);
        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();

        var id =
            Guid.Parse(
                ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, V.Inicio, V.Fim, V.Agora).SimulacaoId!);

        ambiente.Servico.RestaurarAnterior(Cliente, Tag, await V.CarimboDoBancoAsync(ambiente), V.Agora);
        ambiente.Contexto.ChangeTracker.Clear();
        var carimboRestaurado = await V.CarimboDoBancoAsync(ambiente);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.PerfilAtualMudou,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, V.Agora).Status);

        ambiente.Contexto.ChangeTracker.Clear();
        Assert.Equal(carimboRestaurado, await V.CarimboDoBancoAsync(ambiente));
        Assert.Equal(2, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
    }

    [Fact]
    public async Task Voltar_EsperaOLockUnicoDasGravacoes()
    {
        var store = new SimulacaoPerfilStore();
        await using var ambiente = await V.AmbienteComSerieAsync(store);
        await V.GravarPerfilExistenteAsync(ambiente);
        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();
        var carimbo = await V.CarimboDoBancoAsync(ambiente);

        using var dentro = new ManualResetEventSlim();
        using var liberar = new ManualResetEventSlim();

        var segurando =
            Task.Run(() => store.Sincronizar(() =>
            {
                dentro.Set();
                liberar.Wait(TimeSpan.FromSeconds(30));
                return 0;
            }));

        Assert.True(dentro.Wait(TimeSpan.FromSeconds(10)));

        var voltar = Task.Run(() => ambiente.Servico.RestaurarAnterior(Cliente, Tag, carimbo, V.Agora));

        await Task.Delay(TimeSpan.FromMilliseconds(300));
        Assert.False(voltar.IsCompleted);

        liberar.Set();
        await segurando;

        Assert.Equal(
            RestauracaoPerfilStatus.Restaurado,
            (await voltar.WaitAsync(TimeSpan.FromSeconds(10))).Status);
    }

    // ---------------------------------------------------------------
    // Migration T37 não aplicada: 500 com o log da T37, nada muda
    // ---------------------------------------------------------------

    [Fact]
    public async Task SemTabelaDeVersoes_Get_Lanca_ELogDizT37()
    {
        await using var banco = await V.BancoSoAteRc5Async();

        var erro =
            Assert.Throws<InvalidOperationException>(
                () => banco.Servico.ConsultarPerfil(Cliente, Tag));

        Assert.Contains("T37_AddTagPerfilVersao", erro.Message);
        AssertLogDaT37(banco.Logger, "A consulta");
    }

    [Fact]
    public async Task SemTabelaDeVersoes_GetSemPerfil_404_SemLerAsVersoes()
    {
        await using var banco = await V.BancoSoAteRc5Async(comPerfil: false);

        Assert.Null(banco.Servico.ConsultarPerfil(Cliente, Tag));
        Assert.Empty(banco.Logger.Erros);
    }

    [Fact]
    public async Task SemTabelaDeVersoes_Voltar_Lanca_NadaMuda_ELogDizT37()
    {
        await using var banco = await V.BancoSoAteRc5Async();
        var carimboAntes = banco.CarimboDoBanco();

        var erro =
            Assert.Throws<InvalidOperationException>(
                () => banco.Servico.RestaurarAnterior(Cliente, Tag, carimboAntes, V.Agora));

        Assert.Contains("T37_AddTagPerfilVersao", erro.Message);
        Assert.Equal(carimboAntes, banco.CarimboDoBanco());
        AssertLogDaT37(banco.Logger, "O voltar ao anterior");
        Assert.False(banco.Contexto.ChangeTracker.HasChanges());
    }

    // ---------------------------------------------------------------
    // Detecção e rotas
    // ---------------------------------------------------------------

    [Fact]
    public async Task PredictionContextLoader_LeOPerfilRestaurado_DePerfisIa()
    {
        // O que muda a detecção é o conteúdo restaurado em PerfisIa, como
        // em qualquer gravação; a predição continua lendo só PerfisIa.
        await using var ambiente = await V.AmbienteComSerieAsync();
        var (_, carimboOriginal) = await V.GravarPerfilExistenteAsync(ambiente);
        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();

        ambiente.Servico.RestaurarAnterior(Cliente, Tag, await V.CarimboDoBancoAsync(ambiente), V.Agora);
        ambiente.Contexto.ChangeTracker.Clear();

        var loader =
            new PredictionContextLoader(
                ambiente.Contexto,
                new ProcessoAnaliseService(ambiente.Contexto));

        Assert.Equal(
            carimboOriginal,
            PerfilTagService.CalcularCarimbo(loader.BuscarPerfil(Cliente, Tag)));
    }

    [Theory]
    [InlineData("GET", "api/tags/perfis/PK2/TAG24", typeof(PerfilTagController), nameof(PerfilTagController.ObterPerfil))]
    [InlineData("POST", "api/tags/perfis/PK2/TAG24/restaurar-anterior", typeof(PerfilTagController), nameof(PerfilTagController.RestaurarAnterior))]
    // As rotas que já existiam continuam indo para o mesmo lugar.
    [InlineData("GET", "api/tags/PK2/TAG24", typeof(TagConfigController), nameof(TagConfigController.Buscar))]
    [InlineData("GET", "api/tags/perfis", typeof(PerfilTagController), nameof(PerfilTagController.ListarPerfis))]
    public void Rotas_CadaCaminhoCaiEmUmaUnicaAcao(string metodo, string caminho, Type controller, string acao)
    {
        var acoes =
            RotasDaApi()
                .Where(r => r.Metodos.Contains(metodo) && Casa(r.Template, caminho))
                .ToList();

        var unica = Assert.Single(acoes);

        Assert.Equal(controller, unica.Controller);
        Assert.Equal(acao, unica.Acao);
    }

    // ---------------------------------------------------------------

    private static void AssertNadaMudou(Ambiente ambiente, string carimbo, int versoes)
    {
        ambiente.Contexto.ChangeTracker.Clear();

        Assert.Equal(
            carimbo,
            PerfilTagService.CalcularCarimbo(ambiente.Contexto.PerfisIa.AsNoTracking().Single()));
        Assert.Equal(versoes, ambiente.Contexto.PerfisVersoesIa.Count());
    }

    private static void AssertLogDaT37(V.LoggerDeTeste logger, string operacao)
    {
        var erro = Assert.Single(logger.Erros);
        Assert.Contains("T37_AddTagPerfilVersao", erro);
        Assert.Contains("não foi aplicada", erro);
        Assert.Contains($"{operacao} do perfil {Cliente}/{Tag}", erro);
    }

    private static JsonElement Valor(object? objeto, string chave) =>
        JsonSerializer.SerializeToElement(objeto).GetProperty(chave);

    private sealed record Rota(Type Controller, string Acao, string Template, IReadOnlyList<string> Metodos);

    // Templates de todas as ações da API, lidos dos atributos (só [Route]
    // de classe é usado nos controllers; conferido no D3b).
    private static List<Rota> RotasDaApi() =>
        typeof(PerfilTagController).Assembly
            .GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t =>
            {
                var prefixos =
                    t.GetCustomAttributes<RouteAttribute>(inherit: true)
                        .Select(r => r.Template)
                        .DefaultIfEmpty("");

                return t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .SelectMany(m => m.GetCustomAttributes<HttpMethodAttribute>()
                        .SelectMany(h => prefixos.Select(p =>
                            new Rota(t, m.Name, Combinar(p, h.Template), h.HttpMethods.ToList()))));
            })
            .ToList();

    private static string Combinar(string prefixo, string? template) =>
        template switch
        {
            null or "" => prefixo,
            _ when template.StartsWith('/') || template.StartsWith("~/", StringComparison.Ordinal) =>
                template.TrimStart('~', '/'),
            _ => $"{prefixo.TrimEnd('/')}/{template}"
        };

    private static bool Casa(string template, string caminho) =>
        new TemplateMatcher(TemplateParser.Parse(template), new RouteValueDictionary())
            .TryMatch(new PathString("/" + caminho), new RouteValueDictionary());
}
