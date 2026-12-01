using System.Text.Json;
using IAApi.Services.AnomalyDetection.Orchestration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IAApi.Tests.CadastroTag;

/// <summary>
/// Apagar, desativar e reativar a tag (Docs/CONTRATO_TELAS_DEMO.md, D). Offline: banco SQLite em memória
/// com as migrations.
/// </summary>
public sealed class RemocaoTagTests
{
    private const string Cli = "CLI";
    private const string Tag = "CLI.ALVO";
    private const string Outra = "CLI.OUTRA";

    /// <summary>Tipo esperado na lista, nome do caso e o que gravar.</summary>
    private static readonly (string Tipo, string Caso, Action<AppDbContext, string> Gravar)[] Usos =
    [
        ("perfil", "", (c, cli) => c.Add(new TagPerfilIa { ClienteId = cli, TagName = Tag })),
        ("perfilVersao", "", (c, cli) => c.Add(new TagPerfilVersaoIa { ClienteId = cli, TagName = Tag })),
        ("modelo", "", (c, cli) => c.Add(new ModeloTagIaStatus { ClienteId = cli, TagName = Tag, TipoModelo = "m" })),
        ("janelaTreinamento", "", (c, cli) => c.Add(new JanelaTreinamentoTagIa { ClienteId = cli, TagName = Tag })),
        ("comportamento", "", (c, cli) => c.Add(new TagComportamentoIa { ClienteId = cli, TagName = Tag, Codigo = "B" })),
        ("contadorVida", "", (c, cli) => c.Add(new TagContadorVidaIa { ClienteId = cli, TagName = Tag, AvancoEsperadoPorMinuto = 1 })),
        ("estadoEquipamento", "", (c, cli) => c.Add(new TagEstadoEquipamentoIa
            { ClienteId = cli, TagName = Tag, EstadosAnomalos = "3", EquipamentoIa = new EquipamentoIa { ClienteId = cli, Nome = "E" } })),
        ("faixaValida", "", (c, cli) => c.Add(new TagFaixaValidaIa { ClienteId = cli, TagName = Tag, Minimo = 0, Maximo = 1 })),
        ("faixaValida", "inativa", (c, cli) => c.Add(new TagFaixaValidaIa { ClienteId = cli, TagName = Tag, Minimo = 0, Maximo = 1, Ativo = false })),
        ("valorCongelado", "", (c, cli) => c.Add(new TagValorCongeladoIa { ClienteId = cli, TagName = Tag })),
        ("somenteEvidenciaIndependente", "", (c, cli) =>
            c.TagsIaConfig.Local.Single(x => x.ClienteId == cli && x.TagName == Tag).SomenteEvidenciaIndependente = true),
        ("balancoMassa", "", (c, cli) => c.Add(Balanco(cli, Tag, Outra + "=1"))),
        ("balancoMassa", "vazão de outra", (c, cli) => c.Add(Balanco(cli, Outra, $"CLI.X=1;{Tag}=-1"))),
        ("regime", "", (c, cli) => c.Add(new TagRegimeOperacionalIa { ClienteId = cli, TagName = Tag, TagRegime = Outra })),
        ("regime", "estado de outra", (c, cli) => c.Add(new TagRegimeOperacionalIa { ClienteId = cli, TagName = Outra, TagRegime = Tag })),
        ("regime", "componente de outra", (c, cli) =>
        {
            var regime = new TagRegimeOperacionalIa { ClienteId = cli, TagName = Outra, TagRegime = "CLI.X" };
            c.Add(regime);
            c.SaveChanges();
            c.Add(new TagRegimeComponenteIa { ConfiguracaoId = regime.Id, Ordem = 2, TagRegime = Tag });
        }),
        ("relacao", "", (c, cli) => c.Add(Relacao(cli, Tag, Outra + "=1"))),
        ("relacao", "entrada de outra", (c, cli) => c.Add(Relacao(cli, Outra, Tag + "^2=0.5"))),
        ("relacao", "condição de outra", (c, cli) => c.Add(Relacao(cli, Outra, "CLI.X=1", Tag + "=0"))),
        ("relacaoVersao", "", (c, cli) => c.Add(new TagRelacaoVersaoIa { ClienteId = cli, TagName = Tag, Nome = "r", Entradas = "CLI.X=1" })),
        ("contexto", "", (c, cli) => c.Add(new TagContextoIa { ClienteId = cli, TagName = Tag })),
        ("dependencia", "", (c, cli) => c.Add(new TagDependenciaIa { ClienteId = cli, TagName = Tag, TagDependente = Outra })),
        ("dependencia", "de outra", (c, cli) => c.Add(new TagDependenciaIa { ClienteId = cli, TagName = Outra, TagDependente = Tag })),
        ("equipamento", "", (c, cli) => c.Add(new EquipamentoTagIa
            { ClienteId = cli, TagName = Tag, EquipamentoIa = new EquipamentoIa { ClienteId = cli, Nome = "E" } })),
        ("processo", "", (c, cli) => c.Add(new ProcessoTagIa
            { ClienteId = cli, TagName = Tag, ProcessoIa = new ProcessoIa { ClienteId = cli, Nome = "P" } })),
        ("grupo", "", (c, cli) => c.Add(new GrupoAnaliseTagIa { TagName = Tag, Grupo = new GrupoAnaliseIa { ClienteId = cli, Nome = "G" } })),
        ("anomalia", "", (c, cli) => c.Add(new AnomaliaDetectada { ClienteId = cli, TagName = Tag, EhAnomalia = true })),
        ("leitura", "", (c, cli) => c.Add(new AnomaliaDetectada { ClienteId = cli, TagName = Tag, EhAnomalia = false })),
        ("feedback", "", (c, cli) => c.Add(new FeedbackAnomaliaIa { ClienteId = cli, TagName = Tag, AnomaliaId = 1 }))
    ];

