using System.Text.RegularExpressions;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.Unidades;

namespace IAApi.Services.DetalheTecnico;

/// <summary>
/// Frases do detalhe técnico, na escala de engenharia, montadas com os números
/// gravados (as frases da detecção ficam na escala da leitura).
/// </summary>
public static class DetalheTecnicoTextos
{
    /// <summary>"Risco: alto." não vai para a tela (decisão de 01/12).</summary>
    public static string SemRisco(string mensagem) =>
        Regex.Replace(mensagem, @"\s*Risco:\s*[^.]*\.", "", RegexOptions.IgnoreCase).Trim();

    /// <summary>"Vazao de Recalque" de "Vazao de Recalque (m3/h x10)": sem a unidade nem a legenda de estados do fim.</summary>
    public static string? Descricao(string? descricao, UnidadeTag unidade)
    {
        var texto = descricao?.Trim();
        if (string.IsNullOrEmpty(texto))
            return null;
        var m = Regex.Match(texto, @"\s*\(([^()]*)\)$");
        if (!m.Success)
            return texto;
        var fim = m.Groups[1].Value.Trim();
        var ehUnidade = unidade.Catalogo is { Length: > 0 } u &&
                        (fim.Equals(u, StringComparison.OrdinalIgnoreCase) ||
                         fim.StartsWith(u + " ", StringComparison.OrdinalIgnoreCase));
        var ehLegenda = Regex.IsMatch(fim, @"\d\s*=");
        return ehUnidade || ehLegenda ? texto[..m.Index].TrimEnd() : texto;
    }

    /// <summary>Frase de um detector numa leitura.</summary>
    public static string Frase(DetectorGravado d, double valor, UnidadeTag u, EstadoGravado? estado)
    {
        double? M(string nome) => d.Metricas.TryGetValue(nome, out var v) ? v : null;
        string Desvios(double? v, string de) =>
            v is null ? d.Explicacao
            : $"{N(Math.Abs(v.Value))} {(Math.Abs(v.Value) is > 1 and < 1.05 or <= 1 ? "desvio" : "desvios")} {de}" +
              (d.Limite is { } l ? $"; o limite é {N(l)}." : ".");

        switch (DetectoresIa.Id(d.Nome))
        {
            case "zScore":
                return Desvios(M("zScoreEfetivo"), "da média");
            case "mad":
                return Desvios(M("zModificadoEfetivo"), "da mediana");
            case "ewma" when M("ewmaAtual") is { } media:
                return $"Média recente em {u.Texto(media)}: " + Minuscula(Desvios(M("scoreEwma"), "do normal"));
            case "rateOfChange" when M("taxaAtualPorMinuto") is { } taxa:
                return $"Mudou {u.Texto(taxa)} por minuto: " + Minuscula(Desvios(M("scoreTaxa"), "da velocidade normal"));
            case "persistence" when M("pontosConsecutivos") is { } pontos && M("duracaoMinutos") is { } duracao:
                return $"{N(pontos)} leituras seguidas fora do normal, em {N(duracao)} min.";
            case "levelShift" when M("medianaAnterior") is { } antes && M("medianaRecente") is { } agora:
                return $"O patamar passou de {u.Texto(antes)} para {u.Texto(agora)}.";
            case "isolationForest":
                return $"Nota do modelo: {N(d.Nota)} de 100.";
            case "faixaValida" when M("minimoCadastrado") is { } min && M("maximoCadastrado") is { } max:
                return M("leituraInvalida") == 1
                    ? $"{u.Texto(valor)} {(valor <= min ? (valor < min ? "abaixo" : "no mínimo") : valor >= max ? (valor > max ? "acima" : "no máximo") : "no limite")} da escala do instrumento ({u.Faixa(min, max)}): indica falha do instrumento ou do sinal."
                    : M("valorRetido") is { } retido
                        ? $"Houve leitura de {u.Texto(retido)} há {N(M("minutosDesdeLeituraInvalida") ?? 0)} min, no limite da escala do instrumento ({u.Faixa(min, max)})."
                        : $"{u.Texto(valor)} está dentro da escala do instrumento ({u.Faixa(min, max)}).";
            case "estadoEquipamento" when estado is not null:
                var rotulo = EstadosAnomalosMapa.TryParse(estado.Estados, out var mapa, out _)
                    ? mapa!.Encontrar(valor, M("toleranciaEstado") ?? 0.001)?.Rotulo
                    : null;
                return rotulo is null
                    ? $"{estado.Equipamento} no estado {N(valor)}, que não está cadastrado como anormal."
                    : $"{estado.Equipamento} em {rotulo} (estado {N(valor)}).";
            case "contadorVida" when M("avancoMedioPorMinuto") is { } avanco && M("avancoEsperadoPorMinuto") is { } esperado:
                return M("contadorParado") == 1 && d.Disparou
                    ? $"Contador parado em {N(valor)}; o esperado é avançar {N(esperado)} por minuto."
                    : $"Contador avançou {N(avanco)} por minuto; o esperado é {N(esperado)} (mínimo {N(M("avancoMinimoPorMinuto") ?? 0)}).";
            case "valorCongelado" when M("duracaoCongeladaMinutos") is { } parado:
                return d.Disparou
                    ? $"Valor parado em {u.Texto(M("valorCongelado") ?? valor)} há {N(parado)} min; a tag costuma variar."
                    : $"Valor igual há {N(parado)} min; o detector confirma com {N(M("minimoMinutos") ?? 0)} min.";
            case "balancoMassa" when M("residuoMedioPorMinuto") is { } residuo && M("toleranciaDeficit") is { } tolerancia:
                return d.Disparou
                    ? $"O nível caiu {u.Texto(-residuo)} por minuto além do que as vazões explicam; a tolerância é {u.Texto(tolerancia)} por minuto."
                    : $"Diferença de {u.Texto(Math.Abs(residuo))} por minuto entre o nível e as vazões; a tolerância é {u.Texto(tolerancia)} por minuto.";
            case "relacaoTags" when M("desvioMedio") is { } desvio && M("toleranciaDesvio") is { } limite:
                return $"Medido {u.Texto(Math.Abs(desvio))} {(desvio < 0 ? "abaixo" : "acima")} do esperado" +
                       (M("janelaMinutos") is { } janela ? $" (média de {N(janela)} min)" : "") + $"; a tolerância é {u.Texto(limite)}.";
            default:
                return d.Explicacao;
        }
    }

