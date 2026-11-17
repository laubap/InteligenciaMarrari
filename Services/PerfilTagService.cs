using IAApi.Configuration.TreinoPerfil;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

// Serviço responsável por treinar ou atualizar o perfil estatístico de uma tag.
// Ele busca o histórico de leituras, utiliza o calculador estatístico compartilhado
// e persiste o perfil comportamental no banco.
public class PerfilTagService
{
    private const double Epsilon = 1e-9;

    private readonly IHistoricoService _historicoService;
    private readonly AppDbContext _context;
    private readonly TagProfileStatisticsCalculator _statisticsCalculator;
    private readonly TreinoPerfilLimites _limites;

    public PerfilTagService(
        IHistoricoService historicoService,
        AppDbContext context,
        HistoricoLimpezaService limpezaService,
        // Opcional: os dois construtores já existentes nas ferramentas de
        // replay continuam compilando e usam os limites padrão.
        IOptions<TreinoPerfilOptions>? treinoPerfilOptions = null)
    {
        _historicoService =
            historicoService;

        _context =
            context;

        _limites =
            treinoPerfilOptions?.Value.Limites ??
            new TreinoPerfilLimites();

        /*
         * Mantemos o mesmo contrato público do PerfilTagService.
         *
         * Dessa forma não é necessário alterar Program.cs,
         * DI ou consumidores existentes nesta etapa.
         */
        _statisticsCalculator =
            new TagProfileStatisticsCalculator(
                limpezaService);
    }

    public TagPerfilIa TreinarPerfil(
        string clienteId,
        string tagName)
    {
        if (string.IsNullOrWhiteSpace(
                clienteId))
        {
            throw new ArgumentException(
                "O clienteId é obrigatório.",
                nameof(clienteId));
        }

        if (string.IsNullOrWhiteSpace(
                tagName))
        {
            throw new ArgumentException(
                "O nome da tag é obrigatório.",
                nameof(tagName));
        }

        var historico =
            _historicoService.BuscarHistorico(
                clienteId,
                tagName,
                "");

        if (historico == null ||
            historico.Count < 10)
        {
            throw new InvalidOperationException(
                "Histórico insuficiente para treinar o perfil da tag.");
        }

        /*
         * A matemática estatística anteriormente implementada
         * diretamente neste serviço agora fica centralizada no
         * TagProfileStatisticsCalculator.
         *
         * Ele mantém:
         *
         * - limpeza IQR;
         * - média;
         * - variância populacional;
         * - desvio padrão;
         * - mínimo/máximo;
         * - amplitude;
         * - percentual de zeros;
         * - variações consecutivas;
         * - P90/P95/P99;
         * - confiança de deadband;
         * - quantidade de picos.
         */
        var statistics =
            _statisticsCalculator.Calculate(
                historico);

        Console.WriteLine(
            $"Histórico original: " +
            $"{statistics.TotalRegistrosHistorico:N0} registros");

        Console.WriteLine(
            $"Histórico limpo: " +
            $"{statistics.TotalRegistrosUsados:N0} registros");

        Console.WriteLine(
            $"Outliers removidos: " +
            $"{statistics.TotalOutliersRemovidos:N0}");

        var perfilExistente =
            _context.PerfisIa
                .FirstOrDefault(
                    perfil =>
                        perfil.ClienteId ==
                        clienteId &&
                        perfil.TagName ==
                        tagName);

        if (perfilExistente != null)
        {
            AtualizarPerfil(
                perfilExistente,
                statistics);

            _context.SaveChanges();

            ExibirSugestaoDeadband(
                tagName,
                statistics.DeadbandConservador,
                statistics.DeadbandRecomendado,
                statistics.DeadbandAgressivo,
                statistics.ConfiancaDeadband);

            return perfilExistente;
        }

        var perfil =
            new TagPerfilIa
            {
                ClienteId =
                    clienteId,

                TagName =
                    tagName,

                Media =
                    statistics.Media,

                Minimo =
                    statistics.Minimo,

                Maximo =
                    statistics.Maximo,

                DesvioPadrao =
                    statistics.DesvioPadrao,

                Amplitude =
                    statistics.Amplitude,

                PercentualZeros =
                    statistics.PercentualZeros,

                VariacaoMedia =
                    statistics.VariacaoMedia,

                QuantidadePicos =
                    statistics.QuantidadePicos,

                TotalRegistrosHistorico =
                    statistics.TotalRegistrosHistorico,

                TotalRegistrosUsados =
                    statistics.TotalRegistrosUsados,

                TotalOutliersRemovidos =
                    statistics.TotalOutliersRemovidos,

                VariacaoMinimaRelevante =
                    statistics.DeadbandRecomendado,

                DeadbandSugerido =
                    statistics.DeadbandRecomendado,

                ConfiancaDeadband =
                    statistics.ConfiancaDeadband,

                VariacaoMinimaCalculadaAutomaticamente =
                    statistics.DeadbandRecomendado >
                    Epsilon,

                JustificativaDeadbandSugerido =
                    statistics.JustificativaDeadband,

                DataTreinamento =
                    DateTime.Now
            };

        _context.PerfisIa.Add(
            perfil);

        _context.SaveChanges();

        ExibirSugestaoDeadband(
            tagName,
            statistics.DeadbandConservador,
            statistics.DeadbandRecomendado,
            statistics.DeadbandAgressivo,
            statistics.ConfiancaDeadband);

        return perfil;
    }

