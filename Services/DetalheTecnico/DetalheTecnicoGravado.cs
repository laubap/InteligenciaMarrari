using System.Text.Json;
using System.Text.Json.Serialization;
using IAApi.Services.AnomalyDetection;

namespace IAApi.Services.DetalheTecnico;

/// <summary>
/// O que fica gravado de uma leitura anômala, na escala da leitura. Nada aqui
/// é recalculado depois: são os números que a detecção usou.
/// </summary>
public sealed record DetalheTecnicoGravado
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public int Versao { get; init; } = 1;
    public double Valor { get; init; }
    public double Nota { get; init; }
    public double NotaMinima { get; init; }
    public double? NotaMedia { get; init; }
    public FaixaGravada? Faixa { get; init; }
    public IReadOnlyList<DetectorGravado> Detectores { get; init; } = [];
    public EstadoGravado? Estado { get; init; }
    public IReadOnlyList<RelacaoGravada> Relacoes { get; init; } = [];

    public string Serializar() => JsonSerializer.Serialize(this, Opcoes);

    /// <summary>Nulo se o texto não for um detalhe legível.</summary>
    public static DetalheTecnicoGravado? Ler(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<DetalheTecnicoGravado>(json, Opcoes);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Faixa normal usada (média ± limite do Z-Score). <c>Origem</c>: perfil, regime ou comportamento.</summary>
public sealed record FaixaGravada(
    double Minimo, double Maximo, double Media, string Origem, string? RegimeChave, double? RegimeValor, int? Amostras);

public sealed record DetectorGravado(
    string Nome, bool Regra, bool Disparou, double Nota, double? Peso, double? Limite,
    string Explicacao, IReadOnlyDictionary<string, double> Metricas);

/// <summary>Estado de equipamento cadastrado para a tag (a própria tag é o estado).</summary>
public sealed record EstadoGravado(string Equipamento, string Estados);

public sealed record RelacaoGravada(
    string Nome, bool Decisiva, double Tolerancia,
    IReadOnlyList<ValorGravado> Entradas, IReadOnlyList<ValorGravado> Condicao);

/// <summary>Valor de uma tag auxiliar no minuto da leitura (nulo se não havia leitura).</summary>
public sealed record ValorGravado(string Tag, double? Valor);

/// <summary>Nome (o que a detecção usa) ↔ id (o que as telas usam) de cada detector.</summary>
public static class DetectoresIa
{
    public static readonly IReadOnlyDictionary<string, string> IdPorNome = new Dictionary<string, string>
    {
        ["Z-Score"] = "zScore",
        ["Mediana e MAD"] = "mad",
        ["EWMA"] = "ewma",
        ["Taxa de variação"] = "rateOfChange",
        ["Persistência"] = "persistence",
        ["Mudança de patamar"] = "levelShift",
        ["Isolation Forest"] = "isolationForest",
        [ValorCongeladoDetector.NomeDetector] = "valorCongelado",
        [ContadorVidaDetector.NomeDetector] = "contadorVida",
        [EstadoEquipamentoDetector.NomeDetector] = "estadoEquipamento",
        [FaixaValidaDetector.NomeDetector] = "faixaValida",
        [BalancoMassaDetector.NomeDetector] = "balancoMassa",
        [RelacaoTagsDetector.NomeDetector] = "relacaoTags"
    };

    public static string Id(string nome) => IdPorNome.GetValueOrDefault(nome, nome);
}
