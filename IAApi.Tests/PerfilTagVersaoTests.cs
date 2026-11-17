using System.Text.Json;
using IAApi.Services.AnomalyDetection.Orchestration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;
using Ambiente = IAApi.Tests.PerfilTagSimulacaoPorPeriodoTests.Ambiente;
using HistoricoFalso = IAApi.Tests.PerfilTagSimulacaoPorPeriodoTests.HistoricoFalso;

namespace IAApi.Tests;

// BACKLOG 37, D3a (27.3b; PLANO_PRODUTO.md §3.4): toda gravação de perfil
// guarda a linha anterior em PerfisVersoesIa, na mesma transação e com o
// mesmo lock. Tudo offline: SQLite em memória e o histórico falso do D2a.
// Não toca o Bridge nem o banco real.
public sealed class PerfilTagVersaoTests
{
    private const string Cliente = "PK2";
    private const string Tag = "TAG24";

    internal static readonly DateTime Inicio =
        new(2026, 11, 12, 15, 0, 0, DateTimeKind.Unspecified);

    internal static readonly DateTime Fim =
        Inicio.AddHours(24);

    internal static readonly DateTime Agora =
        new(2026, 11, 17, 12, 0, 0, DateTimeKind.Unspecified);

    // ---------------------------------------------------------------
    // Cópia completa
    // ---------------------------------------------------------------

    [Fact]
    public void Copia_TodaColunaDoPerfil_ExisteNaVersao_ComOMesmoTipo()
    {
        // Falha se TagPerfilIa ganhar coluna que a versão não guarda.
        foreach (var propriedade in typeof(TagPerfilIa).GetProperties())
        {
            var nome =
                propriedade.Name == nameof(TagPerfilIa.Id)
                    ? nameof(TagPerfilVersaoIa.PerfilIaId)
                    : propriedade.Name;

            var naVersao = typeof(TagPerfilVersaoIa).GetProperty(nome);

            Assert.True(naVersao is not null, $"TagPerfilVersaoIa não tem {nome}.");
            Assert.Equal(propriedade.PropertyType, naVersao!.PropertyType);
        }
    }

    [Fact]
    public void Copia_IdaEVolta_PreservaTodasAsColunas()
    {
        var perfil = PerfilComTodasAsColunasDistintas();

        var versao =
            TagPerfilVersaoIa.CopiarDe(
                perfil, OrigemVersaoPerfil.Gravacao, Inicio, Fim, "id", Agora);

        var deVolta = versao.ParaPerfil();

        foreach (var propriedade in typeof(TagPerfilIa).GetProperties())
        {
            Assert.Equal(propriedade.GetValue(perfil), propriedade.GetValue(deVolta));
        }

        Assert.Equal(
            PerfilTagService.CalcularCarimbo(perfil),
            PerfilTagService.CalcularCarimbo(deVolta));

        Assert.Equal(OrigemVersaoPerfil.Gravacao, versao.Origem);
        Assert.Equal(Inicio, versao.PeriodoInicio);
        Assert.Equal(Fim, versao.PeriodoFim);
        Assert.Equal("id", versao.SimulacaoId);
        Assert.Equal(Agora, versao.DataVersao);
    }

    [Theory]
    [InlineData("")]
    [InlineData("outra")]
    [InlineData("Gravacao")]
    public void Copia_OrigemDesconhecida_Lanca(string origem)
    {
        Assert.Throws<ArgumentException>(
            () => TagPerfilVersaoIa.CopiarDe(
                PerfilTagSimulacaoPorPeriodoTests.PerfilExistente(), origem, null, null, null, Agora));
    }

    // ---------------------------------------------------------------
    // Treino sem período e retreinar-perfil
    // ---------------------------------------------------------------

