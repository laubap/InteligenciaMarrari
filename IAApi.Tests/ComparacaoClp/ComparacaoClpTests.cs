using System.Text.Json;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.ComparacaoClp;
using IAApi.Services.Unidades;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IAApi.Tests.ComparacaoClp;

/// <summary>
/// Tela IA × alarmes do CLP: seção comparacaoClp do arquivo técnico, alarmes tirados das tags de alarme (TAG48/49
/// no PK2), episódios da IA, pares e a rota GET /api/comparacao-clp. Tudo offline (SQLite em memória, histórico
/// falso); nada lê o gabarito.
/// </summary>
public sealed class ComparacaoClpTests
{
    private static readonly DateTime D = new(2026, 12, 2, 0, 0, 0);
    private static DateTime H(int h, int m) => D.AddHours(h).AddMinutes(m);

    private static readonly ComparacaoClpConfig Config = new(
        "PK2.TAG48", "PK2.TAG49", 60, 10,
        [
            new CodigoAlarmeClp(1, "Falha Bomba B-01", true, ["PK2.TAG27", "PK2.TAG23"]),
            new CodigoAlarmeClp(2, "Falha Bomba B-02", true, ["PK2.TAG28", "PK2.TAG23"]),
            new CodigoAlarmeClp(4, "Fim de memória", false, []),
            new CodigoAlarmeClp(18, "Falha de Sensor (Fora de Faixa)", true, ["PK2.TAG23"])
        ],
        [new LimiteClpTag("PK2.TAG23", 450, "abaixo")]);

    private static string Curto(string t) => t.StartsWith("PK2.") ? t[4..] : t;

    private static List<(DateTime, double)> Serie(params (DateTime T, double V)[] pontos) => pontos.Select(p => (p.T, p.V)).ToList();

    // ------------------------------------------------------------------
    // Alarmes do CLP pelas tags de alarme
    // ------------------------------------------------------------------

    [Fact]
    public void Alarmes_CodigoEContagemNoMesmoMinuto_UmAlarme_TerminaQuandoAtivosVoltamA0()
    {
        var a = ComparacaoClpCalculo.ExtrairAlarmes(
            Serie((H(18, 58), 0), (H(18, 59), 4), (H(19, 9), 4), (H(19, 10), 0)),
            Serie((H(18, 58), 0), (H(18, 59), 1), (H(19, 9), 1), (H(19, 10), 0)),
            H(18, 0), H(20, 0));
        Assert.Equal([new AlarmeClpLido(4, H(18, 59), H(19, 10))], a);
    }

    [Fact]
    public void Alarmes_DoisNoMesmoMinuto_SoOUltimoCodigo_OOutroSemCodigo()
    {
        var a = ComparacaoClpCalculo.ExtrairAlarmes(
            Serie((H(17, 34), 0), (H(17, 35), 2)),
            Serie((H(17, 34), 0), (H(17, 35), 2)),
            H(17, 0), H(18, 0));
        Assert.Equal([(2, H(17, 35)), (0, H(17, 35))], a.Select(x => (x.Codigo, x.Inicio)));
        Assert.All(a, x => Assert.Null(x.Fim));
    }

    [Fact]
    public void Alarmes_CodigoUmMinutoAntesDaContagem_UmAlarmeSo()
    {
        var a = ComparacaoClpCalculo.ExtrairAlarmes(
            Serie((H(10, 0), 0), (H(10, 1), 10), (H(10, 2), 10)),
            Serie((H(10, 0), 0), (H(10, 1), 0), (H(10, 2), 1)),
            H(9, 0), H(11, 0));
        Assert.Equal([new AlarmeClpLido(10, H(10, 1), null)], a);
    }

    [Fact]
    public void Alarmes_ContagemUmMinutoAntesDoCodigo_UmAlarmeComOCodigoQueChegou()
    {
        var a = ComparacaoClpCalculo.ExtrairAlarmes(
            Serie((H(10, 0), 0), (H(10, 1), 0), (H(10, 2), 10)),
            Serie((H(10, 0), 0), (H(10, 1), 1), (H(10, 2), 1)),
            H(9, 0), H(11, 0));
        Assert.Equal([new AlarmeClpLido(10, H(10, 1), null)], a);
    }

