using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using IAApi.Configuration.TreinoPerfil;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// Serviço responsável por treinar ou atualizar o perfil estatístico de uma tag.
// Ele busca o histórico de leituras, utiliza o calculador estatístico compartilhado
// e persiste o perfil comportamental no banco.
public class PerfilTagService
{
    private const double Epsilon = 1e-9;

    /// <summary>Carimbo de quando a tag ainda não tem perfil gravado.</summary>
    public const string CarimboSemPerfil = "sem-perfil";

    private readonly IHistoricoService _historicoService;
    private readonly AppDbContext _context;
    private readonly TagProfileStatisticsCalculator _statisticsCalculator;
    private readonly TreinoPerfilOptions _opcoes;
    private readonly TimeSpan _validadeSimulacao;
    private readonly SimulacaoPerfilStore _simulacoes;
    private readonly ILogger<PerfilTagService> _logger;

    /// <summary>Nome da migration que cria <c>PerfisVersoesIa</c> (D3a).</summary>
    public const string MigrationVersoes = "T37_AddTagPerfilVersao";

    public PerfilTagService(
        IHistoricoService historicoService,
        AppDbContext context,
        HistoricoLimpezaService limpezaService,
        // Opcional: os dois construtores já existentes nas ferramentas de
        // replay continuam compilando e usam os limites padrão.
        IOptions<TreinoPerfilOptions>? treinoPerfilOptions = null,
        // D2b-1: opcional pelo mesmo motivo. Na IAApi vem o Singleton do
        // DI; sem ele (replay, testes), um store só desta instância.
        SimulacaoPerfilStore? simulacoes = null,
        // D3a: opcional pelo mesmo motivo. Usado só para o erro claro de
        // migration T37 não aplicada.
        ILogger<PerfilTagService>? logger = null)
    {
        _logger =
            logger ??
            NullLogger<PerfilTagService>.Instance;

        _historicoService =
            historicoService;

        _context =
            context;

        // D2b-2: os limites são resolvidos por cliente a cada simulação
        // (TreinoPerfil:LimitesPorCliente sobre TreinoPerfil:Limites).
        _opcoes =
            treinoPerfilOptions?.Value ??
            new TreinoPerfilOptions();

        _validadeSimulacao =
            TimeSpan.FromMinutes(
                treinoPerfilOptions?.Value.SimulacaoValidadeMinutos ??
                TreinoPerfilOptions.SimulacaoValidadeMinutosPadrao);

        _simulacoes =
            simulacoes ??
            new SimulacaoPerfilStore();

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

    /// <summary>
    /// Treino de sempre (últimas 24 h; grava na hora). BACKLOG 37, D3a:
    /// se a tag já tem perfil, a linha atual é copiada para
    /// <c>PerfisVersoesIa</c> antes de ser sobrescrita, na mesma transação e
    /// com o mesmo lock da gravação simulada. A busca ao Bridge e o cálculo
    /// ficam fora do lock. Se a versão não puder ser gravada, nada é gravado.
    /// </summary>
    /// <param name="origemVersao">
    /// <see cref="OrigemVersaoPerfil.Treino24h"/> (padrão) ou
    /// <see cref="OrigemVersaoPerfil.Retreino24h"/>.
    /// </param>
    public TagPerfilIa TreinarPerfil(
        string clienteId,
        string tagName,
        string origemVersao = OrigemVersaoPerfil.Treino24h)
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

        if (origemVersao is not (OrigemVersaoPerfil.Treino24h or
                                 OrigemVersaoPerfil.Retreino24h))
        {
            throw new ArgumentException(
                $"Origem de versão inválida para o treino de 24 h: '{origemVersao}'.",
                nameof(origemVersao));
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

        // D3a: só a parte do banco passa pelo lock único do store, o mesmo
        // da gravação simulada. Assim, conferir o carimbo e gravar ficam sem
        // outra gravação no meio (fecha o risco residual do D2b-1).
        var perfilGravado =
            _simulacoes.Sincronizar(
                () => GravarTreinoSincronizado(
                    clienteId,
                    tagName,
                    statistics,
                    origemVersao));

        ExibirSugestaoDeadband(
            tagName,
            statistics.DeadbandConservador,
            statistics.DeadbandRecomendado,
            statistics.DeadbandAgressivo,
            statistics.ConfiancaDeadband);

        return perfilGravado;
    }

    private TagPerfilIa GravarTreinoSincronizado(
        string clienteId,
        string tagName,
        TagProfileStatisticsResult statistics,
        string origemVersao)
    {
        using var transacao =
            _context.Database.BeginTransaction();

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
            // D3a: copia a linha atual ANTES de alterá-la.
            GuardarVersao(
                perfilExistente,
                origemVersao,
                periodoInicio: null,
                periodoFim: null,
                simulacaoId: null,
                dataVersao: NormalizarParaHorarioLocal(
                    DateTime.Now));

            AtualizarPerfil(
                perfilExistente,
                statistics);

            SalvarComVersao(
                transacao,
                clienteId,
                tagName);

            return perfilExistente;
        }

        // Primeiro treino da tag: não há versão anterior a guardar.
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

        SalvarComVersao(
            transacao,
            clienteId,
            tagName);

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
    ///
    /// D2b-2: limites do cliente (<c>TreinoPerfil:LimitesPorCliente</c>
    /// campo a campo sobre <c>TreinoPerfil:Limites</c>), e, sem bloqueio,
    /// avisos, informações e série por minuto (§3.2; ver
    /// <see cref="AvisosTreinoPerfil"/>). Com bloqueio, só os bloqueios.
    /// Os avisos só leem o banco (anomalias e regime da tag).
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

        var limites =
            _opcoes.LimitesDoCliente(
                clienteId);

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
                limites.DuracaoMaximaDias))
        {
            resultado.Bloqueios.Add(
                $"O período não pode passar de " +
                $"{limites.DuracaoMaximaDias} dias.");

            return resultado;
        }

        List<LeituraBruta> historico;

        try
        {
            historico =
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
        }
        catch (InvalidOperationException ex)
        {
            // D2b-1 (decisão de 17/11): o Bridge lança esta exceção quando
            // não há pontos no período, mas também com status HTTP de erro
            // ou resposta vazia. Todos viram o mesmo bloqueio (400), com o
            // texto do Bridge como detalhe. Só aqui, no caminho da
            // simulação: o BuscarHistoricoPorPeriodo compartilhado e o treino
            // de sempre não mudam. Timeout e falha de conexão chegam como
            // Exception e continuam saindo como 500.
            resultado.Bloqueios.Add(
                "O Bridge não devolveu leituras válidas da tag no período.");

            resultado.DetalheBridge =
                ex.Message;

            return resultado;
        }

        resultado.PontosRecebidos =
            historico.Count;

        if (historico.Count <
            limites.PontosMinimos)
        {
            resultado.Bloqueios.Add(
                $"O período tem {historico.Count} pontos; " +
                $"o mínimo é {limites.PontosMinimos}.");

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

        // D2b-2: série, avisos e informações. Só leitura; nada disto entra
        // no candidato, no carimbo nem na decisão de anomalia.
        PreencherAvisos(
            resultado,
            historico,
            candidato,
            limites);

        // D2b-1: guarda as estatísticas (não o objeto devolvido, que quem
        // chama pode alterar) e o carimbo do perfil atual que a prévia viu.
        resultado.CarimboPerfilAtual =
            CalcularCarimbo(
                resultado.PerfilAtual);

        var guardada =
            _simulacoes.Registrar(
                clienteId,
                tagName,
                inicio,
                fim,
                resultado.CarimboPerfilAtual,
                statistics,
                agoraLocal,
                _validadeSimulacao);

        resultado.SimulacaoId =
            guardada.Id.ToString();

        resultado.ValidaAte =
            guardada.ValidaAte;

        return resultado;
    }

    /// <summary>
    /// D2b-2: preenche série, avisos e informações de uma simulação sem
    /// bloqueio. Anomalias: todas as linhas de <c>AnomaliasDetectadas</c> da
    /// tag com <c>EhAnomalia = true</c> e <c>DataDeteccao</c> em
    /// <c>[inicio, fim)</c>; a mensagem diz quantas foram descartadas no
    /// feedback (decisão de 17/11). Regime: a mesma linha que o
    /// <c>OperationalRegimeBaselineProvider</c> lê (a primeira da cliente e
    /// tag), com <c>Ativo = true</c>.
    /// </summary>
    private void PreencherAvisos(
        SimulacaoPerfilResultado resultado,
        IReadOnlyList<LeituraBruta> recebidos,
        TagPerfilIa candidato,
        TreinoPerfilLimites limites)
    {
        var clienteId =
            resultado.ClienteId;

        var tagName =
            resultado.TagName;

        var inicio =
            resultado.Inicio;

        var fim =
            resultado.Fim;

        resultado.Serie =
            AvisosTreinoPerfil.MontarSeriePorMinuto(
                recebidos);

        var anomaliasDaTag =
            _context.AnomaliasDetectadas
                .AsNoTracking()
                .Where(
                    anomalia =>
                        anomalia.ClienteId ==
                        clienteId &&
                        anomalia.TagName ==
                        tagName &&
                        anomalia.EhAnomalia &&
                        anomalia.DataDeteccao >=
                        inicio &&
                        anomalia.DataDeteccao <
                        fim);

        var anomaliasNoPeriodo =
            anomaliasDaTag.Count();

        var anomaliasDescartadas =
            anomaliasNoPeriodo == 0
                ? 0
                : anomaliasDaTag.Count(
                    anomalia =>
                        anomalia.Status ==
                        StatusAnomalia.Descartada);

        var regime =
            _context.TagsRegimesOperacionaisIa
                .AsNoTracking()
                .FirstOrDefault(
                    item =>
                        item.ClienteId ==
                        clienteId &&
                        item.TagName ==
                        tagName);

        var (avisos, informacoes) =
            AvisosTreinoPerfil.Calcular(
                inicio,
                fim,
                recebidos,
                resultado.Serie,
                candidato.TotalRegistrosUsados,
                candidato,
                resultado.PerfilAtual,
                anomaliasNoPeriodo,
                anomaliasDescartadas,
                regime?.Ativo == true,
                limites);

        resultado.Avisos =
            avisos;

        resultado.Informacoes =
            informacoes;
    }

    /// <summary>
    /// BACKLOG 37, D2b-1 (27.3a; <c>PLANO_PRODUTO.md</c> §3.3): grava
    /// <b>exatamente</b> o candidato de uma simulação, sem nova busca ao
    /// Bridge e sem recalcular.
    ///
    /// Recusas (nada é gravado):
    /// <list type="bullet">
    /// <item>id desconhecido, vencido, já usado ou perdido num reinício
    /// (<see cref="GravacaoPerfilSimuladoStatus.SimulacaoDesconhecidaOuVencida"/>);</item>
    /// <item>id de outra tag ou cliente; o id <b>não</b> é consumido
    /// (<see cref="GravacaoPerfilSimuladoStatus.SimulacaoDeOutraTag"/>);</item>
    /// <item>perfil atual diferente do que a simulação viu; o id é
    /// consumido, porque a prévia ficou velha
    /// (<see cref="GravacaoPerfilSimuladoStatus.PerfilAtualMudou"/>).</item>
    /// </list>
    ///
    /// Todas as colunas vêm do candidato, menos <c>Id</c> (o do banco) e
    /// <c>DataTreinamento</c>, que recebe a hora da gravação (decisão de
    /// 17/11). A detecção não lê <c>PerfisIa.DataTreinamento</c>.
    ///
    /// D3a: se a tag já tem perfil, a linha atual é copiada para
    /// <c>PerfisVersoesIa</c> (origem <c>gravacao</c>, com o período e o id
    /// da simulação) antes de ser sobrescrita, na mesma transação. Até a
    /// migration T37 estar aplicada (D3c), este caminho não é usado contra o
    /// banco real (regra registrada no BACKLOG).
    /// </summary>
    public GravacaoPerfilSimuladoResultado GravarPerfilSimulado(
        string clienteId,
        string tagName,
        Guid simulacaoId,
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

        var agoraLocal =
            NormalizarParaHorarioLocal(
                agora ??
                DateTime.Now);

        return _simulacoes.Sincronizar(
            () => GravarPerfilSimuladoSincronizado(
                clienteId,
                tagName,
                simulacaoId,
                agoraLocal));
    }

    private GravacaoPerfilSimuladoResultado GravarPerfilSimuladoSincronizado(
        string clienteId,
        string tagName,
        Guid simulacaoId,
        DateTime agoraLocal)
    {
        var guardada =
            _simulacoes.Obter(
                simulacaoId,
                agoraLocal);

        if (guardada is null)
        {
            return Recusa(
                GravacaoPerfilSimuladoStatus.SimulacaoDesconhecidaOuVencida,
                "Simulação desconhecida, vencida ou já usada. " +
                "Simule de novo antes de gravar.");
        }

        if (!string.Equals(
                guardada.ClienteId,
                clienteId,
                StringComparison.Ordinal) ||
            !string.Equals(
                guardada.TagName,
                tagName,
                StringComparison.Ordinal))
        {
            return Recusa(
                GravacaoPerfilSimuladoStatus.SimulacaoDeOutraTag,
                "O simulacaoId é de outra tag ou de outro cliente.");
        }

        // Uso único. Daqui em diante, qualquer recusa ou erro exige nova
        // simulação.
        _simulacoes.Consumir(
            simulacaoId);

        using var transacao =
            _context.Database.BeginTransaction();

        var perfil =
            _context.PerfisIa
                .FirstOrDefault(
                    item =>
                        item.ClienteId ==
                        clienteId &&
                        item.TagName ==
                        tagName);

        if (!string.Equals(
                CalcularCarimbo(perfil),
                guardada.CarimboPerfilAtual,
                StringComparison.Ordinal))
        {
            return Recusa(
                GravacaoPerfilSimuladoStatus.PerfilAtualMudou,
                "O perfil atual da tag mudou desde a simulação. " +
                "Simule de novo para ver a prévia atualizada.");
        }

        if (perfil is null)
        {
            perfil =
                new TagPerfilIa
                {
                    ClienteId =
                        clienteId,

                    TagName =
                        tagName
                };

            _context.PerfisIa.Add(
                perfil);
        }
        else
        {
            // D3a: copia a linha atual para PerfisVersoesIa ANTES de
            // alterá-la, nesta mesma transação. Sem perfil atual, não há o
            // que guardar.
            GuardarVersao(
                perfil,
                OrigemVersaoPerfil.Gravacao,
                guardada.Inicio,
                guardada.Fim,
                simulacaoId.ToString(),
                agoraLocal);
        }

        // O mesmo método que preencheu o candidato na simulação, com as
        // mesmas estatísticas: as colunas saem iguais por construção.
        AtualizarPerfil(
            perfil,
            guardada.Statistics);

        perfil.DataTreinamento =
            agoraLocal;

        SalvarComVersao(
            transacao,
            clienteId,
            tagName);

        Console.WriteLine(
            $"Perfil gravado a partir da simulação {simulacaoId}: " +
            $"{clienteId}/{tagName}, período " +
            $"{guardada.Inicio:yyyy-MM-dd HH:mm} a " +
            $"{guardada.Fim:yyyy-MM-dd HH:mm}.");

        return new GravacaoPerfilSimuladoResultado
        {
            Status =
                GravacaoPerfilSimuladoStatus.Gravado,

            Mensagem =
                "Perfil gravado a partir da simulação.",

            SimulacaoId =
                simulacaoId.ToString(),

            ClienteId =
                clienteId,

            TagName =
                tagName,

            Inicio =
                guardada.Inicio,

            Fim =
                guardada.Fim,

            Perfil =
                perfil,

            CarimboPerfilAtual =
                CalcularCarimbo(
                    perfil)
        };

        GravacaoPerfilSimuladoResultado Recusa(
            GravacaoPerfilSimuladoStatus status,
            string mensagem) =>
            new()
            {
                Status =
                    status,

                Mensagem =
                    mensagem,

                SimulacaoId =
                    simulacaoId.ToString(),

                ClienteId =
                    clienteId,

                TagName =
                    tagName
            };
    }

    /// <summary>
    /// BACKLOG 37, D3b (<c>PLANO_PRODUTO.md</c> §9.2): perfil atual da tag
    /// (todas as colunas), o carimbo dele e o resumo da versão anterior.
    /// Nulo quando a tag não tem perfil; nesse caso a tabela de versões nem
    /// é lida. Só leitura: nada entra no contexto.
    ///
    /// Lê com o lock das gravações, para que perfil e versão anterior sejam
    /// do mesmo momento. Sem a migration T37, falha com o log da T37.
    /// </summary>
    public PerfilTagConsulta? ConsultarPerfil(
        string clienteId,
        string tagName)
    {
        ValidarClienteETag(
            clienteId,
            tagName);

        return _simulacoes.Sincronizar(
            () =>
            {
                var perfil =
                    _context.PerfisIa
                        .AsNoTracking()
                        .FirstOrDefault(
                            item =>
                                item.ClienteId ==
                                clienteId &&
                                item.TagName ==
                                tagName);

                if (perfil is null)
                {
                    return null;
                }

                var anterior =
                    BuscarVersaoAnterior(
                        clienteId,
                        tagName,
                        "A consulta");

                return MontarConsulta(
                    perfil,
                    anterior);
            });
    }

    /// <summary>
    /// BACKLOG 37, D3b ("voltar ao anterior"; <c>PLANO_PRODUTO.md</c> §3.4):
    /// copia a última versão guardada da tag para <c>PerfisIa</c> e guarda a
    /// linha que estava em uso como nova versão (origem
    /// <c>restauracao</c>), na mesma transação e com o mesmo lock das
    /// gravações. Voltar de novo desfaz o voltar (alterna entre os dois
    /// últimos estados; decisão 4 do D3).
    ///
    /// A versão anterior é a de maior <c>Id</c> da (cliente, tag), sem olhar
    /// o <c>PerfilIaId</c> (decisão de 17/11): o <c>Id</c> cresce na ordem
    /// de inserção, e o <c>PerfilIaId</c> pode mudar ou se repetir depois do
    /// reset do <c>DevController</c>. O <c>Id</c> de <c>PerfisIa</c> não
    /// muda; todas as outras colunas ficam iguais às da versão, inclusive
    /// <c>DataTreinamento</c>.
    ///
    /// Recusas (nada é gravado): sem perfil atual, carimbo diferente do
    /// perfil gravado, sem versão anterior. Sem a migration T37, falha com o
    /// log da T37 e nada é alterado.
    /// </summary>
    public RestauracaoPerfilResultado RestaurarAnterior(
        string clienteId,
        string tagName,
        string carimboAtual,
        DateTime? agora = null)
    {
        ValidarClienteETag(
            clienteId,
            tagName);

        if (string.IsNullOrWhiteSpace(
                carimboAtual))
        {
            throw new ArgumentException(
                "O carimboAtual é obrigatório.",
                nameof(carimboAtual));
        }

        var agoraLocal =
            NormalizarParaHorarioLocal(
                agora ??
                DateTime.Now);

        return _simulacoes.Sincronizar(
            () => RestaurarAnteriorSincronizado(
                clienteId,
                tagName,
                carimboAtual,
                agoraLocal));
    }

    private RestauracaoPerfilResultado RestaurarAnteriorSincronizado(
        string clienteId,
        string tagName,
        string carimboAtual,
        DateTime agoraLocal)
    {
        using var transacao =
            _context.Database.BeginTransaction();

        var perfil =
            _context.PerfisIa
                .FirstOrDefault(
                    item =>
                        item.ClienteId ==
                        clienteId &&
                        item.TagName ==
                        tagName);

        if (perfil is null)
        {
            return Recusa(
                RestauracaoPerfilStatus.SemPerfilAtual,
                "A tag não tem perfil gravado; não há o que voltar.");
        }

        if (!string.Equals(
                CalcularCarimbo(perfil),
                carimboAtual,
                StringComparison.Ordinal))
        {
            return Recusa(
                RestauracaoPerfilStatus.PerfilAtualMudou,
                "O perfil atual da tag mudou desde a última leitura. " +
                "Atualize a tela antes de voltar.");
        }

        var anterior =
            BuscarVersaoAnterior(
                clienteId,
                tagName,
                "O voltar ao anterior");

        if (anterior is null)
        {
            return Recusa(
                RestauracaoPerfilStatus.SemVersaoAnterior,
                "A tag não tem versão anterior guardada.");
        }

        // Copia a linha em uso ANTES de alterá-la: voltar de novo a traz
        // de volta.
        GuardarVersao(
            perfil,
            OrigemVersaoPerfil.Restauracao,
            periodoInicio: null,
            periodoFim: null,
            simulacaoId: null,
            dataVersao: agoraLocal);

        // Todas as colunas mapeadas vêm da versão, menos o Id (a chave não
        // muda). O ParaPerfil é coberto pelo teste de ida e volta da cópia.
        var conteudo =
            anterior.ParaPerfil();

        conteudo.Id =
            perfil.Id;

        _context.Entry(perfil).CurrentValues.SetValues(
            conteudo);

        SalvarComVersao(
            transacao,
            clienteId,
            tagName);

        Console.WriteLine(
            $"Perfil {clienteId}/{tagName} voltou à versão {anterior.Id} " +
            $"(treino de {anterior.DataTreinamento:yyyy-MM-dd HH:mm}).");

        // A versão recém-guardada (a linha que estava em uso) é a nova
        // "anterior": voltar de novo desfaz este voltar.
        var novaAnterior =
            BuscarVersaoAnterior(
                clienteId,
                tagName,
                "O voltar ao anterior");

        return new RestauracaoPerfilResultado
        {
            Status =
                RestauracaoPerfilStatus.Restaurado,

            Mensagem =
                "Perfil voltou à versão anterior.",

            Consulta =
                MontarConsulta(
                    perfil,
                    novaAnterior)
        };

        static RestauracaoPerfilResultado Recusa(
            RestauracaoPerfilStatus status,
            string mensagem) =>
            new()
            {
                Status =
                    status,

                Mensagem =
                    mensagem
            };
    }

    /// <summary>
    /// D3b: última versão guardada da (cliente, tag), pela ordem de
    /// inserção. Sem a tabela (T37 não aplicada), registra o erro da T37 e
    /// lança <see cref="InvalidOperationException"/> (500).
    /// </summary>
    private TagPerfilVersaoIa? BuscarVersaoAnterior(
        string clienteId,
        string tagName,
        string operacao)
    {
        try
        {
            return _context.PerfisVersoesIa
                .AsNoTracking()
                .Where(
                    versao =>
                        versao.ClienteId ==
                        clienteId &&
                        versao.TagName ==
                        tagName)
                .OrderByDescending(
                    versao => versao.Id)
                .FirstOrDefault();
        }
        catch (Exception ex) when (TabelaDeVersoesAusente(ex))
        {
            var mensagem =
                $"A migration {MigrationVersoes} não foi aplicada neste banco: " +
                $"a tabela PerfisVersoesIa não existe. {operacao} do perfil " +
                $"{clienteId}/{tagName} falhou e nada foi alterado. " +
                "Aplique a migration (BACKLOG 37, D3c).";

            _logger.LogError(
                ex,
                "A migration {Migration} não foi aplicada neste banco: a " +
                "tabela PerfisVersoesIa não existe. {Operacao} do perfil " +
                "{ClienteId}/{TagName} falhou e nada foi alterado. " +
                "Aplique a migration (BACKLOG 37, D3c).",
                MigrationVersoes,
                operacao,
                clienteId,
                tagName);

            throw new InvalidOperationException(
                mensagem,
                ex);
        }
    }

    private static PerfilTagConsulta MontarConsulta(
        TagPerfilIa perfil,
        TagPerfilVersaoIa? anterior) =>
        new()
        {
            ClienteId =
                perfil.ClienteId,

            TagName =
                perfil.TagName,

            Perfil =
                perfil,

            Carimbo =
                CalcularCarimbo(
                    perfil),

            VersaoAnterior =
                anterior is null
                    ? null
                    : VersaoPerfilResumo.De(
                        anterior)
        };

    private static void ValidarClienteETag(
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
    }

    /// <summary>
    /// D3a: põe no contexto a cópia completa de <paramref name="perfilAtual"/>
    /// como nova versão. Chamar antes de alterar o perfil e dentro da
    /// transação da gravação.
    /// </summary>
    private void GuardarVersao(
        TagPerfilIa perfilAtual,
        string origem,
        DateTime? periodoInicio,
        DateTime? periodoFim,
        string? simulacaoId,
        DateTime dataVersao)
    {
        _context.PerfisVersoesIa.Add(
            TagPerfilVersaoIa.CopiarDe(
                perfilAtual,
                origem,
                periodoInicio,
                periodoFim,
                simulacaoId,
                dataVersao));
    }

    /// <summary>
    /// D3a: salva o perfil e a versão e confirma a transação. Se falhar,
    /// nada é gravado (a transação é desfeita ao sair do <c>using</c> de
    /// quem chama), as alterações de perfil e versão saem do contexto e a
    /// exceção sobe (500). Quando a causa é a tabela de versões inexistente,
    /// o log diz que a migration T37 não foi aplicada (decisão de 17/11).
    /// </summary>
    private void SalvarComVersao(
        IDbContextTransaction transacao,
        string clienteId,
        string tagName)
    {
        try
        {
            _context.SaveChanges();

            transacao.Commit();
        }
        catch (Exception ex)
        {
            DescartarAlteracoesDePerfil();

            if (!TabelaDeVersoesAusente(
                    ex))
            {
                throw;
            }

            var mensagem =
                $"A migration {MigrationVersoes} não foi aplicada neste banco: " +
                "a tabela PerfisVersoesIa não existe. A gravação do perfil " +
                $"{clienteId}/{tagName} foi cancelada e nada foi alterado. " +
                "Aplique a migration (BACKLOG 37, D3c) antes de gravar perfis.";

            _logger.LogError(
                ex,
                "A migration {Migration} não foi aplicada neste banco: a " +
                "tabela PerfisVersoesIa não existe. A gravação do perfil " +
                "{ClienteId}/{TagName} foi cancelada e nada foi alterado. " +
                "Aplique a migration (BACKLOG 37, D3c) antes de gravar perfis.",
                MigrationVersoes,
                clienteId,
                tagName);

            throw new InvalidOperationException(
                mensagem,
                ex);
        }
    }

    /// <summary>
    /// Depois de uma falha ao salvar, devolve o perfil alterado aos valores
    /// lidos do banco e tira do contexto o que foi acrescentado, para que um
    /// <c>SaveChanges</c> posterior no mesmo contexto não grave o perfil sem
    /// a versão.
    /// </summary>
    private void DescartarAlteracoesDePerfil()
    {
        foreach (var entrada in _context.ChangeTracker
                     .Entries()
                     .Where(item =>
                         item.Entity is TagPerfilIa or TagPerfilVersaoIa)
                     .ToList())
        {
            switch (entrada.State)
            {
                case EntityState.Added:
                    entrada.State =
                        EntityState.Detached;
                    break;

                case EntityState.Modified:
                    entrada.CurrentValues.SetValues(
                        entrada.OriginalValues);

                    entrada.State =
                        EntityState.Unchanged;
                    break;
            }
        }
    }

    private static bool TabelaDeVersoesAusente(
        Exception ex)
    {
        for (var atual = ex;
             atual is not null;
             atual = atual.InnerException)
        {
            if (atual is SqliteException sqlite &&
                sqlite.Message.Contains(
                    "no such table",
                    StringComparison.OrdinalIgnoreCase) &&
                sqlite.Message.Contains(
                    "PerfisVersoesIa",
                    StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// D2b-1 (<c>PLANO_PRODUTO.md</c> §9.2): carimbo do perfil gravado de
    /// uma tag. SHA-256 de <b>todas</b> as propriedades públicas de
    /// <see cref="TagPerfilIa"/>, por reflexão e em ordem de nome, para que
    /// uma coluna nova entre sozinha. Serve para os <c>409</c> sem
    /// acrescentar coluna ao <c>PerfisIa</c>, que a predição lê.
    ///
    /// Formato invariante: double em "R", data pelos ticks (o
    /// <c>Kind</c> muda entre o objeto em memória e o lido do banco),
    /// texto com o tamanho na frente e nulo marcado à parte.
    /// </summary>
    public static string CalcularCarimbo(
        TagPerfilIa? perfil)
    {
        if (perfil is null)
        {
            return CarimboSemPerfil;
        }

        var texto =
            new StringBuilder();

        foreach (var propriedade in
                 typeof(TagPerfilIa)
                     .GetProperties(
                         BindingFlags.Public |
                         BindingFlags.Instance)
                     .OrderBy(
                         item => item.Name,
                         StringComparer.Ordinal))
        {
            texto
                .Append(propriedade.Name)
                .Append('=')
                .Append(
                    FormatarParaCarimbo(
                        propriedade.GetValue(perfil)))
                .Append('\n');
        }

        return Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(
                        texto.ToString())))
            .ToLowerInvariant();
    }

    private static string FormatarParaCarimbo(
        object? valor) =>
        valor switch
        {
            null =>
                "<nulo>",

            string texto =>
                $"{texto.Length}:{texto}",

            double numero =>
                numero.ToString(
                    "R",
                    CultureInfo.InvariantCulture),

            DateTime data =>
                data.Ticks.ToString(
                    CultureInfo.InvariantCulture),

            IFormattable formatavel =>
                formatavel.ToString(
                    null,
                    CultureInfo.InvariantCulture),

            _ =>
                valor.ToString() ??
                ""
        };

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