using System.Globalization;
using System.Text;
using IAApi.Cp300OfflineReplay;
using IAApi.Services.AnomalyDetection;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 45 (etapa 45.2): --detector-relacao no replay. CSV sintético
/// próprio: prevista fictícia TAG25 = 10 + 4 × TAG33 + 0,5 × TAG24 + desvio,
/// com TAG33 = 100 + 3 × (i mod 7), TAG24 = 450 + (i mod 5) e o estado TAG42 = 2,
/// mais: TAG42 = 0 de T+20 a T+29 (fora da condição), desvio +30 de T+30 a
/// T+49 e TAG33 sem leitura em T+5. Só a TAG25 entra no replay: entradas e
/// condição vêm só do histórico do CSV. Offline: SQLite em memória e
/// arquivos temporários.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    private const string RegrasRelacao = """
        { "cliente": "PK2",
          "relacoesTags": [
            { "tag": "TAG25", "nome": "Vazão pela potência", "entradas": "TAG33=4;TAG24=0.5", "intercepto": 10,
              "sigma1Minuto": 2, "toleranciaDesvio": 12, "multiplicador": 6, "condicaoEstado": "TAG42=2",
              "observacao": "relação fictícia" }
          ] }
        """;

    private const double ToleranciaRelacao = 12;
    private const int JanelaRelacao = 10;
    private const int PersistenciaRelacao = 3;

    [Fact]
    public async Task Relacao_DecisaoDaTag25_IgualAAntesOuARegraCalculadaNoTeste()
    {
        var input = WriteCsvRelacao();
        var regras = Escrever("regras-relacao.json", RegrasRelacao);
        var tags = new[] { "TAG25" };
        var basePath = Path.Combine(_root, "relacao-base.csv");
        var comPath = Path.Combine(_root, "relacao-com.csv");
        var log = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, basePath, tags: tags) with { RegrasPath = regras });
        var s = await Cp300Replay.RunAsync(Options(input, comPath, tags: tags) with
        {
            RegrasPath = regras, DetectorRelacao = true, Log = log
        });

        Assert.Equal(0, s.Divergencias);
        Assert.Equal(0, s.LeiturasComErro);
        Assert.Contains("Detector de relacao entre tags: ligado", log.ToString());
        Assert.Contains("janela padrao 10 min, persistencia padrao 3, tolerancia da condicao 0.001", log.ToString());
        Assert.Contains("relacao entre tags 1 (TAG25 [Vazão pela potência]: TAG33=4;TAG24=0.5 se TAG42=2)", log.ToString());

        var antes = Decisoes(ReadOutput(basePath));
        var depois = Decisoes(ReadOutput(comPath));
        Assert.Equal(antes.Keys.Order(), depois.Keys.Order());
        Assert.Equal(60, depois.Count);

        var serie = SerieRelacao();
        var confirmados = 0;
        foreach (var (chave, d) in depois)
        {
            var i = (int)(DateTime.ParseExact(chave.Minuto, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) - Inicio).TotalMinutes;
            var regra = RegraRelacaoNoMinuto(serie, i);
            confirmados += regra ? 1 : 0;
            // Nenhum minuto 1 -> 0, e a decisao = antes OU a regra.
            Assert.True((antes[chave].Decisao || regra) == d.Decisao,
                $"{chave.Minuto}: antes {antes[chave].Decisao}, regra {regra}, depois {d.Decisao}");
        }

        // Janelas validas so a partir de T+39 (fora da condicao ate T+29); o desvio
        // de T+30..T+49 confirma de T+41 a T+49. BACKLOG 45.2b: de T+50 em diante a
        // relacao voltou (residuo 0 no minuto) e o alarme desliga no mesmo minuto,
        // embora a media de 10 min ainda passe da tolerancia ate T+54.
        Assert.Equal(9, confirmados);
        Assert.False(RegraRelacaoNoMinuto(serie, 170));

        var linhas = ReadOutput(comPath).Where(r => r["detector"] == RelacaoTagsDetector.NomeDetector).ToList();
        Assert.Equal(60, linhas.Count);
        foreach (var linha in linhas)
        {
            var i = (int)(DateTime.ParseExact(linha["data_hora"], "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) - Inicio).TotalMinutes - 120;
            // TAG33 sem leitura em T+5 (janelas T+5..T+14) e fora da condicao T+20..T+29 (janelas T+20..T+38).
            var naoAplicavel = i is >= 5 and <= 14 or >= 20 and <= 38;
            Assert.Equal(naoAplicavel ? "0" : "1", linha["aplicavel"]);
        }
    }

    [Fact]
    public async Task Relacao_RegrasSemAChave_SaidaIgualAoReplaySemRegras()
    {
        var input = WriteCsvRelacao();
        var regras = Escrever("regras-relacao-sem-chave.json", RegrasRelacao);
        var tags = new[] { "TAG25" };
        var semRegras = Path.Combine(_root, "relacao-sem-regras.csv");
        var comRegras = Path.Combine(_root, "relacao-com-regras-sem-chave.csv");

        await Cp300Replay.RunAsync(Options(input, semRegras, tags: tags));
        await Cp300Replay.RunAsync(Options(input, comRegras, tags: tags) with { RegrasPath = regras });

        Assert.Equal(File.ReadAllBytes(semRegras), File.ReadAllBytes(comRegras));
    }

    [Fact]
    public async Task Relacao_PrevistaForaDoReplay_FicaDeFora_ComALinhaNoLog()
    {
        var input = WriteCsvRelacao();
        var regras = Escrever("regras-relacao-fora.json", RegrasRelacao.Replace("\"tag\": \"TAG25\"", "\"tag\": \"TAG26\""));
        var log = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, Path.Combine(_root, "relacao-fora.csv"), tags: ["TAG25"]) with
        {
            RegrasPath = regras, DetectorRelacao = true, Log = log
        });

        Assert.Contains("Regras: TAG26 esta no arquivo e fica fora do replay.", log.ToString());
        Assert.DoesNotContain(", relacao entre tags", log.ToString());
    }

    [Fact]
    public async Task Relacao_Expoente1Explicito_SaidaIgualBytePorByte()
    {
        // BACKLOG 46 (T46.1): "TAG33^1" é a mesma entrada que "TAG33" (forma canônica sem expoente 1).
        var input = WriteCsvRelacao();
        var semExpoente = Path.Combine(_root, "relacao-sem-expoente.csv");
        var comExpoente = Path.Combine(_root, "relacao-expoente-1.csv");

        await Cp300Replay.RunAsync(Options(input, semExpoente, tags: ["TAG25"]) with
        {
            RegrasPath = Escrever("regras-relacao-e0.json", RegrasRelacao), DetectorRelacao = true
        });
        await Cp300Replay.RunAsync(Options(input, comExpoente, tags: ["TAG25"]) with
        {
            RegrasPath = Escrever("regras-relacao-e1.json", RegrasRelacao.Replace("TAG33=4", "TAG33^1=4")), DetectorRelacao = true
        });

        Assert.Equal(File.ReadAllBytes(semExpoente), File.ReadAllBytes(comExpoente));
    }

    [Theory]
    [InlineData("\"tauMinutos\": 30,")]
    [InlineData("\"tauMinutos\": 30, \"sentidoDescontinuidade\": \"queda\",")]
    public async Task Relacao_Dinamica_AceitaEAvaliadaPeloReplay(string campos)
    {
        // BACKLOG 46 (T46.2): a relação com τ (e descontinuidade) é gravada e avaliada pelo detector.
        var input = WriteCsvRelacao();
        var regras = Escrever("regras-relacao-tau.json", RegrasRelacao.Replace("\"intercepto\": 10,", "\"intercepto\": 10, " + campos));
        var saida = Path.Combine(_root, "relacao-tau.csv");
        var log = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, saida, tags: ["TAG25"]) with { RegrasPath = regras, DetectorRelacao = true, Log = log });

        Assert.Contains(", relacao entre tags 1", log.ToString());
        Assert.Contains(File.ReadLines(saida), l => l.Contains("Relação entre tags", StringComparison.Ordinal));
    }

    /// <summary>
    /// Regra da relacao recalculada no teste: desvio medio das janelas de 10
    /// minutos que terminam em i, i-1 e i-2, todas com as tags presentes e na
    /// condicao, e |desvio| acima da tolerancia; e (45.2b) o residuo do minuto i
    /// tambem acima da tolerancia, no mesmo sentido do desvio da janela de i.
    /// </summary>
    private static bool RegraRelacaoNoMinuto(
        (Dictionary<int, double> Prevista, Dictionary<int, double> Potencia, Dictionary<int, double> Pressao,
            Dictionary<int, double> Estado) serie, int i)
    {
        double Residuo(int m) => serie.Prevista[m] - (10 + 4 * serie.Potencia[m] + 0.5 * serie.Pressao[m]);
        var desvioAtual = double.NaN;
        for (var k = 0; k < PersistenciaRelacao; k++)
        {
            var fim = i - k;
            var soma = 0.0;
            for (var m = fim - JanelaRelacao + 1; m <= fim; m++)
            {
                if (!serie.Prevista.ContainsKey(m) || !serie.Potencia.ContainsKey(m) || !serie.Pressao.ContainsKey(m) ||
                    !serie.Estado.TryGetValue(m, out var estado) || Math.Abs(estado - 2) > 0.001)
                    return false;
                soma += Residuo(m);
            }

            if (!(Math.Abs(soma / JanelaRelacao) > ToleranciaRelacao))
                return false;
            if (k == 0)
                desvioAtual = soma / JanelaRelacao;
        }

        var ultimo = Residuo(i);
        return Math.Abs(ultimo) > ToleranciaRelacao && ultimo > 0 == desvioAtual > 0;
    }

    private static (Dictionary<int, double> Prevista, Dictionary<int, double> Potencia, Dictionary<int, double> Pressao,
        Dictionary<int, double> Estado) SerieRelacao()
    {
        var prevista = new Dictionary<int, double>();
        var potencia = new Dictionary<int, double>();
        var pressao = new Dictionary<int, double>();
        var estado = new Dictionary<int, double>();
        for (var i = 0; i < TotalMinutos; i++)
        {
            var p = 100.0 + 3 * (i % 7);
            var h = 450.0 + i % 5;
            var desvio = i is >= 150 and <= 169 ? 30.0 : 0;
            prevista[i] = 10 + 4 * p + 0.5 * h + desvio;
            if (i != 125)
                potencia[i] = p;
            pressao[i] = h;
            estado[i] = i is >= 140 and <= 149 ? 0 : 2;
        }

        return (prevista, potencia, pressao, estado);
    }

    private string WriteCsvRelacao()
    {
        var path = Path.Combine(_root, "historico-relacao.csv");
        if (File.Exists(path))
            return path;

        var (prevista, potencia, pressao, estado) = SerieRelacao();
        var sb = new StringBuilder("ClienteId,TagName,DataHora,Valor\n");
        for (var i = 0; i < TotalMinutos; i++)
        {
            var ts = Inicio.AddMinutes(i).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            Append(sb, "TAG25", ts, prevista[i]);
            if (potencia.TryGetValue(i, out var p))
                Append(sb, "TAG33", ts, p);
            Append(sb, "TAG24", ts, pressao[i]);
            Append(sb, "TAG42", ts, estado[i]);
            Append(sb, "TAG73", ts, 0);
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return path;
    }
}
