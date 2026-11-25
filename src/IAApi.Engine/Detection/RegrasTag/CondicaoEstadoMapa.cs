using System.Globalization;

namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Condição de estado de uma relação entre tags (BACKLOG 45, coluna
/// <c>TagRelacaoIa.CondicaoEstado</c>): <c>tag=valor;...</c>. A relação só
/// vale nos minutos em que todas as tags da lista têm o valor indicado (por
/// exemplo, o estado de cada bomba). Valor finito; zero é permitido (estado
/// "parado", por exemplo). Parser comum <see cref="ListaTagNumero"/>; nenhuma
/// tag ou código de estado é especial: tudo vem do cadastro.
/// </summary>
public sealed class CondicaoEstadoMapa
{
    private readonly CondicaoEstado[] _condicoes;

    private CondicaoEstadoMapa(CondicaoEstado[] condicoes) =>
        _condicoes = condicoes;

    /// <summary>Condições na ordem escrita.</summary>
    public IReadOnlyList<CondicaoEstado> Condicoes => _condicoes;

    public static CondicaoEstadoMapa Parse(string? texto)
    {
        if (!TryParse(texto, out var mapa, out var erro))
            throw new FormatException(erro);
        return mapa!;
    }

    public static bool TryParse(string? texto, out CondicaoEstadoMapa? mapa, out string? erro)
    {
        mapa = null;
        erro = null;
        if (!ListaTagNumero.TryParse(texto, permitirZero: true, out var itens, out var falha))
        {
            erro = falha!.Tipo switch
            {
                ListaTagNumeroErroTipo.Vazia => "A condição de estado está vazia.",
                ListaTagNumeroErroTipo.EntradaVazia => $"Entrada vazia em '{falha.Texto}'.",
                ListaTagNumeroErroTipo.SemIgual => $"Entrada '{falha.Entrada}' sem '=' (use tag=valor, com ponto decimal).",
                ListaTagNumeroErroTipo.TagVazia => $"Tag vazia em '{falha.Entrada}'.",
                ListaTagNumeroErroTipo.TagLonga => $"Tag com mais de {ListaTagNumero.TamanhoMaximoTag} caracteres em '{falha.Entrada}'.",
                ListaTagNumeroErroTipo.NumeroInvalido => $"Valor '{falha.TextoNumero}' inválido em '{falha.Entrada}' (número finito com ponto decimal).",
                ListaTagNumeroErroTipo.TagRepetida => $"Tag {falha.Tag} repetida em '{falha.Texto}'.",
                _ => throw new ArgumentOutOfRangeException(nameof(texto))
            };
            return false;
        }

        mapa = new CondicaoEstadoMapa(itens.Select(i => new CondicaoEstado(i.Tag, i.Valor)).ToArray());
        return true;
    }

    /// <summary>Mesmo mapa com outro nome para cada tag (por exemplo, a grafia do banco).</summary>
    public CondicaoEstadoMapa Renomear(Func<string, string> nome)
    {
        ArgumentNullException.ThrowIfNull(nome);
        return new CondicaoEstadoMapa(_condicoes.Select(c => c with { Tag = nome(c.Tag) }).ToArray());
    }

    public bool Contem(string tag) =>
        _condicoes.Any(c => string.Equals(c.Tag, tag?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Texto canônico (o que é gravado): <c>tag=valor;...</c>, valor em "R".</summary>
    public string Formatar() =>
        string.Join(";", _condicoes.Select(c => c.Tag + "=" + c.Valor.ToString("R", CultureInfo.InvariantCulture)));
}

/// <summary>Uma condição: a tag tem de estar com o valor (estado) indicado.</summary>
public sealed record CondicaoEstado(string Tag, double Valor);