    /// <summary>
    /// BACKLOG 37, D2a (27.3a): simula o treino do perfil com um período
    /// escolhido. <b>Nunca grava</b>: não chama SaveChanges, não adiciona
    /// nada ao contexto e lê o perfil atual sem rastreamento.
    ///
    /// Recorte [inicio, fim), como no replay. O
    /// <c>BuscarHistoricoPorPeriodo</c> compartilhado tem fim inclusivo
    /// (o provider de regime e o Isolation Forest dependem disso), então o
    /// ponto exato do fim é descartado aqui.
    ///
    /// <c>inicio</c>, <c>fim</c> e <c>agora</c> são horário local do PC,
    /// a mesma convenção do Bridge e do <c>DateTime.Now</c>; valores em UTC
    /// são convertidos (veja <see cref="NormalizarParaHorarioLocal"/>).
    ///
    /// Bloqueios (devolvidos em <c>Bloqueios</c>, sem exceção): período
    /// invertido, fim no futuro, duração acima do máximo (antes de qualquer
    /// busca) e pontos abaixo do mínimo ou insuficientes após a limpeza.
    /// </summary>
    public SimulacaoPerfilResultado SimularPerfilPorPeriodo(
        string clienteId,
        string tagName,
        DateTime inicio,
        DateTime fim,
        DateTime? agora = null)
    {
        if (string.IsNullOrWhiteSpace(
                clienteId))
        {
            throw new ArgumentException(
                "O clienteId é obrigatório.",
                nameof(clienteId));
        }

        if (string.IsNullOrWhiteSpace(
                tagName))
        {
            throw new ArgumentException(
                "O nome da tag é obrigatório.",
                nameof(tagName));
        }

        inicio =
            NormalizarParaHorarioLocal(
                inicio);

        fim =
            NormalizarParaHorarioLocal(
                fim);

        var agoraLocal =
            NormalizarParaHorarioLocal(
                agora ??
                DateTime.Now);

        var resultado =
            new SimulacaoPerfilResultado
            {
                Mensagem =
                    "Simulação: nada foi gravado.",

                ClienteId =
                    clienteId,

                TagName =
                    tagName,

                Inicio =
                    inicio,

                Fim =
                    fim
            };

        if (fim <= inicio)
        {
            resultado.Bloqueios.Add(
                "O fim do período deve ser maior que o início.");

            return resultado;
        }

        if (fim > agoraLocal)
        {
            resultado.Bloqueios.Add(
                "O fim do período não pode estar no futuro.");

            return resultado;
        }

        if (fim - inicio >
            TimeSpan.FromDays(
                _limites.DuracaoMaximaDias))
        {
            resultado.Bloqueios.Add(
                $"O período não pode passar de " +
                $"{_limites.DuracaoMaximaDias} dias.");

            return resultado;
        }

        var historico =
            (_historicoService.BuscarHistoricoPorPeriodo(
                clienteId,
                tagName,
                inicio,
                fim) ??
             [])
            .Where(leitura =>
                leitura.DataHora <
                fim)
            .ToList();

        resultado.PontosRecebidos =
            historico.Count;

        if (historico.Count <
            _limites.PontosMinimos)
        {
            resultado.Bloqueios.Add(
                $"O período tem {historico.Count} pontos; " +
                $"o mínimo é {_limites.PontosMinimos}.");

            return resultado;
        }

        TagProfileStatisticsResult statistics;

        try
        {
            statistics =
                _statisticsCalculator.Calculate(
                    historico);
        }
        catch (InvalidOperationException ex)
        {
            resultado.Bloqueios.Add(
                ex.Message);

            return resultado;
        }

        // Entidade solta: nunca é adicionada ao contexto. O
        // AtualizarPerfil é o mesmo método do treino atual, então o
        // candidato é calculado e copiado campo a campo igual ao gravado.
        var candidato =
            new TagPerfilIa
            {
                ClienteId =
                    clienteId,

                TagName =
                    tagName
            };

        AtualizarPerfil(
            candidato,
            statistics);

        resultado.Candidato =
            candidato;

        resultado.PontosUsados =
            candidato.TotalRegistrosUsados;

        resultado.PontosRemovidos =
            candidato.TotalOutliersRemovidos;

        resultado.PerfilAtual =
            _context.PerfisIa
                .AsNoTracking()
                .FirstOrDefault(
                    perfil =>
                        perfil.ClienteId ==
                        clienteId &&
                        perfil.TagName ==
                        tagName);

        return resultado;
    }

