using IAApi.Cp300OfflineReplay;
using IAApi.Services.AnomalyDetection;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 41.B: correção na fonte (<c>Bridge:HistoricoPeriodoIncluiFim</c>)
/// no replay, com a mesma função do <c>BridgeHistoricoService</c>. Com o fim
/// exclusivo do Bridge real, relação e balanço nunca são avaliados e o regime
/// usa o estado do minuto anterior nas trocas; com a correção, a saída volta
/// a ser idêntica à do replay inclusivo. Usa os CSVs sintéticos dos testes de
/// relação, balanço e regime. Offline: SQLite em memória e arquivos
/// temporários.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    [Fact]
    public async Task Relacao_FimExclusivo_NuncaAvaliada_ComACorrecaoNaFonte_IgualAoInclusivo()
    {
        var input = WriteCsvRelacao();
        var regras = Escrever("regras-relacao-41b.json", RegrasRelacao);
        var (incl, excl, fonte) = await TresModos(input, ["TAG25"], o => o with { RegrasPath = regras, DetectorRelacao = true });

        var linhasIncl = Linhas(incl.Csv, RelacaoTagsDetector.NomeDetector);
        var linhasExcl = Linhas(excl.Csv, RelacaoTagsDetector.NomeDetector);
        Assert.Equal(60, linhasExcl.Count);
        Assert.Contains(linhasIncl, r => r["aplicavel"] == "1");
        Assert.All(linhasExcl, r => Assert.Equal("0", r["aplicavel"]));
        Assert.Equal(File.ReadAllBytes(incl.Csv), File.ReadAllBytes(fonte.Csv));

        // Contadores no fim do log: os mesmos números da saída.
        var aplicaveisIncl = linhasIncl.Count(r => r["aplicavel"] == "1");
        Assert.Contains($"RELACAO ENTRE TAGS: RESUMO Cliente=PK2 Tag=TAG25 avaliadas={aplicaveisIncl} nao_avaliaveis={60 - aplicaveisIncl} ", incl.Log);
        Assert.Contains("RELACAO ENTRE TAGS: RESUMO Cliente=PK2 Tag=TAG25 avaliadas=0 nao_avaliaveis=60 ultima_avaliada=- ", excl.Log);
        Assert.Contains("ultimo_motivo=NoContiguousHistory ultimo_detalhe=\"Sem leitura de TAG33 em ", excl.Log);
        Assert.Contains($"RELACAO ENTRE TAGS: RESUMO Cliente=PK2 Tag=TAG25 avaliadas={aplicaveisIncl} ", fonte.Log);
        Assert.Contains("Bridge:HistoricoPeriodoIncluiFim ligada", fonte.Log);
    }

    [Fact]
    public async Task Balanco_FimExclusivo_NuncaAvaliado_ComACorrecaoNaFonte_IgualAoInclusivo()
    {
        var input = WriteCsvBalanco();
        var regras = Escrever("regras-balanco-41b.json", RegrasBalanco);
        var (incl, excl, fonte) = await TresModos(input, ["TAG22"], o => o with { RegrasPath = regras, DetectorBalanco = true });

        var linhasIncl = Linhas(incl.Csv, BalancoMassaDetector.NomeDetector);
        Assert.Contains(linhasIncl, r => r["aplicavel"] == "1");
        Assert.All(Linhas(excl.Csv, BalancoMassaDetector.NomeDetector), r => Assert.Equal("0", r["aplicavel"]));
        Assert.Equal(File.ReadAllBytes(incl.Csv), File.ReadAllBytes(fonte.Csv));
        Assert.Contains("BALANCO DE MASSA: RESUMO Cliente=PK2 Tag=TAG22 avaliadas=0 nao_avaliaveis=60 ", excl.Log);
        Assert.Contains($"BALANCO DE MASSA: RESUMO Cliente=PK2 Tag=TAG22 avaliadas={linhasIncl.Count(r => r["aplicavel"] == "1")} ", fonte.Log);
    }

    [Fact]
    public async Task Regime_FimExclusivo_ComACorrecaoNaFonte_IgualAoInclusivo_ComOuSemACorrecaoA()
    {
        var input = WriteRegimeCsv();
        var regimes = Cp300Replay.ParseRegimes(["TAG30=TAG43"]);
        var (incl, _, fonte) = await TresModos(input, ["TAG30"], o => o with { Regimes = regimes });
        var fonteEA = Path.Combine(_root, $"regime-fonte-a-{Guid.NewGuid():N}.csv");

        await Cp300Replay.RunAsync(Options(input, fonteEA, tags: ["TAG30"], regimes: regimes) with
        {
            HistoricoPeriodoFimExclusivo = true,
            HistoricoPeriodoIncluiFim = true,
            RegimeIncluiMinutoDaLeitura = true
        });

        Assert.Equal(File.ReadAllBytes(incl.Csv), File.ReadAllBytes(fonte.Csv));
        Assert.Equal(File.ReadAllBytes(incl.Csv), File.ReadAllBytes(fonteEA));
        Assert.Contains("Contadores de relacao/balanco: nenhuma tag com relacao entre tags ou balanco de massa.", incl.Log);
    }

    [Fact]
    public async Task CorrecaoNaFonte_SemFimExclusivo_SaidaIgualAoInclusivo_ELogSoComAsLinhasDasOpcoes()
    {
        // Fonte inclusiva + correção: pede fim + 1 min e corta em fim = o mesmo [inicio, fim].
        var input = WriteCsvRelacao();
        var regras = Escrever("regras-relacao-41b-incl.json", RegrasRelacao);
        var basePath = Path.Combine(_root, $"relacao-41b-base-{Guid.NewGuid():N}.csv");
        var comPath = Path.Combine(_root, $"relacao-41b-fonte-incl-{Guid.NewGuid():N}.csv");
        var logBase = new StringWriter();
        var logCom = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, basePath, tags: ["TAG25"]) with
        {
            RegrasPath = regras, DetectorRelacao = true, Log = logBase
        });
        await Cp300Replay.RunAsync(Options(input, comPath, tags: ["TAG25"]) with
        {
            RegrasPath = regras, DetectorRelacao = true, HistoricoPeriodoIncluiFim = true, Log = logCom
        });

        Assert.Equal(File.ReadAllBytes(basePath), File.ReadAllBytes(comPath));
        Assert.DoesNotContain("RESUMO", logBase.ToString());
        Assert.DoesNotContain("HistoricoPeriodoIncluiFim", logBase.ToString());
        var extras = Linhas(logCom.ToString()).Except(Linhas(logBase.ToString())).ToList();
        Assert.All(extras, l => Assert.True(l.Contains("HistoricoPeriodoIncluiFim") || l.StartsWith("Saida:"), l));
    }

    // ---- Apoio -------------------------------------------------------------

    private sealed record Execucao(string Csv, string Log);

    /// <summary>incl (padrão), excl (fim exclusivo do Bridge) e excl + correção na fonte, com os contadores no log.</summary>
    private async Task<(Execucao Incl, Execucao Excl, Execucao Fonte)> TresModos(
        string input, string[] tags, Func<Cp300ReplayOptions, Cp300ReplayOptions> configurar)
    {
        async Task<Execucao> Rodar(string modo, bool exclusivo, bool fonte)
        {
            var csv = Path.Combine(_root, $"41b-{modo}-{Guid.NewGuid():N}.csv");
            var log = new StringWriter();
            await Cp300Replay.RunAsync(configurar(Options(input, csv, tags: tags)) with
            {
                HistoricoPeriodoFimExclusivo = exclusivo,
                HistoricoPeriodoIncluiFim = fonte,
                ContadoresRelacaoBalanco = true,
                Log = log
            });
            return new Execucao(csv, log.ToString());
        }

        return (await Rodar("incl", false, false), await Rodar("excl", true, false), await Rodar("fonte", true, true));
    }

    private static List<Dictionary<string, string>> Linhas(string csv, string detector) =>
        ReadOutput(csv).Where(r => r["detector"] == detector).ToList();

    private static IEnumerable<string> Linhas(string texto) =>
        texto.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r'));
}
