using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using M = RegimeCombinadoMigrationTests;

namespace IAApi.Tests.RegrasTags;

/// <summary>
/// Consulta das regras por tag (GET api/regras-tags/{clienteId}), no
/// contrato do IAFront. Offline: SQLite em memória (migrations reais), nada
/// de Bridge nem banco real; nomes fictícios.
/// </summary>
public sealed class RegrasTagsConsultaTests
{
    private const string Cliente = "CLI-TESTE";
    private const string OutroCliente = "CLI-OUTRO";
    private const string MigracaoT43 = "20261124152804_T43_AddRegrasTag";
    private const string MigracaoT45 = "20261125163107_T45_RelacaoTags";

    // ------------------------------------------------------------------
    // Lista vazia
    // ------------------------------------------------------------------

    [Fact]
    public void SemRegras_ListaVazia_Controller200()
    {
        using var banco = Banco.Criar();

        Assert.Empty(banco.Servico().Listar(Cliente));
        var ok = Assert.IsType<OkObjectResult>(new RegrasTagsController(banco.Servico()).Listar(Cliente));
        Assert.Empty(Assert.IsType<List<RegrasDaTag>>(ok.Value));
    }

    [Fact]
    public void Controller_SemClienteId_400()
    {
        using var banco = Banco.Criar();
        Assert.IsType<BadRequestObjectResult>(new RegrasTagsController(banco.Servico()).Listar(" "));
    }