    [Fact]
    public void Alarmes_JaAtivoAntesDoInicio_FicaDeFora_EAntesDaPrimeiraLeituraNadaComeca()
    {
        var a = ComparacaoClpCalculo.ExtrairAlarmes(
            Serie((H(9, 50), 4), (H(10, 0), 4), (H(10, 5), 0)),
            Serie((H(9, 50), 1), (H(10, 0), 1), (H(10, 5), 0)),
            H(10, 0), H(11, 0));
        Assert.Empty(a);

        // Sem leitura antes do início: a primeira só dá o estado.
        Assert.Empty(ComparacaoClpCalculo.ExtrairAlarmes(Serie((H(10, 0), 4)), Serie((H(10, 0), 1)), H(10, 0), H(11, 0)));
    }

    [Fact]
    public void Alarmes_ForaDeProcesso_SaemDaComparacao_ForaDaTabelaFicam()
    {
        Assert.False(ComparacaoClpCalculo.EntraNaComparacao(Config, 4));
        Assert.True(ComparacaoClpCalculo.EntraNaComparacao(Config, 1));
        Assert.True(ComparacaoClpCalculo.EntraNaComparacao(Config, 0));
        Assert.True(ComparacaoClpCalculo.EntraNaComparacao(Config, 13));
    }

    // ------------------------------------------------------------------
    // Episódios e pares
    // ------------------------------------------------------------------

    [Fact]
    public void Episodios_JuntaAte5Min_EContinuacaoDeAntesDoInicioFicaDeFora()
    {
        var anomalias = new[]
        {
            new AnomaliaIaLida(1, "PK2.TAG23", H(9, 57), 1, "antes"),
            new AnomaliaIaLida(2, "PK2.TAG23", H(10, 1), 1, "continua"),
            new AnomaliaIaLida(3, "PK2.TAG23", H(10, 20), 1253, "nova"),
            new AnomaliaIaLida(4, "PK2.TAG23", H(10, 25), 1200, "mesma"),
            new AnomaliaIaLida(5, "PK2.TAG27", H(10, 21), 300, "outra tag")
        };
        var e = ComparacaoClpCalculo.Episodios(anomalias, 5, H(10, 0), H(11, 0));
        Assert.Equal([(3, "PK2.TAG23", H(10, 20), H(10, 25)), (5, "PK2.TAG27", H(10, 21), H(10, 21))],
            e.Select(x => (x.AnomaliaId, x.Tag, x.Inicio, x.Ultima)));
        Assert.Equal((1253d, "nova"), (e[0].Valor, e[0].Mensagem));
    }

    [Theory]
    [InlineData(60, true)]   // IA 60 min antes: par (limite incluído)
    [InlineData(61, false)]
    [InlineData(0, true)]
    [InlineData(-10, true)]  // IA 10 min depois: par (limite incluído)
    [InlineData(-11, false)]
    public void Parear_JanelaDe60AntesA10Depois(int iaAntesMin, bool par)
    {
        var ia = new[] { new EpisodioIa(1, "PK2.TAG23", H(12, 0).AddMinutes(-iaAntesMin), H(12, 0), 1, null) };
        var clp = new[] { new AlarmeClpLido(1, H(12, 0), null) };
        var pares = ComparacaoClpCalculo.Parear(ia, clp, Config, Curto);
        Assert.Equal(par ? [new ParIaClp(0, 0, iaAntesMin)] : [], pares);
    }

