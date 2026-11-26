using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Xunit.Abstractions;

namespace IAApi.Tests.RelacaoTags;

/// <summary>
/// Teste que precisa dos dados da conferência (pasta <c>dados/</c>, fora do
/// git). Sem algum dos arquivos, o teste aparece como <b>ignorado</b>, nunca
/// como aprovado.
/// </summary>
public sealed class DadosConferenciaRelacaoFactAttribute : FactAttribute
{
    public DadosConferenciaRelacaoFactAttribute()
    {
        var faltando = RelacaoTagsCalibracaoCsvTests.ArquivoFaltando();
        if (faltando is not null)
            Skip = $"Arquivo de dados ausente: {faltando} (a pasta dados/ não é versionada).";
    }
}

// BACKLOG 45.3, aceite: com um histórico falso servindo o cp300_09a13nov.csv,
// a calibração pela API reproduz o regras_fixadas.json da conferência (45.C,
// relacao.py fixar). Offline: SQLite em memória, sem Bridge nem banco real.
//
// O regras_fixadas.json guarda coeficientes com 6 casas e tolerância, σ e R²
// com 4. A diferença relativa <= 1e-6 é conferida contra os mesmos números em
// precisão total, gerados pelas funções do próprio relacao.py
// (calibracao_45_3/referencia_45_3.py); contra o JSON, a diferença tem de
// caber no arredondamento gravado (meia unidade da última casa).
//
// Período: o treino do script é fechado [12/11 15:00, 13/11 15:00]; na API o
// recorte é [inicio, fim), então fim = 13/11 15:01 dá os mesmos minutos.
public sealed class RelacaoTagsCalibracaoCsvTests
{
    private const string Csv = "dados/cp300_09a13nov.csv";
    private const string RegrasFixadas = "dados/27_2/relacao/conferencia/regras_fixadas.json";
    private const string Referencia = "dados/27_2/relacao/calibracao_45_3/referencia_precisao_total.json";

    private static readonly DateTime Inicio = new(2026, 11, 12, 15, 0, 0);
    private static readonly DateTime Fim = new(2026, 11, 13, 15, 1, 0);
    private static readonly DateTime Agora = new(2026, 11, 25, 12, 0, 0);

    private readonly ITestOutputHelper _saida;

    public RelacaoTagsCalibracaoCsvTests(ITestOutputHelper saida) =>
        _saida = saida;