    [Fact]
    public async Task TreinoSemPeriodo_ComPerfil_GuardaALinhaAnterior_EAtualizaOPerfil()
    {
        await using var ambiente = await AmbienteComSerieAsync();
        var (idPerfil, carimboAntes) = await GravarPerfilExistenteAsync(ambiente);

        var gravado = ambiente.Servico.TreinarPerfil(Cliente, Tag);

        var versao = await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().SingleAsync();

        Assert.Equal(carimboAntes, PerfilTagService.CalcularCarimbo(versao.ParaPerfil()));
        Assert.Equal(idPerfil, versao.PerfilIaId);
        Assert.Equal(OrigemVersaoPerfil.Treino24h, versao.Origem);
        Assert.Null(versao.PeriodoInicio);
        Assert.Null(versao.PeriodoFim);
        Assert.Null(versao.SimulacaoId);
        Assert.NotEqual(default, versao.DataVersao);

        ambiente.Contexto.ChangeTracker.Clear();
        var doBanco = await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync();

        Assert.Equal(idPerfil, doBanco.Id);
        Assert.NotEqual(carimboAntes, PerfilTagService.CalcularCarimbo(doBanco));
        Assert.Equal(PerfilTagService.CalcularCarimbo(gravado), PerfilTagService.CalcularCarimbo(doBanco));
    }

