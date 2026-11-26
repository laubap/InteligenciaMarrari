using System.Globalization;

namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Lista de estados anômalos de um equipamento (BACKLOG 43, coluna
/// <see cref="TagEstadoEquipamentoIa.EstadosAnomalos"/>).
///
/// Sintaxe: entradas <c>valor=rótulo</c> separadas por <c>;</c>. O valor é
/// um número em <c>InvariantCulture</c> (ponto decimal); o rótulo é o texto
/// que vai para a mensagem. Espaços em volta são ignorados.
///
/// Erro de parse: texto vazio, entrada vazia, entrada sem <c>=</c>, número
/// inválido ou não finito, rótulo vazio ou com mais de
/// <see cref="TamanhoMaximoRotulo"/> caracteres, e valor repetido
/// (numericamente igual). Nenhum valor é especial: a lista vem toda do
/// cadastro de cada equipamento.
///
/// T45.5: a mesma sintaxe serve à coluna <c>RotulosEstados</c> (rótulos de
/// todos os valores do estado, só descritivos).
/// </summary>
public sealed class EstadosAnomalosMapa
{
    public const int TamanhoMaximoRotulo = 100;

    private readonly EstadoAnomalo[] _estados;

    private EstadosAnomalosMapa(EstadoAnomalo[] estados) =>
        _estados = estados;

    /// <summary>Entradas na ordem escrita.</summary>
    public IReadOnlyList<EstadoAnomalo> Estados => _estados;

    /// <summary>Menor distância entre dois valores da lista (infinito com 1 valor).</summary>
    public double MenorDistanciaEntreValores
    {
        get
        {
            var ordenados = _estados.Select(e => e.Valor).Order().ToArray();
            var menor = double.PositiveInfinity;
            for (var i = 1; i < ordenados.Length; i++)
                menor = Math.Min(menor, ordenados[i] - ordenados[i - 1]);
            return menor;
        }
    }

    public static EstadosAnomalosMapa Parse(string? texto)
    {
        if (!TryParse(texto, out var mapa, out var erro))
            throw new FormatException(erro);
        return mapa!;
    }

    public static bool TryParse(string? texto, out EstadosAnomalosMapa? mapa, out string? erro)
    {
        mapa = null;
        erro = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            erro = "A lista de estados anômalos está vazia.";
            return false;
        }

        var estados = new List<EstadoAnomalo>();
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
                erro = $"Entrada '{entrada}' sem '=' (use valor=rótulo).";
                return false;
            }

            var textoValor = entrada[..igual].Trim();
            var rotulo = entrada[(igual + 1)..].Trim();
            if (!double.TryParse(textoValor, NumberStyles.Float, CultureInfo.InvariantCulture, out var valor) ||
                !double.IsFinite(valor))
            {
                erro = $"Valor '{textoValor}' inválido em '{entrada}' (número com ponto decimal).";
                return false;
            }

            if (rotulo.Length == 0)
            {
                erro = $"Rótulo vazio em '{entrada}'.";
                return false;
            }

            if (rotulo.Length > TamanhoMaximoRotulo)
            {
                erro = $"Rótulo com mais de {TamanhoMaximoRotulo} caracteres em '{entrada}'.";
                return false;
            }

            if (estados.Any(e => e.Valor == valor))
            {
                erro = $"Valor {valor.ToString("R", CultureInfo.InvariantCulture)} repetido em '{texto}'.";
                return false;
            }

            estados.Add(new EstadoAnomalo(valor, rotulo));
        }

        mapa = new EstadosAnomalosMapa(estados.ToArray());
        return true;
    }

    /// <summary>
    /// Primeira entrada cujo valor fica a no máximo <paramref name="tolerancia"/>
    /// da leitura; nula se nenhuma casar ou a leitura não for finita.
    /// </summary>
    public EstadoAnomalo? Encontrar(double leitura, double tolerancia)
    {
        if (!double.IsFinite(leitura))
            return null;
        foreach (var estado in _estados)
        {
            if (Math.Abs(leitura - estado.Valor) <= tolerancia)
                return estado;
        }

        return null;
    }

    /// <summary>Texto canônico (o que é gravado): <c>valor=rótulo;...</c>, valor em "R".</summary>
    public string Formatar() =>
        string.Join(";", _estados.Select(e => e.Valor.ToString("R", CultureInfo.InvariantCulture) + "=" + e.Rotulo));
}

public sealed record EstadoAnomalo(double Valor, string Rotulo);
