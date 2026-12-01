using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IAApi.Services.DetalheTecnico;

/// <summary>
/// Grava o detalhe técnico de uma leitura anômala, depois que a decisão e a
/// anomalia já foram gravadas. Só lê o que a detecção calculou. Qualquer falha
/// (inclusive banco sem a migration) vira aviso no log: nunca muda a decisão,
/// a anomalia gravada nem a resposta.
/// </summary>
public sealed class DetalheTecnicoCaptura
{
    private readonly AppDbContext _context;
    private readonly AnomalyDetectionOptions _options;
    private readonly ILogger _logger;

    public DetalheTecnicoCaptura(
        AppDbContext context,
        IOptions<AnomalyDetectionOptions> options,
        ILogger<DetalheTecnicoCaptura>? logger = null)
    {
        _context = context;
        _options = options.Value;
        _logger = logger ?? NullLogger<DetalheTecnicoCaptura>.Instance;
    }

    public void Gravar(
        int anomaliaId, DetectorInput entrada, DetectorResult resultado, BaselineDiagnostic? baseline)
    {
        AnomaliaDetalheTecnicoIa? linha = null;
        try
        {
            linha = new AnomaliaDetalheTecnicoIa
            {
                AnomaliaDetectadaId = anomaliaId,
                ClienteId = entrada.ClienteId,
                TagName = entrada.TagName,
                DataHoraLeitura = entrada.DataHoraAtual,
                DetalheJson = Montar(entrada, resultado, baseline).Serializar()
            };
            _context.AnomaliasDetalhesTecnicosIa.Add(linha);
            _context.SaveChanges();
        }
        catch (Exception ex)
        {
            // A linha recusada não pode ficar no contexto: seria tentada de novo na próxima gravação.
            if (linha is not null)
                _context.Entry(linha).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
            _logger.LogWarning(ex,
                "Detalhe técnico da anomalia {AnomaliaId} não foi gravado; a detecção não é afetada.", anomaliaId);
        }
    }

    public DetalheTecnicoGravado Montar(DetectorInput entrada, DetectorResult resultado, BaselineDiagnostic? baseline)
    {
        var detectores = resultado.DetalhesDetectores
            .Where(d => d.Aplicavel)
            .Select(d => new DetectorGravado(
                d.Nome,
                d.EvidenceRole == DetectorEvidenceRole.IndependentEvidence,
                d.VotouAnomalia,
                Math.Round(Finito(d.ScoreNormalizado) ?? 0, 1),
                d.EvidenceRole == DetectorEvidenceRole.IndependentEvidence ? null : d.Peso,
                Limite(d.Nome),
                string.IsNullOrWhiteSpace(d.ExplicacaoCliente) ? d.Explicacao : d.ExplicacaoCliente,
                d.Metricas.Where(m => double.IsFinite(m.Value)).ToDictionary(m => m.Key, m => m.Value)))
            .ToList();

        // Com a regra confirmada, a nota final é o máximo: a média fica na métrica própria.
        // Sem detector da média (tag "só regras"), não há média.
        double? notaMedia = detectores.All(d => d.Regra)
            ? null
            : Finito(resultado.Metricas.GetValueOrDefault("scoreMediaPonderada", resultado.ScoreNormalizado));

        return new DetalheTecnicoGravado
        {
            Valor = entrada.ValorAtual,
            Nota = Math.Round(Finito(resultado.ScoreNormalizado) ?? 0, 1),
            NotaMinima = _options.EnsembleThreshold,
            NotaMedia = notaMedia is { } media ? Math.Round(media, 1) : null,
            Faixa = Faixa(resultado, baseline),
            Detectores = detectores,
            Estado = entrada.Regras?.EstadoEquipamento is { } estado
                ? new EstadoGravado(estado.Equipamento, estado.Estados.Formatar())
                : null,
            Relacoes = Relacoes(entrada, detectores)
        };
    }

    private static FaixaGravada? Faixa(DetectorResult resultado, BaselineDiagnostic? baseline)
    {
        if (Finito(resultado.LimiteInferior) is not { } minimo ||
            Finito(resultado.LimiteSuperior) is not { } maximo ||
            minimo >= maximo)
            return null;
        var (origem, regime) = baseline?.Kind switch
        {
            BaselineDiagnosticKind.OperationalRegime => ("regime", true),
            BaselineDiagnosticKind.BehaviorMemory => ("comportamento", false),
            _ => ("perfil", false)
        };
        return new FaixaGravada(minimo, maximo, Finito(resultado.Media) ?? (minimo + maximo) / 2, origem,
            regime ? baseline!.RegimeKey : null, regime ? baseline!.RegimeValue : null, regime ? baseline!.SampleCount : null);
    }

    private static IReadOnlyList<RelacaoGravada> Relacoes(DetectorInput entrada, List<DetectorGravado> detectores)
    {
        if (entrada.Regras?.Relacoes is not { Count: > 0 } relacoes)
            return [];
        // O detector decide por uma relação e começa a frase com o nome dela (único por tag).
        var frase = detectores.FirstOrDefault(d => d.Nome == RelacaoTagsDetector.NomeDetector)?.Explicacao;
        double? NoMinuto(RegraRelacaoTags r, string tag)
        {
            if (r.Series is null || !r.Series.TryGetValue(tag, out var pontos))
                return null;
            var minuto = RelacaoTagsDetector.MinutoDe(entrada.DataHoraAtual);
            return pontos.LastOrDefault(p => RelacaoTagsDetector.MinutoDe(p.DataHora) == minuto)?.Valor is { } v ? Finito(v) : null;
        }
        return relacoes
            .Select(r => new RelacaoGravada(
                r.Nome,
                frase?.StartsWith($"Relação \"{r.Nome}\"", StringComparison.Ordinal) == true,
                r.ToleranciaDesvio,
                r.Entradas.Entradas.Select(e => e.Tag).Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(t => new ValorGravado(t, NoMinuto(r, t))).ToList(),
                r.Condicao?.Condicoes.Select(c => new ValorGravado(c.Tag, NoMinuto(r, c.Tag) ?? c.Valor)).ToList() ?? []))
            .OrderByDescending(r => r.Decisiva)
            .ToList();
    }

    private double? Limite(string detector) => DetectoresIa.Id(detector) switch
    {
        "zScore" => _options.ZScoreThreshold,
        "mad" => _options.MadThreshold,
        "ewma" => _options.EwmaSigmaLimit,
        "rateOfChange" => _options.RateOfChangeThreshold,
        "levelShift" => _options.LevelShiftThreshold,
        _ => null
    };

    private static double? Finito(double valor) => double.IsFinite(valor) ? valor : null;
}
