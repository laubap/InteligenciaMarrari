using System.Globalization;
using IAApi.Services.AnomalyDetection;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// BACKLOG 24 (b), 07/12/2026: na prévia do treino por período, o período
/// separado pelos estados do regime da tag (minutos, faixa p5/mediana/p95,
/// pontos que o IQR removeria naquele estado e avisos).
///
/// Só informa: não entra no candidato, no carimbo, no que é gravado nem na
/// decisão de anomalia. Nunca lança; um problema vira <c>Erro</c> na seção.
///
/// Os estados vêm de <see cref="OperationalRegimeHistoryResolver.ClassificarPontos"/>,
/// com a mesma configuração que a detecção lê: a linha do regime da tag e,
/// com <c>AnomalyDetection:RegimeCombinado:Habilitado</c>, os componentes.
/// Tag de regime proibida (RC-7) não é consultada.
///
/// Por que uma classe nova: não há cálculo por estado no treino. A
/// classificação reaproveita o resolver da detecção, e o IQR, o
/// <see cref="TagProfileStatisticsCalculator"/> do treino.
/// </summary>
public sealed class EstadosRegimeTreino
{
    public const string AvisoPoucasAmostras = "estado_poucas_amostras";
    public const string AvisoEstadoAusente = "estado_ausente";

    private readonly AppDbContext _context;
    private readonly IHistoricoService _historicoService;
    private readonly TagProfileStatisticsCalculator _calculator;
    private readonly bool _regimeCombinadoHabilitado;
    private readonly OperationalRegimeForbiddenTagsOptions _proibidas;
    private readonly OperationalRegimeHistoryResolver _resolver = new();

    public EstadosRegimeTreino(
        AppDbContext context,
        IHistoricoService historicoService,
        TagProfileStatisticsCalculator calculator,
        bool regimeCombinadoHabilitado,
        OperationalRegimeForbiddenTagsOptions? proibidas)
    {
        _context = context;
        _historicoService = historicoService;
        _calculator = calculator;
        _regimeCombinadoHabilitado = regimeCombinadoHabilitado;
        _proibidas = proibidas ?? new OperationalRegimeForbiddenTagsOptions();
    }

    /// <summary>
    /// Nulo quando a tag não tem regime ativo (a seção não se aplica).
    /// <paramref name="historico"/>: os pontos do período já recortados em
    /// [inicio, fim), os mesmos do candidato.
    /// </summary>
    public EstadosRegimeTreinoResultado? Calcular(
        string clienteId,
        string tagName,
        DateTime inicio,
        DateTime fim,
        IReadOnlyList<LeituraBruta> historico)
    {
        TagRegimeOperacionalIa? configuracao;

        try
        {
            configuracao =
                _context.TagsRegimesOperacionaisIa
                    .AsNoTracking()
                    .FirstOrDefault(item =>
                        item.ClienteId == clienteId &&
                        item.TagName == tagName);
        }
        catch (Exception ex)
        {
            return new EstadosRegimeTreinoResultado
            {
                Erro = $"Não foi possível ler o regime da tag: {ex.Message}"
            };
        }

        if (configuracao is null || !configuracao.Ativo)
        {
            return null;
        }

        var resultado =
            new EstadosRegimeTreinoResultado
            {
                MinimoAmostrasPorRegime = configuracao.MinimoAmostrasPorRegime
            };

        try
        {
            IReadOnlyList<TagRegimeComponenteIa> componentes =
                _regimeCombinadoHabilitado
                    ? _context.TagsRegimesComponentesIa
                        .AsNoTracking()
                        .Where(item => item.ConfiguracaoId == configuracao.Id)
                        .OrderBy(item => item.Ordem)
                        .ToList()
                    : Array.Empty<TagRegimeComponenteIa>();

            var tagsRegime =
                new[] { configuracao.TagRegime }
                    .Concat(componentes.Select(c => c.TagRegime))
                    .Select(t => t?.Trim() ?? "")
                    .ToList();

            resultado.Componentes = tagsRegime;

            var proibida =
                tagsRegime.FirstOrDefault(t => _proibidas.IsForbidden(clienteId, t));

            if (proibida is not null)
            {
                resultado.Erro =
                    $"A tag de regime {proibida} é proibida como regime do cliente; " +
                    "a detecção não usa este regime.";
                return resultado;
            }

            // Mesma janela do provider: o primeiro ponto precisa do estado em
            // (t - lag), aceito até a tolerância antes.
            var inicioRegime =
                inicio
                    .AddMinutes(-configuracao.LagMinutos)
                    .AddMinutes(-configuracao.ToleranciaAlinhamentoMinutos);

            var fimRegime =
                fim.AddMinutes(-configuracao.LagMinutos);

            var series =
                new List<IReadOnlyList<HistoricoDetectorPoint>>();

            foreach (var tag in tagsRegime)
            {
                series.Add(
                    (_historicoService.BuscarHistoricoPorPeriodo(
                         clienteId,
                         tag,
                         inicioRegime,
                         fimRegime) ?? [])
                    .Where(l => l is not null)
                    .Select(Ponto)
                    .ToList());
            }

            var classificacao =
                _resolver.ClassificarPontos(
                    configuracao,
                    componentes,
                    historico.Where(l => l is not null).Select(Ponto).ToList(),
                    series);

            if (classificacao.Erro is not null)
            {
                resultado.Erro = classificacao.Erro;
                return resultado;
            }

            resultado.PontosSemEstado =
                classificacao.Pontos.Count(p => p.Chave is null);

            foreach (var grupo in classificacao.Pontos
                         .Where(p => p.Chave is not null)
                         .GroupBy(p => p.Chave!, StringComparer.Ordinal)
                         .OrderByDescending(g => g.Count())
                         .ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                resultado.Estados.Add(
                    Estado(
                        grupo.Key,
                        grupo.Select(p => p.Ponto).ToList(),
                        configuracao.MinimoAmostrasPorRegime));
            }

            foreach (var esperado in classificacao.EstadosEsperados ?? [])
            {
                if (resultado.Estados.All(e => e.Chave != esperado))
                {
                    resultado.Avisos.Add(
                        new AvisoEstadoRegimeTreino
                        {
                            Codigo = AvisoEstadoAusente,
                            Chave = esperado,
                            Mensagem =
                                $"O estado {esperado} não aparece no período. Se ele acontecer na " +
                                "operação, este treino não tem referência para ele.",
                            Valor = 0,
                            Limite = configuracao.MinimoAmostrasPorRegime
                        });
                }
            }
        }
        catch (Exception ex)
        {
            resultado.Erro =
                $"Não foi possível separar o período pelos estados do regime: {ex.Message}";
            resultado.Estados.Clear();
            resultado.Avisos.Clear();
        }

        return resultado;
    }

