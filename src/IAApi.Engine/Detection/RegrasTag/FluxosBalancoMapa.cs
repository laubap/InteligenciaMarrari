using System.Globalization;

namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Vazões de um balanço de massa (BACKLOG 44, coluna
/// <c>TagBalancoMassaIa.Fluxos</c>).
///
/// Sintaxe: entradas <c>tag=fator</c> separadas por <c>;</c>. O fator é um
/// número em <c>InvariantCulture</c> (ponto decimal), finito e diferente de
/// zero: sinal + para o que entra no reservatório, − para o que sai; o módulo
/// converte a vazão da tag para a unidade comum do balanço (1 quando todas
/// estão na mesma unidade). Espaços em volta são ignorados.
///
/// Erro de parse: texto vazio, entrada vazia, entrada sem <c>=</c>, tag vazia
/// ou com mais de <see cref="TamanhoMaximoTag"/> caracteres, fator inválido,
/// não finito ou zero, e tag repetida (sem diferenciar caixa). Nenhuma tag é
/// especial: a lista vem toda do cadastro.
/// </summary>
public sealed class FluxosBalancoMapa
{
    public const int TamanhoMaximoTag = 256;

    private readonly FluxoBalanco[] _fluxos;

    private FluxosBalancoMapa(FluxoBalanco[] fluxos) =>
        _fluxos = fluxos;

    /// <summary>Entradas na ordem escrita.</summary>
    public IReadOnlyList<FluxoBalanco> Fluxos => _fluxos;

    public static FluxosBalancoMapa Parse(string? texto)
    {
        if (!TryParse(texto, out var mapa, out var erro))
            throw new FormatException(erro);
        return mapa!;
    }

    public static bool TryParse(string? texto, out FluxosBalancoMapa? mapa, out string? erro)
    {
        mapa = null;
        erro = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            erro = "A lista de vazões está vazia.";
            return false;
        }

        var fluxos = new List<FluxoBalanco>();
        foreach (var bruta in texto.Split(';'))
        {
            var entrada = bruta.Trim();
            if (entrada.Length == 0)
            {
                erro = $"Entrada vazia em '{texto}'.";
                return false;
            }

            var igual = entrada.IndexOf('=');
            if (igual < 0)
            {
                erro = $"Entrada '{entrada}' sem '=' (use tag=fator, com + para entrada e - para saída).";
                return false;
            }

            var tag = entrada[..igual].Trim();
            var textoFator = entrada[(igual + 1)..].Trim();
            if (tag.Length == 0)
            {
                erro = $"Tag vazia em '{entrada}'.";
                return false;
            }

            if (tag.Length > TamanhoMaximoTag)
            {
                erro = $"Tag com mais de {TamanhoMaximoTag} caracteres em '{entrada}'.";
                return false;
            }

            if (!double.TryParse(textoFator, NumberStyles.Float, CultureInfo.InvariantCulture, out var fator) ||
                !double.IsFinite(fator))
            {
                erro = $"Fator '{textoFator}' inválido em '{entrada}' (número com ponto decimal, + entrada, - saída).";
                return false;
            }

            if (fator == 0)
            {
                erro = $"Fator zero em '{entrada}' (use + para entrada e - para saída).";
                return false;
            }

            if (fluxos.Any(f => string.Equals(f.Tag, tag, StringComparison.OrdinalIgnoreCase)))
            {
                erro = $"Tag {tag} repetida em '{texto}'.";
                return false;
            }

            fluxos.Add(new FluxoBalanco(tag, fator));
        }

        mapa = new FluxosBalancoMapa(fluxos.ToArray());
        return true;
    }

    /// <summary>Mesmo mapa com outro nome para cada tag (por exemplo, a grafia do banco).</summary>
    public FluxosBalancoMapa Renomear(Func<string, string> nome)
    {
        ArgumentNullException.ThrowIfNull(nome);
        return new FluxosBalancoMapa(_fluxos.Select(f => f with { Tag = nome(f.Tag) }).ToArray());
    }

    public bool Contem(string tag) =>
        _fluxos.Any(f => string.Equals(f.Tag, tag?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Texto canônico (o que é gravado): <c>tag=fator;...</c>, fator em "R" com sinal.</summary>
    public string Formatar() =>
        string.Join(";", _fluxos.Select(f =>
            f.Tag + "=" + (f.Fator > 0 ? "+" : "") + f.Fator.ToString("R", CultureInfo.InvariantCulture)));
}

/// <summary>Uma vazão do balanço: + entra no reservatório, − sai.</summary>
public sealed record FluxoBalanco(string Tag, double Fator);