    [Theory]
    [InlineData(10, true)]   // terminou 10 min antes do alarme: par (limite incluído)
    [InlineData(11, false)]  // terminou 11 min antes: não explica o alarme
    [InlineData(0, true)]    // última leitura anômala no minuto do alarme
    [InlineData(-5, true)]   // ainda ativa depois do alarme
    public void Parear_IaTerminadaHaMaisDeParMinutosAposFimIa_NaoFormaPar(int terminouAntesMin, bool par)
    {
        var ia = new[] { new EpisodioIa(1, "PK2.TAG23", H(11, 30), H(12, 0).AddMinutes(-terminouAntesMin), 1, null) };
        var clp = new[] { new AlarmeClpLido(1, H(12, 0), null) };
        Assert.Equal(par ? [new ParIaClp(0, 0, 30)] : [], ComparacaoClpCalculo.Parear(ia, clp, Config, Curto));

        // Configurável: com 15, a que terminou 11 min antes forma par.
        Assert.Single(ComparacaoClpCalculo.Parear(ia, clp, Config with { ParMinutosAposFimIa = 15 }, Curto));
    }

    [Fact]
    public void Parear_MaisDeUmaServe_FicaAMaisRecente_EUmaIaPodeSerParDeVariosAlarmes()
    {
        var ia = new[]
        {
            new EpisodioIa(7, "PK2.TAG27", H(11, 20), H(12, 0), 1, null),
            new EpisodioIa(5, "PK2.TAG23", H(11, 40), H(12, 0), 1, null),  // a mais recente para o 01
            new EpisodioIa(9, "PK2.TAG27", H(11, 40), H(11, 45), 1, null)   // mesmo início, mas terminou 15 min antes
        };
        var clp = new[] { new AlarmeClpLido(1, H(12, 0), null), new AlarmeClpLido(18, H(12, 2), null) };
        Assert.Equal([new ParIaClp(1, 0, 20), new ParIaClp(1, 1, 22)], ComparacaoClpCalculo.Parear(ia, clp, Config, Curto));

        // Empate no início: a de maior id.
        var empate = new[] { new EpisodioIa(8, "PK2.TAG23", H(11, 40), H(12, 0), 1, null), ia[1] };
        Assert.Equal([new ParIaClp(0, 0, 20)], ComparacaoClpCalculo.Parear(empate, clp[..1], Config, Curto));
    }

    [Fact]
    public void Parear_TagNaoRelacionada_CodigoForaDeProcesso_SemCodigo_NuncaFormamPar()
    {
        var ia = new[]
        {
            new EpisodioIa(1, "PK2.TAG28", H(12, 0), H(12, 0), 1, null),  // não é tag do código 01
            new EpisodioIa(2, "PK2.TAG23", H(12, 0), H(12, 0), 1, null)
        };
        var clp = new[] { new AlarmeClpLido(1, H(12, 5), null), new AlarmeClpLido(4, H(12, 5), null), new AlarmeClpLido(0, H(12, 5), null) };
        Assert.Equal([new ParIaClp(1, 0, 5)], ComparacaoClpCalculo.Parear(ia, clp, Config, Curto));
    }

    // ------------------------------------------------------------------
    // Seção comparacaoClp do arquivo técnico
    // ------------------------------------------------------------------

    private const string ComSecao = """
        { "cliente": "PK2",
          "comparacaoClp": {
            "tagUltimoAlarme": "TAG48", "tagAlarmesAtivos": "TAG49",
            // padrão 60 e 10
            "codigos": [ { "codigo": 1, "descricao": "Falha Bomba B-01", "processo": true, "tags": "TAG27;TAG23" },
                         { "codigo": 4, "descricao": "Fim de memória", "processo": false, "tags": "" } ],
            "limites": [ { "tag": "TAG23", "valor": 450, "sentido": "Abaixo", "observacao": "PSL + 100" } ] } }
        """;

