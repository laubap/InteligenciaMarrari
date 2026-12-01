using System.Globalization;
using System.Text.RegularExpressions;

namespace IAApi.Services.Unidades;

/// <summary>
/// Unidade do catálogo com escala no texto: "% x10" = a leitura vem
/// multiplicada por 10 (1000 = 100 %). Só para mostrar: leitura, regras e
/// detecção continuam na escala original. Mesma regra do
/// <c>utils/unidade.ts</c> do IAFront ("x10", "x 100", "×10", "*10", "x0,1" no
/// fim, depois de espaço ou sozinho).
/// </summary>
public sealed partial record UnidadeTag(string Base, double Fator, string? Catalogo)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static UnidadeTag Nenhuma { get; } = new("", 1, null);

    public static UnidadeTag Ler(string? unidade)
    {
        var texto = unidade?.Trim() ?? "";
        if (texto.Length == 0)
            return Nenhuma;
        var m = Escala().Match(texto);
        if (m.Success &&
            double.TryParse(m.Groups[2].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var fator) &&
            fator > 0)
            return new(m.Groups[1].Value, fator, texto);
        return new(texto, 1, texto);
    }

    /// <summary>Até 6 casas; pelo decimal, para 1183,2 / 10 não virar 118,32000000000001 no JSON.</summary>
    public double Converter(double leitura)
    {
        var valor = leitura / Fator;
        return Math.Abs(valor) < 1e15 ? (double)Math.Round((decimal)valor, 6) : valor;
    }

    public Medida Medir(double leitura) => new(Converter(leitura), Base, Texto(leitura), leitura);

    /// <summary>"62,8 %": convertido, pt-BR, até 3 casas, com a unidade.</summary>
    public string Texto(double leitura) => ComUnidade(Numero(Converter(leitura)));

    /// <summary>"0 a 100 %".</summary>
    public string Faixa(double de, double ate) =>
        ComUnidade($"{Numero(Converter(de))} a {Numero(Converter(ate))}");

    public static string Numero(double valor)
    {
        var arredondado = Math.Round(valor, 3, MidpointRounding.AwayFromZero);
        return (arredondado == 0 ? 0 : arredondado).ToString("#,##0.###", PtBr);
    }

    private string ComUnidade(string numero) => Base.Length == 0 ? numero : $"{numero} {Base}";

    [GeneratedRegex(@"^(?:(.*\S)\s+)?[x×*]\s*(\d+|0[.,]\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Escala();
}

/// <summary>Um valor de processo para a tela (ver Docs/CONTRATO_TELAS_DEMO.md, Convenções).</summary>
public sealed record Medida(double Valor, string Unidade, string Texto, double Leitura);
