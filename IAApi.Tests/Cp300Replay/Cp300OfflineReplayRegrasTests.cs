using IAApi.Cp300OfflineReplay;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 43, G0 parte 2: --regras e --perfis repetido no replay, sobre o
/// mesmo CSV sintético dos outros testes do replay (TAG22, TAG24, TAG28,
/// TAG73). Offline: SQLite em memória e arquivos temporários. Até os
/// detectores de regra existirem (A2–A4), carregar regras não muda a saída.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    private const string RegrasDoTeste = """
        {
          "cliente": "PK2",
          "contadorVida":      [ { "tag": "TAG22", "avancoEsperadoPorMinuto": 1 } ],
          "estadoEquipamento": [ { "tag": "TAG28", "equipamento": "Equipamento 1", "estadosAnomalos": "7=Defeito" } ],
          "faixaValida":       [ { "tag": "TAG24", "minimo": 0, "maximo": 1000, "minimoIndicaFalha": true } ],
          "valorCongelado":    [ { "tag": "TAG24", "minimoMinutos": 30 } , { "tag": "FORA-DO-REPLAY", "ativo": false } ]
        }
        """;

    [Fact]
    public async Task Regras_SemChaveLigada_SaidaIgualByteAByte_ELogMostraACarga()
    {
        var input = WriteCsv();
        var regras = Escrever("regras.json", RegrasDoTeste);
        var sem = Path.Combine(_root, "sem-regras.csv");
        var com = Path.Combine(_root, "com-regras.csv");
        var logSem = new StringWriter();
        var logCom = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, sem) with { Log = logSem });
        var sCom = await Cp300Replay.RunAsync(Options(input, com) with { RegrasPath = regras, Log = logCom });

        Assert.Equal(File.ReadAllText(sem), File.ReadAllText(com));
        Assert.Equal(0, sCom.Divergencias);
        var log = logCom.ToString();
        Assert.Contains("Regras (--regras): " + Path.GetFullPath(regras), log);
        Assert.Contains("carregadas: contador de vida 1, estado do equipamento 1, faixa valida 1, ajuste do valor congelado 1", log);
        Assert.Contains("Regras: FORA-DO-REPLAY esta no arquivo e fica fora do replay.", log);
        // Fora as linhas das regras, o log e o mesmo.
        Assert.Equal(
            logSem.ToString(),
            string.Join(Environment.NewLine, log.Split(Environment.NewLine).Where(l => !l.StartsWith("Regras", StringComparison.Ordinal))));
    }

    [Fact]
    public async Task Regras_ComCongeladoLigado_SaoLidasMasNaoMudamASaida()
    {
        // A chave do valor congelado ligada faz o PredictionService ler o
        // ajuste por tag; o detector so o usa na A1.2. Saida igual a sem --regras.
        var input = WriteCsv();
        var regras = Escrever("regras-congelado.json", RegrasDoTeste);
        var sem = Path.Combine(_root, "congelado-sem-regras.csv");
        var com = Path.Combine(_root, "congelado-com-regras.csv");

        await Cp300Replay.RunAsync(Options(input, sem) with { DetectorValorCongelado = true });
        var sCom = await Cp300Replay.RunAsync(Options(input, com) with { DetectorValorCongelado = true, RegrasPath = regras });

        Assert.Equal(File.ReadAllText(sem), File.ReadAllText(com));
        Assert.Equal(0, sCom.Divergencias);
        Assert.Equal(0, sCom.LeiturasComErro);
    }

    [Theory]
    [InlineData("TAG73", "lista de tags proibidas")]
    [InlineData("TAG60", "lista de tags proibidas")]
    public async Task Regras_RotuloDoSimulador_Recusado(string tag, string trecho)
    {
        var input = WriteCsv();
        var regras = Escrever($"regras-{tag}.json",
            $$"""{ "cliente": "PK2", "faixaValida": [ { "tag": "{{tag}}", "minimo": 0, "maximo": 1 } ] }""");

        var ex = await Assert.ThrowsAsync<FormatException>(() =>
            Cp300Replay.RunAsync(Options(input, Path.Combine(_root, "x.csv")) with { RegrasPath = regras }));

        Assert.Contains(trecho, ex.Message);
    }

    [Fact]
    public async Task Regras_ArquivoDeOutroCliente_Recusado()
    {
        var input = WriteCsv();
        var regras = Escrever("regras-outro.json", RegrasDoTeste.Replace("\"PK2\"", "\"OUTRO\""));

        var ex = await Assert.ThrowsAsync<FormatException>(() =>
            Cp300Replay.RunAsync(Options(input, Path.Combine(_root, "y.csv")) with { RegrasPath = regras }));

        Assert.Contains("não de 'PK2'", ex.Message);
    }

    [Fact]
    public async Task PerfisRepetido_UniaoDosArquivos_SaidaIgualAUmArquivoSo()
    {
        var input = WriteCsv();
        var todos = PerfisQ3("todos.json", [LinhaQ3("PK2.TAG22", 40, 3), LinhaQ3("PK2.TAG24", 300, 2), LinhaQ3("TAG28", 1, 1)]);
        var parte1 = PerfisQ3("parte1.json", [LinhaQ3("PK2.TAG22", 40, 3), LinhaQ3("PK2.TAG24", 300, 2)]);
        var parte2 = PerfisQ3("parte2.json", [LinhaQ3("TAG28", 1, 1)]);
        var umSo = Path.Combine(_root, "um-so.csv");
        var dois = Path.Combine(_root, "dois.csv");
        var log = new StringWriter();

        await Cp300Replay.RunAsync(OptionsPerfis(input, umSo, todos));
        var s = await Cp300Replay.RunAsync(OptionsPerfis(input, dois, parte1) with
        {
            PerfisAdicionais = [parte2],
            Log = log
        });

        Assert.Equal(File.ReadAllText(umSo), File.ReadAllText(dois));
        Assert.Equal(3, s.TagsReproduzidas);
        Assert.Contains($"Perfis (--perfis): {Path.GetFullPath(parte1)} + {Path.GetFullPath(parte2)}", log.ToString());
        Assert.Contains(" + ", s.PerfisSha256);
    }

    [Fact]
    public async Task PerfisRepetido_TagEmDoisArquivos_Recusado()
    {
        var input = WriteCsv();
        var a = PerfisQ3("a.json", [LinhaQ3("PK2.TAG22", 40, 3)]);
        var b = PerfisQ3("b.json", [LinhaQ3("TAG22", 41, 3)]);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            Cp300Replay.RunAsync(OptionsPerfis(input, Path.Combine(_root, "z.csv"), a) with { PerfisAdicionais = [b] }));

        Assert.Contains("TAG22 esta em mais de um arquivo", ex.Message);
    }
}
