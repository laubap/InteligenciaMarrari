using System.Text.Json;
using IAApi.Services.AnomalyDetection.Multivariate;

namespace IAApi.Services.AnomalyDetection.Presentation;

public static class PredictionResponseFormatter
{
    public static string MapearSeveridadeRisco(
        string? classificacao)
    {
        return classificacao?.Trim().ToLowerInvariant() switch
        {
            "critico" or "crítico" =>
                "Crítica",

            "alto" =>
                "Alta",

            "medio" or "médio" =>
                "Média",

            "baixo" =>
                "Baixa",

            _ =>
                "Normal"
        };
    }

    public static string MontarMensagemMultivariada(
        AnomaliaRequest request,
        TagContextoIa? contexto,
        ResultadoRiscoProcesso riscoProcesso,
        MultivariateDecisionEvidence evidence)
    {
        var descricaoTag =
            !string.IsNullOrWhiteSpace(
                contexto?.Descricao)
                ? contexto.Descricao
                : request.TagName;

        var risco =
            !string.IsNullOrWhiteSpace(
                riscoProcesso.Classificacao)
                ? riscoProcesso.Classificacao
                : "não classificado";

        return
            $"{descricaoTag} participa de uma condição multivariada " +
            $"anômala no grupo '{evidence.GroupName}'. " +
            $"Risco: {risco}. Recomenda-se verificar em conjunto " +
            "as tags participantes e o estado operacional do processo.";
    }

    public static string MontarMensagemCliente(
        AnomaliaRequest request,
        TagContextoIa? contexto,
        bool ehAnomalia,
        double score,
        ResultadoRiscoProcesso riscoProcesso,
        ResultadoTendenciaValor tendenciaValor)
    {
        var descricaoTag =
            !string.IsNullOrWhiteSpace(
                contexto?.Descricao)
                ? contexto.Descricao
                : request.TagName;

        if (!ehAnomalia)
        {
            return
                $"{descricaoTag} está operando " +
                "dentro do comportamento esperado. " +
                "Nenhuma ação imediata é necessária.";
        }

        var risco =
            !string.IsNullOrWhiteSpace(
                riscoProcesso.Classificacao)
                ? riscoProcesso.Classificacao
                : "não classificado";

        return
            $"{descricaoTag} apresentou comportamento " +
            $"fora do padrão esperado. Risco: {risco}. " +
            "Recomenda-se verificar a condição " +
            "operacional da tag.";
    }

    /// <summary>
    /// BACKLOG 43 (G1): quando a leitura é anomalia e algum detector de
    /// evidência independente (estado, faixa, contador, congelado, balanço,
    /// relação) confirmou, a mensagem passa a ser
    /// <c>{descrição da tag}: {frase da regra}</c>, com as ações recomendadas
    /// do <see cref="TagContextoIa"/> no fim, quando houver. A frase é a
    /// <c>Explicacao</c> que o próprio detector monta só com o cadastro, na
    /// versão com números em pt-BR (<c>ExplicacaoCliente</c>) quando o
    /// detector a preenche.
    /// Devolve <c>null</c> quando nenhuma regra confirmou (o chamador usa a
    /// mensagem de hoje). Só texto: não muda a decisão nem o contrato.
    /// </summary>
    public static string? MontarMensagemRegraConfirmada(
        AnomaliaRequest request,
        TagContextoIa? contexto,
        bool ehAnomalia,
        IEnumerable<DetectorDebugItem>? detalhesDetectores)
    {
        if (!ehAnomalia || detalhesDetectores is null)
        {
            return null;
        }

        var frases =
            detalhesDetectores
                .Where(x =>
                    x.EvidenceRole == DetectorEvidenceRole.IndependentEvidence &&
                    x.Aplicavel &&
                    x.VotouAnomalia &&
                    !string.IsNullOrWhiteSpace(x.Explicacao))
                .Select(x => (string.IsNullOrWhiteSpace(x.ExplicacaoCliente)
                    ? x.Explicacao
                    : x.ExplicacaoCliente).Trim())
                .Distinct(StringComparer.Ordinal)
                .ToList();

        if (frases.Count == 0)
        {
            return null;
        }

        var descricaoTag =
            !string.IsNullOrWhiteSpace(
                contexto?.Descricao)
                ? contexto.Descricao.Trim()
                : request.TagName;

        var mensagem =
            $"{descricaoTag}: {string.Join(" ", frases)}";

        var acoes =
            LerLista(contexto?.AcoesRecomendadas);

        if (acoes.Count > 0)
        {
            mensagem +=
                $" Ações recomendadas: {string.Join("; ", acoes)}.";
        }

        return mensagem;
    }

    public static List<string> LerLista(
        string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<string>();
        }

        try
        {
            return
                JsonSerializer.Deserialize<List<string>>(json)
                ?? new List<string>();
        }
        catch
        {
            return json
                .Split(';', ',')
                .Select(x => x.Trim())
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x))
                .ToList();
        }
    }
}