    public static TheoryData<int, string> Casos()
    {
        var dados = new TheoryData<int, string>();
        for (var i = 0; i < Usos.Length; i++) dados.Add(i, $"{Usos[i].Tipo} {Usos[i].Caso}".Trim());
        return dados;
    }

    [Fact]
    public async Task SemNadaLigado_ApagaSoEla()
    {
        await using var amb = await Ambiente.CriarAsync();

        // O cliente vale sem diferenciar maiúsculas.
        Assert.IsType<OkObjectResult>(await amb.Controller().Remover("cli", Tag));

        Assert.Equal([Tag, Outra], await amb.CadastradasAsync());
        Assert.Equal("CLI2", (await amb.Contexto.TagsIaConfig.SingleAsync(x => x.TagName == Tag)).ClienteId);
    }

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task ComUmItem_409_ListaOItem_ENadaMuda(int indice, string caso)
    {
        await using var amb = await Ambiente.CriarAsync();
        Usos[indice].Gravar(amb.Contexto, Cli);
        await amb.Contexto.SaveChangesAsync();

        var conflito = Assert.IsType<ConflictObjectResult>(await amb.Controller().Remover(Cli, Tag));

        var corpo = Json(conflito.Value);
        Assert.Equal("tag_em_uso", corpo.GetProperty("motivo").GetString());
        Assert.NotEmpty(corpo.GetProperty("erro").GetString()!);
        var item = Assert.Single(corpo.GetProperty("itens").EnumerateArray());
        Assert.True(Usos[indice].Tipo == item.GetProperty("tipo").GetString(), caso);
        Assert.Equal(1, item.GetProperty("quantidade").GetInt32());
        Assert.NotEmpty(item.GetProperty("frase").GetString()!);
        Assert.Equal([Tag, Tag, Outra], await amb.CadastradasAsync());
    }

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task ItemDeOutroCliente_NaoBloqueia(int indice, string caso)
    {
        await using var amb = await Ambiente.CriarAsync();
        Usos[indice].Gravar(amb.Contexto, "CLI2");
        await amb.Contexto.SaveChangesAsync();

        Assert.True(await amb.Controller().Remover(Cli, Tag) is OkObjectResult, caso);
    }

