using System.Text.Json;
using IAApi.Services.AnomalyDetection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace IAApi.Tests;

// BACKLOG 24 (b), 07/12/2026: seção estadosRegime da simulação do treino.
// Tudo offline: SQLite em memória e histórico falso por tag. Não toca o Bridge.
//
// Período de 24 h (1 ponto por minuto) da TAG24, com o regime da TAG24
// (TAG42 + TAG43 + TAG46, mapas do PK2, lag 0, tolerância 2):
//   A = TAG42=2|TAG43=0|TAG46=450: minutos 0..599 e 1220..1439 (820), valor ~45, 1 pico de 450;
//   B = TAG42=0|TAG43=2|TAG46=380: minutos 600..1199, valor ~38; TAG46 sem leitura em 700..709;
//   C = TAG42=2|TAG43=2|TAG46=450: minutos 1200..1219 (20 < 30), valor ~50.
public sealed class PerfilTagEstadosRegimeTests
{
    private const string Cliente = "PK2";
    private const string Tag = "TAG24";

    private static readonly DateTime Inicio = new(2026, 11, 12, 15, 0, 0);
    private static readonly DateTime Fim = Inicio.AddHours(24);
    private static readonly DateTime Agora = new(2026, 11, 17, 12, 0, 0);

    private const string ChaveA = "TAG42=2|TAG43=0|TAG46=450";
    private const string ChaveB = "TAG42=0|TAG43=2|TAG46=380";
    private const string ChaveC = "TAG42=2|TAG43=2|TAG46=450";

    private static char Estado(int minuto) =>
        minuto < 600 ? 'A' : minuto < 1200 ? 'B' : minuto < 1220 ? 'C' : 'A';

    private static HistoricoPorTag CriarHistorico()
    {
        var h = new HistoricoPorTag();
        for (var i = 0; i < 1440; i++)
        {
            var t = Inicio.AddMinutes(i);
            var e = Estado(i);
            var baseValor = e == 'A' ? 45.0 : e == 'B' ? 38.0 : 50.0;
            h.Add(Tag, t, i == 100 ? 450 : baseValor + (i % 5) * 0.1);
            h.Add("TAG42", t, e == 'B' ? 0 : 2);
            h.Add("TAG43", t, e == 'A' ? 0 : 2);
            if (i is < 700 or >= 710)
                h.Add("TAG46", t, e == 'B' ? 380 : 450);
        }

        return h;
    }

    [Fact]
    public async Task Simular_RegimeCombinado_EstadosComMinutosFaixaIqrEAvisos()
    {
        await using var amb = await Amb.CriarAsync(comRegime: true, combinado: true);

        var r = amb.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        Assert.Empty(r.Bloqueios);
        var e = r.EstadosRegime!;
        Assert.Null(e.Erro);
        Assert.Equal(["TAG42", "TAG43", "TAG46"], e.Componentes);
        Assert.Equal(30, e.MinimoAmostrasPorRegime);
        // TAG46 sem leitura em 700..709: 700 e 701 aceitam a leitura de 699 (tolerância 2); 702..709 ficam sem estado.
        Assert.Equal(8, e.PontosSemEstado);
        Assert.Equal([ChaveA, ChaveB, ChaveC], e.Estados.Select(x => x.Chave));
        Assert.Equal([820, 592, 20], e.Estados.Select(x => x.Pontos));
        Assert.Equal([820, 592, 20], e.Estados.Select(x => x.Minutos));

        var a = e.Estados[0];
        Assert.Equal(45.0, a.P5!.Value, 3);
        Assert.Equal(45.2, a.Mediana!.Value, 3);
        Assert.Equal(45.4, a.P95!.Value, 3);
        Assert.True(a.PontosRemovidosIqr >= 1);   // o pico de 450
        Assert.Empty(a.Avisos);

        var b = e.Estados[1];
        Assert.Equal(38.2, b.Mediana!.Value, 3);
        Assert.Equal(0, b.PontosRemovidosIqr);

        var c = e.Estados[2];
        Assert.Equal(50.0, c.P5!.Value, 3);
        var aviso = Assert.Single(c.Avisos);
        Assert.Equal((EstadosRegimeTreino.AvisoPoucasAmostras, ChaveC, (double?)20, (double?)30), (aviso.Codigo, aviso.Chave, aviso.Valor, aviso.Limite));

        // 8 combinações pelos mapas; 3 aparecem.
        Assert.Equal(5, e.Avisos.Count);
        Assert.All(e.Avisos, x => Assert.Equal(EstadosRegimeTreino.AvisoEstadoAusente, x.Codigo));
        // A chave vem em campo próprio (a tela não precisa tirá-la da mensagem).
        Assert.Equal(
            ["TAG42=0|TAG43=0|TAG46=380", "TAG42=0|TAG43=0|TAG46=450", "TAG42=0|TAG43=2|TAG46=450",
             "TAG42=2|TAG43=0|TAG46=380", "TAG42=2|TAG43=2|TAG46=380"],
            e.Avisos.Select(x => x.Chave).Order(StringComparer.Ordinal));
        Assert.All(e.Avisos, x => Assert.Contains(x.Chave, x.Mensagem));
        Assert.DoesNotContain(e.Avisos, x => x.Chave is ChaveA or ChaveB or ChaveC);
    }