    private EstadoRegimeTreino Estado(
        string chave,
        IReadOnlyList<HistoricoDetectorPoint> pontos,
        int minimo)
    {
        var valores =
            pontos.Select(p => p.Valor).OrderBy(v => v).ToArray();

        int? removidos = null;

        try
        {
            removidos =
                _calculator
                    .Calculate(
                        pontos
                            .Select(p => new LeituraBruta { DataHora = p.DataHora, Valor = (float)p.Valor })
                            .ToList())
                    .TotalOutliersRemovidos;
        }
        catch (InvalidOperationException)
        {
            // Poucos pontos para o cálculo do treino (menos de 10): sem número.
        }

        var estado =
            new EstadoRegimeTreino
            {
                Chave = chave,
                Pontos = pontos.Count,
                Minutos = pontos.Select(p => Minuto(p.DataHora)).Distinct().Count(),
                P5 = Percentil(valores, 0.05),
                Mediana = Percentil(valores, 0.50),
                P95 = Percentil(valores, 0.95),
                PontosRemovidosIqr = removidos
            };

        if (pontos.Count < minimo)
        {
            estado.Avisos.Add(
                new AvisoEstadoRegimeTreino
                {
                    Codigo = AvisoPoucasAmostras,
                    Chave = chave,
                    Mensagem =
                        $"O estado {chave} tem {Numero(pontos.Count)} pontos no período; " +
                        $"a detecção exige {Numero(minimo)} nas últimas 24 h para usar o regime.",
                    Valor = pontos.Count,
                    Limite = minimo
                });
        }

        return estado;
    }

    /// <summary>Percentil com interpolação linear entre posições (o padrão do numpy). Vetor ordenado.</summary>
    public static double? Percentil(
        IReadOnlyList<double> ordenados,
        double q)
    {
        if (ordenados.Count == 0)
        {
            return null;
        }

        var posicao = q * (ordenados.Count - 1);
        var baixo = (int)Math.Floor(posicao);
        var alto = Math.Min(baixo + 1, ordenados.Count - 1);
        return ordenados[baixo] + (ordenados[alto] - ordenados[baixo]) * (posicao - baixo);
    }

    private static HistoricoDetectorPoint Ponto(LeituraBruta leitura) =>
        new() { DataHora = leitura.DataHora, Valor = leitura.Valor };

    private static DateTime Minuto(DateTime t) =>
        new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, t.Kind);

    private static string Numero(int n) =>
        n.ToString(CultureInfo.InvariantCulture);
}
