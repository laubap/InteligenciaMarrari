using IAApi.Cp300OfflineReplay;
using IAApi.Services.AnomalyDetection;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 43 (A3): --detector-estado e --tipo-representacao no replay, sobre o
/// CSV sintetico dos outros testes (TAG28 = 0 ate T+39 e ~25 depois). Cadastro
/// ficticio ("Equipamento 1", "0=Parada"). Offline: SQLite em memoria e
/// arquivos temporarios.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    private const string RegrasEstado = """
        { "cliente": "PK2",
          "estadoEquipamento": [ { "tag": "TAG28", "equipamento": "Equipamento 1", "estadosAnomalos": "0=Parada" } ] }
        """;

    [Fact]
    public async Task Estado_TagDigital_AlarmaSoNoEstadoCadastrado_SeisDaMediaBloqueados_OutrasTagsIguais()
    {
        var input = WriteCsv();
        var regras = Escrever("regras-estado.json", RegrasEstado);
        var tipos = new Dictionary<string, string> { ["TAG28"] = "digital" };
        var basePath = Path.Combine(_root, "estado-base.csv");
        var comPath = Path.Combine(_root, "estado-com.csv");
        var log = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, basePath) with { RegrasPath = regras, TiposRepresentacao = tipos });
        var s = await Cp300Replay.RunAsync(Options(input, comPath) with
        {
            RegrasPath = regras, TiposRepresentacao = tipos, DetectorEstado = true, Log = log
        });

        Assert.Equal(0, s.Divergencias);
        Assert.Equal(0, s.LeiturasComErro);
        Assert.Contains("Detector de estado do equipamento: ligado", log.ToString());
        Assert.Contains("Tipo (--tipo-representacao): TAG28 = digital", log.ToString());

        var antes = Decisoes(ReadOutput(basePath));
        var depois = Decisoes(ReadOutput(comPath));
        Assert.Equal(antes.Keys.Order(), depois.Keys.Order());

        // Nenhum minuto 1 -> 0; fora da TAG28, tudo igual.
        Assert.DoesNotContain(antes, p => p.Value.Decisao && !depois[p.Key].Decisao);
        Assert.All(antes.Where(p => p.Key.Tag != "TAG28"), p => Assert.Equal(p.Value.Decisao, depois[p.Key].Decisao));

        // TAG28: com o tipo digital, a media nunca alarma; o estado alarma so com valor 0.
        var tag28 = depois.Where(p => p.Key.Tag == "TAG28").ToList();
        Assert.NotEmpty(tag28);
        Assert.All(antes.Where(p => p.Key.Tag == "TAG28"), p => Assert.False(p.Value.Decisao));
        Assert.All(tag28, p => Assert.Equal(p.Value.Valor == 0, p.Value.Decisao));
        Assert.Equal(40, tag28.Count(p => p.Value.Decisao));

        var linhas28 = ReadOutput(comPath).Where(r => r["tag"] == "TAG28").ToList();
        Assert.Contains(linhas28, r => r["detector"] == EstadoEquipamentoDetector.NomeDetector && r["aplicavel"] == "1");
        Assert.All(linhas28.Where(r => r["detector"] != EstadoEquipamentoDetector.NomeDetector),
            r => Assert.Equal("0", r["aplicavel"]));
    }

    [Fact]
    public async Task Estado_SemCadastroDaTag_DetectorNaoAplicavel_DecisoesIguais()
    {
        // Detector ligado, mas o arquivo nao tem estado para as tags: decisoes iguais.
        var input = WriteCsv();
        var basePath = Path.Combine(_root, "estado-sem-cadastro-base.csv");
        var comPath = Path.Combine(_root, "estado-sem-cadastro-com.csv");

        await Cp300Replay.RunAsync(Options(input, basePath));
        await Cp300Replay.RunAsync(Options(input, comPath) with { DetectorEstado = true });

        var antes = Decisoes(ReadOutput(basePath));
        var depois = Decisoes(ReadOutput(comPath));
        Assert.All(antes, p => Assert.Equal(p.Value.Decisao, depois[p.Key].Decisao));
        Assert.All(ReadOutput(comPath).Where(r => r["detector"] == EstadoEquipamentoDetector.NomeDetector),
            r => Assert.Equal("0", r["aplicavel"]));
    }

    [Fact]
    public async Task TipoRepresentacao_RotuloRecusado_TagForaDoReplayAvisada()
    {
        var input = WriteCsv();

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => Cp300Replay.RunAsync(
            Options(input, Path.Combine(_root, "tipo-rotulo.csv")) with
            {
                TiposRepresentacao = new Dictionary<string, string> { ["TAG73"] = "digital" }
            }));
        Assert.Contains("rotulo", ex.Message);

        var log = new StringWriter();
        await Cp300Replay.RunAsync(Options(input, Path.Combine(_root, "tipo-fora.csv")) with
        {
            TiposRepresentacao = new Dictionary<string, string> { ["TAG99"] = "digital" },
            Log = log
        });
        Assert.Contains("Tipo (--tipo-representacao): TAG99 fica fora do replay.", log.ToString());
    }

    private static Dictionary<(string Tag, string Minuto), (double Valor, bool Decisao)> Decisoes(
        List<Dictionary<string, string>> linhas) =>
        linhas
            .GroupBy(r => (r["tag"], r["data_hora"]))
            .ToDictionary(
                g => g.Key,
                g => (double.Parse(g.First()["valor"], System.Globalization.CultureInfo.InvariantCulture),
                      g.First()["decisao_final"] == "1"));
}
