using System.Globalization;
using System.Text;
using IAApi.Cp300OfflineReplay;
using IAApi.Services.AnomalyDetection;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 44 (etapa 44.2): --detector-balanco no replay. CSV sintetico proprio:
/// nivel ficticio TAG22, entrada TAG26 = 10 e saida TAG25 alternando 4 e 8 a
/// cada 20 min, com o nivel seguindo o balanco (coeficiente 0,5, vazoes pela
/// media dos dois minutos), mais: deficit de 4 por minuto de T+15 a T+34, um
/// degrau de -60 em T+45 (descontinuidade) e TAG26 sem leitura em T+5. So a
/// TAG22 entra no replay: as vazoes vem so do historico do CSV. Offline:
/// SQLite em memoria e arquivos temporarios.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    private const string RegrasBalanco = """
        { "cliente": "PK2",
          "balancoMassa": [
            { "tag": "TAG22", "fluxos": "TAG26=+1;TAG25=-1", "coeficiente": 0.5, "toleranciaDeficit": 2,
              "saltoMaximoPorMinuto": 20, "observacao": "balanco ficticio" }
          ] }
        """;

    private const double CoeficienteBalanco = 0.5;
    private const double ToleranciaBalanco = 2;
    private const double SaltoBalanco = 20;
    private const int JanelaBalanco = 10;
    private const int PersistenciaBalanco = 3;

    [Fact]
    public async Task Balanco_DecisaoDaTag22_IgualAAntesOuARegraCalculadaNoTeste()
    {
        var input = WriteCsvBalanco();
        var regras = Escrever("regras-balanco.json", RegrasBalanco);
        var tags = new[] { "TAG22" };
        var basePath = Path.Combine(_root, "balanco-base.csv");
        var comPath = Path.Combine(_root, "balanco-com.csv");
        var log = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, basePath, tags: tags) with { RegrasPath = regras });
        var s = await Cp300Replay.RunAsync(Options(input, comPath, tags: tags) with
        {
            RegrasPath = regras, DetectorBalanco = true, Log = log
        });

        Assert.Equal(0, s.Divergencias);
        Assert.Equal(0, s.LeiturasComErro);
        Assert.Contains("Detector de balanco de massa: ligado", log.ToString());
        Assert.Contains("janela padrao 10 min, persistencia padrao 3", log.ToString());
        Assert.Contains("balanco de massa 1 (TAG22: TAG26=+1;TAG25=-1)", log.ToString());

        var antes = Decisoes(ReadOutput(basePath));
        var depois = Decisoes(ReadOutput(comPath));
        Assert.Equal(antes.Keys.Order(), depois.Keys.Order());
        Assert.Equal(60, depois.Count);

        var serie = SerieBalanco();
        var confirmados = 0;
        foreach (var (chave, d) in depois)
        {
            var i = (int)(DateTime.ParseExact(chave.Minuto, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) - Inicio).TotalMinutes;
            var regra = RegraBalancoNoMinuto(serie, i);
            confirmados += regra ? 1 : 0;
            // Nenhum minuto 1 -> 0, e a decisao = antes OU a regra.
            Assert.True((antes[chave].Decisao || regra) == d.Decisao,
                $"{chave.Minuto}: antes {antes[chave].Decisao}, regra {regra}, depois {d.Decisao}");
        }

        // O deficit confirma (a partir de T+15+3 com a janela de 10 e 3 seguidas);
        // o degrau e a falta de leitura nao confirmam.
        Assert.InRange(confirmados, 15, 25);
        Assert.False(RegraBalancoNoMinuto(serie, 120 + 46));

        var linhas = ReadOutput(comPath).Where(r => r["detector"] == BalancoMassaDetector.NomeDetector).ToList();
        Assert.Equal(60, linhas.Count);
        // Janelas com o minuto sem TAG26 (T+5..T+15) e com o degrau (T+45..T+54): nao aplicavel.
        foreach (var linha in linhas)
        {
            var i = (int)(DateTime.ParseExact(linha["data_hora"], "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) - Inicio).TotalMinutes - 120;
            var naoAplicavel = i is >= 5 and <= 15 or >= 45 and <= 54;
            Assert.Equal(naoAplicavel ? "0" : "1", linha["aplicavel"]);
        }
    }

    [Fact]
    public async Task Balanco_RegrasSemAChave_SaidaIgualAoReplaySemRegras()
    {
        var input = WriteCsvBalanco();
        var regras = Escrever("regras-balanco-sem-chave.json", RegrasBalanco);
        var tags = new[] { "TAG22" };
        var semRegras = Path.Combine(_root, "balanco-sem-regras.csv");
        var comRegras = Path.Combine(_root, "balanco-com-regras-sem-chave.csv");

        await Cp300Replay.RunAsync(Options(input, semRegras, tags: tags));
        await Cp300Replay.RunAsync(Options(input, comRegras, tags: tags) with { RegrasPath = regras });

        Assert.Equal(File.ReadAllBytes(semRegras), File.ReadAllBytes(comRegras));
    }

    [Fact]
    public async Task Balanco_VazaoRotuloDoSimulador_Recusada()
    {
        var input = WriteCsvBalanco();
        var regras = Escrever("regras-balanco-rotulo.json", RegrasBalanco.Replace("TAG25=-1", "TAG73=-1"));

        var ex = await Assert.ThrowsAsync<FormatException>(() => Cp300Replay.RunAsync(
            Options(input, Path.Combine(_root, "balanco-rotulo.csv"), tags: ["TAG22"]) with
            {
                RegrasPath = regras, DetectorBalanco = true
            }));

        Assert.Contains("a vazão TAG73 está na lista de tags proibidas", ex.Message);
    }

    /// <summary>
    /// Regra do balanco recalculada no teste: deficit medio das janelas de 10
    /// passos que terminam em i, i-1 e i-2, todas completas, sem passo acima do
    /// salto e abaixo de -tolerancia.
    /// </summary>
    private static bool RegraBalancoNoMinuto(
        (Dictionary<int, double> Nivel, Dictionary<int, double> Entrada, Dictionary<int, double> Saida) serie, int i)
    {
        for (var k = 0; k < PersistenciaBalanco; k++)
        {
            var fim = i - k;
            var soma = 0.0;
            for (var s = fim - JanelaBalanco + 1; s <= fim; s++)
            {
                if (!serie.Nivel.ContainsKey(s) || !serie.Nivel.ContainsKey(s - 1) ||
                    !serie.Entrada.ContainsKey(s) || !serie.Entrada.ContainsKey(s - 1) ||
                    !serie.Saida.ContainsKey(s) || !serie.Saida.ContainsKey(s - 1))
                    return false;
                var liquida = (serie.Entrada[s] + serie.Entrada[s - 1]) / 2 - (serie.Saida[s] + serie.Saida[s - 1]) / 2;
                var residuo = serie.Nivel[s] - serie.Nivel[s - 1] - CoeficienteBalanco * liquida;
                if (Math.Abs(residuo) > SaltoBalanco)
                    return false;
                soma += residuo;
            }

            if (!(soma / JanelaBalanco < -ToleranciaBalanco))
                return false;
        }

        return true;
    }

    private static (Dictionary<int, double> Nivel, Dictionary<int, double> Entrada, Dictionary<int, double> Saida) SerieBalanco()
    {
        var nivel = new Dictionary<int, double>();
        var entrada = new Dictionary<int, double>();
        var saida = new Dictionary<int, double>();
        var anterior = 100.0;
        for (var i = 0; i < TotalMinutos; i++)
        {
            var qe = 10.0;
            var qs = i / 20 % 2 == 0 ? 4.0 : 8.0;
            if (i > 0)
            {
                var liquida = (qe + 10.0) / 2 - (qs + (((i - 1) / 20 % 2 == 0) ? 4.0 : 8.0)) / 2;
                var deficit = i is >= 135 and <= 154 ? -4.0 : 0;
                var degrau = i == 165 ? -60.0 : 0;
                anterior += CoeficienteBalanco * liquida + deficit + degrau;
            }

            nivel[i] = anterior;
            if (i != 125)
                entrada[i] = qe;
            saida[i] = qs;
        }

        return (nivel, entrada, saida);
    }

    private string WriteCsvBalanco()
    {
        var path = Path.Combine(_root, "historico-balanco.csv");
        if (File.Exists(path))
            return path;

        var (nivel, entrada, saida) = SerieBalanco();
        var sb = new StringBuilder("ClienteId,TagName,DataHora,Valor\n");
        for (var i = 0; i < TotalMinutos; i++)
        {
            var ts = Inicio.AddMinutes(i).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            Append(sb, "TAG22", ts, nivel[i]);
            if (entrada.TryGetValue(i, out var qe))
                Append(sb, "TAG26", ts, qe);
            Append(sb, "TAG25", ts, saida[i]);
            Append(sb, "TAG73", ts, 0);
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return path;
    }
}
