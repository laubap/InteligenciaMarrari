using System.Globalization;

namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Parser comum das listas <c>tag=número;tag=número</c> do cadastro das regras:
/// vazões do balanço de massa (BACKLOG 44, <see cref="FluxosBalancoMapa"/>) e
/// entradas e condição da relação entre tags (BACKLOG 45,
/// <see cref="EntradasRelacaoMapa"/> e <see cref="CondicaoEstadoMapa"/>).
///
/// Só a estrutura é comum: cada mapa monta as próprias mensagens a partir do
/// <see cref="ListaTagNumeroErro"/>. Ordem das conferências (a 1ª entrada
/// inválida decide): texto vazio; por entrada, entrada vazia, sem <c>=</c>,
/// tag vazia, tag longa, número inválido ou não finito, zero (quando não é
/// permitido) e tag repetida (sem diferenciar caixa). Número em
/// <c>InvariantCulture</c> (ponto decimal); espaços em volta ignorados.
/// </summary>
public static class ListaTagNumero
{
    public const int TamanhoMaximoTag = 256;

    public static bool TryParse(
        string? texto,
        bool permitirZero,
        out IReadOnlyList<(string Tag, double Valor)> itens,
        out ListaTagNumeroErro? erro)
    {
        itens = Array.Empty<(string, double)>();
        erro = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            erro = new ListaTagNumeroErro(ListaTagNumeroErroTipo.Vazia, texto ?? "", "", "", "");
            return false;
        }

        var lista = new List<(string Tag, double Valor)>();
        foreach (var bruta in texto.Split(';'))
        {
            var entrada = bruta.Trim();
            if (entrada.Length == 0)
            {
                erro = new ListaTagNumeroErro(ListaTagNumeroErroTipo.EntradaVazia, texto, entrada, "", "");
                return false;
            }

            var igual = entrada.IndexOf('=');
            if (igual < 0)
            {
                erro = new ListaTagNumeroErro(ListaTagNumeroErroTipo.SemIgual, texto, entrada, "", "");
                return false;
            }

            var tag = entrada[..igual].Trim();
            var textoNumero = entrada[(igual + 1)..].Trim();
            if (tag.Length == 0)
            {
                erro = new ListaTagNumeroErro(ListaTagNumeroErroTipo.TagVazia, texto, entrada, tag, textoNumero);
                return false;
            }

            if (tag.Length > TamanhoMaximoTag)
            {
                erro = new ListaTagNumeroErro(ListaTagNumeroErroTipo.TagLonga, texto, entrada, tag, textoNumero);
                return false;
            }

            if (!double.TryParse(textoNumero, NumberStyles.Float, CultureInfo.InvariantCulture, out var valor) ||
                !double.IsFinite(valor))
            {
                erro = new ListaTagNumeroErro(ListaTagNumeroErroTipo.NumeroInvalido, texto, entrada, tag, textoNumero);
                return false;
            }

            if (!permitirZero && valor == 0)
            {
                erro = new ListaTagNumeroErro(ListaTagNumeroErroTipo.Zero, texto, entrada, tag, textoNumero);
                return false;
            }

            if (lista.Any(i => string.Equals(i.Tag, tag, StringComparison.OrdinalIgnoreCase)))
            {
                erro = new ListaTagNumeroErro(ListaTagNumeroErroTipo.TagRepetida, texto, entrada, tag, textoNumero);
                return false;
            }

            // -0 vira 0 (forma canônica sem sinal no zero).
            lista.Add((tag, valor == 0 ? 0 : valor));
        }

        itens = lista;
        return true;
    }
}

public enum ListaTagNumeroErroTipo
{
    Vazia,
    EntradaVazia,
    SemIgual,
    TagVazia,
    TagLonga,
    NumeroInvalido,
    Zero,
    TagRepetida
}

/// <summary>Primeiro erro da lista: o texto inteiro, a entrada, a tag e o número como vieram.</summary>
public sealed record ListaTagNumeroErro(
    ListaTagNumeroErroTipo Tipo,
    string Texto,
    string Entrada,
    string Tag,
    string TextoNumero);