    [Fact]
    public async Task TreinoSemPeriodo_SemPerfil_CriaOPerfil_ENaoCriaVersao()
    {
        await using var ambiente = await AmbienteComSerieAsync();

        ambiente.Servico.TreinarPerfil(Cliente, Tag);

        Assert.Equal(1, await ambiente.Contexto.PerfisIa.CountAsync());
        Assert.Equal(0, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
    }

    [Fact]
    public async Task DoisTreinos_DuasVersoes_ASegundaGuardaOPrimeiroTreino()
    {
        await using var ambiente = await AmbienteComSerieAsync();
        var (_, carimboOriginal) = await GravarPerfilExistenteAsync(ambiente);

        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        ambiente.Contexto.ChangeTracker.Clear();
        var carimboPrimeiroTreino =
            PerfilTagService.CalcularCarimbo(
                await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync());

        ambiente.Servico.TreinarPerfil(Cliente, Tag, OrigemVersaoPerfil.Retreino24h);

        var versoes =
            await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().OrderBy(v => v.Id).ToListAsync();

        Assert.Equal(2, versoes.Count);
        Assert.Equal(carimboOriginal, PerfilTagService.CalcularCarimbo(versoes[0].ParaPerfil()));
        Assert.Equal(OrigemVersaoPerfil.Treino24h, versoes[0].Origem);
        Assert.Equal(carimboPrimeiroTreino, PerfilTagService.CalcularCarimbo(versoes[1].ParaPerfil()));
        Assert.Equal(OrigemVersaoPerfil.Retreino24h, versoes[1].Origem);
    }

    [Theory]
    [InlineData(OrigemVersaoPerfil.Gravacao)]
    [InlineData(OrigemVersaoPerfil.Restauracao)]
    [InlineData("qualquer")]
    public async Task TreinoSemPeriodo_OrigemQueNaoEDe24h_Lanca_SemBuscarESemGravar(string origem)
    {
        await using var ambiente = await AmbienteComSerieAsync();
        await GravarPerfilExistenteAsync(ambiente);

        Assert.Throws<ArgumentException>(
            () => ambiente.Servico.TreinarPerfil(Cliente, Tag, origem));

        Assert.Equal(0, ambiente.Historico.ChamadasBuscarHistorico);
        Assert.Equal(0, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
    }

    [Fact]
    public async Task TreinoSemPeriodo_HistoricoInsuficiente_Lanca_ENaoCriaVersao()
    {
        await using var ambiente = await Ambiente.CriarAsync();
        var (_, carimboAntes) = await GravarPerfilExistenteAsync(ambiente);

        Assert.Throws<InvalidOperationException>(
            () => ambiente.Servico.TreinarPerfil(Cliente, Tag));

        Assert.Equal(0, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
        Assert.Equal(carimboAntes, await CarimboDoBancoAsync(ambiente));
    }

    [Fact]
    public async Task Controller_TreinarSemPeriodo_GuardaTreino24h_ComAsMesmasChaves()
    {
        await using var ambiente = await AmbienteComSerieAsync();
        await GravarPerfilExistenteAsync(ambiente);
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta =
            Assert.IsType<OkObjectResult>(
                controller.TreinarPerfil(new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag
                }));

        Assert.Equal(
            new[]
            {
                "mensagem", "ClienteId", "TagName", "Media",
                "DesvioPadrao", "Minimo", "Maximo", "Amplitude",
                "PercentualZeros", "VariacaoMedia", "QuantidadePicos",
                "DataTreinamento"
            },
            Chaves(resposta));

        Assert.Equal(
            OrigemVersaoPerfil.Treino24h,
            (await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().SingleAsync()).Origem);
    }

    [Fact]
    public async Task Controller_Retreinar_GuardaRetreino24h_ComAsMesmasChaves()
    {
        await using var ambiente = await AmbienteComSerieAsync();
        await GravarPerfilExistenteAsync(ambiente);
        var controller = new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta =
            Assert.IsType<OkObjectResult>(
                controller.RetreinarPerfil(new TreinarPerfilRequest
                {
                    ClienteId = Cliente,
                    TagName = Tag
                }));

        // Mesmas chaves de antes do D3a.
        Assert.Equal(
            new[]
            {
                "mensagem", "ClienteId", "TagName", "Media",
                "DesvioPadrao", "Minimo", "Maximo", "Amplitude",
                "PercentualZeros", "VariacaoMedia", "QuantidadePicos",
                "TotalRegistrosHistorico", "TotalRegistrosUsados",
                "TotalOutliersRemovidos", "DataTreinamento"
            },
            Chaves(resposta));

        Assert.Equal(
            OrigemVersaoPerfil.Retreino24h,
            (await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().SingleAsync()).Origem);
    }

    // ---------------------------------------------------------------
    // Gravação do simulado
    // ---------------------------------------------------------------

    [Fact]
    public async Task GravacaoSimulada_ComPerfil_GuardaALinhaAnterior_ComPeriodoEId()
    {
        await using var ambiente = await AmbienteComSerieAsync();
        var (idPerfil, carimboAntes) = await GravarPerfilExistenteAsync(ambiente);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.Gravado,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);

        var versao = await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().SingleAsync();

        // A linha ANTERIOR, e não a nova (a cópia vem antes do AtualizarPerfil).
        Assert.Equal(carimboAntes, PerfilTagService.CalcularCarimbo(versao.ParaPerfil()));
        Assert.Equal(idPerfil, versao.PerfilIaId);
        Assert.Equal(OrigemVersaoPerfil.Gravacao, versao.Origem);
        Assert.Equal(Inicio, versao.PeriodoInicio);
        Assert.Equal(Fim, versao.PeriodoFim);
        Assert.Equal(id.ToString(), versao.SimulacaoId);
        Assert.Equal(Agora, versao.DataVersao);
        Assert.NotEqual(carimboAntes, await CarimboDoBancoAsync(ambiente));
    }

    [Fact]
    public async Task GravacaoSimulada_SemPerfil_CriaOPerfil_ENaoCriaVersao()
    {
        await using var ambiente = await AmbienteComSerieAsync();

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.Gravado,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);

        Assert.Equal(1, await ambiente.Contexto.PerfisIa.CountAsync());
        Assert.Equal(0, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
    }

    [Fact]
    public async Task GravacaoSimulada_Recusas_NaoCriamVersao_ENaoMudamOPerfil()
    {
        await using var ambiente = await AmbienteComSerieAsync();
        var (_, carimboAntes) = await GravarPerfilExistenteAsync(ambiente);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        // Id de outra tag (não consome), id desconhecido.
        Assert.Equal(
            GravacaoPerfilSimuladoStatus.SimulacaoDeOutraTag,
            ambiente.Servico.GravarPerfilSimulado(Cliente, "OUTRA", id, Agora).Status);
        Assert.Equal(
            GravacaoPerfilSimuladoStatus.SimulacaoDesconhecidaOuVencida,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, Guid.NewGuid(), Agora).Status);

        Assert.Equal(0, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
        Assert.Equal(carimboAntes, await CarimboDoBancoAsync(ambiente));
    }

    [Fact]
    public async Task GravacaoSimulada_PerfilMudouPeloTreinoDeSempre_409_SoOTreinoCriouVersao()
    {
        await using var ambiente = await AmbienteComSerieAsync();
        await GravarPerfilExistenteAsync(ambiente);

        var id = Guid.Parse(Simular(ambiente.Servico).SimulacaoId!);

        ambiente.Servico.TreinarPerfil(Cliente, Tag);
        var carimboDoTreino = await CarimboDoBancoAsync(ambiente);

        Assert.Equal(
            GravacaoPerfilSimuladoStatus.PerfilAtualMudou,
            ambiente.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora).Status);

        var versao = await ambiente.Contexto.PerfisVersoesIa.AsNoTracking().SingleAsync();
        Assert.Equal(OrigemVersaoPerfil.Treino24h, versao.Origem);
        Assert.Equal(carimboDoTreino, await CarimboDoBancoAsync(ambiente));
    }