    [Fact]
    public void TagSoComPerfil_NaoVemNaLista()
    {
        using var banco = Banco.Criar();
        banco.Contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = Cliente, TagName = "SO_PERFIL", IaAtiva = true });
        banco.Salvar();

        Assert.Empty(banco.Servico().Listar(Cliente));
    }

    // ------------------------------------------------------------------
    // Seções
    // ------------------------------------------------------------------

    [Fact]
    public void TodasAsSecoes_ComLigadaPelaChaveDoCliente()
    {
        using var banco = Banco.Criar();
        var bomba = banco.Equipamento("Bomba fictícia");
        banco.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa
        {
            ClienteId = Cliente, TagName = "FAIXA", Minimo = 0, Maximo = 500, MinimoIndicaFalha = true, MaximoIndicaFalha = false
        });
        banco.Contexto.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
        {
            ClienteId = Cliente, TagName = "ESTADO", EquipamentoIaId = bomba, EstadosAnomalos = "4=Falha;5=Manutenção",
            RotulosEstados = "0=Parada;2=Operando;4=Falha;5=Manutenção"
        });
        banco.Contexto.TagsContadoresVidaIa.Add(new TagContadorVidaIa
        {
            ClienteId = Cliente, TagName = "CONTADOR", AvancoEsperadoPorMinuto = 60, ValorMaximo = 59999
        });
        banco.Contexto.TagsContadoresVidaIa.Add(new TagContadorVidaIa
        {
            ClienteId = Cliente, TagName = "CONTADOR_SEM_VOLTA", AvancoEsperadoPorMinuto = 2
        });
        banco.Contexto.TagsValoresCongeladosIa.Add(new TagValorCongeladoIa { ClienteId = Cliente, TagName = "CONG_PADRAO", MinimoPontos = 5 });
        banco.Contexto.TagsValoresCongeladosIa.Add(new TagValorCongeladoIa { ClienteId = Cliente, TagName = "CONG_15", MinimoMinutos = 15 });
        banco.Contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = Cliente, TagName = "FAIXA", IaAtiva = true, SomenteEvidenciaIndependente = true });
        banco.Salvar();

        // Só a faixa e o congelado ligados para o cliente; o estado ligado para outro.
        var r = banco.Servico(
            faixa: Ligada(Cliente),
            congelado: new ValorCongeladoOptions { Habilitado = true, ClientesHabilitados = [Cliente], MinimoMinutos = 12 },
            estado: Ligada(OutroCliente)).Listar(Cliente);

        Assert.Equal(["CONG_15", "CONG_PADRAO", "CONTADOR", "CONTADOR_SEM_VOLTA", "ESTADO", "FAIXA"], r.Select(t => t.TagName));

        var faixa = r.Single(t => t.TagName == "FAIXA");
        Assert.True(faixa.SomenteRegras);
        Assert.Equal(0, faixa.FaixaValida!.Minimo);
        Assert.Equal(500, faixa.FaixaValida.Maximo);
        Assert.True(faixa.FaixaValida.MinimoIndicaFalha);
        Assert.False(faixa.FaixaValida.MaximoIndicaFalha);
        Assert.True(faixa.FaixaValida.Ligada);
        Assert.Null(faixa.EstadoEquipamento);
        Assert.Empty(faixa.Relacoes);

        var estado = r.Single(t => t.TagName == "ESTADO").EstadoEquipamento!;
        Assert.False(r.Single(t => t.TagName == "ESTADO").SomenteRegras);
        Assert.Equal("Bomba fictícia", estado.Equipamento);
        Assert.Equal([(4d, "Falha"), (5d, "Manutenção")], estado.EstadosAnomalos.Select(e => (e.Valor, e.Rotulo!)));
        Assert.Equal([(0d, "Parada"), (2d, "Operando"), (4d, "Falha"), (5d, "Manutenção")], estado.Rotulos.Select(e => (e.Valor, e.Rotulo)));
        Assert.False(estado.Ligada);

        var contador = r.Single(t => t.TagName == "CONTADOR").ContadorVida!;
        Assert.Equal(60, contador.AvancoEsperadoPorMinuto);
        Assert.Equal(59999, contador.ValorMaximo);
        Assert.False(contador.Ligada);
        Assert.Null(r.Single(t => t.TagName == "CONTADOR_SEM_VOLTA").ContadorVida!.ValorMaximo);

        // Nulo na linha = o padrão da chave.
        Assert.Equal(12, r.Single(t => t.TagName == "CONG_PADRAO").ValorCongelado!.MinimoMinutos);
        Assert.Equal(15, r.Single(t => t.TagName == "CONG_15").ValorCongelado!.MinimoMinutos);
        Assert.True(r.Single(t => t.TagName == "CONG_15").ValorCongelado!.Ligada);

        // Só leitura: nada no rastreador do contexto.
        Assert.Empty(banco.Contexto.ChangeTracker.Entries());
    }

    [Fact]
    public void EstadoSemRotulos_RotulosVazio_EquipamentoNulo_NaoAconteceNoCadastro()
    {
        using var banco = Banco.Criar();
        var bomba = banco.Equipamento("Válvula fictícia");
        banco.Contexto.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
        {
            ClienteId = Cliente, TagName = "ESTADO", EquipamentoIaId = bomba, EstadosAnomalos = "4=Falha"
        });
        banco.Salvar();

        var estado = Assert.Single(banco.Servico().Listar(Cliente)).EstadoEquipamento!;
        Assert.Empty(estado.Rotulos);
        Assert.Equal("Válvula fictícia", estado.Equipamento);
        Assert.Equal("Falha", Assert.Single(estado.EstadosAnomalos).Rotulo);
    }

    [Fact]
    public void Balanco_NivelEVazoes_ONivelVenceAVazao()
    {
        using var banco = Banco.Criar();
        banco.Contexto.TagsBalancosMassaIa.Add(new TagBalancoMassaIa
        {
            ClienteId = Cliente, TagName = "NIVEL", Fluxos = "ENTRA=1;SAI=-1", Coeficiente = 0.5, ToleranciaDeficit = 1
        });
        // NIVEL também é vazão deste balanço: fica com o papel de nível.
        banco.Contexto.TagsBalancosMassaIa.Add(new TagBalancoMassaIa
        {
            ClienteId = Cliente, TagName = "NIVEL2", Fluxos = "NIVEL=+2;SAI2=-1", Coeficiente = 0.5, ToleranciaDeficit = 1
        });
        banco.Salvar();

        var r = banco.Servico(balanco: Ligada(Cliente)).Listar(Cliente);

        Assert.Equal(["ENTRA", "NIVEL", "NIVEL2", "SAI", "SAI2"], r.Select(t => t.TagName));
        var nivel = r.Single(t => t.TagName == "NIVEL").BalancoMassa!;
        Assert.Equal("nivel", nivel.Papel);
        Assert.Equal("ENTRA=+1;SAI=-1", nivel.Fluxos);
        Assert.Null(nivel.TagNivel);
        Assert.True(nivel.Ligada);
        var entra = r.Single(t => t.TagName == "ENTRA").BalancoMassa!;
        Assert.Equal("vazao", entra.Papel);
        Assert.Equal("NIVEL", entra.TagNivel);
        Assert.Equal("ENTRA=+1;SAI=-1", entra.Fluxos);
        Assert.Equal("NIVEL2", r.Single(t => t.TagName == "SAI2").BalancoMassa!.TagNivel);
    }

    [Fact]
    public void Relacoes_PrevistaEEntradas_InativaEntraComAtivaFalse_EmOrdemDeId()
    {
        using var banco = Banco.Criar();
        banco.Contexto.TagsRelacoesIa.AddRange(
            Relacao("PREVISTA", "pela A", "ENT_A=0.5;ENT_A^2=0.01;ENT_B=-1", ativo: true, condicao: "EST=2"),
            Relacao("PREVISTA", "só B", "ENT_B=1", ativo: false),
            Relacao("ENT_A", "A pela C", "ENT_C=1", ativo: true));
        banco.Salvar();

        var r = banco.Servico().Listar(Cliente);

        // A tag da condição não é entrada.
        Assert.Equal(["ENT_A", "ENT_B", "ENT_C", "PREVISTA"], r.Select(t => t.TagName));
        var prevista = r.Single(t => t.TagName == "PREVISTA").Relacoes;
        Assert.Equal([("pela A", "prevista", true), ("só B", "prevista", false)], prevista.Select(x => (x.Nome, x.Papel, x.Ativa)));
        Assert.True(prevista[0].Id < prevista[1].Id);
        // A mesma tag com dois expoentes conta uma vez; prevista e entrada na mesma tag.
        Assert.Equal([("pela A", "entrada"), ("A pela C", "prevista")],
            r.Single(t => t.TagName == "ENT_A").Relacoes.Select(x => (x.Nome, x.Papel)));
        Assert.Equal([("pela A", "entrada", true), ("só B", "entrada", false)],
            r.Single(t => t.TagName == "ENT_B").Relacoes.Select(x => (x.Nome, x.Papel, x.Ativa)));
        Assert.Null(r.Single(t => t.TagName == "PREVISTA").FaixaValida);
    }

    // ------------------------------------------------------------------
    // O que fica de fora
    // ------------------------------------------------------------------

    [Fact]
    public void LinhasInativas_OutroClienteETextoInvalido_FicamDeFora()
    {
        using var banco = Banco.Criar();
        var bomba = banco.Equipamento("Bomba fictícia");
        banco.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cliente, TagName = "INATIVA", Minimo = 0, Maximo = 1, Ativo = false });
        banco.Contexto.TagsContadoresVidaIa.Add(new TagContadorVidaIa { ClienteId = Cliente, TagName = "INATIVA", AvancoEsperadoPorMinuto = 1, Ativo = false });
        banco.Contexto.TagsValoresCongeladosIa.Add(new TagValorCongeladoIa { ClienteId = Cliente, TagName = "INATIVA", Ativo = false });
        banco.Contexto.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
        {
            ClienteId = Cliente, TagName = "INATIVA", EquipamentoIaId = bomba, EstadosAnomalos = "4=Falha", Ativo = false
        });
        banco.Contexto.TagsBalancosMassaIa.Add(new TagBalancoMassaIa
        {
            ClienteId = Cliente, TagName = "INATIVA", Fluxos = "V=1", Coeficiente = 1, ToleranciaDeficit = 1, Ativo = false
        });
        banco.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = OutroCliente, TagName = "DO_OUTRO", Minimo = 0, Maximo = 1 });
        banco.Contexto.TagsRelacoesIa.Add(Relacao("DO_OUTRO", "outra", "X=1", ativo: true, cliente: OutroCliente));
        banco.Contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = OutroCliente, TagName = "DO_OUTRO", IaAtiva = true, SomenteEvidenciaIndependente = true });
        banco.Salvar();
        // Texto inválido gravado direto no banco: a detecção também não aplica.
        banco.Sql("INSERT INTO \"TagsRelacoesIa\" (\"ClienteId\", \"TagName\", \"Nome\", \"Ativo\", \"Entradas\", \"Intercepto\", " +
                  "\"Sigma1Minuto\", \"ToleranciaDesvio\", \"Multiplicador\", \"DataCriacao\") " +
                  $"VALUES ('{Cliente}', 'RUIM', 'ruim', 1, 'sem igual', 0, 1, 1, 6, '2026-11-26 00:00:00')");

        Assert.Empty(banco.Servico().Listar(Cliente));
        Assert.Equal(["DO_OUTRO", "X"], banco.Servico().Listar(OutroCliente).Select(t => t.TagName));
    }

    [Fact]
    public void TagsProibidas_NuncaAparecem_BalancoERelacaoComTagProibidaSaemInteiros()
    {
        using var banco = Banco.Criar();
        banco.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cliente, TagName = "PROIBIDA", Minimo = 0, Maximo = 1 });
        banco.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cliente, TagName = "LIVRE", Minimo = 0, Maximo = 1 });
        banco.Contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = Cliente, TagName = "proibida ", IaAtiva = true, SomenteEvidenciaIndependente = true });
        banco.Contexto.TagsBalancosMassaIa.Add(new TagBalancoMassaIa
        {
            ClienteId = Cliente, TagName = "NIVEL", Fluxos = "PROIBIDA=1;SAI=-1", Coeficiente = 1, ToleranciaDeficit = 1
        });
        banco.Contexto.TagsRelacoesIa.AddRange(
            Relacao("PREV", "com entrada proibida", "PROIBIDA=1;ENT=1", ativo: true),
            Relacao("PREV2", "com condição proibida", "ENT2=1", ativo: true, condicao: "PROIBIDA=1"),
            Relacao("PROIBIDA", "prevista proibida", "ENT3=1", ativo: true));
        banco.Salvar();

        var proibidas = new OperationalRegimeForbiddenTagsOptions
        {
            TagsProibidasPorCliente = new() { [Cliente] = ["PROIBIDA"] }
        };
        var r = banco.Servico(proibidas: proibidas).Listar(Cliente);

        Assert.Equal(["LIVRE"], r.Select(t => t.TagName));
    }

    [Fact]
    public void GrafiaDiferente_MesmaTag_UmItem()
    {
        using var banco = Banco.Criar();
        banco.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cliente, TagName = "P.TAGX", Minimo = 0, Maximo = 1 });
        banco.Contexto.TagsContadoresVidaIa.Add(new TagContadorVidaIa { ClienteId = Cliente, TagName = " p.tagx", AvancoEsperadoPorMinuto = 1 });
        banco.Salvar();

        var item = Assert.Single(banco.Servico().Listar(Cliente));
        Assert.Equal("P.TAGX", item.TagName);
        Assert.NotNull(item.FaixaValida);
        Assert.NotNull(item.ContadorVida);
    }

    // ------------------------------------------------------------------
    // Banco sem alguma migration
    // ------------------------------------------------------------------

    [Fact]
    public void BancoSoComAT43_SemA5T44T45_SecoesSomem_RotaNaoCai()
    {
        using var banco = Banco.Criar(ate: MigracaoT43);
        banco.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cliente, TagName = "FAIXA", Minimo = 0, Maximo = 1 });
        banco.Salvar();

        var item = Assert.Single(banco.Servico().Listar(Cliente));
        Assert.Equal("FAIXA", item.TagName);
        Assert.False(item.SomenteRegras);
        Assert.NotNull(item.FaixaValida);
        Assert.Null(item.BalancoMassa);
        Assert.Empty(item.Relacoes);
    }

    [Fact]
    public void BancoAntesDaT43_ListaVazia()
    {
        using var banco = Banco.Criar(antesDaT43: true);
        Assert.Empty(banco.Servico().Listar(Cliente));
    }

    [Fact]
    public void BancoComAT45_SemT45_5ESemT46_EstadoSemRotulos_RelacoesLidas()
    {
        using var banco = Banco.Criar(ate: MigracaoT45);
        var bomba = banco.Equipamento("Bomba fictícia");
        banco.Sql("INSERT INTO \"TagsEstadosEquipamentoIa\" (\"ClienteId\", \"TagName\", \"Ativo\", \"EquipamentoIaId\", " +
                  "\"EstadosAnomalos\", \"ToleranciaEstado\", \"DataCriacao\") " +
                  $"VALUES ('{Cliente}', 'ESTADO', 1, {bomba}, '4=Falha', 0.001, '2026-11-26 00:00:00')");
        banco.Sql("INSERT INTO \"TagsRelacoesIa\" (\"ClienteId\", \"TagName\", \"Nome\", \"Ativo\", \"Entradas\", \"Intercepto\", " +
                  "\"Sigma1Minuto\", \"ToleranciaDesvio\", \"Multiplicador\", \"DataCriacao\") " +
                  $"VALUES ('{Cliente}', 'PREV', 'rel', 1, 'ENT=1', 0, 1, 1, 6, '2026-11-26 00:00:00')");

        var r = banco.Servico().Listar(Cliente);

        Assert.Equal(["ENT", "ESTADO", "PREV"], r.Select(t => t.TagName));
        var estado = r.Single(t => t.TagName == "ESTADO").EstadoEquipamento!;
        Assert.Empty(estado.Rotulos);
        Assert.Equal("Bomba fictícia", estado.Equipamento);
        Assert.Equal("rel", Assert.Single(r.Single(t => t.TagName == "PREV").Relacoes).Nome);
    }

    // ------------------------------------------------------------------
    // Contrato JSON e rota
    // ------------------------------------------------------------------

    [Fact]
    public void Json_NoContratoDoIAFront()
    {
        using var banco = Banco.Criar();
        banco.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cliente, TagName = "NIVEL", Minimo = 0, Maximo = 10 });
        banco.Contexto.TagsBalancosMassaIa.Add(new TagBalancoMassaIa
        {
            ClienteId = Cliente, TagName = "NIVEL", Fluxos = "ENTRA=1", Coeficiente = 1, ToleranciaDeficit = 1
        });
        banco.Salvar();

        var json = JsonSerializer.SerializeToElement(banco.Servico().Listar(Cliente), new JsonSerializerOptions(JsonSerializerDefaults.Web));

        var entra = json[0];
        Assert.Equal(["tagName", "somenteRegras", "faixaValida", "estadoEquipamento", "contadorVida", "valorCongelado", "balancoMassa", "relacoes"],
            entra.EnumerateObject().Select(p => p.Name));
        Assert.Equal("ENTRA", entra.GetProperty("tagName").GetString());
        Assert.Equal(JsonValueKind.Null, entra.GetProperty("faixaValida").ValueKind);
        Assert.Equal(["papel", "fluxos", "tagNivel", "ligada"], entra.GetProperty("balancoMassa").EnumerateObject().Select(p => p.Name));
        Assert.Equal(JsonValueKind.Array, entra.GetProperty("relacoes").ValueKind);

        var nivel = json[1];
        // No papel de nível, sem tagNivel.
        Assert.Equal(["papel", "fluxos", "ligada"], nivel.GetProperty("balancoMassa").EnumerateObject().Select(p => p.Name));
        Assert.Equal(["minimo", "maximo", "minimoIndicaFalha", "maximoIndicaFalha", "ligada"],
            nivel.GetProperty("faixaValida").EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public void Json_EstadoContadorCongeladoERelacao()
    {
        var json = JsonSerializer.SerializeToElement(new RegrasDaTag
        {
            TagName = "T",
            EstadoEquipamento = new EstadoEquipamentoRegra { EstadosAnomalos = [new EstadoAnomaloRotulado { Valor = 4 }] },
            ContadorVida = new ContadorVidaRegra(),
            ValorCongelado = new ValorCongeladoRegra(),
            Relacoes = [new RelacaoDaTag { Id = 1, Nome = "r", Papel = "prevista", Ativa = true }]
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(["equipamento", "estadosAnomalos", "rotulos", "ligada"], json.GetProperty("estadoEquipamento").EnumerateObject().Select(p => p.Name));
        Assert.Equal(["valor", "rotulo"], json.GetProperty("estadoEquipamento").GetProperty("estadosAnomalos")[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal(["avancoEsperadoPorMinuto", "valorMaximo", "ligada"], json.GetProperty("contadorVida").EnumerateObject().Select(p => p.Name));
        Assert.Equal(["minimoMinutos", "ligada"], json.GetProperty("valorCongelado").EnumerateObject().Select(p => p.Name));
        Assert.Equal(["id", "nome", "papel", "ativa"], json.GetProperty("relacoes")[0].EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public void TagIaConfig_ContinuaComJsonIgnoreNoSomenteEvidencia()
    {
        var propriedade = typeof(TagIaConfig).GetProperty(nameof(TagIaConfig.SomenteEvidenciaIndependente))!;
        Assert.NotNull(propriedade.GetCustomAttribute<JsonIgnoreAttribute>());
    }

    [Fact]
    public void Rota_CaiNumaUnicaAcao()
    {
        var rotas = typeof(RegrasTagsController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t =>
            {
                var prefixos = t.GetCustomAttributes<RouteAttribute>(inherit: true).Select(r => r.Template).DefaultIfEmpty("");
                return t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .SelectMany(m => m.GetCustomAttributes<HttpMethodAttribute>()
                        .Where(h => h.HttpMethods.Contains("GET"))
                        .SelectMany(h => prefixos.Select(p => (Controller: t, Acao: m.Name,
                            Template: string.IsNullOrEmpty(h.Template) ? p : h.Template.StartsWith('/') ? h.Template.TrimStart('/') : $"{p.TrimEnd('/')}/{h.Template}"))));
            })
            .Where(r => new TemplateMatcher(TemplateParser.Parse(r.Template), new RouteValueDictionary())
                .TryMatch(new PathString("/api/regras-tags/PKX"), new RouteValueDictionary()))
            .ToList();

        var rota = Assert.Single(rotas);
        Assert.Equal(typeof(RegrasTagsController), rota.Controller);
        Assert.Equal(nameof(RegrasTagsController.Listar), rota.Acao);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static ChaveLigada Ligada(string cliente) => new(cliente);

    private static TagRelacaoIa Relacao(
        string prevista, string nome, string entradas, bool ativo, string? condicao = null, string cliente = Cliente) =>
        new()
        {
            ClienteId = cliente,
            TagName = prevista,
            Nome = nome,
            Entradas = entradas,
            CondicaoEstado = condicao,
            Ativo = ativo,
            Sigma1Minuto = 1,
            ToleranciaDesvio = 1,
            Multiplicador = 6
        };

    /// <summary>Cliente com a chave ligada (convertido para as opções de cada regra).</summary>
    private sealed record ChaveLigada(string Cliente)
    {
        public T Para<T>() where T : EvidenciaIndependenteOptions, new() =>
            new() { Habilitado = true, ClientesHabilitados = [Cliente] };
    }

    private sealed class Banco : IDisposable
    {
        private readonly SqliteConnection _conexao;

        private Banco(SqliteConnection conexao, AppDbContext contexto)
        {
            _conexao = conexao;
            Contexto = contexto;
        }

        public AppDbContext Contexto { get; }

        public static Banco Criar(string? ate = null, bool antesDaT43 = false)
        {
            var conexao = M.AbrirConexao();
            var contexto = M.CriarContexto(conexao);
            if (antesDaT43)
            {
                // A migration logo antes da T43.
                var migracoes = contexto.Database.GetMigrations().ToList();
                ate = migracoes[migracoes.IndexOf(MigracaoT43) - 1];
            }

            if (ate is null)
                contexto.Database.Migrate();
            else
                contexto.GetService<IMigrator>().Migrate(ate);

            return new Banco(conexao, contexto);
        }

        public RegrasTagsConsultaService Servico(
            ChaveLigada? faixa = null,
            ChaveLigada? estado = null,
            ChaveLigada? balanco = null,
            ValorCongeladoOptions? congelado = null,
            OperationalRegimeForbiddenTagsOptions? proibidas = null) =>
            new(Contexto, new RegrasTagChaves(
                valorCongelado: congelado,
                estadoEquipamento: estado?.Para<EstadoEquipamentoOptions>(),
                faixaValida: faixa?.Para<FaixaValidaOptions>(),
                proibidas: proibidas,
                balancoMassa: balanco?.Para<BalancoMassaOptions>()));

        public int Equipamento(string nome)
        {
            var equipamento = new EquipamentoIa { ClienteId = Cliente, Nome = nome };
            Contexto.EquipamentosIa.Add(equipamento);
            Salvar();
            return equipamento.Id;
        }

        public void Salvar()
        {
            Contexto.SaveChanges();
            Contexto.ChangeTracker.Clear();
        }

        public void Sql(string sql) => M.EscalarBruto(_conexao, sql);

        public void Dispose()
        {
            Contexto.Dispose();
            _conexao.Dispose();
        }
    }
}