    [Fact]
    public async Task Simular_RegimeCombinadoDesligado_UmComponenteSemMapa_SemListaDeEsperados()
    {
        await using var amb = await Amb.CriarAsync(comRegime: true, combinado: false);

        var e = amb.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora).EstadosRegime!;

        Assert.Null(e.Erro);
        Assert.Equal(["TAG42"], e.Componentes);
        Assert.Equal(0, e.PontosSemEstado);
        Assert.Equal(["TAG42=2", "TAG42=0"], e.Estados.Select(x => x.Chave));
        Assert.Equal([840, 600], e.Estados.Select(x => x.Pontos));
        Assert.Empty(e.Avisos);
    }

    [Fact]
    public async Task Simular_NaoMudaCandidatoNemCarimbo_ComESemRegime_ESemAvisoNovoNaListaPrincipal()
    {
        await using var semRegime = await Amb.CriarAsync(comRegime: false, combinado: true);
        await using var comRegime = await Amb.CriarAsync(comRegime: true, combinado: true);

        var s = semRegime.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);
        var c = comRegime.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        Assert.Null(s.EstadosRegime);
        Assert.NotNull(c.EstadosRegime);
        // DataTreinamento é a hora do relógio em cada simulação; o resto do candidato tem de ser igual.
        c.Candidato!.DataTreinamento = s.Candidato!.DataTreinamento;
        Assert.Equal(JsonSerializer.Serialize(s.Candidato), JsonSerializer.Serialize(c.Candidato));
        Assert.Equal((s.PontosRecebidos, s.PontosUsados, s.PontosRemovidos), (c.PontosRecebidos, c.PontosUsados, c.PontosRemovidos));
        Assert.Equal(s.CarimboPerfilAtual, c.CarimboPerfilAtual);
        Assert.Equal(
            s.Avisos.Select(x => x.Codigo),
            c.Avisos.Select(x => x.Codigo));
        Assert.DoesNotContain(
            c.Avisos.Concat(c.Informacoes),
            x => x.Codigo is EstadosRegimeTreino.AvisoPoucasAmostras or EstadosRegimeTreino.AvisoEstadoAusente);
    }

    [Fact]
    public async Task Simular_TagDeRegimeProibida_NemConsulta_ErroNaSecao_SimulacaoNormal()
    {
        var proibidas = new OperationalRegimeForbiddenTagsOptions
        {
            TagsProibidasPorCliente = new Dictionary<string, List<string>> { ["PK2"] = ["TAG43"] }
        };
        await using var amb = await Amb.CriarAsync(comRegime: true, combinado: true, proibidas);

        var r = amb.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        Assert.Empty(r.Bloqueios);
        Assert.NotNull(r.Candidato);
        Assert.Contains("TAG43", r.EstadosRegime!.Erro);
        Assert.Empty(r.EstadosRegime.Estados);
        Assert.Equal(0, amb.Historico.ConsultasDe("TAG42") + amb.Historico.ConsultasDe("TAG43") + amb.Historico.ConsultasDe("TAG46"));
    }

    [Fact]
    public async Task Simular_FalhaAoLerATagDeRegime_ErroNaSecao_SimulacaoNormal()
    {
        await using var amb = await Amb.CriarAsync(comRegime: true, combinado: true);
        amb.Historico.Falhar = "TAG46";

        var r = amb.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        Assert.Empty(r.Bloqueios);
        Assert.NotNull(r.SimulacaoId);
        Assert.Contains("TAG46", r.EstadosRegime!.Erro);
        Assert.Empty(r.EstadosRegime.Estados);
        Assert.Empty(r.EstadosRegime.Avisos);
    }

    [Fact]
    public async Task Simular_RegimeDesativado_SemSecao()
    {
        await using var amb = await Amb.CriarAsync(comRegime: true, combinado: true);
        var cfg = await amb.Contexto.TagsRegimesOperacionaisIa.SingleAsync();
        cfg.Ativo = false;
        await amb.Contexto.SaveChangesAsync();

        Assert.Null(amb.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora).EstadosRegime);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(650)]
    [InlineData(1210)]
    [InlineData(1300)]
    public async Task Classificar_IgualAoResolveDaDeteccao_NoEstadoAtual(int minutoAtual)
    {
        // A mesma regra de alinhamento e de estado da detecção: no instante T, os pontos que o Resolve
        // seleciona são os que a classificação põe na chave do estado atual.
        await using var amb = await Amb.CriarAsync(comRegime: true, combinado: true);
        var cfg = await amb.Contexto.TagsRegimesOperacionaisIa.AsNoTracking().SingleAsync();
        var comps = await amb.Contexto.TagsRegimesComponentesIa.AsNoTracking().OrderBy(x => x.Ordem).ToListAsync();
        var agora = Inicio.AddMinutes(minutoAtual);
        var alvo = amb.Historico.Pontos(Tag, Inicio, agora.AddMinutes(-1));
        var series = new[] { "TAG42", "TAG43", "TAG46" }
            .Select(t => (IReadOnlyList<HistoricoDetectorPoint>)amb.Historico.Pontos(t, Inicio.AddMinutes(-2), agora))
            .ToList();
        var resolver = new OperationalRegimeHistoryResolver();

        var resolve = resolver.Resolve(cfg, comps, alvo, series, agora);
        var classif = resolver.ClassificarPontos(cfg, comps, alvo, series);

        Assert.NotNull(resolve.CurrentRegimeKey);
        Assert.Equal(
            resolve.SelectedSamples,
            classif.Pontos.Count(p => p.Chave == resolve.CurrentRegimeKey));
        Assert.Equal(resolve.AlignedSamples, classif.Pontos.Count(p => p.Chave is not null));
        if (resolve.Applied)
            Assert.Equal(
                resolve.History.Select(p => p.DataHora),
                classif.Pontos.Where(p => p.Chave == resolve.CurrentRegimeKey).Select(p => p.Ponto.DataHora));
    }

    [Theory]
    [InlineData(0.05, 1.2)]
    [InlineData(0.5, 3.0)]
    [InlineData(0.95, 4.8)]
    public void Percentil_InterpolacaoLinear(double q, double esperado) =>
        Assert.Equal(esperado, EstadosRegimeTreino.Percentil([1, 2, 3, 4, 5], q)!.Value, 9);

    // ------------------------------------------------------------------

    private sealed class Amb : IAsyncDisposable
    {
        private readonly SqliteConnection _conexao;

        private Amb(SqliteConnection conexao, AppDbContext contexto, HistoricoPorTag historico, PerfilTagService servico)
        {
            _conexao = conexao;
            Contexto = contexto;
            Historico = historico;
            Servico = servico;
        }

        public AppDbContext Contexto { get; }
        public HistoricoPorTag Historico { get; }
        public PerfilTagService Servico { get; }

        public static async Task<Amb> CriarAsync(
            bool comRegime, bool combinado, OperationalRegimeForbiddenTagsOptions? proibidas = null)
        {
            var conexao = new SqliteConnection("Data Source=:memory:");
            await conexao.OpenAsync();
            var contexto = new AppDbContext(
                new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexao).Options);
            await contexto.Database.EnsureCreatedAsync();

            if (comRegime)
            {
                var cfg = new TagRegimeOperacionalIa
                {
                    ClienteId = Cliente, TagName = Tag, TagRegime = "TAG42", MapaEstados = "2:2;*:0", Ativo = true,
                    LagMinutos = 0, ToleranciaAlinhamentoMinutos = 2, ToleranciaEstado = 0.001, MinimoAmostrasPorRegime = 30
                };
                contexto.TagsRegimesOperacionaisIa.Add(cfg);
                await contexto.SaveChangesAsync();
                contexto.TagsRegimesComponentesIa.AddRange(
                    new TagRegimeComponenteIa { ConfiguracaoId = cfg.Id, Ordem = 3, TagRegime = "TAG46", MapaEstados = "380:380;*:450" },
                    new TagRegimeComponenteIa { ConfiguracaoId = cfg.Id, Ordem = 2, TagRegime = "TAG43", MapaEstados = "2:2;*:0" });
                await contexto.SaveChangesAsync();
                contexto.ChangeTracker.Clear();
            }

            var historico = CriarHistorico();
            var servico = new PerfilTagService(
                historico,
                contexto,
                new HistoricoLimpezaService(),
                regimeCombinado: Options.Create(new RegimeCombinadoOptions { Habilitado = combinado }),
                regimesProibidos: Options.Create(proibidas ?? new OperationalRegimeForbiddenTagsOptions()));

            return new Amb(conexao, contexto, historico, servico);
        }

        public async ValueTask DisposeAsync()
        {
            await Contexto.DisposeAsync();
            await _conexao.DisposeAsync();
        }
    }

    // Imita o Bridge por tag: início e fim inclusivos; erro sem pontos ou na tag de Falhar.
    private sealed class HistoricoPorTag : IHistoricoService
    {
        private readonly Dictionary<string, List<LeituraBruta>> _porTag = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _consultas = new(StringComparer.OrdinalIgnoreCase);

        public string? Falhar { get; set; }

        public void Add(string tag, DateTime t, double v)
        {
            if (!_porTag.TryGetValue(tag, out var lista))
                _porTag[tag] = lista = [];
            lista.Add(new LeituraBruta { DataHora = t, Valor = (float)v });
        }

        public int ConsultasDe(string tag) => _consultas.GetValueOrDefault(tag);

        public List<HistoricoDetectorPoint> Pontos(string tag, DateTime inicio, DateTime fim) =>
            _porTag[tag]
                .Where(l => l.DataHora >= inicio && l.DataHora <= fim)
                .Select(l => new HistoricoDetectorPoint { DataHora = l.DataHora, Valor = l.Valor })
                .ToList();

        public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) =>
            [.. _porTag.GetValueOrDefault(tagName) ?? []];

        public List<LeituraBruta> BuscarHistoricoPorPeriodo(string clienteId, string tagName, DateTime inicio, DateTime fim)
        {
            _consultas[tagName] = ConsultasDe(tagName) + 1;
            if (string.Equals(tagName, Falhar, StringComparison.OrdinalIgnoreCase))
                throw new TimeoutException($"Tempo limite ao consultar {tagName}.");
            var r = (_porTag.GetValueOrDefault(tagName) ?? [])
                .Where(l => l.DataHora >= inicio && l.DataHora <= fim)
                .ToList();
            if (r.Count == 0)
                throw new InvalidOperationException("Nenhuma leitura foi encontrada.");
            return r;
        }
    }
}