    [Fact]
    public void Arquivo_SecaoValida_ViraConfig_ComPadroesDaJanela()
    {
        var leitura = RegrasTagArquivo.Analisar(ComSecao, "PK2", paraImportacao: true);
        Assert.Empty(leitura.Erros);
        var c = leitura.Plano!.ComparacaoClp!;
        Assert.Contains("comparacaoClp", leitura.Plano.Secoes);
        Assert.Equal(("TAG48", "TAG49", 60, 10), (c.TagUltimoAlarme, c.TagAlarmesAtivos, c.ParMinutosAntes, c.ParMinutosDepois));
        Assert.Equal(10, c.ParMinutosAposFimIa);
        Assert.Equal(["TAG27", "TAG23"], c.Codigo(1)!.Tags);
        Assert.Empty(c.Codigo(4)!.Tags);
        Assert.Equal(new LimiteClpTag("TAG23", 450, "abaixo", "PSL + 100"), Assert.Single(c.Limites));

        // Ida e volta pelo banco e pelo arquivo anterior.
        Assert.Equivalent(c, ComparacaoClpArquivo.Desserializar(ComparacaoClpArquivo.Serializar(c)));
        var deNovo = JsonSerializer.Serialize(new { cliente = "PK2", comparacaoClp = ComparacaoClpArquivo.ParaArquivo(c) });
        Assert.Equivalent(c, RegrasTagArquivo.Analisar(deNovo, "PK2", paraImportacao: true).Plano!.ComparacaoClp);
    }

    [Fact]
    public void Arquivo_ParMinutosAposFimIa_Lido_IdaEVolta_E_ConfigGravadaSemOCampo_UsaOPadrao()
    {
        var texto = ComSecao.Replace("// padrão 60 e 10", "\"parMinutosAposFimIa\": 5,");
        var c = RegrasTagArquivo.Analisar(texto, "PK2", paraImportacao: true).Plano!.ComparacaoClp!;
        Assert.Equal(5, c.ParMinutosAposFimIa);
        Assert.Equal(5, ComparacaoClpArquivo.Desserializar(ComparacaoClpArquivo.Serializar(c))!.ParMinutosAposFimIa);
        Assert.Equal(5, ComparacaoClpArquivo.ParaArquivo(c)["parMinutosAposFimIa"]);

        // Configuração gravada antes do campo existir (sem a propriedade no JSON do banco): padrão 10.
        var antiga = System.Text.Json.Nodes.JsonNode.Parse(ComparacaoClpArquivo.Serializar(c))!.AsObject();
        antiga.Remove("parMinutosAposFimIa");
        Assert.Equal(10, ComparacaoClpArquivo.Desserializar(antiga.ToJsonString())!.ParMinutosAposFimIa);
    }

    [Fact]
    public void Arquivo_SemASecao_ComoAntes_E_SecaoVaziaLimpa()
    {
        var sem = RegrasTagArquivo.Analisar("""{ "cliente": "PK2", "faixaValida": [] }""", "PK2", paraImportacao: true);
        Assert.Null(sem.Plano!.ComparacaoClp);
        Assert.DoesNotContain("comparacaoClp", sem.Plano.Secoes);

        var vazia = RegrasTagArquivo.Analisar("""{ "cliente": "PK2", "comparacaoClp": {} }""", "PK2", paraImportacao: true);
        Assert.Empty(vazia.Erros);
        Assert.Null(vazia.Plano!.ComparacaoClp);
        Assert.Contains("comparacaoClp", vazia.Plano.Secoes);
    }

