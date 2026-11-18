using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using IAApi.Configuration.TreinoPerfil;
using IAApi.Cp300OfflineReplay;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 27.1: --perfis no replay e o subcomando simular-perfis, sobre o
/// mesmo CSV sintetico dos outros testes do replay (TAG22, TAG24, TAG28, TAG73;
/// janela de 2 h; T = 02:00). Offline: SQLite em memoria e arquivos temporarios.
/// O periodo [00:00, 02:00) tem 120 pontos por tag, abaixo dos 720 padrao,
/// entao os testes do simular-perfis usam PontosMinimos menor.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    private static readonly string[] TagsDoCsv = ["TAG22", "TAG24", "TAG28"];

    private static TreinoPerfilLimites LimitesDoTeste(int pontosMinimos = 60) => new() { PontosMinimos = pontosMinimos };

    private Cp300ReplayOptions OptionsPerfis(string input, string output, string perfis) =>
        Options(input, output) with { InstanteTreino = null, PerfisPath = perfis, InicioReplay = T };

    [Fact]
    public async Task Perfis_DoSimularPerfis_SaidaIgualAoTreinoPorPeriodo_ByteAByte()
    {
        var input = WriteCsv();
        var json = Path.Combine(_root, "candidato.json");
        var resumo = await Cp300SimularPerfis.RunAsync(new Cp300SimularPerfisOptions
        {
            CsvEntrada = input, JsonSaida = json, Inicio = Inicio, Fim = T, Limites = LimitesDoTeste()
        });
        Assert.Empty(resumo.TagsBloqueadas);
        Assert.Equal(0, resumo.MinutosFalhaNoPeriodo);

        var porPeriodo = Path.Combine(_root, "por-periodo.csv");
        var porArquivo = Path.Combine(_root, "por-arquivo.csv");
        var sPeriodo = await Cp300Replay.RunAsync(Options(input, porPeriodo) with
        {
            InstanteTreino = null, TreinoInicio = Inicio, TreinoFim = T
        });
        var log = new StringWriter();
        var sArquivo = await Cp300Replay.RunAsync(OptionsPerfis(input, porArquivo, json) with { Log = log });

        // O perfil simulado e exatamente o que o treino grava: a deteccao sai igual.
        Assert.Equal(File.ReadAllText(porPeriodo), File.ReadAllText(porArquivo));
        Assert.Equal(sPeriodo.Leituras, sArquivo.Leituras);
        Assert.Equal(3, sArquivo.TagsReproduzidas);
        Assert.Empty(sArquivo.TagsIgnoradas);
        Assert.Empty(sArquivo.PontosTreino);
        Assert.Null(sArquivo.MinutosFalhaNoTreino);
        Assert.Equal(resumo.JsonSha256, sArquivo.PerfisSha256);
        Assert.Equal(Path.GetFullPath(json), sArquivo.PerfisArquivo);
        Assert.Contains("treino nao executado", log.ToString());
        Assert.Contains("Perfil TAG22: (arquivo) media=", log.ToString());

        // Candidato gravado com o nome do banco, a data = fim e sem o Id.
        var raiz = JsonNode.Parse(File.ReadAllText(json))!;
        Assert.Equal("PerfisIa", raiz["tabela"]!.GetValue<string>());
        Assert.Equal("PK2", raiz["clienteId"]!.GetValue<string>());
        var linhas = raiz["linhas"]!.AsArray();
        Assert.Equal(["PK2.TAG22", "PK2.TAG24", "PK2.TAG28"], linhas.Select(l => l!["TagName"]!.GetValue<string>()).ToArray());
        Assert.All(linhas, l => Assert.Equal("2026-01-01 02:00:00", l!["DataTreinamento"]!.GetValue<string>()));
        Assert.All(linhas, l => Assert.Null(l!.AsObject()["Id"]));
        Assert.DoesNotContain("Id", raiz["colunas"]!.AsArray().Select(c => c!.GetValue<string>()));
        Assert.True(File.Exists(resumo.RelatorioSaida));
    }

    [Fact]
    public async Task Perfis_FormatoQ3_SubstituiOPerfilNaDeteccao()
    {
        var input = WriteCsv();
        var json = PerfisQ3("q3.json", [LinhaQ3("PK2.TAG22", 40, 3), LinhaQ3("PK2.TAG24", 300, 2), LinhaQ3("TAG28", 1, 1)]);
        var output = Path.Combine(_root, "q3-saida.csv");
        var log = new StringWriter();

        var summary = await Cp300Replay.RunAsync(OptionsPerfis(input, output, json) with { Log = log });

        Assert.Equal(3, summary.TagsReproduzidas);
        Assert.Equal(3 * 60, summary.Leituras);
        var tag22 = ReadOutput(output).Where(r => r["tag"] == "TAG22").ToList();
        Assert.NotEmpty(tag22);
        Assert.All(tag22, r => Assert.Equal(40, D(r["media"])));
        Assert.All(tag22, r => Assert.Equal(3, D(r["desvio"])));
        Assert.Contains("Perfil TAG22: (arquivo) media=40 desvio=3 deadband=0.5 confianca=80", log.ToString());
    }

    public static TheoryData<string> CasosDeRecusa() =>
    [
        "com-treino-por-periodo", "com-treino-ate", "sem-inicio", "cliente-do-arquivo", "cliente-da-linha",
        "tag-repetida", "rotulo", "sem-media", "media-texto", "coluna-desconhecida", "tag-pedida-sem-perfil",
        "json-invalido", "tabela-errada", "linhas-vazia", "arquivo-inexistente", "sem-cliente"
    ];

    [Theory]
    [MemberData(nameof(CasosDeRecusa))]
    public async Task Perfis_Recusas_ArgumentException_SemGravarSaida(string caso)
    {
        var input = WriteCsv();
        var output = Path.Combine(_root, $"recusa-{caso}.csv");
        LinhaQ3Padrao[] padrao = [new("PK2.TAG22"), new("PK2.TAG24"), new("PK2.TAG28")];
        string Json(params JsonObject[] linhas) => PerfisQ3($"{caso}.json", linhas);
        JsonObject[] Linhas() => padrao.Select(p => LinhaQ3(p.Tag, 50, 1)).ToArray();
        var valido = Json(Linhas());

        var options = caso switch
        {
            "com-treino-por-periodo" => OptionsPerfis(input, output, valido) with { TreinoInicio = Inicio, TreinoFim = T },
            "com-treino-ate" => OptionsPerfis(input, output, valido) with { InstanteTreino = T },
            "sem-inicio" => OptionsPerfis(input, output, valido) with { InicioReplay = null },
            "cliente-do-arquivo" => OptionsPerfis(input, output, PerfisQ3($"{caso}.json", Linhas(), cliente: "PK7")),
            "cliente-da-linha" => OptionsPerfis(input, output, Json([.. Linhas()[..2], Com(LinhaQ3("TAG28", 1, 1), "ClienteId", "PK7")])),
            "tag-repetida" => OptionsPerfis(input, output, Json([.. Linhas(), LinhaQ3("TAG22", 1, 1)])),
            "rotulo" => OptionsPerfis(input, output, Json([.. Linhas(), LinhaQ3("PK2.TAG73", 0, 1)])),
            "sem-media" => OptionsPerfis(input, output, Json([.. Linhas()[..2], Sem(LinhaQ3("TAG28", 1, 1), "Media")])),
            "media-texto" => OptionsPerfis(input, output, Json([.. Linhas()[..2], Com(LinhaQ3("TAG28", 1, 1), "Media", "1")])),
            "coluna-desconhecida" => OptionsPerfis(input, output, Json([.. Linhas()[..2], Com(LinhaQ3("TAG28", 1, 1), "Mediaa", 1)])),
            "tag-pedida-sem-perfil" => OptionsPerfis(input, output, Json(Linhas()[..1])) with { Tags = ["TAG22", "TAG24"] },
            "json-invalido" => OptionsPerfis(input, output, Escrever($"{caso}.json", "{ \"linhas\": [ ")),
            "tabela-errada" => OptionsPerfis(input, output, PerfisQ3($"{caso}.json", Linhas(), ajustar: r => r["tabela"] = "Outra")),
            "linhas-vazia" => OptionsPerfis(input, output, Json()),
            "arquivo-inexistente" => OptionsPerfis(input, output, Path.Combine(_root, "nao-existe.json")),
            "sem-cliente" => OptionsPerfis(input, output, PerfisQ3($"{caso}.json",
                Linhas().Select(l => Sem(l, "ClienteId")).ToArray(), cliente: null)),
            _ => throw new ArgumentOutOfRangeException(nameof(caso))
        };

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => Cp300Replay.RunAsync(options));
        Assert.Contains("--perfis", ex.Message);
        Assert.False(File.Exists(output), "Nada deve ser gravado quando --perfis e recusado.");
    }

    [Fact]
    public async Task Perfis_SemTags_UsaSoAsTagsComPerfil_EListaAsOutras()
    {
        var input = WriteCsv();
        var json = PerfisQ3("parcial.json", [LinhaQ3("PK2.TAG22", 50, 1), LinhaQ3("PK2.TAG24", 300, 2), LinhaQ3("PK2.TAG99", 1, 1)]);
        var log = new StringWriter();

        var summary = await Cp300Replay.RunAsync(
            OptionsPerfis(input, Path.Combine(_root, "parcial.csv"), json) with { Tags = null, Log = log });

        Assert.Equal(2, summary.TagsReproduzidas);
        Assert.Equal(["TAG28: sem perfil em --perfis"], summary.TagsIgnoradas);
        Assert.Contains("Perfis: TAG99 esta no arquivo e fica fora do replay.", log.ToString());
    }

    [Fact]
    public async Task Perfis_TravaDoTreino_NaoSeAplica()
    {
        // Falha rotulada de 01:00 a 01:09, antes do replay: sem treino, nao bloqueia.
        var input = WriteCsv("falha-no-treino.csv", t => t >= Inicio.AddHours(1) && t < Inicio.AddMinutes(70));
        var json = PerfisQ3("trava.json", TagsDoCsv.Select(t => LinhaQ3(t, 50, 1)).ToArray());
        var log = new StringWriter();

        var summary = await Cp300Replay.RunAsync(OptionsPerfis(input, Path.Combine(_root, "trava.csv"), json) with { Log = log });

        Assert.Null(summary.MinutosFalhaNoTreino);
        Assert.Equal(3 * 60, summary.Leituras);
        Assert.Contains("Trava TAG73 (treino): nao se aplica (--perfis; nenhum treino).", log.ToString());
    }

    [Fact]
    public async Task SimularPerfis_TravaTag73_RecusaPeriodoComFalha_SemGravar()
    {
        var input = WriteCsv("falha-no-treino.csv", t => t >= Inicio.AddHours(1) && t < Inicio.AddMinutes(70));
        var json = Path.Combine(_root, "falha.json");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Cp300SimularPerfis.RunAsync(
            new Cp300SimularPerfisOptions
            {
                CsvEntrada = input, JsonSaida = json, Inicio = Inicio, Fim = T, Limites = LimitesDoTeste()
            }));

        Assert.Contains("TAG73", ex.Message);
        Assert.Contains("10 min", ex.Message);
        Assert.False(File.Exists(json));
    }

    [Fact]
    public async Task SimularPerfis_FimAntesDoInicio_ArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Cp300SimularPerfis.RunAsync(new Cp300SimularPerfisOptions
        {
            CsvEntrada = WriteCsv(), JsonSaida = Path.Combine(_root, "x.json"), Inicio = T, Fim = Inicio
        }));
    }

    [Fact]
    public async Task SimularPerfis_ComBloqueio_GravaSemATag_ERelata()
    {
        // TAG24 com 60 dos 120 minutos invalidos (NaN, descartados pelo CSV).
        var path = Path.Combine(_root, "com-buracos.csv");
        var sb = new StringBuilder("ClienteId,TagName,DataHora,Valor\n");
        for (var i = 0; i < 120; i++)
        {
            var ts = Inicio.AddMinutes(i).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            sb.Append($"PK2,TAG22,{ts},{(50 + Ruido(i, 0)).ToString(CultureInfo.InvariantCulture)}\n");
            sb.Append($"PK2,TAG24,{ts},{(i % 2 == 0 ? "NaN" : (300 + Ruido(i, 7)).ToString(CultureInfo.InvariantCulture))}\n");
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        var json = Path.Combine(_root, "bloqueio.json");

        var resumo = await Cp300SimularPerfis.RunAsync(new Cp300SimularPerfisOptions
        {
            CsvEntrada = path, JsonSaida = json, Inicio = Inicio, Fim = T, Limites = LimitesDoTeste(100)
        });

        Assert.Equal(["TAG24"], resumo.TagsBloqueadas);
        Assert.Null(resumo.MinutosFalhaNoPeriodo);
        var linhas = JsonNode.Parse(File.ReadAllText(json))!["linhas"]!.AsArray();
        Assert.Equal(["PK2.TAG22"], linhas.Select(l => l!["TagName"]!.GetValue<string>()).ToArray());
        var relatorio = File.ReadAllText(resumo.RelatorioSaida);
        Assert.Contains("| TAG24 | 60 / - / - | **bloqueada**", relatorio);
        Assert.Contains("## Bloqueios", relatorio);
        Assert.Contains("O período tem 60 pontos; o mínimo é 100.", relatorio);
        Assert.Contains("TAG73 ausente no CSV", relatorio);
    }

    [Fact]
    public async Task SimularPerfis_ComPerfisAtuais_AvisaMudancaGrande_ContraOArquivo()
    {
        var input = WriteCsv();
        // TAG22 tem media ~50; o "banco" diz 500 com desvio 1: mudanca grande.
        var atuais = PerfisQ3("atuais.json", [LinhaQ3("PK2.TAG22", 500, 1)]);
        var json = Path.Combine(_root, "contra-atuais.json");
        var log = new StringWriter();

        var resumo = await Cp300SimularPerfis.RunAsync(new Cp300SimularPerfisOptions
        {
            CsvEntrada = input, JsonSaida = json, Inicio = Inicio, Fim = T, Tags = ["TAG22", "TAG24"],
            PerfisAtuaisPath = atuais, Limites = LimitesDoTeste(), Log = log
        });

        var tag22 = resumo.Resultados.Single(r => r.TagName == "TAG22");
        Assert.Equal(500, tag22.PerfilAtual!.Media);
        Assert.Contains(tag22.Avisos, a => a.Codigo == "mudanca_grande");
        var tag24 = resumo.Resultados.Single(r => r.TagName == "TAG24");
        Assert.Null(tag24.PerfilAtual);
        Assert.DoesNotContain(tag24.Avisos, a => a.Codigo == "mudanca_grande");
        Assert.Contains("TAG24 sem perfil no arquivo (sem comparacao)", log.ToString());
        var relatorio = File.ReadAllText(resumo.RelatorioSaida);
        Assert.Contains("| TAG22 | 120 / ", relatorio);
        Assert.Contains("| 500 → ", relatorio);
        Assert.Contains("`mudanca_grande`", relatorio);
    }

    [Fact]
    public void Perfis_GravarELer_IdaEVolta_TodasAsColunas()
    {
        var original = new TagPerfilIa
        {
            Id = 0, ClienteId = "PK2", TagName = "TAG22", Media = 553.123456789012, DesvioPadrao = 0.1 + 0.2,
            Minimo = -1e-300, Maximo = 1e300, Amplitude = 7.5, PercentualZeros = 12.25, VariacaoMedia = 1.0 / 3,
            QuantidadePicos = 3, TotalRegistrosHistorico = 1437, TotalRegistrosUsados = 1135, TotalOutliersRemovidos = 302,
            VariacaoMinimaRelevante = 0.04, DeadbandSugerido = 0.05, ConfiancaDeadband = 87.5,
            VariacaoMinimaCalculadaAutomaticamente = true,
            JustificativaDeadbandSugerido = "Variação \"mínima\", com vírgula",
            DataTreinamento = new DateTime(2026, 11, 13, 15, 0, 0).AddTicks(1234567)
        };
        var json = Path.Combine(_root, "ida-volta.json");

        Cp300Perfis.Gravar(json, "teste", "PK2", [original]);
        var lido = Cp300Perfis.Ler(json, "PK2");

        Assert.Equal("PK2.TAG22", lido.PorTag["TAG22"].TagName);
        var copia = lido.CopiaPara("TAG22", "PK2");
        foreach (var propriedade in typeof(TagPerfilIa).GetProperties())
            Assert.Equal(propriedade.GetValue(original), propriedade.GetValue(copia));
        Assert.Equal(PerfilTagService.CalcularCarimbo(original), PerfilTagService.CalcularCarimbo(copia));
    }

    [Fact]
    public void Perfis_Colunas_SaoAsPropriedadesDeTagPerfilIa()
    {
        Assert.Equal(
            typeof(TagPerfilIa).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal),
            Cp300Perfis.Colunas.Order(StringComparer.Ordinal));
        Assert.Subset(Cp300Perfis.Colunas.ToHashSet(), Cp300Perfis.CamposDaDeteccao.ToHashSet());
    }

    [Theory]
    [InlineData("PK2.TAG22", "TAG22")]
    [InlineData("pk2.TAG22", "TAG22")]
    [InlineData(" PK2.TAG22 ", "TAG22")]
    [InlineData("TAG22", "TAG22")]
    [InlineData("PK7.TAG22", "PK7.TAG22")]
    public void Perfis_NomeCurto_RetiraSoOPrefixoDoCliente(string nome, string esperado)
    {
        Assert.Equal(esperado, Cp300Perfis.NomeCurto(nome, "PK2"));
        Assert.Equal("PK2." + Cp300Perfis.NomeCurto(nome, "PK2"), Cp300Perfis.NomeNoBanco(nome, "PK2"));
    }

    // --- Auxiliares -----------------------------------------------------

    private sealed record LinhaQ3Padrao(string Tag);

    /// <summary>Linha no formato Q3, com as 20 colunas e os tipos do SQLite (data texto, bool 0/1).</summary>
    private static JsonObject LinhaQ3(string tagName, double media, double desvio) => new()
    {
        ["Id"] = 7, ["ClienteId"] = "PK2", ["TagName"] = tagName, ["Media"] = media, ["DesvioPadrao"] = desvio,
        ["Minimo"] = media - 3 * desvio, ["Maximo"] = media + 3 * desvio,
        ["DataTreinamento"] = "2026-10-30 10:00:00.1234567", ["Amplitude"] = 6 * desvio, ["PercentualZeros"] = 0.0,
        ["QuantidadePicos"] = 0, ["VariacaoMedia"] = 0.5, ["TotalOutliersRemovidos"] = 0,
        ["TotalRegistrosHistorico"] = 180, ["TotalRegistrosUsados"] = 180, ["ConfiancaDeadband"] = 80.0,
        ["DeadbandSugerido"] = 0.5, ["JustificativaDeadbandSugerido"] = null,
        ["VariacaoMinimaCalculadaAutomaticamente"] = 1, ["VariacaoMinimaRelevante"] = 0.5
    };

    private static JsonObject Com(JsonObject linha, string campo, JsonNode? valor)
    {
        linha[campo] = valor;
        return linha;
    }

    private static JsonObject Sem(JsonObject linha, string campo)
    {
        linha.Remove(campo);
        return linha;
    }

    private string PerfisQ3(string nome, IEnumerable<JsonObject> linhas, string? cliente = "PK2",
        Action<JsonObject>? ajustar = null)
    {
        var raiz = new JsonObject { ["origem"] = "teste", ["tabela"] = "PerfisIa" };
        if (cliente is not null)
            raiz["clienteId"] = cliente;
        raiz["colunas"] = new JsonArray(Cp300Perfis.Colunas.Select(c => (JsonNode?)JsonValue.Create(c)).ToArray());
        raiz["linhas"] = new JsonArray(linhas.Select(l => (JsonNode?)l).ToArray());
        ajustar?.Invoke(raiz);
        return Escrever(nome, raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private string Escrever(string nome, string conteudo)
    {
        var path = Path.Combine(_root, nome);
        File.WriteAllText(path, conteudo, new UTF8Encoding(false));
        return path;
    }
}
