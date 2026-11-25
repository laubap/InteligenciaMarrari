using System.Globalization;

namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Entradas de uma relação entre tags (BACKLOG 45, coluna
/// <c>TagRelacaoIa.Entradas</c>): <c>tag=coeficiente;...</c>.
///
/// O previsto da tag da relação é <c>Intercepto + Σ coeficiente × entrada</c>.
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

        mapa = new EntradasRelacaoMapa(itens.Select(i => new EntradaRelacao(i.Tag, i.Valor)).ToArray());
        return true;
    }

    /// <summary>Mesmo mapa com outro nome para cada tag (por exemplo, a grafia do banco).</summary>
    public EntradasRelacaoMapa Renomear(Func<string, string> nome)
    {
        ArgumentNullException.ThrowIfNull(nome);
        return new EntradasRelacaoMapa(_entradas.Select(e => e with { Tag = nome(e.Tag) }).ToArray());
    }

    public bool Contem(string tag) =>
        _entradas.Any(e => string.Equals(e.Tag, tag?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Texto canônico (o que é gravado): <c>tag=coeficiente;...</c>, coeficiente em "R".</summary>
    public string Formatar() =>
        string.Join(";", _entradas.Select(e => e.Tag + "=" + e.Coeficiente.ToString("R", CultureInfo.InvariantCulture)));
}

/// <summary>Uma entrada da relação: tag e coeficiente.</summary>
public sealed record EntradaRelacao(string Tag, double Coeficiente);