    [DadosConferenciaRelacaoFact]
    public async Task Calibracao_SobreOCsv_ReproduzORegrasFixadas()
    {
        using var regras = JsonDocument.Parse(File.ReadAllText(Caminho(RegrasFixadas)));
        using var referencia = JsonDocument.Parse(File.ReadAllText(Caminho(Referencia)));
        var relacoes = regras.RootElement.GetProperty("relacoes").EnumerateArray().ToList();
        var precisas = referencia.RootElement.GetProperty("relacoes").EnumerateArray()
            .ToDictionary(r => r.GetProperty("id").GetString()!);
        Assert.Equal(10, relacoes.Count);
        Assert.Equal(6.0, regras.RootElement.GetProperty("multiplicador_sigma").GetDouble());
        Assert.Equal(10, regras.RootElement.GetProperty("janela_minutos").GetInt32());

        var tags = relacoes
            .SelectMany(r => new[] { r.GetProperty("prevista").GetString()! }
                .Concat(r.GetProperty("entradas").EnumerateArray().Select(e => e.GetString()!))
                .Concat(r.GetProperty("condicao").EnumerateObject().Select(c => c.Name)))
            .ToHashSet(StringComparer.Ordinal);
        var (cliente, leituras) = LerCsv(tags);

        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        foreach (var (tag, lista) in leituras)
            amb.Historico.Definir(tag, lista);

        var maiorContraPrecisa = 0.0;
        _saida.WriteLine("relacao     n   nW  R2      tolerancia  aplic%  folga  avisos");
        foreach (var rel in relacoes)
        {
            var id = rel.GetProperty("id").GetString()!;
            var pedido = new SimularRelacaoRequest
            {
                ClienteId = cliente,
                Nome = id,
                TagPrevista = rel.GetProperty("prevista").GetString()!,
                Entradas = rel.GetProperty("entradas").EnumerateArray().Select(e => e.GetString()!).ToList(),
                Condicao = rel.GetProperty("condicao").EnumerateObject()
                    .Select(c => new ValorEstado { Tag = c.Name, Valor = c.Value.GetDouble() }).ToList(),
                Inicio = Inicio,
                Fim = Fim
            };

            var r = amb.Servico.Simular(pedido, Agora);

            Assert.Empty(r.Bloqueios);
            var c = r.Candidato!;
            var treino = rel.GetProperty("treino");
            var precisa = precisas[id];

            // Minutos e janelas: exatos.
            Assert.Equal(treino.GetProperty("n").GetInt32(), c.Pontos);
            Assert.Equal(treino.GetProperty("nW").GetInt32(), c.JanelasAvaliaveis);
            Assert.Equal(precisa.GetProperty("n").GetInt32(), c.Pontos);
            Assert.Equal(precisa.GetProperty("nW").GetInt32(), c.JanelasAvaliaveis);

            var calculados = new[] { c.Intercepto }.Concat(c.Coeficientes.Select(x => x.Coeficiente)).ToArray();
            var json = rel.GetProperty("coeficientes").EnumerateArray().Select(e => e.GetDouble()).ToArray();
            var exatos = precisa.GetProperty("coeficientes").EnumerateArray().Select(e => e.GetDouble()).ToArray();
            Assert.Equal(json.Length, calculados.Length);

            var pares = new List<(string Nome, double Calculado, double Precisa, double Json, int Casas)>();
            for (var i = 0; i < calculados.Length; i++)
                pares.Add(($"coef{i}", calculados[i], exatos[i], json[i], 6));
            pares.Add(("tolerancia", c.ToleranciaDesvio, Num(precisa, "tolerancia"), Num(rel, "tolerancia"), 4));
            pares.Add(("sigma1", c.Sigma1Minuto, Num(precisa, "sigma1"), Num(treino, "sigma1"), 4));
            pares.Add(("sigmaW", c.SigmaJanela, Num(precisa, "sigmaW"), Num(treino, "sigmaW"), 4));
            pares.Add(("r2", c.R2!.Value, Num(precisa, "r2"), Num(treino, "r2"), 4));

            foreach (var (nome, calculado, exato, gravado, casas) in pares)
            {
                var relativa = Math.Abs(calculado - exato) / Math.Abs(exato);
                maiorContraPrecisa = Math.Max(maiorContraPrecisa, relativa);
                Assert.True(relativa <= 1e-6, $"{id} {nome}: {calculado:R} contra {exato:R} (relativa {relativa:E2}).");

                var meiaUnidade = 0.5 * Math.Pow(10, -casas) * (1 + 1e-9);
                Assert.True(Math.Abs(calculado - gravado) <= meiaUnidade,
                    $"{id} {nome}: {calculado:R} não arredonda para {gravado:R} ({casas} casas).");
            }

            // Folga e maior desvio do período: os do script.
            Assert.True(Math.Abs(r.FolgaPeriodo!.Value - Num(precisa, "folga")) <= 1e-6 * Num(precisa, "folga"));
            Assert.True(Math.Abs(Num(treino, "max_abs_desvio") - r.FolgaPeriodo.Value * c.ToleranciaDesvio) <= 5e-5);
            Assert.Equal(1441, r.MinutosPeriodo);
            Assert.NotNull(r.SimulacaoId);

            _saida.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{id,-10} {c.Pontos,3} {c.JanelasAvaliaveis,4}  {c.R2:0.0000}  {c.ToleranciaDesvio,10:0.0000}  " +
                $"{r.Aplicabilidade,6:0.0}  {r.FolgaPeriodo,5:0.000}  {string.Join(",", r.Avisos.Select(a => a.Codigo))}"));
        }

        _saida.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"maior diferença relativa contra a precisão total: {maiorContraPrecisa:E2}"));

        // Nunca grava; uma prévia guardada por relação.
        Assert.Empty(amb.Contexto.ChangeTracker.Entries());
        Assert.Equal(0, amb.Contexto.TagsRelacoesIa.Count());
        Assert.Equal(0, amb.Contexto.TagsRelacoesVersoesIa.Count());
        Assert.Equal(10, amb.Store.Quantidade);
    }

    internal static string? ArquivoFaltando()
    {
        var raiz = Raiz();
        if (raiz is null)
            return "raiz do repositório";
        return new[] { Csv, RegrasFixadas, Referencia }.FirstOrDefault(a => !File.Exists(Path.Combine(raiz, a)));
    }

    private static double Num(JsonElement elemento, string nome) =>
        elemento.GetProperty(nome).GetDouble();

    internal static (string Cliente, Dictionary<string, List<LeituraBruta>> Leituras) LerCsv(HashSet<string> tags)
    {
        var leituras = tags.ToDictionary(t => t, _ => new List<LeituraBruta>(), StringComparer.Ordinal);
        string? cliente = null;
        foreach (var linha in File.ReadLines(Caminho(Csv)).Skip(1))
        {
            var partes = linha.Split(',');
            if (partes.Length < 4 || !leituras.TryGetValue(partes[1], out var lista))
                continue;
            cliente ??= partes[0];
            lista.Add(new LeituraBruta
            {
                DataHora = DateTime.ParseExact(partes[2], "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
                Valor = float.Parse(partes[3], CultureInfo.InvariantCulture)
            });
        }

        return (cliente!, leituras);
    }

    internal static string Caminho(string relativo) =>
        Path.Combine(Raiz()!, relativo);

    internal static string? Raiz([CallerFilePath] string arquivoFonte = "")
    {
        static DirectoryInfo? Subir(string? inicio)
        {
            var dir = string.IsNullOrEmpty(inicio) ? null : new DirectoryInfo(inicio);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "IAApi.csproj")))
                dir = dir.Parent;
            return dir;
        }

        return (Subir(AppContext.BaseDirectory) ?? Subir(Path.GetDirectoryName(arquivoFonte)))?.FullName;
    }
}
