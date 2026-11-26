using System.Globalization;

namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Entradas de uma relação entre tags (BACKLOG 45, coluna
/// <c>TagRelacaoIa.Entradas</c>): <c>tag=coeficiente;...</c>, com expoente
/// opcional por entrada (BACKLOG 46): <c>tag^p=coeficiente</c>, p de 0,5 a 3.
///
/// O previsto da tag da relação é <c>Intercepto + Σ coeficiente × entrada^p</c>.
/// A mesma tag pode entrar com expoentes diferentes (polinômio); a mesma tag
/// com o mesmo expoente é recusada.
/// Coeficiente finito e diferente de zero (uma entrada com coeficiente zero não
/// contribui e deve sair da lista). Parser comum <see cref="ListaTagNumero"/>;
/// nenhuma tag é especial: a lista vem toda do cadastro.
/// </summary>
public sealed class EntradasRelacaoMapa
{
    private readonly EntradaRelacao[] _entradas;

    private EntradasRelacaoMapa(EntradaRelacao[] entradas) =>
        _entradas = entradas;

    /// <summary>Entradas na ordem escrita.</summary>
    public IReadOnlyList<EntradaRelacao> Entradas => _entradas;

    public static EntradasRelacaoMapa Parse(string? texto)
    {
        if (!TryParse(texto, out var mapa, out var erro))
            throw new FormatException(erro);
        return mapa!;
    }

    public static bool TryParse(string? texto, out EntradasRelacaoMapa? mapa, out string? erro)
    {
        mapa = null;
        erro = null;
        if (!ListaTagNumero.TryParse(texto, permitirZero: false, out var itens, out var falha))
        {
            erro = falha!.Tipo switch
            {
                ListaTagNumeroErroTipo.Vazia => "A lista de entradas está vazia.",
                ListaTagNumeroErroTipo.EntradaVazia => $"Entrada vazia em '{falha.Texto}'.",
                ListaTagNumeroErroTipo.SemIgual => $"Entrada '{falha.Entrada}' sem '=' (use tag=coeficiente, com ponto decimal).",
                ListaTagNumeroErroTipo.TagVazia => $"Tag vazia em '{falha.Entrada}'.",
                ListaTagNumeroErroTipo.TagLonga => $"Tag com mais de {ListaTagNumero.TamanhoMaximoTag} caracteres em '{falha.Entrada}'.",
                ListaTagNumeroErroTipo.NumeroInvalido => $"Coeficiente '{falha.TextoNumero}' inválido em '{falha.Entrada}' (número finito com ponto decimal).",
                ListaTagNumeroErroTipo.Zero => $"Coeficiente zero em '{falha.Entrada}' (a entrada não contribui; retire-a da lista).",
                ListaTagNumeroErroTipo.TagRepetida => $"Tag {falha.Tag} repetida em '{falha.Texto}'.",
                _ => throw new ArgumentOutOfRangeException(nameof(texto))
            };
            return false;
        }

        // BACKLOG 46 (T46.1): expoente opcional na tag (tag^p=coeficiente). O
        // ListaTagNumero não muda (é o parser do balanço também): o "^p" chega
        // como parte da tag e é separado aqui. Sem "^", tudo como antes.
        var entradas = new List<EntradaRelacao>();
        foreach (var (bruta, coeficiente) in itens)
        {
            var tag = bruta;
            var expoente = 1.0;
            var circunflexo = bruta.IndexOf('^');
            if (circunflexo >= 0)
            {
                tag = bruta[..circunflexo].Trim();
                var textoExpoente = bruta[(circunflexo + 1)..].Trim();
                if (tag.Length == 0)
                {
                    erro = $"Tag vazia antes de '^' em '{bruta}'.";
                    return false;
                }

                if (!double.TryParse(textoExpoente, NumberStyles.Float, CultureInfo.InvariantCulture, out expoente) ||
                    !double.IsFinite(expoente))
                {
                    erro = $"Expoente '{textoExpoente}' inválido em '{bruta}' (número com ponto decimal, de " +
                           $"{Numero(ExpoenteMinimo)} a {Numero(ExpoenteMaximo)}).";
                    return false;
                }

                if (expoente < ExpoenteMinimo || expoente > ExpoenteMaximo)
                {
                    erro = $"Expoente {Numero(expoente)} fora do intervalo de {Numero(ExpoenteMinimo)} a " +
                           $"{Numero(ExpoenteMaximo)} em '{bruta}'.";
                    return false;
                }
            }

            var repetida = new EntradaRelacao(tag, coeficiente, expoente);
            if (entradas.Any(e => string.Equals(e.Tag, tag, StringComparison.OrdinalIgnoreCase) && e.Expoente == expoente))
            {
                erro = $"Entrada {repetida.Termo()} repetida em '{texto}' (a mesma tag com o mesmo expoente).";
                return false;
            }

            entradas.Add(repetida);
        }

        mapa = new EntradasRelacaoMapa(entradas.ToArray());
        return true;
    }

    /// <summary>BACKLOG 46: intervalo aceito para o expoente de uma entrada.</summary>
    public const double ExpoenteMinimo = 0.5;

    public const double ExpoenteMaximo = 3;

    private static string Numero(double valor) => valor.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Mesmo mapa com outro nome para cada tag (por exemplo, a grafia do banco).</summary>
    public EntradasRelacaoMapa Renomear(Func<string, string> nome)
    {
        ArgumentNullException.ThrowIfNull(nome);
        return new EntradasRelacaoMapa(_entradas.Select(e => e with { Tag = nome(e.Tag) }).ToArray());
    }

    public bool Contem(string tag) =>
        _entradas.Any(e => string.Equals(e.Tag, tag?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Texto canônico (o que é gravado): <c>tag=coeficiente;...</c>, coeficiente
    /// em "R"; expoente diferente de 1 como <c>tag^p</c> (expoente 1 sem "^").
    /// </summary>
    public string Formatar() =>
        string.Join(";", _entradas.Select(e => e.Termo() + "=" + e.Coeficiente.ToString("R", CultureInfo.InvariantCulture)));
}

/// <summary>
/// Uma entrada da relação: tag, coeficiente e expoente (BACKLOG 46; padrão 1).
/// A contribuição para o previsto é <c>coeficiente × valor^expoente</c>.
/// </summary>
public sealed record EntradaRelacao(string Tag, double Coeficiente, double Expoente = 1)
{
    /// <summary>
    /// <c>valor^Expoente</c>. Com expoente 1 devolve o próprio valor (a conta
    /// da BACKLOG 45 fica exatamente igual). Expoente não inteiro com valor
    /// negativo dá <see cref="double.NaN"/> (fora do domínio).
    /// </summary>
    public double Aplicar(double valor) =>
        Expoente == 1 ? valor : Math.Pow(valor, Expoente);

    /// <summary>A tag como aparece no texto e na mensagem: <c>tag</c> ou <c>tag^p</c>.</summary>
    public string Termo() =>
        Expoente == 1 ? Tag : Tag + "^" + Expoente.ToString("R", CultureInfo.InvariantCulture);
}