    [Fact]
    public async Task VariosItens_VemTodos_ComAsTagsQueAUsam()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.AddRange(
            new TagPerfilIa { ClienteId = Cli, TagName = Tag },
            Relacao(Cli, Tag, Outra + "=1"), Relacao(Cli, "CLI.B", Tag + "=1"), Relacao(Cli, "CLI.A", Tag + "=1"),
            new AnomaliaDetectada { ClienteId = Cli, TagName = Tag, EhAnomalia = true },
            new AnomaliaDetectada { ClienteId = Cli, TagName = Tag, EhAnomalia = true });
        await amb.Contexto.SaveChangesAsync();

        Assert.Equal(
            [
                new("perfil", 1, "Perfil treinado"), new("relacao", 1, "1 relação entre tags"),
                new("relacao", 2, "Usada na relação de CLI.A, CLI.B"), new("anomalia", 2, "2 anomalias registradas")
            ],
            await UsoDaTag.ListarAsync(amb.Contexto, Cli, Tag));
    }

    [Fact]
    public async Task NaoCadastrada_404()
    {
        await using var amb = await Ambiente.CriarAsync();

        var resposta = Assert.IsType<NotFoundObjectResult>(await amb.Controller().Remover(Cli, "CLI.NAO_EXISTE"));

        Assert.Equal("tag_nao_cadastrada", Json(resposta.Value).GetProperty("motivo").GetString());
        Assert.Equal(3, await amb.Contexto.TagsIaConfig.CountAsync());
    }

    /// <summary>Tabela nova com TagName: entra no UsoDaTag (e aqui) ou a tag apagada deixa linha solta.</summary>
    [Fact]
    public async Task TodaTabelaComTag_EstaNaConferencia()
    {
        await using var amb = await Ambiente.CriarAsync();
        // O cadastro é a própria linha apagada; o detalhe técnico só existe com a anomalia dele.
        var fora = new[] { typeof(TagIaConfig), typeof(AnomaliaDetalheTecnicoIa) };
        var cobertas = new HashSet<Type>();
        foreach (var uso in Usos)
        {
            amb.Contexto.ChangeTracker.Clear();
            await amb.Contexto.TagsIaConfig.LoadAsync();
            uso.Gravar(amb.Contexto, Cli);
            cobertas.UnionWith(amb.Contexto.ChangeTracker.Entries().Select(e => e.Metadata.ClrType));
        }

        var semConferencia = amb.Contexto.Model.GetEntityTypes()
            .Where(e => e.FindProperty("TagName") is not null && !fora.Contains(e.ClrType) && !cobertas.Contains(e.ClrType))
            .Select(e => e.ClrType.Name);

        Assert.Empty(semConferencia);
    }

    [Fact]
    public async Task DesativarEReativar_PeloConfigurar_MudaSoAIa_EGuardaOHistorico()
    {
        await using var amb = await Ambiente.CriarAsync();
        var c = amb.Contexto;
        var linha = await c.TagsIaConfig.SingleAsync(x => x.ClienteId == Cli && x.TagName == Tag);
        linha.SomenteEvidenciaIndependente = true;
        c.AddRange(
            new TagPerfilIa { ClienteId = Cli, TagName = Tag }, new TagContextoIa { ClienteId = Cli, TagName = Tag },
            new AnomaliaDetectada { ClienteId = Cli, TagName = Tag, EhAnomalia = true });
        await c.SaveChangesAsync();
        var loader = new PredictionContextLoader(c, new ProcessoAnaliseService(c));
        var uso = await UsoDaTag.ListarAsync(c, Cli, Tag);

        foreach (var ativa in new[] { false, true })
        {
            Assert.IsType<OkObjectResult>(amb.Controller().ConfigurarTag(new TagIaConfig { ClienteId = Cli, TagName = Tag, IaAtiva = ativa }));
            c.ChangeTracker.Clear();

            var depois = await c.TagsIaConfig.SingleAsync(x => x.ClienteId == Cli && x.TagName == Tag);
            Assert.Equal((ativa, true, linha.DataConfiguracao), (depois.IaAtiva, depois.SomenteEvidenciaIndependente, depois.DataConfiguracao));
            // Desativada, a predição não encontra configuração ativa.
            Assert.Equal(ativa, loader.BuscarConfiguracaoAtiva(Cli, Tag) is not null);
            Assert.NotNull(loader.BuscarPerfil(Cli, Tag));
            Assert.Equal(uso, await UsoDaTag.ListarAsync(c, Cli, Tag));
            Assert.All(await c.TagsIaConfig.Where(x => x.ClienteId != Cli || x.TagName != Tag).ToListAsync(), x => Assert.True(x.IaAtiva));
        }
        Assert.Equal(3, await c.TagsIaConfig.CountAsync());
    }

    [Fact]
    public async Task ListaDeTags_TagDesativada_VemComoInativa()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.AddRange(
            new TagPerfilIa { ClienteId = Cli, TagName = Tag }, new TagPerfilIa { ClienteId = Cli, TagName = Outra },
            new TagPerfilIa { ClienteId = "CLI2", TagName = Tag });
        await amb.Contexto.SaveChangesAsync();
        List<(string?, string?, bool)> Lista() => Json(Assert.IsType<OkObjectResult>(
                new PerfilTagController(null!, amb.Contexto).ListarTagsVisaoCliente()).Value).EnumerateArray()
            .Select(t => (t.GetProperty("clienteId").GetString(), t.GetProperty("tagName").GetString(), t.GetProperty("monitoramentoIa").GetBoolean()))
            .ToList();
        Assert.All(Lista(), t => Assert.True(t.Item3));

        amb.Controller().ConfigurarTag(new TagIaConfig { ClienteId = Cli, TagName = Tag, IaAtiva = false });

        Assert.Equal((Cli, Tag, false), Assert.Single(Lista(), t => !t.Item3));
    }

    private static TagBalancoMassaIa Balanco(string cliente, string tag, string fluxos) => new()
        { ClienteId = cliente, TagName = tag, Fluxos = fluxos, Coeficiente = 1, ToleranciaDeficit = 1 };

    private static TagRelacaoIa Relacao(string cliente, string tag, string entradas, string? condicao = null) => new()
    {
        ClienteId = cliente, TagName = tag, Nome = "r", Entradas = entradas, CondicaoEstado = condicao,
        Sigma1Minuto = 1, ToleranciaDesvio = 1, Multiplicador = 6
    };

    private static JsonElement Json(object? valor) =>
        JsonSerializer.SerializeToElement(valor, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private sealed class Ambiente : IAsyncDisposable
    {
        private SqliteConnection _conexao = null!;

        public AppDbContext Contexto { get; private set; } = null!;

        public static async Task<Ambiente> CriarAsync()
        {
            var amb = new Ambiente { _conexao = new SqliteConnection("Data Source=:memory:") };
            await amb._conexao.OpenAsync();
            amb.Contexto = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(amb._conexao).Options);
            await amb.Contexto.Database.MigrateAsync();
            amb.Contexto.TagsIaConfig.AddRange(
                new TagIaConfig { ClienteId = Cli, TagName = Tag }, new TagIaConfig { ClienteId = Cli, TagName = Outra },
                new TagIaConfig { ClienteId = "CLI2", TagName = Tag });
            await amb.Contexto.SaveChangesAsync();
            return amb;
        }

        public TagConfigController Controller() => new(Contexto);

        public async Task<List<string>> CadastradasAsync()
        {
            Contexto.ChangeTracker.Clear();
            return (await Contexto.TagsIaConfig.Select(x => x.TagName).ToListAsync()).Order(StringComparer.Ordinal).ToList();
        }

        public async ValueTask DisposeAsync()
        {
            await Contexto.DisposeAsync();
            await _conexao.DisposeAsync();
        }
    }
}
