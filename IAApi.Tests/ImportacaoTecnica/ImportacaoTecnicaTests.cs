using System.Text;
using System.Text.Json;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.ImportacaoTecnica;
using IAApi.Services.Unidades;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAApi.Tests.ImportacaoTecnica;

/// <summary>
/// Importação técnica (Docs/CONTRATO_TELAS_DEMO.md, A). Offline: SQLite em
/// memória com as migrations reais e catálogo falso; nada de Bridge nem banco
/// real; nomes fictícios.
/// </summary>
public sealed class ImportacaoTecnicaTests
{
    private const string Cli = "CLI";

    private const string Completo = """
        // comentário aceito
        {
          "cliente": "CLI",
          "tiposTag": [ { "tag": "VIDA", "tipo": "contador" }, { "tag": "ESTADO", "tipo": "Digital" } ],
          "regimes": [
            { "tag": "CORRENTE", "componentes": [ { "tag": "ESTADO", "mapa": "2:2;*:0" }, { "tag": "SP", "mapa": "380:380;*:450" } ] },
            { "tag": "VAZAO", "componentes": [ { "tag": "ESTADO", "mapa": "2:2;*:0" } ] }
          ],
          "contadorVida": [ { "tag": "VIDA", "avancoEsperadoPorMinuto": 60, "valorMaximo": 59999 } ],
          "estadoEquipamento": [ { "tag": "ESTADO", "equipamento": "Bomba 1", "estadosAnomalos": "4=Falha", "rotulosEstados": "0=Parada;4=Falha" } ],
          "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 1000, "minimoIndicaFalha": true }, { "tag": "CORRENTE", "minimo": 0, "maximo": 500 } ],
          "valorCongelado": [],
          "somenteEvidenciaIndependente": [ { "tag": "CORRENTE" } ],
          "balancoMassa": [ { "tag": "NIVEL", "fluxos": "ENTRA=+1;VAZAO=-1", "coeficiente": 0.03333, "toleranciaDeficit": 2.95, "saltoMaximoPorMinuto": 30.7 } ],
        }
        """;

    // ------------------------------------------------------------------
    // Banco vazio → prévia → aplicar
    // ------------------------------------------------------------------

    [Fact]
    public async Task Simular_NaoGrava_EPreviaTemCamposEFrases()
    {
        await using var amb = await Ambiente.CriarAsync();

        var r = await amb.Servico().SimularAsync("cli", Completo);

        Assert.Equal(ImportacaoStatus.Ok, r.Status);
        var p = r.Previa!;
        Assert.Equal(Cli, p.ClienteId);
        Assert.True(p.PodeAplicar);
        Assert.Matches("^[0-9a-f]{64}$", p.Hash);
        Assert.True(p.UnidadesDisponiveis);
        Assert.Equal(new[] { 5, 10, 0, 0, 0, 0 },
            new[] { p.Resumo.Tags, p.Resumo.Entra, p.Resumo.Muda, p.Resumo.Sai, p.Resumo.Igual, p.Resumo.Ignorado });
        Assert.Equal(["CLI.CORRENTE", "CLI.ESTADO", "CLI.NIVEL", "CLI.VAZAO", "CLI.VIDA"], p.Tags.Select(t => t.TagName));
        Assert.Equal([new EquipamentoImportacao("Bomba 1", "entra")], p.Equipamentos);

        var nivel = p.Tags.Single(t => t.TagName == "CLI.NIVEL");
        Assert.Equal(("NIVEL", "Nível do tanque", "entra"), (nivel.TagArquivo, nivel.Descricao, nivel.Situacao));
        var faixa = nivel.Itens.Single(i => i.Secao == "faixaValida");
        Assert.Equal("Faixa válida de 0 a 100 %; leitura no mínimo, no máximo ou fora indica falha do instrumento.", faixa.Frase);
        Assert.Equal(new CampoImportacao("maximo", "Máximo", null, "100 %", null, 1000, true), faixa.Campos.Single(c => c.Campo == "maximo"));
        Assert.DoesNotContain(faixa.Campos, c => c.Campo is "ativo" or "observacao");
        Assert.Equal("Nível comparado com a vazão que entra (ENTRA) e a que sai (VAZAO); avisa se faltar mais de 0,295 % por minuto.",
            nivel.Itens.Single(i => i.Secao == "balancoMassa").Frase);
        Assert.Equal("O normal passa a ser separado por ESTADO (2 ou outro) e SP (380 ou outro).",
            p.Tags.Single(t => t.TagName == "CLI.CORRENTE").Itens.Single(i => i.Secao == "regimes").Frase);
        Assert.Equal("Tipo passa a ser digital: os detectores estatísticos deixam de avaliar esta tag.",
            p.Tags.Single(t => t.TagName == "CLI.ESTADO").Itens.Single(i => i.Secao == "tiposTag").Frase);

        Assert.Equal(0, await amb.TotalAsync());
        Assert.Empty(await amb.Contexto.EquipamentosIa.ToListAsync());
    }