    /// <summary>
    /// Converte para o horário local do PC, sem informação de fuso: UTC
    /// vira local; local e sem fuso ficam como estão. É o formato que o
    /// <c>BuscarHistoricoPorPeriodo</c> envia ao Bridge (<c>"O"</c> sem
    /// offset) e com o qual compara as leituras.
    /// </summary>
    public static DateTime NormalizarParaHorarioLocal(
        DateTime valor)
    {
        var local =
            valor.Kind ==
            DateTimeKind.Utc
                ? valor.ToLocalTime()
                : valor;

        return DateTime.SpecifyKind(
            local,
            DateTimeKind.Unspecified);
    }

    private static void AtualizarPerfil(
        TagPerfilIa perfil,
        TagProfileStatisticsResult statistics)
    {
        perfil.Media =
            statistics.Media;

        perfil.Minimo =
            statistics.Minimo;

        perfil.Maximo =
            statistics.Maximo;

        perfil.DesvioPadrao =
            statistics.DesvioPadrao;

        perfil.Amplitude =
            statistics.Amplitude;

        perfil.PercentualZeros =
            statistics.PercentualZeros;

        perfil.VariacaoMedia =
            statistics.VariacaoMedia;

        perfil.QuantidadePicos =
            statistics.QuantidadePicos;

        perfil.TotalRegistrosHistorico =
            statistics.TotalRegistrosHistorico;

        perfil.TotalRegistrosUsados =
            statistics.TotalRegistrosUsados;

        perfil.TotalOutliersRemovidos =
            statistics.TotalOutliersRemovidos;

        perfil.VariacaoMinimaRelevante =
            statistics.DeadbandRecomendado;

        perfil.DeadbandSugerido =
            statistics.DeadbandRecomendado;

        perfil.ConfiancaDeadband =
            statistics.ConfiancaDeadband;

        perfil.VariacaoMinimaCalculadaAutomaticamente =
            statistics.DeadbandRecomendado >
            Epsilon;

        perfil.JustificativaDeadbandSugerido =
            statistics.JustificativaDeadband;

        perfil.DataTreinamento =
            DateTime.Now;
    }

    private static void ExibirSugestaoDeadband(
        string tagName,
        double deadbandConservador,
        double deadbandRecomendado,
        double deadbandAgressivo,
        double confiancaDeadband)
    {
        Console.WriteLine();

        Console.WriteLine(
            "========================================");

        Console.WriteLine(
            " SUGESTÃO DE VARIAÇÃO MÍNIMA RELEVANTE");

        Console.WriteLine(
            "========================================");

        Console.WriteLine(
            $"Tag: {tagName}");

        Console.WriteLine(
            $"Conservadora (P90): " +
            $"{deadbandConservador:G6}");

        Console.WriteLine(
            $"Recomendada (P95): " +
            $"{deadbandRecomendado:G6}");

        Console.WriteLine(
            $"Agressiva (P99): " +
            $"{deadbandAgressivo:G6}");

        Console.WriteLine(
            $"Confiança: " +
            $"{confiancaDeadband:F1}%");

        Console.WriteLine(
            "========================================");
    }
}