    [Theory]
    [InlineData("""{ "tagUltimoAlarme": "TAG48", "tagAlarmesAtivos": "TAG49", "janela": 5 }""", "campo_desconhecido", "comparacaoClp")]
    [InlineData("""{ "tagUltimoAlarme": "TAG48", "codigos": [] }""", "campo_obrigatorio", "comparacaoClp")]
    [InlineData("""{ "tagUltimoAlarme": "TAG48", "tagAlarmesAtivos": "TAG49", "parMinutosAntes": -1 }""", "valor_invalido", "comparacaoClp")]
    [InlineData("""{ "tagUltimoAlarme": "TAG48", "tagAlarmesAtivos": "TAG49", "parMinutosAposFimIa": -1 }""", "valor_invalido", "comparacaoClp")]
    [InlineData("""{ "tagUltimoAlarme": "TAG48", "tagAlarmesAtivos": "TAG49", "codigos": [ { "codigo": 1, "descricao": "x", "processo": true }, { "codigo": 1, "descricao": "y", "processo": true } ] }""", "codigo_repetido", "comparacaoClp.codigos")]
    [InlineData("""{ "tagUltimoAlarme": "TAG48", "tagAlarmesAtivos": "TAG49", "codigos": [ { "codigo": 1, "descricao": "x" } ] }""", "campo_obrigatorio", "comparacaoClp.codigos")]
    [InlineData("""{ "tagUltimoAlarme": "TAG48", "tagAlarmesAtivos": "TAG49", "limites": [ { "tag": "TAG23", "valor": 1, "sentido": "baixo" } ] }""", "valor_invalido", "comparacaoClp.limites")]
    [InlineData("""{ "tagUltimoAlarme": "TAG48", "tagAlarmesAtivos": "TAG49", "codigos": [ { "codigo": 1, "descricao": "x", "processo": true, "tags": "TAG61" } ] }""", "tag_proibida", "comparacaoClp.codigos")]
    [InlineData("""{ "tagUltimoAlarme": "TAG61", "tagAlarmesAtivos": "TAG49" }""", "tag_proibida", "comparacaoClp")]
    public void Arquivo_SecaoInvalida_Erro(string secao, string codigo, string onde)
    {
        var leitura = RegrasTagArquivo.Analisar($$"""{ "cliente": "PK2", "comparacaoClp": {{secao}} }""", "PK2",
            t => t.EndsWith("TAG61"), paraImportacao: true);
        Assert.Null(leitura.Plano);
        Assert.Contains(leitura.Erros, e => e.Codigo == codigo && e.Secao == onde);
    }

    // ------------------------------------------------------------------
    // Serviço e rota (SQLite em memória, histórico falso)
    // ------------------------------------------------------------------

    /// <summary>
    /// Cenário do teste de 02/12 (o mesmo do modo de dados falsos do IAFront): 16:39 CLP 18 e IA na TAG23 (par, 0);
    /// 17:11 IA na TAG23 (1253 mbar); 17:35 CLP 01 e 02 no mesmo minuto. Pela TAG48 só sai o último código (02);
    /// o outro alarme vem "sem código" e não forma par.
    /// </summary>
    [Fact]
    public async Task Servico_CenarioDe0212()
    {
        await using var amb = await Ambiente.CriarAsync(Config);
        // 16:39: falha de sensor (falha 27), terminou às 16:48. 17:11: sucção baixa, ativa até o desarme das 17:35.
        amb.Anomalia(127, "PK2.TAG23", H(16, 39), 2500, "Anomalia na TAG23 às 16:39.");
        amb.Anomalia(128, "PK2.TAG23", H(16, 44), 2500, "Anomalia na TAG23 às 16:44.");
        amb.Anomalia(129, "PK2.TAG23", H(16, 48), 2500, "Anomalia na TAG23 às 16:48.");
        amb.Anomalia(103, "PK2.TAG23", H(17, 11), 1253, "Anomalia na TAG23 às 17:11.");
        foreach (var (id, m) in new[] { (104, 16), (105, 21), (106, 26), (107, 31), (108, 35) })
            amb.Anomalia(id, "PK2.TAG23", H(17, m), 900, $"Anomalia na TAG23 às 17:{m}.");
        await amb.SalvarAsync();
        amb.Historico.Series["PK2.TAG48"] = Serie((H(16, 38), 0), (H(16, 39), 18), (H(16, 45), 0), (H(17, 34), 0), (H(17, 35), 2));
        amb.Historico.Series["PK2.TAG49"] = Serie((H(16, 38), 0), (H(16, 39), 1), (H(16, 45), 0), (H(17, 34), 0), (H(17, 35), 2));

        var r = await amb.Servico().CompararAsync("pk2", H(16, 0), H(18, 0), agora: H(18, 30));

        Assert.Empty(r.Avisos);
        Assert.Equal((3, 2, 1, 1, 0, 0, 1, true), (r.Resumo.AlarmesClp, r.Resumo.AnomaliasIa, r.Resumo.IaAntes, r.Resumo.Juntos,
            r.Resumo.ClpAntes, r.Resumo.SoIa, r.Resumo.SoClp, r.Resumo.Configurado));
        var ia = r.Eventos.OfType<EventoIaDto>().ToList();
        var clp = r.Eventos.OfType<EventoClpDto>().ToList();
        Assert.Equal(["clp-18-202612021639", "ia-127", "ia-103", "clp-02-202612021735", "clp-00-202612021735"],
            r.Eventos.Select(e => e is EventoIaDto i ? i.Id : ((EventoClpDto)e).Id));
        Assert.Equal(("2026-12-02T16:39:00", "2026-12-02T16:45:00"), (clp[0].Inicio, clp[0].Fim));
        // A IA das 16:39 começou 56 min antes do 02 das 17:35 (dentro dos 60), mas terminou às 16:48, 47 min antes
        // do alarme (mais que os 10 de parMinutosAposFimIa): só forma par com o 18. O 02 fica com a das 17:11.
        Assert.Equal(["clp-18-202612021639"], ia[0].Pares);
        Assert.Equal(0, ia[0].DiferencaMin);
        Assert.Equal(["clp-02-202612021735"], ia[1].Pares);
        Assert.Equal(24, ia[1].DiferencaMin);
        Assert.Equal(("Anomalia na TAG23 às 17:11.", 1253d, "abaixo"), (ia[1].Descricao, ia[1].Valor, ia[1].LimiteClp!.Sentido));
        Assert.Equal(450, ia[1].LimiteClp!.Valor);
        Assert.Equal(["ia-103"], clp[1].Pares);
        Assert.Equal(24, clp[1].DiferencaMin);
        Assert.Empty(clp[2].Pares);
        Assert.Equal(["PK2.TAG28", "PK2.TAG23"], clp[1].Tags);
    }