    /// <summary>Mensagem específica da anomalia: a regra que confirmou, a faixa ou o detector mais forte.</summary>
    public static string Mensagem(string nome, DetalheTecnicoGravado g, UnidadeTag u, Func<string, string> nomeTag)
    {
        var regras = g.Detectores.Where(d => d.Regra && d.Disparou).ToList();
        if (regras.Count > 0)
            return $"{nome}: " + string.Join(" ", regras.Select(r =>
                DetectoresIa.Id(r.Nome) == "relacaoTags" && g.Relacoes.FirstOrDefault(x => x.Decisiva) is { } relacao
                    ? FraseRelacao(r, g, relacao, u, nomeTag)
                    : Frase(r, g.Valor, u, g.Estado)));

        if (g.Faixa is { } f && (g.Valor < f.Minimo || g.Valor > f.Maximo))
            return $"{nome} em {u.Texto(g.Valor)}, {(g.Valor < f.Minimo ? "abaixo" : "acima")} da faixa normal" +
                   (f.Origem == "regime" ? " neste estado" : "") + $" ({u.Faixa(f.Minimo, f.Maximo)}).";

        var forte = g.Detectores.Where(d => d.Disparou).OrderByDescending(d => d.Nota).FirstOrDefault();
        return forte is null
            ? $"{nome} em {u.Texto(g.Valor)}, fora do comportamento normal."
            : $"{nome} em {u.Texto(g.Valor)}. {Frase(forte, g.Valor, u, g.Estado)}";
    }

    private static string FraseRelacao(
        DetectorGravado d, DetalheTecnicoGravado g, RelacaoGravada relacao, UnidadeTag u, Func<string, string> nomeTag)
    {
        if (!d.Metricas.TryGetValue("desvioMedio", out var desvio))
            return d.Explicacao;
        return $"{u.Texto(g.Valor)}, em média {u.Texto(Math.Abs(desvio))} {(desvio < 0 ? "abaixo" : "acima")} do esperado por " +
               $"{Juntar(relacao.Entradas.Select(e => nomeTag(e.Tag)).ToList())} (tolerância {u.Texto(relacao.Tolerancia)}).";
    }

    public static string Juntar(IReadOnlyList<string> itens) => itens.Count switch
    {
        0 => "",
        1 => itens[0],
        _ => string.Join(", ", itens.Take(itens.Count - 1)) + " e " + itens[^1]
    };

    private static string Minuscula(string texto) =>
        texto.Length == 0 ? texto : char.ToLowerInvariant(texto[0]) + texto[1..];

    private static string N(double valor) => UnidadeTag.Numero(Math.Round(valor, 2));
}