    [Fact]
    public async Task Aplicar_GravaTudoComAGrafiaDoBanco()
    {
        await using var amb = await Ambiente.CriarAsync();

        var r = await amb.ImportarAsync(Completo);

        Assert.True(r.Alterado);
        Assert.Equal(["Bomba 1"], r.EquipamentosCriados);
        var c = amb.Contexto;
        Assert.Equal([("CLI.ESTADO", "digital"), ("CLI.VIDA", "contador")],
            (await c.TagsContextoIa.OrderBy(x => x.TagName).ToListAsync()).Select(x => (x.TagName, x.TipoRepresentacao!)));
        var regime = await c.TagsRegimesOperacionaisIa.SingleAsync(x => x.TagName == "CLI.CORRENTE");
        Assert.Equal(("CLI.ESTADO", "2:2;*:0", 0, 2, 30, true),
            (regime.TagRegime, regime.MapaEstados, regime.LagMinutos, regime.ToleranciaAlinhamentoMinutos, regime.MinimoAmostrasPorRegime, regime.Ativo));
        var componente = await c.TagsRegimesComponentesIa.SingleAsync();
        Assert.Equal((regime.Id, 2, "CLI.SP", "380:380;*:450", 0.001),
            (componente.ConfiguracaoId, componente.Ordem, componente.TagRegime, componente.MapaEstados, componente.ToleranciaEstado));
        Assert.Null((await c.TagsRegimesOperacionaisIa.SingleAsync(x => x.TagName == "CLI.VAZAO")).MapaEstados);
        Assert.Equal(60, (await c.TagsContadoresVidaIa.SingleAsync()).AvancoEsperadoPorMinuto);
        var estado = await c.TagsEstadosEquipamentoIa.Include(x => x.EquipamentoIa).SingleAsync();
        Assert.Equal(("CLI.ESTADO", "Bomba 1", "4=Falha", "0=Parada;4=Falha"),
            (estado.TagName, estado.EquipamentoIa!.Nome, estado.EstadosAnomalos, estado.RotulosEstados));
        Assert.Equal(2, await c.TagsFaixasValidasIa.CountAsync());
        Assert.Equal("CLI.ENTRA=1;CLI.VAZAO=-1", (await c.TagsBalancosMassaIa.SingleAsync()).Fluxos.Replace("+", ""));
        Assert.Equal(["CLI.CORRENTE"],
            await c.TagsIaConfig.Where(x => x.SomenteEvidenciaIndependente).Select(x => x.TagName).ToListAsync());
    }

    [Fact]
    public async Task Reimportar_OMesmo_TudoIgual_NadaGravado()
    {
        await using var amb = await Ambiente.CriarAsync();
        await amb.ImportarAsync(Completo);

        var r = await amb.ImportarAsync(Completo.Replace("\"maximo\": 500", "\"maximo\":   500.0"));

        Assert.False(r.Alterado);
        Assert.Equal((0, 10), (r.Resumo.Tags, r.Resumo.Igual));
        Assert.Null((await amb.Contexto.TagsFaixasValidasIa.FirstAsync()).DataAtualizacao);
    }

    [Fact]
    public async Task Reimportar_Substitui_EDesfazComOArquivoAnterior()
    {
        await using var amb = await Ambiente.CriarAsync();
        await amb.ImportarAsync(Completo);
        var idNivel = (await amb.Contexto.TagsFaixasValidasIa.SingleAsync(x => x.TagName == "CLI.NIVEL")).Id;
        var antes = await amb.RetratoAsync();

        const string segundo = """
            { "cliente": "CLI",
              "regimes": [ { "tag": "CORRENTE", "componentes": [ { "tag": "ESTADO", "mapa": "2:2;*:0" }, { "tag": "SP", "mapa": "400:400;*:0" } ] } ],
              "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 900, "minimoIndicaFalha": true }, { "tag": "CORRENTE", "minimo": 0, "maximo": 500 } ],
              "balancoMassa": [] }
            """;
        var previa = (await amb.Servico().SimularAsync(Cli, segundo)).Previa!;
        Assert.Equal((0, 2, 2), (previa.Resumo.Entra, previa.Resumo.Muda, previa.Resumo.Sai));
        Assert.Equal("Faixa válida passa de 0 a 100 % para 0 a 90 %.",
            previa.Tags.Single(t => t.TagName == "CLI.NIVEL").Itens.Single(i => i.Secao == "faixaValida").Frase);
        Assert.Equal(("muda", "sai"), (
            previa.Tags.Single(t => t.TagName == "CLI.NIVEL").Situacao,
            previa.Tags.Single(t => t.TagName == "CLI.VAZAO").Situacao));
        Assert.Null(previa.Tags.Single(t => t.TagName == "CLI.VAZAO").TagArquivo);
        Assert.Equal("Regime de operação muda: valores que separam de ESTADO (2 ou outro); SP (380 ou outro) para ESTADO (2 ou outro); SP (400 ou outro).",
            previa.Tags.Single(t => t.TagName == "CLI.CORRENTE").Itens.Single().Frase);

        var r = await amb.ImportarAsync(segundo);

        // Presente substitui, [] limpa, ausente não mexe.
        Assert.Equal(900, (await amb.Contexto.TagsFaixasValidasIa.SingleAsync(x => x.Id == idNivel)).Maximo);
        Assert.Empty(await amb.Contexto.TagsBalancosMassaIa.ToListAsync());
        Assert.Equal("CLI.CORRENTE", (await amb.Contexto.TagsRegimesOperacionaisIa.SingleAsync()).TagName);
        Assert.Equal("400:400;*:0", (await amb.Contexto.TagsRegimesComponentesIa.SingleAsync()).MapaEstados);
        Assert.Single(await amb.Contexto.TagsContadoresVidaIa.ToListAsync());
        Assert.Equal(2, await amb.Contexto.TagsContextoIa.CountAsync(x => x.TipoRepresentacao != null));

        // O estado anterior, como a API o devolve, desfaz a importação.
        var anterior = JsonSerializer.Serialize(r.ArquivoAnterior, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var desfeito = await amb.ImportarAsync(anterior);
        Assert.True(desfeito.Alterado);
        Assert.Equal(antes, await amb.RetratoAsync());
        Assert.False((await amb.ImportarAsync(anterior)).Alterado);
    }

    // ------------------------------------------------------------------
    // Hash
    // ------------------------------------------------------------------

    [Fact]
    public async Task Aplicar_BancoMudouDesdeAPrevia_409ComPreviaNova_NadaGravado()
    {
        await using var amb = await Ambiente.CriarAsync();
        var hash = (await amb.Servico().SimularAsync(Cli, Completo)).Previa!.Hash!;
        amb.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cli, TagName = "CLI.NIVEL", Minimo = 0, Maximo = 10 });
        await amb.SalvarAsync();