    [Fact]
    public async Task Servico_SemConfiguracao_NaoConfigurado_SemTabela_Aviso_SemLeituras_Aviso()
    {
        await using (var amb = await Ambiente.CriarAsync(null))
        {
            var r = await amb.Servico().CompararAsync("PK2", H(16, 0), H(18, 0), agora: H(18, 30));
            Assert.False(r.Resumo.Configurado);
            Assert.Empty(r.Eventos);
        }

        await using (var amb = await Ambiente.CriarAsync(null))
        {
            await amb.Contexto.Database.ExecuteSqlRawAsync("DROP TABLE ComparacoesClpIa;");
            var r = await amb.Servico().CompararAsync("PK2", H(16, 0), H(18, 0), agora: H(18, 30));
            Assert.False(r.Resumo.Configurado);
            Assert.Contains("T48", Assert.Single(r.Avisos));
        }

        await using (var amb = await Ambiente.CriarAsync(Config))
        {
            // Bridge sem dados (ex.: PSi4 parado): eventos só da IA, com aviso por tag de alarme.
            var r = await amb.Servico().CompararAsync("PK2", H(16, 0), H(18, 0), agora: H(18, 30));
            Assert.True(r.Resumo.Configurado);
            Assert.Equal(2, r.Avisos.Count);
        }
    }

