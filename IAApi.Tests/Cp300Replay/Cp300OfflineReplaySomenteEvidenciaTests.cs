using IAApi.Cp300OfflineReplay;
using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 43 (A5): opção "só evidência independente" no replay (seção
/// somenteEvidenciaIndependente do --regras), sobre o CSV sintético dos outros
/// testes. Escalas fictícias (as mesmas do teste da faixa): TAG22 0 a 60 e
/// TAG28 0 a 100 (só a TAG28 com a opção). Offline: SQLite em memória e arquivos temporários.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    private const string RegrasSoEvidencia = """
        { "cliente": "PK2",
          "faixaValida": [
            { "tag": "TAG22", "minimo": 0, "maximo": 60 },
            { "tag": "TAG28", "minimo": 0, "maximo": 100, "minimoIndicaFalha": true }
          ],
          "somenteEvidenciaIndependente": [ { "tag": "TAG28" } ] }
        """;

    private static readonly HashSet<string> SeisDaMedia =
        ["Z-Score", "Mediana e MAD", "EWMA", "Taxa de variação", "Persistência", "Mudança de patamar"];

    [Fact]
    public async Task SoEvidencia_TagComAOpcao_DecideSoPelaFaixa_AsOutrasIguais()
    {
        var input = WriteCsv();
        var comOpcao = Escrever("regras-so-evidencia.json", RegrasSoEvidencia);
        var semOpcao = Escrever("regras-faixa-a5.json", RegrasFaixa);
        var faixaPath = Path.Combine(_root, "so-evidencia-faixa.csv");
        var comPath = Path.Combine(_root, "so-evidencia-com.csv");
        var log = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, faixaPath) with { RegrasPath = semOpcao, DetectorFaixa = true });
        var s = await Cp300Replay.RunAsync(Options(input, comPath) with
        {
            RegrasPath = comOpcao, DetectorFaixa = true, Log = log
        });

        Assert.Equal(0, s.Divergencias);
        Assert.Equal(0, s.LeiturasComErro);
        Assert.Contains("so evidencia independente 1 (TAG28)", log.ToString());

        var faixa = Decisoes(ReadOutput(faixaPath));
        var com = Decisoes(ReadOutput(comPath));
        Assert.Equal(faixa.Keys.Order(), com.Keys.Order());

        // TAG28: decisão = só a leitura inválida pelo cadastro (mínimo indica falha; a média não conta).
        foreach (var (chave, d) in com.Where(p => p.Key.Tag == "TAG28"))
            Assert.Equal(d.Valor <= 0, d.Decisao);
        Assert.Contains(com, p => p.Key.Tag == "TAG28" && p.Value.Decisao);
        // Pré-condição: sem a opção, a média alarmava a TAG28 em algum minuto válido.
        Assert.Contains(faixa, p => p.Key.Tag == "TAG28" && p.Value.Decisao && p.Value.Valor > 0);

        // As outras tags: iguais à rodada com a faixa e sem a opção.
        Assert.All(com.Where(p => p.Key.Tag != "TAG28"), p => Assert.Equal(faixa[p.Key], p.Value));

        // Os 6 da média ficam bloqueados na TAG28; na TAG22 (sem a opção), não.
        var linhas = ReadOutput(comPath);
        Assert.All(linhas.Where(r => r["tag"] == "TAG28" && SeisDaMedia.Contains(r["detector"])),
            r => Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, r["motivo_nao_aplicavel"]));
        Assert.Contains(linhas, r => r["tag"] == "TAG28" && r["detector"] == FaixaValidaDetector.NomeDetector &&
                                     r["aplicavel"] == "1");
        Assert.DoesNotContain(linhas, r => r["tag"] == "TAG22" && SeisDaMedia.Contains(r["detector"]) &&
                                           r["motivo_nao_aplicavel"] == DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy);
    }

    [Fact]
    public async Task SoEvidencia_RegrasSemAChave_SaidaIgualAoReplaySemRegras()
    {
        // Com a opção no arquivo, mas sem nenhuma chave de regra: nada é lido; saída igual byte a byte.
        var input = WriteCsv();
        var regras = Escrever("regras-so-evidencia-sem-chave.json", RegrasSoEvidencia);
        var semRegras = Path.Combine(_root, "so-evidencia-sem-regras.csv");
        var comRegras = Path.Combine(_root, "so-evidencia-com-regras-sem-chave.csv");

        await Cp300Replay.RunAsync(Options(input, semRegras));
        await Cp300Replay.RunAsync(Options(input, comRegras) with { RegrasPath = regras });

        Assert.Equal(File.ReadAllBytes(semRegras), File.ReadAllBytes(comRegras));
    }
}
