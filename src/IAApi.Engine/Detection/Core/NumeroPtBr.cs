using System.Globalization;

namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 43 (G1): números das frases dos detectores de regra no padrão
/// brasileiro (vírgula decimal, ponto de milhar), só para a
/// <see cref="DetectorResult.ExplicacaoCliente"/>, que vai para o campo
/// <c>Mensagem</c>. A <c>Explicacao</c> técnica (JSON de detalhes, logs,
/// replay, prompts) continua com ponto e sem separador.
/// Casas decimais pela grandeza, sem zeros à direita: |v| ≥ 100 → até 1;
/// 1 ≤ |v| &lt; 100 → até 2; |v| &lt; 1 → 3 algarismos significativos
/// (no mínimo 2 casas, no máximo 10).
/// </summary>
public static class NumeroPtBr
{
    private static readonly CultureInfo Cultura =
        CultureInfo.GetCultureInfo("pt-BR");

    public static string Formatar(double valor)
    {
        if (!double.IsFinite(valor))
            return valor.ToString(CultureInfo.InvariantCulture);

        var absoluto = Math.Abs(valor);
        var casas = absoluto >= 100
            ? 1
            : absoluto >= 1
                ? 2
                : absoluto == 0
                    ? 0
                    : Math.Clamp(2 - (int)Math.Floor(Math.Log10(absoluto)), 2, 10);

        var arredondado = Math.Round(valor, casas, MidpointRounding.AwayFromZero);
        if (arredondado == 0)
            arredondado = 0; // sem "-0"

        var formato = casas == 0 ? "#,##0" : "#,##0." + new string('#', casas);
        return arredondado.ToString(formato, Cultura);
    }

    /// <summary>Fração (0,45) como porcentagem inteira ("45 %").</summary>
    public static string Porcentagem(double fracao) =>
        double.IsFinite(fracao)
            ? Formatar(Math.Round(fracao * 100, MidpointRounding.AwayFromZero)) + " %"
            : Formatar(fracao);
}
