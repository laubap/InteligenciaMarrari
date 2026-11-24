using IAApi.Cp300OfflineReplay;
using IAApi.Services.AnomalyDetection;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 43 (A4): --detector-faixa no replay, sobre o CSV sintetico dos
/// outros testes (TAG22 ~50 e ~65 depois do degrau; TAG28 = 0 ate T+39 e ~25
/// depois; TAG24 congelada). Escalas ficticias: TAG22 0 a 60 (so o maximo
/// indica falha) e TAG28 0 a 100 (o minimo indica falha). Offline: SQLite em
/// memoria e arquivos temporarios.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    private const string RegrasFaixa = """
        { "cliente": "PK2",
          "faixaValida": [
            { "tag": "TAG22", "minimo": 0, "maximo": 60 },
            { "tag": "TAG28", "minimo": 0, "maximo": 100, "minimoIndicaFalha": true, "observacao": "escala ficticia" }
          ] }
        """;

    [Fact]
    public async Task Faixa_AlarmaSoNasLeiturasInvalidas_NenhumUmParaZero_TagSemCadastroIgual()
    {
        var input = WriteCsv();
        var regras = Escrever("regras-faixa.json", RegrasFaixa);
        var basePath = Path.Combine(_root, "faixa-base.csv");
        var comPath = Path.Combine(_root, "faixa-com.csv");
        var log = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, basePath) with { RegrasPath = regras });
        var s = await Cp300Replay.RunAsync(Options(input, comPath) with
        {
            RegrasPath = regras, DetectorFaixa = true, Log = log
        });

        Assert.Equal(0, s.Divergencias);
        Assert.Equal(0, s.LeiturasComErro);
        Assert.Contains("Detector de faixa valida: ligado", log.ToString());
        Assert.Contains("retencao padrao 0 min", log.ToString());

        var antes = Decisoes(ReadOutput(basePath));
        var depois = Decisoes(ReadOutput(comPath));
        Assert.Equal(antes.Keys.Order(), depois.Keys.Order());

        // Nenhum minuto 1 -> 0; TAG24 (sem cadastro) igual.
        Assert.DoesNotContain(antes, p => p.Value.Decisao && !depois[p.Key].Decisao);
        Assert.All(antes.Where(p => p.Key.Tag == "TAG24"), p => Assert.Equal(p.Value.Decisao, depois[p.Key].Decisao));

        // TAG22 e TAG28: decisao = antes OU leitura invalida pelo cadastro (retencao 0).
        static bool Invalida(string tag, double v) => tag == "TAG22" ? v >= 60 : v <= 0;
        foreach (var (chave, d) in depois.Where(p => p.Key.Tag != "TAG24"))
            Assert.Equal(antes[chave].Decisao || Invalida(chave.Tag, d.Valor), d.Decisao);

        // Os dois casos acontecem no CSV.
        Assert.Contains(depois, p => p.Key.Tag == "TAG22" && p.Value.Valor >= 60);
        Assert.Contains(depois, p => p.Key.Tag == "TAG28" && p.Value.Valor == 0);

        var linhas = ReadOutput(comPath);
        Assert.All(linhas.Where(r => r["tag"] == "TAG24" && r["detector"] == FaixaValidaDetector.NomeDetector),
            r => Assert.Equal("0", r["aplicavel"]));
        Assert.Contains(linhas, r => r["tag"] == "TAG28" && r["detector"] == FaixaValidaDetector.NomeDetector &&
                                     r["aplicavel"] == "1");
    }

    [Fact]
    public async Task Faixa_RegrasSemAChave_SaidaIgualAoReplaySemRegras()
    {
        // Arquivo com faixas, mas sem --detector-faixa: nada e lido; saida igual byte a byte.
        var input = WriteCsv();
        var regras = Escrever("regras-faixa-sem-chave.json", RegrasFaixa);
        var semRegras = Path.Combine(_root, "faixa-sem-regras.csv");
        var comRegras = Path.Combine(_root, "faixa-com-regras-sem-chave.csv");

        await Cp300Replay.RunAsync(Options(input, semRegras));
        await Cp300Replay.RunAsync(Options(input, comRegras) with { RegrasPath = regras });

        Assert.Equal(File.ReadAllBytes(semRegras), File.ReadAllBytes(comRegras));
    }
}
