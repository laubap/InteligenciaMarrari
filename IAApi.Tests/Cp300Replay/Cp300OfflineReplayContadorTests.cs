using System.Globalization;
using System.Text;
using IAApi.Cp300OfflineReplay;
using IAApi.Services.AnomalyDetection;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 43 (A2): --detector-contador-vida no replay. CSV sintetico proprio:
/// TAG22 igual a dos outros testes e um contador ficticio (TAG40) de +60 por
/// minuto que volta a 0 depois de 59999, parado de T+8 a T+17 (Δ = 0) e
/// avancando 20 por minuto de T+45 a T+54. Offline: SQLite em memoria e
/// arquivos temporarios.
/// </summary>
public sealed partial class Cp300OfflineReplayTests
{
    private const string RegrasContador = """
        { "cliente": "PK2",
          "contadorVida": [
            { "tag": "TAG40", "avancoEsperadoPorMinuto": 60, "valorMaximo": 59999, "observacao": "contador ficticio" }
          ] }
        """;

    private const double ModuloContador = 60000;

    [Fact]
    public async Task Contador_AlarmaQuandoAMediaDe3MinCaiAbaixoDe54_VoltaA0SemAlarme_SeisDaMediaBloqueados()
    {
        var input = WriteCsvContador();
        var regras = Escrever("regras-contador.json", RegrasContador);
        var tipos = new Dictionary<string, string> { ["TAG40"] = "contador" };
        var tags = new[] { "TAG22", "TAG40" };
        var basePath = Path.Combine(_root, "contador-base.csv");
        var comPath = Path.Combine(_root, "contador-com.csv");
        var log = new StringWriter();

        await Cp300Replay.RunAsync(Options(input, basePath, tags: tags) with { RegrasPath = regras, TiposRepresentacao = tipos });
        var s = await Cp300Replay.RunAsync(Options(input, comPath, tags: tags) with
        {
            RegrasPath = regras, TiposRepresentacao = tipos, DetectorContadorVida = true, Log = log
        });

        Assert.Equal(0, s.Divergencias);
        Assert.Equal(0, s.LeiturasComErro);
        Assert.Contains("Detector de contador de vida: ligado", log.ToString());
        Assert.Contains("tolerancia padrao 10 %, janela padrao 3 min", log.ToString());

        var antes = Decisoes(ReadOutput(basePath));
        var depois = Decisoes(ReadOutput(comPath));
        Assert.Equal(antes.Keys.Order(), depois.Keys.Order());

        // Nenhum minuto 1 -> 0; TAG22 (sem cadastro) igual.
        Assert.DoesNotContain(antes, p => p.Value.Decisao && !depois[p.Key].Decisao);
        Assert.All(antes.Where(p => p.Key.Tag == "TAG22"), p => Assert.Equal(p.Value.Decisao, depois[p.Key].Decisao));

        // TAG40 declarada contador: os 6 da media nunca alarmam; o contador alarma
        // exatamente quando a media de 3 min (modulo 60000) E o ultimo intervalo
        // ficam abaixo de 54.
        Assert.All(antes.Where(p => p.Key.Tag == "TAG40"), p => Assert.False(p.Value.Decisao));
        var tag40 = depois.Where(p => p.Key.Tag == "TAG40").ToList();
        Assert.Equal(60, tag40.Count);
        foreach (var (chave, d) in tag40)
        {
            var i = (int)(DateTime.ParseExact(chave.Minuto, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) - Inicio).TotalMinutes;
            var media = (ValorContador(i) - ValorContador(i - 3) + ModuloContador) % ModuloContador / 3;
            var ultimo = (ValorContador(i) - ValorContador(i - 1) + ModuloContador) % ModuloContador;
            Assert.True((media < 54 && ultimo < 54) == d.Decisao,
                $"{chave.Minuto}: media {media}, ultimo {ultimo}, decisao {d.Decisao}");
        }

        // Parado (T+8..T+17) e devagar (T+45..T+54) alarmam; a volta a 0 (T+40) nao.
        Assert.Contains(tag40, p => p.Value.Decisao && p.Value.Valor == ValorContador(130));
        Assert.True(tag40.Count(p => p.Value.Decisao) >= 18);
        // A comunicacao volta em T+18 (+60): o alarme desliga no mesmo minuto,
        // com a media de 3 min ainda baixa (20).
        var retomada = tag40.Single(p => p.Value.Valor == ValorContador(138));
        Assert.False(retomada.Value.Decisao);
        Assert.Contains(tag40, p => p.Value.Valor == ValorContador(137) && p.Value.Decisao);
        var volta = tag40.Single(p => p.Value.Valor == ValorContador(160));
        Assert.Equal(0, volta.Value.Valor);
        Assert.False(volta.Value.Decisao);

        var linhas40 = ReadOutput(comPath).Where(r => r["tag"] == "TAG40").ToList();
        Assert.Contains(linhas40, r => r["detector"] == ContadorVidaDetector.NomeDetector && r["aplicavel"] == "1");
        Assert.All(linhas40.Where(r => r["detector"] != ContadorVidaDetector.NomeDetector),
            r => Assert.Equal("0", r["aplicavel"]));
        Assert.All(ReadOutput(comPath).Where(r => r["tag"] == "TAG22" && r["detector"] == ContadorVidaDetector.NomeDetector),
            r => Assert.Equal("0", r["aplicavel"]));
    }

    [Fact]
    public async Task Contador_RegrasSemAChave_SaidaIgualAoReplaySemRegras()
    {
        // Arquivo com o contador, mas sem --detector-contador-vida: nada e lido.
        var input = WriteCsvContador();
        var regras = Escrever("regras-contador-sem-chave.json", RegrasContador);
        var tags = new[] { "TAG22", "TAG40" };
        var semRegras = Path.Combine(_root, "contador-sem-regras.csv");
        var comRegras = Path.Combine(_root, "contador-com-regras-sem-chave.csv");

        await Cp300Replay.RunAsync(Options(input, semRegras, tags: tags));
        await Cp300Replay.RunAsync(Options(input, comRegras, tags: tags) with { RegrasPath = regras });

        Assert.Equal(File.ReadAllBytes(semRegras), File.ReadAllBytes(comRegras));
    }

    /// <summary>Avanco do contador ficticio no minuto i (desde Inicio).</summary>
    private static double PassoContador(int i) =>
        i is >= 128 and <= 137 ? 0 : i is >= 165 and <= 174 ? 20 : 60;

    private static double ValorContador(int i)
    {
        var v = 51000.0;
        for (var k = 1; k <= i; k++)
            v = (v + PassoContador(k)) % ModuloContador;
        return v;
    }

    private string WriteCsvContador()
    {
        var path = Path.Combine(_root, "historico-contador.csv");
        if (File.Exists(path))
            return path;

        var sb = new StringBuilder("ClienteId,TagName,DataHora,Valor\n");
        for (var i = 0; i < TotalMinutos; i++)
        {
            var ts = Inicio.AddMinutes(i).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            Append(sb, "TAG22", ts, 50 + Ruido(i, 0) + (Inicio.AddMinutes(i) >= Degrau ? 15 : 0));
            Append(sb, "TAG40", ts, ValorContador(i));
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return path;
    }
}