    [Fact]
    public async Task Servico_BridgeForaDoAr_Controller502()
    {
        await using var amb = await Ambiente.CriarAsync(Config);
        amb.Historico.Falha = new HttpRequestException("recusada");
        var r = await new ComparacaoClpController(amb.Servico()).Comparar("PK2", "2026-12-02T16:00:00", "2026-12-02T18:00:00");
        Assert.Equal(502, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Theory]
    [InlineData(null, "2026-12-02T18:00:00", "Informe o início e o fim do período.")]
    [InlineData("2026-12-02T18:00:00", "2026-12-02T18:00:00", "O fim do período deve ser depois do início.")]
    [InlineData("2026-11-20T00:00:00", "2026-11-28T00:00:00", "O período pode ter no máximo 7 dias.")]
    [InlineData("2026-12-02 16:00", "2026-12-02T18:00:00", "Datas no formato AAAA-MM-DDTHH:mm:ss, em horário local, sem fuso.")]
    public async Task Controller_PeriodoInvalido_400(string? inicio, string fim, string erro)
    {
        await using var amb = await Ambiente.CriarAsync(Config);
        var r = Assert.IsType<BadRequestObjectResult>(await new ComparacaoClpController(amb.Servico()).Comparar("PK2", inicio, fim));
        Assert.Equal(erro, JsonSerializer.SerializeToElement(r.Value).GetProperty("erro").GetString());
    }

    [Fact]
    public void Periodo_FimNoFuturo_400()
    {
        Assert.Equal("O fim do período não pode estar no futuro.",
            ComparacaoClpService.ValidarPeriodo(H(10, 0), H(12, 0), agora: H(11, 0)));
        Assert.Null(ComparacaoClpService.ValidarPeriodo(H(10, 0), H(12, 0), agora: H(12, 0)));
    }

    private sealed class HistoricoFalso : IHistoricoService
    {
        public Dictionary<string, List<(DateTime T, double V)>> Series { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Exception? Falha { get; set; }

        public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) =>
            throw new NotSupportedException();

        public List<LeituraBruta> BuscarHistoricoPorPeriodo(string clienteId, string tagName, DateTime inicio, DateTime fim)
        {
            if (Falha is not null)
                throw Falha;
            // Como o Bridge: período sem leitura vira exceção.
            var lidas = (Series.GetValueOrDefault(tagName) ?? [])
                .Where(p => p.T >= inicio && p.T <= fim)
                .Select(p => new LeituraBruta { DataHora = p.T, Valor = (float)p.V })
                .ToList();
            return lidas.Count > 0 ? lidas : throw new InvalidOperationException($"Nenhuma leitura foi encontrada para a tag '{tagName}'.");
        }
    }

    private sealed class CatalogoNulo : ICatalogoTags
    {
        public Task<IReadOnlyDictionary<string, BridgeTagDto>?> ObterAsync(string clienteId) =>
            Task.FromResult<IReadOnlyDictionary<string, BridgeTagDto>?>(new Dictionary<string, BridgeTagDto>(StringComparer.OrdinalIgnoreCase)
            {
                ["PK2.TAG23"] = new() { FullName = "PK2.TAG23", Unidade = "mbar" }
            });
    }

    private sealed class Ambiente : IAsyncDisposable
    {
        private readonly SqliteConnection _conexao;

        private Ambiente(SqliteConnection conexao, AppDbContext contexto) => (_conexao, Contexto) = (conexao, contexto);

        public AppDbContext Contexto { get; }
        public HistoricoFalso Historico { get; } = new();

        public static async Task<Ambiente> CriarAsync(ComparacaoClpConfig? config)
        {
            var conexao = new SqliteConnection("Data Source=:memory:");
            await conexao.OpenAsync();
            var contexto = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexao).Options);
            await contexto.Database.MigrateAsync();
            contexto.TagsIaConfig.Add(new TagIaConfig { ClienteId = "PK2", TagName = "PK2.TAG23" });
            if (config is not null)
                contexto.ComparacoesClpIa.Add(new ComparacaoClpConfigIa
                {
                    ClienteId = "PK2", Conteudo = ComparacaoClpArquivo.Serializar(config), DataAtualizacao = D
                });
            var amb = new Ambiente(conexao, contexto);
            await amb.SalvarAsync();
            return amb;
        }

        public void Anomalia(int id, string tag, DateTime quando, double valor, string mensagem) =>
            Contexto.AnomaliasDetectadas.Add(new AnomaliaDetectada
            {
                Id = id, ClienteId = "PK2", TagName = tag, TipoTag = "analogico", ValorRecebido = valor,
                EhAnomalia = true, Mensagem = mensagem, DataDeteccao = quando
            });

        public async Task SalvarAsync()
        {
            await Contexto.SaveChangesAsync();
            Contexto.ChangeTracker.Clear();
        }

        public ComparacaoClpService Servico() => new(Contexto, Historico, new CatalogoNulo());

        public async ValueTask DisposeAsync()
        {
            await Contexto.DisposeAsync();
            await _conexao.DisposeAsync();
        }
    }
}