        var r = await amb.Servico().AplicarAsync(Cli, Completo, hash);

        Assert.Equal(ImportacaoStatus.PreviaDiferente, r.Status);
        Assert.NotEqual(hash, r.Previa!.Hash);
        Assert.Equal(1, r.Previa.Resumo.Muda);
        Assert.Equal(10, (await amb.Contexto.TagsFaixasValidasIa.AsNoTracking().SingleAsync()).Maximo);
    }

    [Fact]
    public async Task Aplicar_ArquivoDiferenteDoDaPrevia_409()
    {
        await using var amb = await Ambiente.CriarAsync();
        var hash = (await amb.Servico().SimularAsync(Cli, Completo)).Previa!.Hash!;

        var r = await amb.Servico().AplicarAsync(Cli, Completo.Replace("\"maximo\": 500", "\"maximo\": 501"), hash);

        Assert.Equal(ImportacaoStatus.PreviaDiferente, r.Status);
        Assert.Equal(0, await amb.TotalAsync());
    }

    [Fact]
    public async Task Hash_NaoDependeDeEspacosComentariosNemUnidade()
    {
        await using var amb = await Ambiente.CriarAsync();
        var a = (await amb.Servico().SimularAsync(Cli, Completo)).Previa!.Hash;
        var b = (await amb.Servico().SimularAsync(Cli, "// outro\n" + Completo.Replace(": ", ":   "))).Previa!.Hash;
        var semBridge = (await amb.Servico(catalogo: new CatalogoFalso(null)).SimularAsync(Cli, Completo)).Previa!;

        Assert.Equal(a, b);
        Assert.Equal(a, semBridge.Hash);
        Assert.False(semBridge.UnidadesDisponiveis);
        Assert.Contains(semBridge.Avisos, x => x.Codigo == "unidade_indisponivel");
        Assert.Equal("1.000", semBridge.Tags.Single(t => t.TagName == "CLI.NIVEL").Itens
            .Single(i => i.Secao == "faixaValida").Campos.Single(c => c.Campo == "maximo").Depois);
    }

    [Fact]
    public async Task Aplicar_FalhaNoMeio_DesfazTudo()
    {
        await using var amb = await Ambiente.CriarAsync();
        var hash = (await amb.Servico().SimularAsync(Cli, Completo)).Previa!.Hash!;
        await amb.Contexto.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER falha BEFORE INSERT ON TagsBalancosMassaIa BEGIN SELECT RAISE(ABORT, 'falha de teste'); END;");

        await Assert.ThrowsAsync<DbUpdateException>(() => amb.Servico().AplicarAsync(Cli, Completo, hash));

        Assert.Equal(0, await amb.TotalAsync());
        Assert.Empty(await amb.Contexto.EquipamentosIa.AsNoTracking().ToListAsync());
    }

    // ------------------------------------------------------------------
    // Avisos
    // ------------------------------------------------------------------

    [Fact]
    public async Task TagNaoCadastrada_AvisaSoAquelaEntrada_ENaoApagaALinhaAntigaDela()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cli, TagName = "CLI.ORFA", Minimo = 0, Maximo = 10 });
        await amb.SalvarAsync();
        const string arquivo = """
            { "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 1000 }, { "tag": "ORFA", "minimo": 0, "maximo": 1 } ] }
            """;

        var r = await amb.ImportarAsync(arquivo);

        Assert.Equal(1, r.Resumo.Ignorado);
        var aviso = Assert.Single(r.Avisos, a => a.Codigo == "tag_nao_cadastrada");
        Assert.Equal(("faixaValida", "ORFA"), (aviso.Secao, aviso.Tag));
        Assert.Equal([("CLI.NIVEL", 1000.0), ("CLI.ORFA", 10.0)],
            (await amb.Contexto.TagsFaixasValidasIa.OrderBy(x => x.TagName).ToListAsync()).Select(x => (x.TagName, x.Maximo)));
    }

    [Fact]
    public async Task Relacoes_IgnoradasComAviso_MesmoInvalidas_ENenhumaETocada()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.TagsRelacoesIa.Add(new TagRelacaoIa
        {
            ClienteId = Cli, TagName = "CLI.VAZAO", Nome = "r", Entradas = "CLI.NIVEL=1", Sigma1Minuto = 1, ToleranciaDesvio = 1, Multiplicador = 6
        });
        await amb.SalvarAsync();

        var r = await amb.ImportarAsync("""
            { "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 1 } ], "relacoesTags": [ { "nada": "valido" }, 3 ] }
            """);

        Assert.Equal("O arquivo tem 2 relações entre tags. Elas não são importadas: crie as relações na tela Relações entre tags.",
            Assert.Single(r.Avisos, a => a.Codigo == "relacoes_ignoradas").Mensagem);
        Assert.Single(await amb.Contexto.TagsRelacoesIa.ToListAsync());
    }

    [Fact]
    public async Task Avisos_Codigos()
    {
        await using var amb = await Ambiente.CriarAsync();
        var p = (await amb.Servico().SimularAsync(Cli, Completo)).Previa!;

        Assert.Equal(
            ["contadorVida", "estadoEquipamento", "faixaValida", "balancoMassa"],
            p.Avisos.Where(a => a.Codigo == "detector_desligado").Select(a => a.Secao));
        Assert.Single(p.Avisos, a => a.Codigo == "regime_combinado_desligado");
        Assert.Equal("CLI.VAZAO", Assert.Single(p.Avisos, a => a.Codigo == "mapa_ignorado").Tag);
        Assert.Contains("CLI.VIDA", Assert.Single(p.Avisos, a => a.Codigo == "tipo_muda_deteccao").Mensagem);
        Assert.DoesNotContain(p.Avisos, a => a.Codigo == "tag_sem_perfil" && a.Tag == "CLI.NIVEL");
        Assert.Contains(p.Avisos, a => a.Codigo == "tag_sem_perfil" && a.Tag == "CLI.VIDA");

        var ligado = (await amb.Servico(
            chaves: new RegrasTagChaves(faixaValida: new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cli] }),
            regimeCombinado: true).SimularAsync(Cli, Completo)).Previa!;
        Assert.DoesNotContain(ligado.Avisos, a => a.Codigo == "detector_desligado" && a.Secao == "faixaValida");
        Assert.DoesNotContain(ligado.Avisos, a => a.Codigo == "regime_combinado_desligado");
        Assert.Contains(p.Avisos, a => a.Codigo == "equipamento_sera_criado");
    }

    [Fact]
    public async Task EquipamentoQueExiste_EReaproveitadoPeloNome()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.EquipamentosIa.Add(new EquipamentoIa { ClienteId = Cli, Nome = "BOMBA 1" });
        await amb.SalvarAsync();

        var r = await amb.ImportarAsync(Completo);

        Assert.Empty(r.EquipamentosCriados);
        Assert.Single(await amb.Contexto.EquipamentosIa.ToListAsync());
        Assert.False((await amb.ImportarAsync(Completo)).Alterado);
    }

    [Fact]
    public async Task TipoDescritivoDaTelaDeContexto_NaoEApagado_EOContextoNaoMuda()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.TagsContextoIa.AddRange(
            new TagContextoIa { ClienteId = Cli, TagName = "CLI.NIVEL", TipoRepresentacao = "nivel", Descricao = "Tanque A" },
            new TagContextoIa { ClienteId = Cli, TagName = "CLI.VIDA", TipoRepresentacao = "digital", Descricao = "Vida" });
        await amb.SalvarAsync();

        var r = await amb.ImportarAsync("""{ "cliente": "CLI", "tiposTag": [] }""");

        Assert.Equal(1, r.Resumo.Sai);
        Assert.Equal([("CLI.NIVEL", "nivel", "Tanque A"), ("CLI.VIDA", null, "Vida")],
            (await amb.Contexto.TagsContextoIa.OrderBy(x => x.TagName).ToListAsync())
                .Select(x => (x.TagName, x.TipoRepresentacao, x.Descricao!)));

        const string descritivo = """{ "cliente": "CLI", "tiposTag": [ { "tag": "VIDA", "tipo": "pressao" } ] }""";
        Assert.True((await amb.ImportarAsync(descritivo)).Alterado);
        Assert.False((await amb.ImportarAsync(descritivo)).Alterado);
    }

    [Fact]
    public async Task EquipamentosTag_GravaNoContexto_SubstituiLimpaEDesfaz()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.TagsContextoIa.Add(new TagContextoIa { ClienteId = Cli, TagName = "CLI.NIVEL", Equipamento = "Antigo", Descricao = "Tanque" });
        await amb.SalvarAsync();
        async Task<List<(string, string?, string?, string?)>> Lidos() =>
            (await amb.Contexto.TagsContextoIa.AsNoTracking().OrderBy(x => x.TagName).ToListAsync())
            .Select(x => (x.TagName, x.Equipamento, x.TipoRepresentacao, x.Descricao)).ToList();
        const string arquivo = """
            { "cliente": "CLI", "tiposTag": [ { "tag": "ESTADO", "tipo": "digital" } ],
              "equipamentosTag": [ { "tag": "ESTADO", "equipamento": " Bomba 1 " }, { "tag": "NIVEL", "equipamento": "Tanque A" }, { "tag": "FORA", "equipamento": "X" } ] }
            """;

        var previa = (await amb.Servico().SimularAsync(Cli, arquivo)).Previa!;
        Assert.Equal((2, 1, 0, 1), (previa.Resumo.Entra, previa.Resumo.Muda, previa.Resumo.Sai, previa.Resumo.Ignorado));
        Assert.Equal("Equipamento da tag muda: equipamento de Antigo para Tanque A.",
            previa.Tags.Single(t => t.TagName == "CLI.NIVEL").Itens.Single().Frase);
        Assert.Equal("Equipamento da tag passa a ser Bomba 1.",
            previa.Tags.Single(t => t.TagName == "CLI.ESTADO").Itens.Single(i => i.Secao == "equipamentosTag").Frase);
        // É só o nome no contexto: não cria equipamento.
        Assert.Empty(previa.Equipamentos);

        var r = await amb.ImportarAsync(arquivo);
        // Tipo e equipamento da mesma tag nova vão para a mesma linha; o resto do contexto não muda.
        Assert.Equal([("CLI.ESTADO", "Bomba 1", "digital", null), ("CLI.NIVEL", "Tanque A", null, "Tanque")], await Lidos());
        Assert.Empty(await amb.Contexto.EquipamentosIa.ToListAsync());
        Assert.False((await amb.ImportarAsync(arquivo)).Alterado);

        await amb.ImportarAsync("""{ "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 1 } ] }""");
        Assert.Equal("Tanque A", (await Lidos())[1].Item2);
        await amb.ImportarAsync("""{ "cliente": "CLI", "equipamentosTag": [] }""");
        Assert.All(await Lidos(), x => Assert.Null(x.Item2));

        await amb.ImportarAsync(JsonSerializer.Serialize(r.ArquivoAnterior, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        Assert.Equal([("CLI.ESTADO", null, null, null), ("CLI.NIVEL", "Antigo", null, "Tanque")], await Lidos());
    }

    // ------------------------------------------------------------------
    // Erros
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("""{ "cliente": "CLI", """, "json_invalido", null, null)]
    [InlineData("null", "json_invalido", null, null)]
    [InlineData("""{ "cliente": "OUTRO", "faixaValida": [] }""", "cliente_diferente", null, "cliente")]
    [InlineData("""{ "cliente": "CLI", "outra": [] }""", "campo_desconhecido", "outra", "outra")]
    [InlineData("""{ "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 1, "maxmo": 2 } ] }""", "campo_desconhecido", "faixaValida", "maxmo")]
    [InlineData("""{ "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": "0", "maximo": 1 } ] }""", "valor_invalido", "faixaValida", "minimo")]
    [InlineData("""{ "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": 2, "maximo": 1 } ] }""", "valor_invalido", "faixaValida", "maximo")]
    [InlineData("""{ "cliente": "CLI", "contadorVida": [ { "tag": "VIDA" } ] }""", "campo_obrigatorio", "contadorVida", "avancoEsperadoPorMinuto")]
    [InlineData("""{ "cliente": "CLI", "tiposTag": [ { "tag": "VIDA", "tipo": "analógica2" } ] }""", "tipo_desconhecido", "tiposTag", "tipo")]
    [InlineData("""{ "cliente": "CLI", "tiposTag": [ { "tag": "VIDA", "tipo": "digital", "observacao": "x" } ] }""", "campo_desconhecido", "tiposTag", "observacao")]
    [InlineData("""{ "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 1 }, { "tag": "nivel", "minimo": 0, "maximo": 1 } ] }""", "tag_repetida", "faixaValida", "tag")]
    [InlineData("""{ "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 1 }, { "tag": "CLI.NIVEL", "minimo": 0, "maximo": 1 } ] }""", "tag_repetida", "faixaValida", null)]
    [InlineData("""{ "cliente": "CLI", "faixaValida": [ { "tag": "CLI.PROIBIDA", "minimo": 0, "maximo": 1 } ] }""", "tag_proibida", "faixaValida", "tag")]
    [InlineData("""{ "cliente": "CLI", "faixaValida": [ { "tag": "PROIBIDA", "minimo": 0, "maximo": 1 } ] }""", "tag_proibida", "faixaValida", null)]
    [InlineData("""{ "cliente": "CLI", "regimes": [ { "tag": "VAZAO", "componentes": [ { "tag": "PROIBIDA" } ] } ] }""", "tag_proibida", "regimes", null)]
    [InlineData("""{ "cliente": "CLI", "equipamentosTag": [ { "tag": "VAZAO", "equipamento": " " } ] }""", "campo_obrigatorio", "equipamentosTag", "equipamento")]
    [InlineData("""{ "cliente": "CLI", "equipamentosTag": [ { "tag": "VAZAO", "equipamento": "X", "ativo": true } ] }""", "campo_desconhecido", "equipamentosTag", "ativo")]
    [InlineData("""{ "cliente": "CLI", "regimes": [ { "tag": "VAZAO" } ] }""", "campo_obrigatorio", "regimes", "componentes")]
    [InlineData("""{ "cliente": "CLI", "regimes": [ { "tag": "VAZAO", "componentes": [ { "tag": "VAZAO" } ] } ] }""", "regime_invalido", "regimes", "componentes")]
    [InlineData("""{ "cliente": "CLI", "regimes": [ { "tag": "VAZAO", "componentes": [ { "tag": "CLI.VAZAO" } ] } ] }""", "regime_invalido", "regimes", null)]
    [InlineData("""{ "cliente": "CLI", "regimes": [ { "tag": "VAZAO", "componentes": [ { "tag": "SP", "mapa": "2" }, { "tag": "ESTADO" } ] } ] }""", "regime_invalido", "regimes", "componentes")]
    [InlineData("""{ "cliente": "CLI", "regimes": [ { "tag": "VAZAO", "componentes": [ { "tag": "SP", "mapas": "2:2" } ] } ] }""", "campo_desconhecido", "regimes", "mapas")]
    [InlineData("""{ "cliente": "CLI", "somenteEvidenciaIndependente": [ { "tag": "VAZAO" } ] }""", "somente_regras_sem_regra", "somenteEvidenciaIndependente", null)]
    [InlineData("""{ "cliente": "CLI" }""", "nada_a_importar", null, null)]
    [InlineData("""{ "cliente": "CLI", "relacoesTags": [] }""", "nada_a_importar", null, null)]
    [InlineData("""{ "cliente": "CLI", "faixaValida": [ { "tag": "NENHUMA", "minimo": 0, "maximo": 1 } ] }""", "nada_a_importar", null, null)]
    public async Task Erros_ImpedemAplicar(string arquivo, string codigo, string? secao, string? campo)
    {
        await using var amb = await Ambiente.CriarAsync();

        var r = await amb.Servico().SimularAsync(Cli, arquivo);

        Assert.Equal(ImportacaoStatus.ArquivoInvalido, r.Status);
        Assert.False(r.Previa!.PodeAplicar);
        Assert.Null(r.Previa.Hash);
        Assert.Empty(r.Previa.Tags);
        var erro = Assert.Single(r.Previa.Erros);
        Assert.Equal((codigo, secao, campo), (erro.Codigo, erro.Secao, erro.Campo));
        Assert.DoesNotContain("JSON inválido:", erro.Mensagem);
        Assert.Equal(ImportacaoStatus.ArquivoInvalido, (await amb.Servico().AplicarAsync(Cli, arquivo, "x")).Status);
        Assert.Equal(0, await amb.TotalAsync());
    }

    [Fact]
    public async Task Erros_TodosDeUmaVez()
    {
        await using var amb = await Ambiente.CriarAsync();
        var r = await amb.Servico().SimularAsync(Cli, """
            { "cliente": "CLI", "faixaValida": [ { "tag": "NIVEL", "minimo": 2, "maximo": 1, "x": 1 } ],
              "tiposTag": [ { "tag": "VIDA", "tipo": "zzz" } ] }
            """);
        Assert.Equal(["campo_desconhecido", "valor_invalido", "tipo_desconhecido"], r.Previa!.Erros.Select(e => e.Codigo));
    }

    [Fact]
    public async Task SoRegras_AceitaRelacaoJaCriadaNaTela()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.TagsRelacoesIa.Add(new TagRelacaoIa
        {
            ClienteId = Cli, TagName = "CLI.VAZAO", Nome = "r", Entradas = "CLI.NIVEL=1", Sigma1Minuto = 1, ToleranciaDesvio = 1, Multiplicador = 6
        });
        await amb.SalvarAsync();

        Assert.True((await amb.ImportarAsync("""{ "cliente": "CLI", "somenteEvidenciaIndependente": [ { "tag": "VAZAO" } ] }""")).Alterado);
    }

    [Fact]
    public async Task TirarAUltimaRegraDeUmaTagSoRegras_Recusado()
    {
        await using var amb = await Ambiente.CriarAsync();
        await amb.ImportarAsync(Completo);

        var r = await amb.Servico().SimularAsync(Cli, """{ "cliente": "CLI", "faixaValida": [] }""");

        Assert.Equal("somente_regras_sem_regra", Assert.Single(r.Previa!.Erros).Codigo);
    }

    [Fact]
    public async Task OutroCliente_NuncaETocado()
    {
        await using var amb = await Ambiente.CriarAsync();
        amb.Contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = "CLI2", TagName = "CLI2.NIVEL", SomenteEvidenciaIndependente = true });
        amb.Contexto.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = "CLI2", TagName = "CLI2.NIVEL", Minimo = 0, Maximo = 10 });
        await amb.SalvarAsync();

        await amb.ImportarAsync(Completo);
        await amb.ImportarAsync("""{ "cliente": "CLI", "faixaValida": [ { "tag": "CORRENTE", "minimo": 0, "maximo": 1 } ], "somenteEvidenciaIndependente": [] }""");

        Assert.Equal(10, (await amb.Contexto.TagsFaixasValidasIa.SingleAsync(x => x.ClienteId == "CLI2")).Maximo);
        Assert.True((await amb.Contexto.TagsIaConfig.SingleAsync(x => x.ClienteId == "CLI2")).SomenteEvidenciaIndependente);
    }

    [Fact]
    public async Task ArquivoVersionadoDoPk2_ELidoInteiro()
    {
        await using var amb = await Ambiente.CriarAsync();
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(raiz!.FullName, "IAApi.csproj")))
            raiz = raiz.Parent;
        var arquivo = await File.ReadAllTextAsync(Path.Combine(raiz.FullName, "config", "regras", "regras_PK2.json"));
        // Banco com só uma das tags: as outras entradas ficam de fora, com aviso.
        amb.Contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = "PK2", TagName = "PK2.TAG22" });
        await amb.SalvarAsync();

        var p = (await amb.Servico().SimularAsync("PK2", arquivo)).Previa!;

        Assert.Empty(p.Erros);
        Assert.Equal("PK2.TAG22", Assert.Single(p.Tags).TagName);
        Assert.Contains(p.Avisos, a => a.Codigo == "relacoes_ignoradas" && a.Mensagem.Contains("7 relações"));
        Assert.Equal(["tiposTag", "equipamentosTag", "regimes", "valorCongelado"], p.Avisos.Where(a => a.Codigo == "secao_ausente").Select(a => a.Secao));
    }

    /// <summary>Arquivo técnico da demo num banco sem nada além das tags: entra inteiro, sem relações.</summary>
    [Fact]
    public async Task ArquivoDaDemo_BancoNovoComAs20Tags_EntraInteiro_EReimportarNaoMuda()
    {
        await using var amb = await Ambiente.CriarAsync();
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(raiz!.FullName, "IAApi.csproj")))
            raiz = raiz.Parent;
        var arquivo = await File.ReadAllTextAsync(Path.Combine(raiz.FullName, "config", "regras", "tecnica_PK2_demo.json"));
        foreach (var n in Enumerable.Range(22, 16).Concat([40, 42, 43, 45]))
            amb.Contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = "PK2", TagName = $"PK2.TAG{n}" });
        await amb.SalvarAsync();

        var p = (await amb.Servico().SimularAsync("PK2", arquivo)).Previa!;
        Assert.Empty(p.Erros);
        // 57 linhas das regras e do contexto + 31 da comparação com o CLP (1 de alarmes, 19 códigos, 11 limites).
        Assert.Equal((88, 0, 0, 0), (p.Resumo.Entra, p.Resumo.Muda, p.Resumo.Sai, p.Resumo.Ignorado));
        Assert.DoesNotContain(p.Avisos, a => a.Codigo == "tag_sem_perfil" && a.Tag is "PK2.TAG48" or "PK2.TAG49");
        Assert.Equal(["Bomba B-01", "Bomba B-02", "Válvula de entrada XV-01"], p.Equipamentos.Select(e => e.Nome));
        Assert.DoesNotContain(p.Avisos, a => a.Codigo is "relacoes_ignoradas" or "tag_nao_cadastrada" or "mapa_ignorado");
        Assert.Equal("valorCongelado", Assert.Single(p.Avisos, a => a.Codigo == "secao_ausente").Secao);

        var r = (await amb.Servico().AplicarAsync("PK2", arquivo, p.Hash!)).Resultado!;
        Assert.True(r.Alterado);
        var c = amb.Contexto;
        Assert.Equal(
            [("PK2.TAG40", "contador"), ("PK2.TAG42", "digital"), ("PK2.TAG43", "digital"), ("PK2.TAG45", "digital")],
            (await c.TagsContextoIa.Where(x => x.TipoRepresentacao != null).OrderBy(x => x.TagName).ToListAsync())
                .Select(x => (x.TagName, x.TipoRepresentacao!)));
        // As 20 tags com equipamento; os da regra de estado batem com os nomes do contexto.
        var equipamentos = await c.TagsContextoIa.ToDictionaryAsync(x => x.TagName, x => x.Equipamento);
        Assert.Equal(20, equipamentos.Count(x => x.Value is not null));
        Assert.All(await c.TagsEstadosEquipamentoIa.Include(x => x.EquipamentoIa).ToListAsync(),
            e => Assert.Equal(e.EquipamentoIa!.Nome, equipamentos[e.TagName]));
        // Os 8 regimes da RC-12, como no banco: tag de regime, mapa e os componentes 2 e 3.
        var componentes = await c.TagsRegimesComponentesIa.OrderBy(x => x.Ordem).ToListAsync();
        var regimes = (await c.TagsRegimesOperacionaisIa.OrderBy(x => x.TagName).ToListAsync()).Select(x =>
            $"{x.TagName}={x.TagRegime}[{x.MapaEstados}]" + string.Concat(componentes.Where(k => k.ConfiguracaoId == x.Id).Select(k => $"+{k.TagRegime}[{k.MapaEstados}]")) +
            $" {x.LagMinutos}/{x.ToleranciaAlinhamentoMinutos}/{x.MinimoAmostrasPorRegime}/{x.Ativo}");
        static string Bomba(int tag, int uma, int outra) =>
            $"PK2.TAG{tag}=PK2.TAG{uma}[2:2;*:0]+PK2.TAG{outra}[2:2;*:0]+PK2.TAG46[380:380;*:450] 0/2/30/True";
        Assert.Equal(
            ["PK2.TAG24=PK2.TAG46[] 0/2/30/True", "PK2.TAG26=PK2.TAG45[] 0/2/30/True",
             Bomba(27, 42, 43), Bomba(28, 43, 42), Bomba(29, 42, 43), Bomba(30, 43, 42), Bomba(31, 42, 43), Bomba(32, 43, 42)], regimes);
        Assert.Empty(await c.TagsRelacoesIa.ToListAsync());
        // Comparação IA × CLP: uma linha, com as tags na grafia do cadastro (TAG48/49 com o prefixo do cliente).
        var clp = IAApi.Services.ComparacaoClp.ComparacaoClpArquivo.Desserializar((await c.ComparacoesClpIa.SingleAsync()).Conteudo)!;
        Assert.Equal(("PK2.TAG48", "PK2.TAG49", 60, 10), (clp.TagUltimoAlarme, clp.TagAlarmesAtivos, clp.ParMinutosAntes, clp.ParMinutosDepois));
        Assert.Equal(19, clp.Codigos.Count);
        Assert.False(clp.Codigo(4)!.Processo);
        Assert.Contains("PK2.TAG23", clp.Codigo(1)!.Tags);
        Assert.Contains("PK2.TAG23", clp.Codigo(2)!.Tags);
        Assert.Equal((450d, "abaixo"), clp.Limites.Where(l => l.Tag == "PK2.TAG23").Select(l => (l.Valor, l.Sentido)).Single());
        Assert.Equal(11, clp.Limites.Count);

        var de_novo = (await amb.Servico().SimularAsync("PK2", arquivo)).Previa!;
        Assert.Equal((0, 88), (de_novo.Resumo.Tags, de_novo.Resumo.Igual));
    }

    // ------------------------------------------------------------------
    // Controller
    // ------------------------------------------------------------------

    [Fact]
    public async Task Controller_Status()
    {
        await using var amb = await Ambiente.CriarAsync();

        Assert.Equal("corpo_vazio", Motivo(Assert.IsType<BadRequestObjectResult>(await amb.Controller(" ").Simular(Cli))));
        Assert.Equal("hash_ausente", Motivo(Assert.IsType<BadRequestObjectResult>(await amb.Controller(Completo).Aplicar(Cli, " "))));
        Assert.Equal("arquivo_grande", Motivo(Assert.IsType<BadRequestObjectResult>(
            await amb.Controller(new string(' ', ImportacaoTecnicaController.TamanhoMaximoBytes + 1)).Simular(Cli))));
        Assert.IsType<UnprocessableEntityObjectResult>(await amb.Controller("{").Simular(Cli));
        Assert.Equal("previa_diferente", Motivo(Assert.IsType<ConflictObjectResult>(await amb.Controller(Completo).Aplicar(Cli, "0000"))));

        var previa = Assert.IsType<PreviaImportacao>(Assert.IsType<OkObjectResult>(
            await amb.Controller("﻿" + Completo).Simular(Cli)).Value);
        var r = Assert.IsType<ResultadoImportacao>(Assert.IsType<OkObjectResult>(
            await amb.Controller(Completo).Aplicar(Cli, previa.Hash!.ToUpperInvariant())).Value);
        Assert.True(r.Alterado);
    }

    [Fact]
    public async Task Controller_BancoSemMigration_500()
    {
        await using var amb = await Ambiente.CriarAsync();
        await amb.Contexto.Database.ExecuteSqlRawAsync("DROP TABLE TagsBalancosMassaIa;");

        var r = Assert.IsType<ObjectResult>(await amb.Controller(Completo).Simular(Cli));
        Assert.Equal(500, r.StatusCode);
        Assert.Equal("banco_sem_migration", Motivo(r));
    }

    private static string Motivo(ObjectResult r) =>
        JsonSerializer.SerializeToElement(r.Value).GetProperty("motivo").GetString()!;

    // ------------------------------------------------------------------
    // Unidades
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("% x10", 628, "62,8 %")]
    [InlineData("bar x100", 450, "4,5 bar")]
    [InlineData("m3/h ×10", 1050, "105 m3/h")]
    [InlineData("A *10", 178, "17,8 A")]
    [InlineData("x10", 5, "0,5")]
    [InlineData("kg x0,1", 5, "50 kg")]
    [InlineData("mbar", 1234.5678, "1.234,568 mbar")]
    [InlineData("max10", 5, "5 max10")]
    [InlineData(null, 5, "5")]
    public void Unidade_MesmaRegraDoIAFront(string? unidade, double leitura, string esperado) =>
        Assert.Equal(esperado, UnidadeTag.Ler(unidade).Texto(leitura));

    // ------------------------------------------------------------------

    private sealed class CatalogoFalso(Dictionary<string, BridgeTagDto>? tags) : ICatalogoTags
    {
        public Task<IReadOnlyDictionary<string, BridgeTagDto>?> ObterAsync(string clienteId) =>
            Task.FromResult<IReadOnlyDictionary<string, BridgeTagDto>?>(tags);
    }

    private sealed class Ambiente : IAsyncDisposable
    {
        private readonly SqliteConnection _conexao;

        private Ambiente(SqliteConnection conexao, AppDbContext contexto) => (_conexao, Contexto) = (conexao, contexto);

        public AppDbContext Contexto { get; }

        public static async Task<Ambiente> CriarAsync()
        {
            var conexao = new SqliteConnection("Data Source=:memory:");
            await conexao.OpenAsync();
            var contexto = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexao).Options);
            await contexto.Database.MigrateAsync();
            foreach (var tag in new[] { "NIVEL", "VAZAO", "CORRENTE", "ESTADO", "VIDA", "PROIBIDA" })
                contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = Cli, TagName = "CLI." + tag });
            contexto.PerfisIa.Add(new TagPerfilIa { ClienteId = Cli, TagName = "CLI.NIVEL" });
            var amb = new Ambiente(conexao, contexto);
            await amb.SalvarAsync();
            return amb;
        }

        public async Task SalvarAsync()
        {
            await Contexto.SaveChangesAsync();
            Contexto.ChangeTracker.Clear();
        }

        public ImportacaoTecnicaService Servico(
            ICatalogoTags? catalogo = null, RegrasTagChaves? chaves = null, bool regimeCombinado = false)
        {
            var proibidas = new OperationalRegimeForbiddenTagsOptions
            {
                TagsProibidasPorCliente = new() { [Cli] = ["CLI.PROIBIDA"] }
            };
            return new(Contexto, chaves ?? new RegrasTagChaves(proibidas: proibidas),
                catalogo ?? new CatalogoFalso(new(StringComparer.OrdinalIgnoreCase)
                {
                    ["CLI.NIVEL"] = new() { FullName = "CLI.NIVEL", Unidade = "% x10", Descricao = "Nível do tanque" }
                }),
                Options.Create(new RegimeCombinadoOptions { Habilitado = regimeCombinado }));
        }

        public async Task<ResultadoImportacao> ImportarAsync(string arquivo)
        {
            var previa = await Servico().SimularAsync(Cli, arquivo);
            Assert.True(previa.Previa!.PodeAplicar, string.Join("; ", previa.Previa.Erros));
            var r = await Servico().AplicarAsync(Cli, arquivo, previa.Previa.Hash!);
            Assert.Equal(ImportacaoStatus.Ok, r.Status);
            return r.Resultado!;
        }

        public ImportacaoTecnicaController Controller(string corpo) => new(Servico())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { Request = { Body = new MemoryStream(Encoding.UTF8.GetBytes(corpo)) } }
            }
        };

        public async Task<int> TotalAsync() =>
            await Contexto.TagsContextoIa.CountAsync() + await Contexto.TagsRegimesOperacionaisIa.CountAsync() +
            await Contexto.TagsRegimesComponentesIa.CountAsync() + await Contexto.TagsContadoresVidaIa.CountAsync() +
            await Contexto.TagsEstadosEquipamentoIa.CountAsync() + await Contexto.TagsFaixasValidasIa.CountAsync() +
            await Contexto.TagsValoresCongeladosIa.CountAsync() + await Contexto.TagsBalancosMassaIa.CountAsync() +
            await Contexto.TagsIaConfig.CountAsync(x => x.SomenteEvidenciaIndependente);

        /// <summary>Configuração do cliente sem ids nem datas.</summary>
        public async Task<string> RetratoAsync()
        {
            var c = Contexto;
            return JsonSerializer.Serialize(new
            {
                tipos = await c.TagsContextoIa.OrderBy(x => x.TagName).Select(x => new { x.TagName, x.TipoRepresentacao }).ToListAsync(),
                regimes = await c.TagsRegimesOperacionaisIa.OrderBy(x => x.TagName)
                    .Select(x => new { x.TagName, x.TagRegime, x.MapaEstados, x.Ativo, x.ToleranciaEstado }).ToListAsync(),
                componentes = await c.TagsRegimesComponentesIa.OrderBy(x => x.Ordem)
                    .Select(x => new { x.Ordem, x.TagRegime, x.MapaEstados }).ToListAsync(),
                contadores = await c.TagsContadoresVidaIa.Select(x => new { x.TagName, x.AvancoEsperadoPorMinuto, x.ValorMaximo }).ToListAsync(),
                estados = await c.TagsEstadosEquipamentoIa.Select(x => new { x.TagName, x.EstadosAnomalos, x.RotulosEstados, x.EquipamentoIaId }).ToListAsync(),
                faixas = await c.TagsFaixasValidasIa.OrderBy(x => x.TagName).Select(x => new { x.TagName, x.Minimo, x.Maximo, x.MinimoIndicaFalha }).ToListAsync(),
                balancos = await c.TagsBalancosMassaIa.Select(x => new { x.TagName, x.Fluxos, x.Coeficiente, x.SaltoMaximoPorMinuto }).ToListAsync(),
                somente = await c.TagsIaConfig.Where(x => x.SomenteEvidenciaIndependente).Select(x => x.TagName).ToListAsync()
            });
        }

        public async ValueTask DisposeAsync()
        {
            await Contexto.DisposeAsync();
            await _conexao.DisposeAsync();
        }
    }
}
