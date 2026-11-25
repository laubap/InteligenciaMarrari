using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Carimbo de uma linha de cadastro: SHA-256 das propriedades públicas, por
/// reflexão e em ordem de nome, para que uma coluna nova entre sozinha. Serve
/// para os <c>409</c> ("a linha mudou desde a prévia") sem acrescentar coluna
/// às tabelas que a detecção lê.
///
/// Extraído do <c>PerfilTagService.CalcularCarimbo</c> (BACKLOG 37, D2b-1)
/// na BACKLOG 45.3, com o mesmo texto e o mesmo hash para o perfil (os testes
/// do perfil conferem). Formato invariante: double em "R", data pelos ticks
/// (o <c>Kind</c> muda entre o objeto em memória e o lido do banco), texto com
/// o tamanho na frente e nulo marcado à parte.
/// </summary>
public static class CarimboLinha
{
    /// <summary>
    /// Hash hexadecimal minúsculo das propriedades públicas de instância de
    /// <paramref name="tipo"/> lidas em <paramref name="linha"/>. Com
    /// <paramref name="incluir"/>, só as propriedades aceitas (por exemplo,
    /// sem as de navegação do EF).
    /// </summary>
    public static string Calcular(
        object linha,
        Type tipo,
        Func<PropertyInfo, bool>? incluir = null)
    {
        ArgumentNullException.ThrowIfNull(
            linha);

        ArgumentNullException.ThrowIfNull(
            tipo);

        var texto =
            new StringBuilder();

        foreach (var propriedade in
                 tipo
                     .GetProperties(
                         BindingFlags.Public |
                         BindingFlags.Instance)
                     .Where(item =>
                         incluir is null ||
                         incluir(item))
                     .OrderBy(
                         item => item.Name,
                         StringComparer.Ordinal))
        {
            texto
                .Append(propriedade.Name)
                .Append('=')
                .Append(
                    Formatar(
                        propriedade.GetValue(linha)))
                .Append('\n');
        }

        return Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(
                        texto.ToString())))
            .ToLowerInvariant();
    }

    /// <summary>Verdadeiro para colunas simples (texto, número, data, booleano, enum e os anuláveis).</summary>
    public static bool ColunaSimples(
        PropertyInfo propriedade)
    {
        var tipo =
            Nullable.GetUnderlyingType(
                propriedade.PropertyType) ??
            propriedade.PropertyType;

        return tipo.IsPrimitive ||
               tipo.IsEnum ||
               tipo == typeof(string) ||
               tipo == typeof(decimal) ||
               tipo == typeof(DateTime) ||
               tipo == typeof(DateTimeOffset) ||
               tipo == typeof(Guid);
    }

    private static string Formatar(
        object? valor) =>
        valor switch
        {
            null =>
                "<nulo>",

            string texto =>
                $"{texto.Length}:{texto}",

            double numero =>
                numero.ToString(
                    "R",
                    CultureInfo.InvariantCulture),

            DateTime data =>
                data.Ticks.ToString(
                    CultureInfo.InvariantCulture),

            IFormattable formatavel =>
                formatavel.ToString(
                    null,
                    CultureInfo.InvariantCulture),

            _ =>
                valor.ToString() ??
                ""
        };
}