    // ---------------------------------------------------------------
    // Lock único
    // ---------------------------------------------------------------

    [Fact]
    public async Task TreinoSemPeriodo_BuscaForaDoLock_EGravaSoDepoisQueOLockLibera()
    {
        var store = new SimulacaoPerfilStore();
        await using var ambiente = await AmbienteComSerieAsync(store);
        await GravarPerfilExistenteAsync(ambiente);

        using var dentro = new ManualResetEventSlim();
        using var liberar = new ManualResetEventSlim();

        // Outra gravação segura o lock.
        var segurando =
            Task.Run(() => store.Sincronizar(() =>
            {
                dentro.Set();
                liberar.Wait(TimeSpan.FromSeconds(30));
                return 0;
            }));

        Assert.True(dentro.Wait(TimeSpan.FromSeconds(10)));

        var treino = Task.Run(() => ambiente.Servico.TreinarPerfil(Cliente, Tag));

        // A busca (Bridge) acontece fora do lock...
        Assert.True(SpinWait.SpinUntil(
            () => ambiente.Historico.ChamadasBuscarHistorico == 1,
            TimeSpan.FromSeconds(10)));

        // ...mas a gravação espera o lock.
        await Task.Delay(TimeSpan.FromMilliseconds(300));
        Assert.False(treino.IsCompleted);

        liberar.Set();
        await segurando;
        await treino.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(1, await ambiente.Contexto.PerfisVersoesIa.CountAsync());
    }

    // ---------------------------------------------------------------
    // Migration T37 não aplicada: falha (500), nada é gravado, log claro
    // ---------------------------------------------------------------

    [Fact]
    public async Task SemTabelaDeVersoes_TreinoSemPeriodo_Lanca_NadaMuda_ELogDizT37()
    {
        await using var banco = await BancoSoAteRc5Async();
        var carimboAntes = banco.CarimboDoBanco();

        var erro =
            Assert.Throws<InvalidOperationException>(
                () => banco.Servico.TreinarPerfil(Cliente, Tag));

        Assert.Contains("T37_AddTagPerfilVersao", erro.Message);
        Assert.Equal(carimboAntes, banco.CarimboDoBanco());
        AssertLogDaT37(banco.Logger);

        // O contexto ficou sem alterações pendentes: um SaveChanges
        // posterior não grava o perfil sem a versão.
        Assert.False(banco.Contexto.ChangeTracker.HasChanges());
        banco.Contexto.SaveChanges();
        Assert.Equal(carimboAntes, banco.CarimboDoBanco());
    }

