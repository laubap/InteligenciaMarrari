using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using static IAApi.Tests.RelacaoTags.SeriesSinteticas;
using S = RelacaoTagsCalibracaoService;

namespace IAApi.Tests.RelacaoTags;

// T45.4b: campo tag nos avisos por tag da prévia da relação e rota das tags
// de estado já cadastradas. Offline: SQLite em memória e histórico falso;
// nada de Bridge nem banco real; nomes fictícios.
public sealed class RelacaoTagsAvisosETagsEstadoTests
{
    private static readonly DateTime Inicio = new(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified);
    private const int Minutos = 1440;
    private static readonly DateTime Fim = Inicio.AddMinutes(Minutos);
    private static readonly DateTime Agora = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Unspecified);
    private const string Cliente = RelacaoTagsAmbiente.Cliente;

    // ------------------------------------------------------------------
    // Campo tag nos avisos
    // ------------------------------------------------------------------

    [Fact]
    public async Task Avisos_BuracoECongelado_TemTag_CodigoEMensagemSemMudanca()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        var a = amb.Historico.BuscarHistoricoPorPeriodo("", EntradaA, Inicio, Fim);
        amb.Historico.Definir(EntradaA, a.Where((_, i) => i is < 500 or >= 520));
        var b = amb.Historico.BuscarHistoricoPorPeriodo("", EntradaB, Inicio, Fim);
        amb.Historico.Definir(EntradaB, b.Select((l, i) =>
            new LeituraBruta { DataHora = l.DataHora, Valor = i is >= 800 and < 820 ? 401f : l.Valor }));

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        var buraco = Assert.Single(r.Avisos, x => x.Codigo == "buraco");
        Assert.Equal(EntradaA, buraco.Tag);
        Assert.StartsWith(EntradaA + ": maior trecho sem leitura de 20 min;", buraco.Mensagem);
        Assert.Equal(20, buraco.Valor);
        Assert.Equal(15, buraco.Limite);
        var congelado = Assert.Single(r.Avisos, x => x.Codigo == "valor_congelado");
        Assert.Equal(EntradaB, congelado.Tag);
        Assert.StartsWith(EntradaB + ": valor constante não nulo por 20 min seguidos", congelado.Mensagem);
        Assert.Equal(20, congelado.Valor);
    }

    [Fact]
    public async Task Avisos_BuracoNaTagDaCondicao_TemATagDaCondicao()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos);
        amb.Historico.Definir(Estado1, Inicio,
            Enumerable.Range(0, Minutos).Select(i => i is >= 600 and < 630 ? null : (double?)2).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Fim, condicao: [(Estado1, 2)]), Agora);

        Assert.Empty(r.Bloqueios);
        var buraco = Assert.Single(r.Avisos, x => x.Codigo == "buraco");
        Assert.Equal(Estado1, buraco.Tag);
        Assert.StartsWith(Estado1 + ":", buraco.Mensagem);
        Assert.DoesNotContain(r.Avisos, x => x.Codigo == "valor_congelado");
    }

    [Fact]
    public async Task Avisos_QueNaoSaoDeUmaTag_TemTagNula()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos, amplitudeRuido: 400);
        amb.Historico.Definir(Estado1, Inicio,
            Enumerable.Range(0, Minutos).Select(i => (double?)(i < 1000 ? 2 : 0)).ToList());
        await CriarEstadoEquipamentoAsync(amb, Estado1, "Bomba fictícia", ativo: true);
        amb.Contexto.AnomaliasDetectadas.Add(new AnomaliaDetectada
        {
            ClienteId = Cliente,
            TagName = Prevista,
            EhAnomalia = true,
            DataDeteccao = Inicio.AddMinutes(100)
        });
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.ChangeTracker.Clear();

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);

        Assert.Empty(r.Bloqueios);
        foreach (var codigo in new[] { S.AvisoR2Baixo, S.AvisoAnomaliasNoPeriodo, S.AvisoEstadosMisturados })
            Assert.Null(Assert.Single(r.Avisos, x => x.Codigo == codigo).Tag);
        Assert.All(r.Avisos.Where(x => x.Codigo is not ("buraco" or "valor_congelado")), x => Assert.Null(x.Tag));
    }

    [Fact]
    public async Task Avisos_Json_TemCampoTag_NuloQuandoNaoEDeUmaTag_PerfilSemOCampo()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Preencher(amb.Historico, Inicio, Minutos, amplitudeRuido: 400);
        var a = amb.Historico.BuscarHistoricoPorPeriodo("", EntradaA, Inicio, Fim);
        amb.Historico.Definir(EntradaA, a.Where((_, i) => i is < 500 or >= 520));

        var r = amb.Servico.Simular(Pedido(Inicio, Fim), Agora);
        using var json = JsonDocument.Parse(
            JsonSerializer.Serialize(r, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var avisos = json.RootElement.GetProperty("avisos").EnumerateArray().ToList();

        var buraco = Assert.Single(avisos, x => x.GetProperty("codigo").GetString() == "buraco");
        Assert.Equal(EntradaA, buraco.GetProperty("tag").GetString());
        var r2 = Assert.Single(avisos, x => x.GetProperty("codigo").GetString() == S.AvisoR2Baixo);
        Assert.Equal(JsonValueKind.Null, r2.GetProperty("tag").ValueKind);
        Assert.Equal(
            ["codigo", "mensagem", "valor", "limite", "tag"],
            buraco.EnumerateObject().Select(p => p.Name));

        // O formato do perfil (D2b-2), dos bloqueios e das informações não muda.
        Assert.Null(typeof(AvisoTreinoPerfil).GetProperty("Tag"));
        Assert.Equal(typeof(List<AvisoTreinoPerfil>),
            typeof(SimulacaoRelacaoResultado).GetProperty(nameof(SimulacaoRelacaoResultado.Bloqueios))!.PropertyType);
        Assert.Equal(typeof(List<AvisoTreinoPerfil>),
            typeof(SimulacaoRelacaoResultado).GetProperty(nameof(SimulacaoRelacaoResultado.Informacoes))!.PropertyType);
    }

    // ------------------------------------------------------------------
    // Rota das tags de estado
    // ------------------------------------------------------------------

    [Fact]
    public async Task TagsEstado_VemDoCadastro_ComEquipamentoERegimes_SemBuscarNoBridge()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoEquipamentoAsync(amb, Estado1, "Bomba fictícia 1", ativo: true);
        await CriarEstadoEquipamentoAsync(amb, Estado2, "Bomba fictícia 2", ativo: false);
        await CriarRegimeAsync(amb, Cliente, analisada: "MEDIDA_2", estado: Estado1, componentes: ["EST_3"]);
        await CriarRegimeAsync(amb, Cliente, analisada: "MEDIDA_1", estado: " est_1 ", componentes: []);
        await CriarRegimeAsync(amb, Cliente, analisada: "MEDIDA_3", estado: "EST_4", componentes: [], ativo: false);
        await CriarEstadoEquipamentoAsync(amb, "EST_OUTRO", "Bomba de outro cliente", ativo: true, cliente: "OUTRO");
        await CriarRegimeAsync(amb, "OUTRO", analisada: "MEDIDA_9", estado: "EST_9", componentes: ["EST_10"]);

        var r = amb.Servico.ListarTagsEstado(Cliente);

        Assert.Equal(Cliente, r.ClienteId);
        Assert.Equal([Estado1, Estado2, "EST_3", "EST_4"], r.Tags.Select(t => t.Tag));

        var est1 = r.Tags[0];
        Assert.True(est1.EstadoEquipamento);
        Assert.True(est1.EstadoEquipamentoAtivo);
        Assert.Equal("Bomba fictícia 1", est1.Equipamento);
        Assert.NotNull(est1.EquipamentoIaId);
        Assert.True(est1.Regime);
        Assert.Equal(["MEDIDA_1", "MEDIDA_2"], est1.TagsDosRegimes);

        var est2 = r.Tags[1];
        Assert.True(est2.EstadoEquipamento);
        Assert.False(est2.EstadoEquipamentoAtivo);
        Assert.Equal("Bomba fictícia 2", est2.Equipamento);
        Assert.False(est2.Regime);
        Assert.Empty(est2.TagsDosRegimes);

        var componente = r.Tags[2];
        Assert.False(componente.EstadoEquipamento);
        Assert.Null(componente.EstadoEquipamentoAtivo);
        Assert.Null(componente.Equipamento);
        Assert.Null(componente.EquipamentoIaId);
        Assert.True(componente.Regime);
        Assert.Equal(["MEDIDA_2"], componente.TagsDosRegimes);

        Assert.Equal(["MEDIDA_3"], r.Tags[3].TagsDosRegimes);
        Assert.Empty(amb.Historico.Buscas);
    }

    [Fact]
    public async Task TagsEstado_SemCadastro_ListaVazia_ESemTagsProibidas()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        Assert.Empty(amb.Servico.ListarTagsEstado(Cliente).Tags);

        await CriarEstadoEquipamentoAsync(amb, Estado1, "Bomba fictícia 1", ativo: true);
        await CriarRegimeAsync(amb, Cliente, analisada: "MEDIDA_1", estado: Estado2, componentes: []);
        Assert.Equal([Estado1, Estado2], amb.Servico.ListarTagsEstado(Cliente).Tags.Select(t => t.Tag));

        amb.Proibidas.TagsProibidasPorCliente[Cliente] = [Estado2];
        Assert.Equal([Estado1], amb.Servico.ListarTagsEstado(Cliente).Tags.Select(t => t.Tag));
        Assert.Empty(amb.Historico.Buscas);
    }

    [Fact]
    public async Task TagsEstado_NaoGravaNada()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoEquipamentoAsync(amb, Estado1, "Bomba fictícia 1", ativo: true);
        await CriarRegimeAsync(amb, Cliente, analisada: "MEDIDA_1", estado: Estado2, componentes: ["EST_3"]);
        var antes = Contagens(amb);

        amb.Servico.ListarTagsEstado(Cliente);

        Assert.Equal(antes, Contagens(amb));
        Assert.False(amb.Contexto.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task Controller_TagsEstado_200_E400SemCliente()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoEquipamentoAsync(amb, Estado1, "Bomba fictícia 1", ativo: true);
        var controller = new RelacoesTagsController(amb.Servico, amb.Gravacao);

        var ok = Assert.IsType<OkObjectResult>(controller.TagsEstado(Cliente));
        var corpo = Assert.IsType<TagsEstadoResultado>(ok.Value);
        Assert.Equal(Estado1, Assert.Single(corpo.Tags).Tag);
        Assert.IsType<BadRequestObjectResult>(controller.TagsEstado(" "));
        Assert.Empty(amb.Historico.Buscas);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static string Contagens(RelacaoTagsAmbiente amb) =>
        $"{amb.Contexto.TagsEstadosEquipamentoIa.Count()}/{amb.Contexto.TagsRegimesOperacionaisIa.Count()}/" +
        $"{amb.Contexto.TagsRegimesComponentesIa.Count()}/{amb.Contexto.EquipamentosIa.Count()}";

    private static async Task CriarEstadoEquipamentoAsync(
        RelacaoTagsAmbiente amb,
        string tag,
        string equipamento,
        bool ativo,
        string cliente = Cliente)
    {
        var linha = new EquipamentoIa { ClienteId = cliente, Nome = equipamento };
        amb.Contexto.EquipamentosIa.Add(linha);
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
        {
            ClienteId = cliente,
            TagName = tag,
            Ativo = ativo,
            EquipamentoIaId = linha.Id,
            EstadosAnomalos = "4=Falha"
        });
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.ChangeTracker.Clear();
    }

    private static async Task CriarRegimeAsync(
        RelacaoTagsAmbiente amb,
        string cliente,
        string analisada,
        string estado,
        string[] componentes,
        bool ativo = true)
    {
        var regime = new TagRegimeOperacionalIa
        {
            ClienteId = cliente,
            TagName = analisada,
            TagRegime = estado,
            Ativo = ativo
        };
        amb.Contexto.TagsRegimesOperacionaisIa.Add(regime);
        await amb.Contexto.SaveChangesAsync();
        var ordem = 2;
        foreach (var componente in componentes)
        {
            amb.Contexto.TagsRegimesComponentesIa.Add(new TagRegimeComponenteIa
            {
                ConfiguracaoId = regime.Id,
                Ordem = ordem++,
                TagRegime = componente
            });
        }

        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.ChangeTracker.Clear();
    }
}