    [Fact]
    public async Task SemTabelaDeVersoes_GravacaoSimulada_Lanca_NadaMuda_ELogDizT37()
    {
        await using var banco = await BancoSoAteRc5Async();
        var carimboAntes = banco.CarimboDoBanco();

        var id =
            Guid.Parse(
                banco.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora).SimulacaoId!);

        var erro =
            Assert.Throws<InvalidOperationException>(
                () => banco.Servico.GravarPerfilSimulado(Cliente, Tag, id, Agora));

        Assert.Contains("T37_AddTagPerfilVersao", erro.Message);
        Assert.Equal(carimboAntes, banco.CarimboDoBanco());
        AssertLogDaT37(banco.Logger);
        Assert.False(banco.Contexto.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task SemTabelaDeVersoes_PrimeiroTreinoDaTag_GravaNormalmente_PorqueNaoHaVersaoAGuardar()
    {
        // Sem perfil, não há versão a inserir: o treino grava normalmente.
        // Documenta que só a gravação COM perfil anterior depende da T37.
        await using var banco = await BancoSoAteRc5Async(comPerfil: false);

        banco.Servico.TreinarPerfil(Cliente, Tag);

        Assert.NotEqual(PerfilTagService.CarimboSemPerfil, banco.CarimboDoBanco());
        Assert.Empty(banco.Logger.Erros);
    }

    // ---------------------------------------------------------------
    // Detecção
    // ---------------------------------------------------------------

    [Fact]
    public async Task PredictionContextLoader_LeOMesmoPerfil_ComOuSemVersoes()
    {
        await using var ambiente = await AmbienteComSerieAsync();
        await GravarPerfilExistenteAsync(ambiente);

        var loader =
            new PredictionContextLoader(
                ambiente.Contexto,
                new ProcessoAnaliseService(ambiente.Contexto));

        var semVersoes =
            PerfilTagService.CalcularCarimbo(loader.BuscarPerfil(Cliente, Tag));

        // Versões com outro conteúdo (e mais recentes) não mudam o que a
        // predição lê.
        var outro = PerfilComTodasAsColunasDistintas();
        ambiente.Contexto.PerfisVersoesIa.AddRange(
            TagPerfilVersaoIa.CopiarDe(outro, OrigemVersaoPerfil.Gravacao, Inicio, Fim, "x", Agora),
            TagPerfilVersaoIa.CopiarDe(outro, OrigemVersaoPerfil.Treino24h, null, null, null, Agora.AddMinutes(1)));
        await ambiente.Contexto.SaveChangesAsync();
        ambiente.Contexto.ChangeTracker.Clear();

        Assert.Equal(
            semVersoes,
            PerfilTagService.CalcularCarimbo(loader.BuscarPerfil(Cliente, Tag)));
    }

    // ---------------------------------------------------------------

    internal static async Task<Ambiente> AmbienteComSerieAsync(
        SimulacaoPerfilStore? store = null)
    {
        var ambiente = await Ambiente.CriarAsync(simulacoes: store);
        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        return ambiente;
    }

    private static SimulacaoPerfilResultado Simular(PerfilTagService servico) =>
        servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

    internal static async Task<(int Id, string Carimbo)> GravarPerfilExistenteAsync(Ambiente ambiente)
    {
        ambiente.Contexto.PerfisIa.Add(PerfilTagSimulacaoPorPeriodoTests.PerfilExistente());
        await ambiente.Contexto.SaveChangesAsync();
        ambiente.Contexto.ChangeTracker.Clear();

        var doBanco = await ambiente.Contexto.PerfisIa.AsNoTracking().SingleAsync();
        return (doBanco.Id, PerfilTagService.CalcularCarimbo(doBanco));
    }

    internal static async Task<string> CarimboDoBancoAsync(Ambiente ambiente) =>
        PerfilTagService.CalcularCarimbo(
            await ambiente.Contexto.PerfisIa.AsNoTracking().SingleOrDefaultAsync());

    internal static string[] Chaves(OkObjectResult resposta) =>
        JsonSerializer.SerializeToElement(resposta.Value)
            .EnumerateObject()
            .Select(p => p.Name)
            .ToArray();

    private static void AssertLogDaT37(LoggerDeTeste logger)
    {
        var erro = Assert.Single(logger.Erros);
        Assert.Contains("T37_AddTagPerfilVersao", erro);
        Assert.Contains("não foi aplicada", erro);
        Assert.Contains($"{Cliente}/{Tag}", erro);
    }

    internal static TagPerfilIa PerfilComTodasAsColunasDistintas()
    {
        var perfil = new TagPerfilIa();
        var indice = 1;

        foreach (var propriedade in typeof(TagPerfilIa).GetProperties())
        {
            var tipo = Nullable.GetUnderlyingType(propriedade.PropertyType) ?? propriedade.PropertyType;

            object valor = tipo switch
            {
                _ when tipo == typeof(string) => $"valor-{indice}",
                _ when tipo == typeof(double) => indice + 0.125,
                _ when tipo == typeof(int) => indice * 10,
                _ when tipo == typeof(bool) => true,
                _ when tipo == typeof(DateTime) => new DateTime(2026, 1, 1).AddMinutes(indice),
                _ => throw new InvalidOperationException(
                    $"Tipo sem valor no teste da cópia: {tipo}. Acrescente aqui.")
            };

            propriedade.SetValue(perfil, valor);
            indice++;
        }

        return perfil;
    }

    // Banco só até a RC-5 (sem PerfisVersoesIa), como o ia_config.db antes
    // do D3c, com um perfil gravado.
    internal static async Task<BancoSemVersoes> BancoSoAteRc5Async(bool comPerfil = true)
    {
        var conexao = new SqliteConnection("Data Source=:memory:");
        await conexao.OpenAsync();

        var contexto =
            new AppDbContext(
                new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexao).Options);

        contexto.GetService<IMigrator>().Migrate("20261113160248_RC5_AddTagRegimeComponente");

        if (comPerfil)
        {
            contexto.PerfisIa.Add(PerfilTagSimulacaoPorPeriodoTests.PerfilExistente());
            await contexto.SaveChangesAsync();
            contexto.ChangeTracker.Clear();
        }

        var historico = new HistoricoFalso();
        historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var logger = new LoggerDeTeste();

        var servico =
            new PerfilTagService(
                historico,
                contexto,
                new HistoricoLimpezaService(),
                simulacoes: new SimulacaoPerfilStore(),
                logger: logger);

        return new BancoSemVersoes(conexao, contexto, servico, logger);
    }

    internal sealed record BancoSemVersoes(
        SqliteConnection Conexao,
        AppDbContext Contexto,
        PerfilTagService Servico,
        LoggerDeTeste Logger) : IAsyncDisposable
    {
        // Lê por um contexto novo, para ver o que está no banco e não o que
        // está no contexto do serviço.
        public string CarimboDoBanco()
        {
            using var leitura =
                new AppDbContext(
                    new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Conexao).Options);

            return PerfilTagService.CalcularCarimbo(
                leitura.PerfisIa.AsNoTracking().SingleOrDefault());
        }

        public async ValueTask DisposeAsync()
        {
            await Contexto.DisposeAsync();
            await Conexao.DisposeAsync();
        }
    }

    internal sealed class LoggerDeTeste : ILogger<PerfilTagService>
    {
        public List<string> Erros { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Error)
            {
                Erros.Add(formatter(state, exception));
            }
        }
    }
}
