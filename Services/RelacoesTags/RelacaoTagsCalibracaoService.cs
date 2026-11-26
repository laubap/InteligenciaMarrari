using System.Globalization;
using IAApi.Configuration.RelacaoTags;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

/// <summary>
/// BACKLOG 45.3: calibração e prévia da relação entre tags
/// (<c>POST api/relacoes-tags/simular</c>) e estados observados num período
/// (<c>GET api/relacoes-tags/{clienteId}/estados</c>). <b>Nunca grava</b>:
/// o banco só é lido (<c>AsNoTracking</c>); aplicar é a 45.4.
///
/// Os dados vêm pelo caminho normal de histórico
/// (<see cref="IHistoricoService.BuscarHistoricoPorPeriodo"/>, uma busca por
/// tag), recortados em <c>[inicio, fim)</c> e reduzidos a 1 ponto por minuto
/// (último valor do minuto, a rotina do D2b-2). O cálculo é o de
/// <see cref="CalibracaoRelacaoTags"/>. Janela, persistência e tolerância da
/// condição são os padrões da chave <c>AnomalyDetection:RelacaoTags</c>, os
/// mesmos que o detector usa; o candidato leva os valores explícitos.
///
/// Bloqueios (devolvidos em <c>Bloqueios</c>; os de pedido e de cadastro
/// <b>antes</b> de qualquer busca): período (D2a), tag prevista nas entradas,
/// tag repetida, tag proibida (RC-7), entradas demais, relação inexistente ou
/// de outra tag, nome repetido; depois da busca: Bridge sem pontos (D2b-1),
/// minutos insuficientes, entradas redundantes e os invariantes da linha
/// (janela avaliável e variação não nula).
///
/// Avisos e informações no formato do D2b-2; não impedem aplicar e não
/// mudam nenhuma decisão de anomalia. Nenhuma tag, estado ou valor de planta
/// fica no código: tudo vem do pedido e do cadastro.
/// </summary>
public sealed class RelacaoTagsCalibracaoService
{
    /// <summary>Carimbo de quando a prévia é de uma relação nova.</summary>
    public const string CarimboSemRelacao = "sem-relacao";

    /// <summary>Migration que cria <c>TagsRelacoesIa</c> (45.1).</summary>
    public const string MigrationRelacao = "T45_RelacaoTags";

    // Códigos estáveis (a tela pode usá-los).
    public const string BloqueioPeriodoInvertido = "periodo_invertido";
    public const string BloqueioPeriodoNoFuturo = "periodo_no_futuro";
    public const string BloqueioPeriodoLongo = "periodo_longo";
    public const string BloqueioPrevistaNasEntradas = "prevista_nas_entradas";
    public const string BloqueioTagRepetida = "tag_repetida";
    public const string BloqueioTagProibida = "tag_proibida";
    public const string BloqueioEntradasDemais = "entradas_demais";
    public const string BloqueioCadastroInvalido = "cadastro_invalido";
    public const string BloqueioRelacaoInexistente = "relacao_inexistente";
    public const string BloqueioRelacaoDeOutraTag = "relacao_de_outra_tag";
    public const string BloqueioNomeRepetido = "nome_repetido";
    public const string BloqueioBridgeSemPontos = "bridge_sem_pontos";
    public const string BloqueioMinutosInsuficientes = "minutos_insuficientes";
    public const string BloqueioEntradasRedundantes = "entradas_redundantes";
    public const string BloqueioSemJanelaAvaliavel = "sem_janela_avaliavel";
    public const string BloqueioVariacaoNula = "variacao_nula";
    public const string BloqueioSemTags = "sem_tags";
    public const string BloqueioTagsDemais = "tags_demais";

    public const string AvisoR2Baixo = "r2_baixo";
    public const string AvisoPoucoAplicavel = "pouco_aplicavel";
    public const string AvisoFolgaBaixa = "folga_baixa";
    public const string AvisoBuraco = AvisosTreinoPerfil.Buraco;
    public const string AvisoValorCongelado = AvisosTreinoPerfil.ValorCongelado;
    public const string AvisoAnomaliasNoPeriodo = AvisosTreinoPerfil.AnomaliasNoPeriodo;
    public const string AvisoEstadosMisturados = "estados_misturados";

    public const string InformacaoMinutosNaCondicao = "minutos_na_condicao";
    public const string InformacaoEstadosNaoConferidos = "estados_nao_conferidos";

    private static readonly NumberFormatInfo Numero =
        new()
        {
            NumberDecimalSeparator = ",",
            NumberGroupSeparator = "."
        };

    private readonly IHistoricoService _historico;
    private readonly AppDbContext _context;
    private readonly RegrasTagChaves _chaves;
    private readonly SimulacaoRelacaoStore _simulacoes;
    private readonly RelacaoTagsCalibracaoOptions _opcoes;
    private readonly ILogger<RelacaoTagsCalibracaoService> _logger;

    public RelacaoTagsCalibracaoService(
        IHistoricoService historico,
        AppDbContext context,
        RegrasTagChaves chaves,
        SimulacaoRelacaoStore simulacoes,
        IOptions<RelacaoTagsCalibracaoOptions>? opcoes = null,
        ILogger<RelacaoTagsCalibracaoService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(historico);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(chaves);
        ArgumentNullException.ThrowIfNull(simulacoes);
        _historico = historico;
        _context = context;
        _chaves = chaves;
        _simulacoes = simulacoes;
        _opcoes = opcoes?.Value ?? new RelacaoTagsCalibracaoOptions();
        _logger = logger ?? NullLogger<RelacaoTagsCalibracaoService>.Instance;
    }

    /// <summary>
    /// Carimbo de uma relação gravada: SHA-256 das colunas de
    /// <see cref="TagRelacaoIa"/> (sem a navegação do equipamento), pelo mesmo
    /// cálculo do carimbo do perfil.
    /// </summary>
    public static string CalcularCarimbo(TagRelacaoIa? relacao) =>
        relacao is null
            ? CarimboSemRelacao
            : CarimboLinha.Calcular(relacao, typeof(TagRelacaoIa), CarimboLinha.ColunaSimples);

    // ------------------------------------------------------------------
    // Prévia
    // ------------------------------------------------------------------

    public SimulacaoRelacaoResultado Simular(
        SimularRelacaoRequest pedido,
        DateTime? agora = null)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        if (string.IsNullOrWhiteSpace(pedido.ClienteId))
            throw new ArgumentException("O clienteId é obrigatório.", nameof(pedido));
        if (string.IsNullOrWhiteSpace(pedido.TagPrevista))
            throw new ArgumentException("A tag prevista é obrigatória.", nameof(pedido));
        if (string.IsNullOrWhiteSpace(pedido.Nome))
            throw new ArgumentException("O nome da relação é obrigatório.", nameof(pedido));
        if (pedido.Entradas is not { Count: > 0 })
            throw new ArgumentException("Informe ao menos uma entrada.", nameof(pedido));
        if (!pedido.Inicio.HasValue || !pedido.Fim.HasValue)
            throw new ArgumentException("Informe inicio e fim juntos.", nameof(pedido));

        var clienteId = pedido.ClienteId;
        var prevista = pedido.TagPrevista.Trim();
        // BACKLOG 46 (T46.4): cada entrada é "tag" ou "tag^p"; termos = o texto
        // pedido, entradas = só as tags (busca, tags proibidas, avisos).
        var termos = pedido.Entradas.Select(t => (t ?? "").Trim()).ToList();
        var entradas = termos.Select(TagDoTermo).ToList();
        var tau = pedido.TauMinutos;
        var sentido = string.IsNullOrWhiteSpace(pedido.SentidoDescontinuidade)
            ? null
            : pedido.SentidoDescontinuidade.Trim().ToLowerInvariant();
        var multiplicadorDescontinuidade = pedido.MultiplicadorDescontinuidade;
        var condicao = (pedido.Condicao ?? [])
            .Select(c => new CondicaoEstado((c?.Tag ?? "").Trim(), c?.Valor ?? double.NaN))
            .ToList();
        var inicio = PerfilTagService.NormalizarParaHorarioLocal(pedido.Inicio.Value);
        var fim = PerfilTagService.NormalizarParaHorarioLocal(pedido.Fim.Value);
        var agoraLocal = PerfilTagService.NormalizarParaHorarioLocal(agora ?? DateTime.Now);
        var limites = _opcoes.LimitesDoCliente(clienteId);
        var padroes = _chaves.RelacaoTags;

        var resultado = new SimulacaoRelacaoResultado
        {
            Mensagem = "Prévia: nada foi gravado.",
            ClienteId = clienteId,
            RelacaoId = pedido.RelacaoId,
            Nome = pedido.Nome.Trim(),
            TagPrevista = prevista,
            Inicio = inicio,
            Fim = fim
        };

        // 1. Bloqueios antes de qualquer busca no Bridge (todos de uma vez).
        resultado.Bloqueios.AddRange(BloqueiosDoPeriodo(inicio, fim, agoraLocal, limites.DuracaoMaximaDias));
        resultado.Bloqueios.AddRange(BloqueiosDasTags(clienteId, prevista, termos, condicao, limites));
        if (resultado.Bloqueios.Count == 0)
        {
            var provisoria = new TagRelacaoIa
            {
                ClienteId = clienteId,
                TagName = prevista,
                Nome = resultado.Nome,
                Entradas = string.Join(";", termos.Select(t => t + "=1")),
                CondicaoEstado = condicao.Count == 0
                    ? null
                    : string.Join(";", condicao.Select(c => c.Tag + "=" + c.Valor.ToString("R", CultureInfo.InvariantCulture))),
                Intercepto = 0,
                Sigma1Minuto = 1,
                ToleranciaDesvio = 1,
                Multiplicador = limites.Multiplicador,
                JanelaMinutos = padroes.JanelaMinutosPadrao,
                PersistenciaMinutos = padroes.PersistenciaMinutosPadrao,
                // T46.4: τ, sentido e multiplicador validados pela regra da linha (T46.1).
                TauMinutos = tau,
                SentidoDescontinuidade = sentido,
                MultiplicadorDescontinuidade = multiplicadorDescontinuidade
            };
            foreach (var erro in RegrasTagValidacao.Validar(provisoria))
                resultado.Bloqueios.Add(Novo(BloqueioCadastroInvalido, erro, null, null));
        }

        var atual = BloqueiosDoCadastro(resultado, clienteId, prevista, pedido.RelacaoId);
        if (resultado.Bloqueios.Count > 0)
            return resultado;

        // Sem bloqueio, o texto "termo=1;..." é válido: tags e expoentes na ordem pedida.
        var termosLidos = EntradasRelacaoMapa.Parse(string.Join(";", termos.Select(t => t + "=1"))).Entradas;
        var tagsEntrada = entradas.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // 2. Busca: prevista, entradas e tags da condição, cada tag uma vez.
        var tagsDaRelacao = new[] { prevista }
            .Concat(tagsEntrada)
            .Concat(condicao.Select(c => c.Tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var series = new Dictionary<string, IReadOnlyList<PontoSeriePerfil>>(StringComparer.OrdinalIgnoreCase);
        if (!BuscarSeries(clienteId, tagsDaRelacao, inicio, fim, series, out var falhaBridge))
        {
            resultado.Bloqueios.Add(falhaBridge!.Value.Bloqueio);
            resultado.DetalheBridge = falhaBridge.Value.Detalhe;
            return resultado;
        }

        // 3. Calibração.
        var calibracao = CalibracaoRelacaoTags.Calibrar(
            new CalibracaoRelacaoEntrada(
                prevista,
                termosLidos.Select(t => t.Tag).ToList(),
                condicao,
                series,
                inicio,
                fim,
                padroes.JanelaMinutosPadrao,
                limites.Multiplicador,
                padroes.ToleranciaCondicao,
                limites.MinutosMinimos)
            {
                Expoentes = termosLidos.Select(t => t.Expoente).ToList(),
                TauMinutos = tau,
                SentidoDescontinuidade = sentido,
                MultiplicadorDescontinuidade = multiplicadorDescontinuidade ?? padroes.MultiplicadorDescontinuidadePadrao
            });

        var bloqueioCalibracao = BloqueioDaCalibracao(calibracao, condicao.Count > 0, padroes.JanelaMinutosPadrao, limites);
        if (bloqueioCalibracao is not null)
        {
            resultado.Bloqueios.Add(bloqueioCalibracao);
            return resultado;
        }

        var coeficientes = termosLidos
            .Select((t, i) => new CoeficienteRelacao(t.Tag, calibracao.Coeficientes[i], t.Expoente == 1 ? null : t.Expoente))
            .ToArray();
        var candidato = new CandidatoRelacao
        {
            TagPrevista = prevista,
            Nome = resultado.Nome,
            Intercepto = calibracao.Intercepto,
            Coeficientes = Array.AsReadOnly(coeficientes),
            Entradas = CandidatoRelacao.FormatarEntradas(coeficientes),
            CondicaoEstado = condicao.Count == 0
                ? null
                : CondicaoEstadoMapa.Parse(string.Join(";", condicao.Select(c =>
                    c.Tag + "=" + c.Valor.ToString("R", CultureInfo.InvariantCulture)))).Formatar(),
            Sigma1Minuto = calibracao.Sigma1Minuto,
            SigmaJanela = calibracao.SigmaJanela,
            ToleranciaDesvio = calibracao.ToleranciaDesvio,
            Multiplicador = limites.Multiplicador,
            JanelaMinutos = padroes.JanelaMinutosPadrao,
            PersistenciaMinutos = padroes.PersistenciaMinutosPadrao,
            R2 = calibracao.R2,
            Pontos = calibracao.Pontos,
            JanelasAvaliaveis = calibracao.JanelasAvaliaveis,
            PeriodoInicio = inicio,
            PeriodoFim = fim,
            TauMinutos = tau,
            SentidoDescontinuidade = sentido,
            MultiplicadorDescontinuidade = multiplicadorDescontinuidade,
            LimiteDescontinuidade = calibracao.LimiteDescontinuidade
        };

        // Defesa: o candidato tem de ser uma linha válida (o que a 45.4 grava).
        var errosCandidato = RegrasTagValidacao.Validar(candidato.ParaLinha(clienteId));
        if (errosCandidato.Count > 0)
        {
            foreach (var erro in errosCandidato)
                resultado.Bloqueios.Add(Novo(BloqueioCadastroInvalido, "Candidato inválido: " + erro, null, null));
            return resultado;
        }

        resultado.Candidato = candidato;
        resultado.Atual = atual;
        resultado.MinutosPeriodo = calibracao.MinutosPeriodo;
        resultado.Aplicabilidade = calibracao.Aplicabilidade;
        resultado.FolgaPeriodo = calibracao.Folga;
        resultado.Serie = calibracao.Serie;
        resultado.Descontinuidades = calibracao.Descontinuidades;

        // 4. Estados observados, avisos e informações (só leitura).
        PreencherAvisos(resultado, calibracao, clienteId, prevista, tagsEntrada, condicao, series, inicio, fim, limites);

        // 5. Guarda o candidato para aplicar (45.4).
        resultado.CarimboAtual = CalcularCarimbo(atual);
        var guardada = _simulacoes.Registrar(
            clienteId,
            pedido.RelacaoId,
            resultado.CarimboAtual,
            candidato,
            agoraLocal,
            TimeSpan.FromMinutes(_opcoes.SimulacaoValidadeMinutos));
        resultado.SimulacaoId = guardada.Id.ToString();
        resultado.ValidaAte = guardada.ValidaAte;
        return resultado;
    }

    // ------------------------------------------------------------------
    // Estados observados
    // ------------------------------------------------------------------

    public EstadosObservadosResultado ConsultarEstados(
        string clienteId,
        IReadOnlyList<string> tags,
        DateTime inicio,
        DateTime fim,
        DateTime? agora = null)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            throw new ArgumentException("O clienteId é obrigatório.", nameof(clienteId));
        ArgumentNullException.ThrowIfNull(tags);

        inicio = PerfilTagService.NormalizarParaHorarioLocal(inicio);
        fim = PerfilTagService.NormalizarParaHorarioLocal(fim);
        var agoraLocal = PerfilTagService.NormalizarParaHorarioLocal(agora ?? DateTime.Now);
        var limites = _opcoes.LimitesDoCliente(clienteId);
        var lista = tags
            .Select(t => (t ?? "").Trim())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var resultado = new EstadosObservadosResultado
        {
            ClienteId = clienteId,
            Tags = lista,
            Inicio = inicio,
            Fim = fim
        };

        resultado.Bloqueios.AddRange(BloqueiosDoPeriodo(inicio, fim, agoraLocal, limites.DuracaoMaximaDias));
        if (lista.Count == 0)
            resultado.Bloqueios.Add(Novo(BloqueioSemTags, "Informe ao menos uma tag de estado.", null, null));

        // 45.4: cada tag é uma busca no Bridge; limite por pedido.
        var maximo = limites.MaximoTagsEstados();
        if (lista.Count > maximo)
        {
            resultado.Bloqueios.Add(Novo(
                BloqueioTagsDemais,
                $"O pedido tem {lista.Count} tags; o máximo é {maximo}.",
                lista.Count,
                maximo));
        }

        foreach (var tag in lista.Where(t => _chaves.TagProibida(clienteId, t)))
        {
            resultado.Bloqueios.Add(Novo(
                BloqueioTagProibida,
                $"A tag {tag} está na lista de tags proibidas do cliente.",
                null,
                null));
        }

        if (resultado.Bloqueios.Count > 0)
            return resultado;

        var series = new Dictionary<string, IReadOnlyList<PontoSeriePerfil>>(StringComparer.OrdinalIgnoreCase);
        if (!BuscarSeries(clienteId, lista, inicio, fim, series, out var falha))
        {
            resultado.Bloqueios.Add(falha!.Value.Bloqueio);
            resultado.DetalheBridge = falha.Value.Detalhe;
            return resultado;
        }

        var estados = CalibracaoRelacaoTags.EstadosObservados(series, lista, inicio, fim);
        resultado.MinutosPeriodo = estados.MinutosPeriodo;
        resultado.MinutosSemLeitura = estados.MinutosSemLeitura;
        var rotulos = RotulosPorTag(clienteId, lista);
        resultado.Combinacoes = estados.Combinacoes
            .Select(c => new EstadoObservadoRotulado
            {
                Valores = c.Valores.Select(v => new ValorEstadoRotulado
                {
                    Tag = v.Tag,
                    Valor = v.Valor,
                    Rotulo = rotulos.TryGetValue(v.Tag, out var r) ? r.Mapa.Encontrar(v.Valor, r.Tolerancia)?.Rotulo : null
                }).ToList(),
                Minutos = c.Minutos,
                Percentual = c.Percentual
            })
            .ToList();
        return resultado;
    }

    /// <summary>
    /// T45.5: rótulos cadastrados (<c>RotulosEstados</c>) das
    /// <paramref name="tags"/>, com a tolerância da linha. Comparação sem
    /// caixa e sem espaços nas pontas; com mais de uma linha para a tag, vale
    /// a ativa (como em <see cref="ListarTagsEstado"/>). Linha sem rótulos ou
    /// com texto inválido no banco fica de fora (rótulo nulo). Só lê o banco.
    /// </summary>
    private Dictionary<string, (EstadosAnomalosMapa Mapa, double Tolerancia)> RotulosPorTag(
        string clienteId,
        IReadOnlyCollection<string> tags)
    {
        var resultado = new Dictionary<string, (EstadosAnomalosMapa, double)>(StringComparer.OrdinalIgnoreCase);
        var pedidas = new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase);
        var linhas = _context.TagsEstadosEquipamentoIa
            .AsNoTracking()
            .Where(e => e.ClienteId == clienteId && e.RotulosEstados != null)
            .Select(e => new { e.TagName, e.Ativo, e.RotulosEstados, e.ToleranciaEstado })
            .ToList()
            .Where(e => pedidas.Contains((e.TagName ?? "").Trim()))
            .OrderByDescending(e => e.Ativo)
            .ThenBy(e => e.TagName, StringComparer.Ordinal);
        foreach (var e in linhas)
        {
            var tag = e.TagName.Trim();
            var mapa = MapaRotulos(e.RotulosEstados);
            if (mapa is not null && double.IsFinite(e.ToleranciaEstado) && e.ToleranciaEstado >= 0)
                resultado.TryAdd(tag, (mapa, e.ToleranciaEstado));
        }

        return resultado;
    }

    /// <summary>T45.5: o texto de <c>RotulosEstados</c> lido; nulo se vazio ou inválido.</summary>
    private static EstadosAnomalosMapa? MapaRotulos(string? texto) =>
        !string.IsNullOrWhiteSpace(texto) && EstadosAnomalosMapa.TryParse(texto, out var mapa, out _)
            ? mapa
            : null;

    // ------------------------------------------------------------------
    // Tags de estado cadastradas (T45.4b)
    // ------------------------------------------------------------------

    /// <summary>
    /// Tags de estado que já existem no cadastro do cliente: as de
    /// <c>TagsEstadosEquipamentoIa</c> (ativas ou não, com o equipamento) e as
    /// tags de estado dos regimes operacionais (componente 1 e 2..N). Só lê o
    /// banco; o Bridge não é chamado. Tags proibidas do cliente ficam de fora
    /// (a prévia as bloquearia). Grafia de <c>TagsEstadosEquipamentoIa</c>
    /// quando a tag está nas duas origens; comparação sem caixa; ordem ordinal.
    /// </summary>
    public TagsEstadoResultado ListarTagsEstado(string clienteId)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            throw new ArgumentException("O clienteId é obrigatório.", nameof(clienteId));

        var porTag = new Dictionary<string, TagEstadoCadastrada>(StringComparer.OrdinalIgnoreCase);
        TagEstadoCadastrada Item(string tag)
        {
            if (!porTag.TryGetValue(tag, out var item))
                porTag[tag] = item = new TagEstadoCadastrada { Tag = tag };
            return item;
        }

        var estados = _context.TagsEstadosEquipamentoIa
            .AsNoTracking()
            .Where(e => e.ClienteId == clienteId)
            .Select(e => new
            {
                e.TagName,
                e.Ativo,
                e.EquipamentoIaId,
                Equipamento = e.EquipamentoIa == null ? null : e.EquipamentoIa.Nome,
                e.RotulosEstados
            })
            .ToList();
        foreach (var e in estados.OrderBy(e => e.TagName, StringComparer.Ordinal))
        {
            var tag = (e.TagName ?? "").Trim();
            if (tag.Length == 0)
                continue;

            var item = Item(tag);
            // Uma linha por cliente + tag; se houver mais, vale a ativa.
            if (item.EstadoEquipamento && item.EstadoEquipamentoAtivo == true && !e.Ativo)
                continue;

            item.EstadoEquipamento = true;
            item.EstadoEquipamentoAtivo = e.Ativo;
            item.EquipamentoIaId = e.EquipamentoIaId;
            item.Equipamento = e.Equipamento;
            item.RotulosEstados = MapaRotulos(e.RotulosEstados)?.Estados
                .Select(r => new RotuloEstado { Valor = r.Valor, Rotulo = r.Rotulo })
                .ToList();
        }

        var regimes = _context.TagsRegimesOperacionaisIa
            .AsNoTracking()
            .Where(r => r.ClienteId == clienteId)
            .Select(r => new { r.Id, r.TagName, r.TagRegime })
            .ToList();
        var ids = regimes.Select(r => r.Id).ToList();
        var componentes = _context.TagsRegimesComponentesIa
            .AsNoTracking()
            .Where(c => ids.Contains(c.ConfiguracaoId))
            .Select(c => new { c.ConfiguracaoId, c.TagRegime })
            .ToList();
        var analisadaPorId = regimes.ToDictionary(r => r.Id, r => (r.TagName ?? "").Trim());
        var usos = regimes
            .Select(r => (Estado: r.TagRegime, Analisada: analisadaPorId[r.Id]))
            .Concat(componentes.Select(c => (Estado: c.TagRegime, Analisada: analisadaPorId[c.ConfiguracaoId])));
        foreach (var (estado, analisada) in usos)
        {
            var tag = (estado ?? "").Trim();
            if (tag.Length == 0)
                continue;

            var item = Item(tag);
            item.Regime = true;
            if (analisada.Length > 0 && !item.TagsDosRegimes.Contains(analisada, StringComparer.OrdinalIgnoreCase))
                item.TagsDosRegimes.Add(analisada);
        }

        foreach (var item in porTag.Values)
            item.TagsDosRegimes.Sort(StringComparer.Ordinal);

        return new TagsEstadoResultado
        {
            ClienteId = clienteId,
            Tags = porTag.Values
                .Where(t => !_chaves.TagProibida(clienteId, t.Tag))
                .OrderBy(t => t.Tag, StringComparer.Ordinal)
                .ToList()
        };
    }

    // ------------------------------------------------------------------
    // Bloqueios
    // ------------------------------------------------------------------

    /// <summary>Os bloqueios de período do D2a (mesmas mensagens).</summary>
    private static IEnumerable<AvisoTreinoPerfil> BloqueiosDoPeriodo(
        DateTime inicio,
        DateTime fim,
        DateTime agora,
        int duracaoMaximaDias)
    {
        if (fim <= inicio)
        {
            yield return Novo(BloqueioPeriodoInvertido, "O fim do período deve ser maior que o início.", null, null);
            yield break;
        }

        if (fim > agora)
        {
            yield return Novo(BloqueioPeriodoNoFuturo, "O fim do período não pode estar no futuro.", null, null);
            yield break;
        }

        if (fim - inicio > TimeSpan.FromDays(duracaoMaximaDias))
        {
            yield return Novo(
                BloqueioPeriodoLongo,
                $"O período não pode passar de {duracaoMaximaDias} dias.",
                (fim - inicio).TotalDays,
                duracaoMaximaDias);
        }
    }

    private IEnumerable<AvisoTreinoPerfil> BloqueiosDasTags(
        string clienteId,
        string prevista,
        IReadOnlyList<string> termos,
        IReadOnlyList<CondicaoEstado> condicao,
        RelacaoTagsCalibracaoLimites limites)
    {
        var comparador = StringComparer.OrdinalIgnoreCase;
        // T46.4: sem "^", termo = tag (mensagens e contas como antes). A mesma
        // tag com expoentes diferentes não é repetição (decisão (a) da 46).
        var entradas = termos.Select(TagDoTermo).ToList();

        if (entradas.Contains(prevista, comparador))
        {
            yield return Novo(
                BloqueioPrevistaNasEntradas,
                $"A tag prevista {prevista} não pode ser uma das entradas.",
                null,
                null);
        }

        if (termos.Count > limites.EntradasMaximas)
        {
            yield return Novo(
                BloqueioEntradasDemais,
                $"A relação tem {termos.Count} entradas; o máximo é {limites.EntradasMaximas}.",
                termos.Count,
                limites.EntradasMaximas);
        }

        foreach (var termo in termos.GroupBy(ChaveDoTermo, comparador).Where(g => g.Count() > 1).Select(g => g.First()))
            yield return Novo(BloqueioTagRepetida, $"A tag {termo} aparece mais de uma vez nas entradas.", null, null);

        var tagsCondicao = condicao.Select(c => c.Tag).ToList();
        foreach (var tag in tagsCondicao.GroupBy(t => t, comparador).Where(g => g.Count() > 1).Select(g => g.Key))
            yield return Novo(BloqueioTagRepetida, $"A tag {tag} aparece mais de uma vez na condição.", null, null);

        if (tagsCondicao.Contains(prevista, comparador))
        {
            yield return Novo(
                BloqueioTagRepetida,
                $"A tag prevista {prevista} não pode fazer parte da condição.",
                null,
                null);
        }

        foreach (var tag in tagsCondicao.Where(t => entradas.Contains(t, comparador)).Distinct(comparador))
        {
            yield return Novo(
                BloqueioTagRepetida,
                $"A tag {tag} está na condição e nas entradas (na condição ela é constante).",
                null,
                null);
        }

        foreach (var c in condicao.Where(c => !double.IsFinite(c.Valor)))
            yield return Novo(BloqueioCadastroInvalido, $"Valor da condição de {c.Tag} inválido.", null, null);

        var todas = new[] { prevista }.Concat(entradas).Concat(tagsCondicao).Distinct(comparador);
        foreach (var tag in todas.Where(t => _chaves.TagProibida(clienteId, t)))
        {
            yield return Novo(
                BloqueioTagProibida,
                $"A tag {tag} está na lista de tags proibidas do cliente.",
                null,
                null);
        }
    }

    /// <summary>
    /// Relação de origem (com <paramref name="relacaoId"/>) e nome repetido.
    /// Só lê o banco. Sem a migration T45, lança (500) com o log da migration.
    /// </summary>
    private TagRelacaoIa? BloqueiosDoCadastro(
        SimulacaoRelacaoResultado resultado,
        string clienteId,
        string prevista,
        int? relacaoId)
    {
        try
        {
            TagRelacaoIa? atual = null;
            if (relacaoId is { } id)
            {
                atual = _context.TagsRelacoesIa
                    .AsNoTracking()
                    .FirstOrDefault(r => r.Id == id && r.ClienteId == clienteId);
                if (atual is null)
                {
                    resultado.Bloqueios.Add(Novo(
                        BloqueioRelacaoInexistente,
                        $"Relação {id} não encontrada para o cliente {clienteId}.",
                        null,
                        null));
                    return null;
                }

                if (!string.Equals(atual.TagName, prevista, StringComparison.OrdinalIgnoreCase))
                {
                    resultado.Bloqueios.Add(Novo(
                        BloqueioRelacaoDeOutraTag,
                        $"A relação {id} é da tag {atual.TagName}, não de {prevista}.",
                        null,
                        null));
                    return null;
                }
            }

            var nomes = _context.TagsRelacoesIa
                .AsNoTracking()
                .Where(r => r.ClienteId == clienteId && r.TagName == prevista && (relacaoId == null || r.Id != relacaoId))
                .Select(r => r.Nome)
                .ToList();
            if (nomes.Any(n => string.Equals(n?.Trim(), resultado.Nome, StringComparison.OrdinalIgnoreCase)))
            {
                resultado.Bloqueios.Add(Novo(
                    BloqueioNomeRepetido,
                    $"Já existe uma relação \"{resultado.Nome}\" na tag {prevista}. " +
                    "Use outro nome ou recalibre a existente (relacaoId).",
                    null,
                    null));
            }

            return atual;
        }
        catch (Exception ex) when (TabelaAusente(ex))
        {
            _logger.LogError(
                ex,
                "A migration {Migration} não foi aplicada neste banco: a tabela TagsRelacoesIa não existe. " +
                "A prévia da relação do cliente {ClienteId} falhou e nada foi alterado.",
                MigrationRelacao,
                clienteId);
            throw new InvalidOperationException(
                $"A migration {MigrationRelacao} não foi aplicada neste banco: a tabela TagsRelacoesIa não existe. " +
                "Nada foi alterado.",
                ex);
        }
    }

    /// <summary>T46.4: a tag de um termo <c>tag</c> ou <c>tag^p</c> (sem espaços nas pontas).</summary>
    private static string TagDoTermo(string termo)
    {
        var circunflexo = termo.IndexOf('^');
        return circunflexo < 0 ? termo : termo[..circunflexo].Trim();
    }

    /// <summary>T46.4: tag + expoente (expoente 1 = sem "^"), para achar entradas repetidas.</summary>
    private static string ChaveDoTermo(string termo)
    {
        var circunflexo = termo.IndexOf('^');
        if (circunflexo < 0)
            return termo;
        var texto = termo[(circunflexo + 1)..].Trim();
        var expoente = double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
        return expoente == 1
            ? TagDoTermo(termo)
            : TagDoTermo(termo) + "^" + (double.IsNaN(expoente) ? texto : expoente.ToString("R", CultureInfo.InvariantCulture));
    }

    private static AvisoTreinoPerfil? BloqueioDaCalibracao(
        CalibracaoRelacaoResultado calibracao,
        bool comCondicao,
        int janela,
        RelacaoTagsCalibracaoLimites limites) =>
        calibracao.Falha switch
        {
            FalhaCalibracaoRelacao.Nenhuma => null,
            FalhaCalibracaoRelacao.MinutosInsuficientes => Novo(
                BloqueioMinutosInsuficientes,
                $"O período tem {calibracao.Pontos} minutos com todas as tags" +
                (comCondicao ? " e na condição" : "") +
                $"; o mínimo é {limites.MinutosMinimos}.",
                calibracao.Pontos,
                limites.MinutosMinimos),
            FalhaCalibracaoRelacao.EntradasRedundantes => Novo(
                BloqueioEntradasRedundantes,
                "As entradas são redundantes no período (uma é constante ou é combinação das outras): " +
                "retire uma entrada ou escolha outro período.",
                null,
                null),
            FalhaCalibracaoRelacao.SemJanelaAvaliavel => Novo(
                BloqueioSemJanelaAvaliavel,
                $"Nenhuma janela de {janela} min seguidos com todas as tags" +
                (comCondicao ? " e na condição" : "") +
                ": a tolerância não pode ser calculada.",
                0,
                null),
            _ => Novo(
                BloqueioVariacaoNula,
                "O desvio da relação não varia no período (σ = 0): a tolerância não pode ser calculada.",
                null,
                null)
        };

    // ------------------------------------------------------------------
    // Avisos e informações
    // ------------------------------------------------------------------

    private void PreencherAvisos(
        SimulacaoRelacaoResultado resultado,
        CalibracaoRelacaoResultado calibracao,
        string clienteId,
        string prevista,
        IReadOnlyList<string> entradas,
        IReadOnlyList<CondicaoEstado> condicao,
        Dictionary<string, IReadOnlyList<PontoSeriePerfil>> series,
        DateTime inicio,
        DateTime fim,
        RelacaoTagsCalibracaoLimites limites)
    {
        var avisos = resultado.Avisos;
        var informacoes = resultado.Informacoes;

        if (calibracao.R2 is not { } r2Calculado || r2Calculado < limites.R2Minimo)
        {
            avisos.Add(NovoAviso(
                AvisoR2Baixo,
                calibracao.R2 is not { } r2
                    ? "R² indefinido: a tag prevista não varia no período."
                    : $"R² de {F(r2, "0.000")}, abaixo de {L(limites.R2Minimo)}: as entradas explicam pouco da tag prevista.",
                calibracao.R2,
                limites.R2Minimo));
        }

        if (calibracao.Aplicabilidade < limites.AplicabilidadeMinimaPercentual)
        {
            avisos.Add(NovoAviso(
                AvisoPoucoAplicavel,
                $"Só {F(calibracao.Aplicabilidade)} % dos minutos do período têm janela avaliável " +
                $"(avisa abaixo de {L(limites.AplicabilidadeMinimaPercentual)} %): a condição troca muito " +
                "ou faltam leituras, e a relação vai ficar pouco tempo em uso.",
                calibracao.Aplicabilidade,
                limites.AplicabilidadeMinimaPercentual));
        }

        if (calibracao.Folga > limites.FolgaMaxima)
        {
            avisos.Add(NovoAviso(
                AvisoFolgaBaixa,
                $"No próprio período, o maior desvio chegou a {F(calibracao.Folga, "0.00")} da tolerância " +
                $"(avisa acima de {L(limites.FolgaMaxima)}): pouca folga, risco de alarme em operação normal.",
                calibracao.Folga,
                limites.FolgaMaxima));
        }

        // Buraco em qualquer tag da relação; valor congelado só na prevista e
        // nas entradas (na condição, o estado constante é o esperado).
        var medidas = new[] { prevista }.Concat(entradas);
        var todas = medidas.Concat(condicao.Select(c => c.Tag)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var tag in todas)
        {
            var tempo = AvisosTreinoPerfil.MedirTempo(series[tag].ToList(), inicio, fim);
            var buracoGrande = tempo.MaiorBuracoMinutos >= limites.BuracoMaximoMinutos;
            if (buracoGrande || tempo.CoberturaPercentual < limites.CoberturaMinimaPercentual)
            {
                avisos.Add(NovoAviso(
                    AvisoBuraco,
                    $"{tag}: maior trecho sem leitura de {tempo.MaiorBuracoMinutos} min; " +
                    $"{F(tempo.CoberturaPercentual)} % dos minutos com leitura (avisa com trecho de " +
                    $"{limites.BuracoMaximoMinutos} min ou mais, ou menos de {L(limites.CoberturaMinimaPercentual)} % de cobertura).",
                    buracoGrande ? tempo.MaiorBuracoMinutos : tempo.CoberturaPercentual,
                    buracoGrande ? limites.BuracoMaximoMinutos : limites.CoberturaMinimaPercentual,
                    tag));
            }

            if (medidas.Contains(tag, StringComparer.OrdinalIgnoreCase) &&
                tempo.MaiorCongeladoNaoNuloMinutos >= limites.ValorCongeladoMinutos)
            {
                avisos.Add(NovoAviso(
                    AvisoValorCongelado,
                    $"{tag}: valor constante não nulo por {tempo.MaiorCongeladoNaoNuloMinutos} min seguidos " +
                    $"(avisa a partir de {limites.ValorCongeladoMinutos} min): pode ser sensor congelado no período.",
                    tempo.MaiorCongeladoNaoNuloMinutos,
                    limites.ValorCongeladoMinutos,
                    tag));
            }
        }

        var tagsMedidas = medidas.ToList();
        var anomalias = _context.AnomaliasDetectadas
            .AsNoTracking()
            .Where(a => a.ClienteId == clienteId && tagsMedidas.Contains(a.TagName) && a.EhAnomalia &&
                        a.DataDeteccao >= inicio && a.DataDeteccao < fim)
            .GroupBy(a => a.TagName)
            .Select(g => new { Tag = g.Key, Quantidade = g.Count() })
            .ToList();
        var totalAnomalias = anomalias.Sum(a => a.Quantidade);
        if (totalAnomalias >= limites.AnomaliasNoPeriodoMinimo)
        {
            avisos.Add(NovoAviso(
                AvisoAnomaliasNoPeriodo,
                $"{totalAnomalias} anomalia(s) registrada(s) no período na prevista ou nas entradas (" +
                string.Join(", ", anomalias.OrderBy(a => a.Tag, StringComparer.Ordinal).Select(a => $"{a.Tag}: {a.Quantidade}")) +
                "). O período pode conter falha; confira antes de aplicar.",
                totalAnomalias,
                limites.AnomaliasNoPeriodoMinimo));
        }

        // Estados: os da condição; sem condição, as tags de estado do
        // equipamento cadastradas (T43) para o cliente.
        if (condicao.Count > 0)
        {
            var tagsCondicao = condicao.Select(c => c.Tag).ToList();
            resultado.EstadosObservados = CalibracaoRelacaoTags
                .EstadosObservados(series, tagsCondicao, inicio, fim).Combinacoes.ToList();

            var minutosNaCondicao = calibracao.Serie.Count(p => p.NaCondicao);
            var percentual = calibracao.MinutosPeriodo == 0 ? 0 : minutosNaCondicao * 100.0 / calibracao.MinutosPeriodo;
            informacoes.Add(Novo(
                InformacaoMinutosNaCondicao,
                $"A condição vale em {minutosNaCondicao} de {calibracao.MinutosPeriodo} min do período " +
                $"({F(percentual)} %); {calibracao.Pontos} desses minutos têm todas as tags.",
                percentual,
                null));
            return;
        }

        var tagsEstado = _context.TagsEstadosEquipamentoIa
            .AsNoTracking()
            .Where(e => e.ClienteId == clienteId && e.Ativo)
            .Select(e => e.TagName)
            .ToList()
            .Select(t => t.Trim())
            .Where(t => t.Length > 0 && !_chaves.TagProibida(clienteId, t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();
        if (tagsEstado.Count == 0)
            return;

        var faltando = tagsEstado.Where(t => !series.ContainsKey(t)).ToList();
        if (!BuscarSeries(clienteId, faltando, inicio, fim, series, out var falha))
        {
            informacoes.Add(Novo(
                InformacaoEstadosNaoConferidos,
                "Não foi possível ler as tags de estado do cliente no período; a mistura de estados não foi conferida. " +
                falha!.Value.Bloqueio.Mensagem,
                null,
                null));
            return;
        }

        var estados = CalibracaoRelacaoTags.EstadosObservados(series, tagsEstado, inicio, fim).Combinacoes.ToList();
        resultado.EstadosObservados = estados;
        if (estados.Count > 1)
        {
            avisos.Add(NovoAviso(
                AvisoEstadosMisturados,
                $"Sem condição de estado, e as tags de estado do cliente ({string.Join(", ", tagsEstado)}) " +
                $"tiveram {estados.Count} combinações no período: a relação mistura estados. " +
                "Considere uma relação por estado (condição).",
                estados.Count,
                1));
        }
    }

    // ------------------------------------------------------------------
    // Busca
    // ------------------------------------------------------------------

    /// <summary>
    /// Uma busca por tag pelo caminho normal de histórico, recortada em
    /// <c>[inicio, fim)</c> e reduzida a 1 ponto por minuto. O Bridge lança
    /// <see cref="InvalidOperationException"/> sem pontos, com status de erro
    /// ou resposta vazia: vira o bloqueio do D2b-1 e a busca para. Timeout e
    /// falha de conexão chegam como outra exceção e saem como 500.
    /// </summary>
    private bool BuscarSeries(
        string clienteId,
        IReadOnlyList<string> tags,
        DateTime inicio,
        DateTime fim,
        Dictionary<string, IReadOnlyList<PontoSeriePerfil>> series,
        out (AvisoTreinoPerfil Bloqueio, string Detalhe)? falha)
    {
        falha = null;
        foreach (var tag in tags)
        {
            if (series.ContainsKey(tag))
                continue;

            List<LeituraBruta> leituras;
            try
            {
                leituras = (_historico.BuscarHistoricoPorPeriodo(clienteId, tag, inicio, fim) ?? [])
                    .Where(l => l is not null && l.DataHora >= inicio && l.DataHora < fim)
                    .ToList();
            }
            catch (InvalidOperationException ex)
            {
                falha = (
                    Novo(
                        BloqueioBridgeSemPontos,
                        $"O Bridge não devolveu leituras válidas da tag {tag} no período.",
                        null,
                        null),
                    ex.Message);
                return false;
            }

            series[tag] = AvisosTreinoPerfil.MontarSeriePorMinuto(leituras);
        }

        return true;
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static bool TabelaAusente(Exception ex)
    {
        for (var atual = ex; atual is not null; atual = atual.InnerException)
        {
            if (atual is SqliteException sqlite &&
                sqlite.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase) &&
                sqlite.Message.Contains("TagsRelacoesIa", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Aviso da prévia (T45.4b): mesmo código, mensagem, valor e limite de
    /// <see cref="Novo"/>, mais a tag a que o aviso se refere (nula nos
    /// avisos que não são de uma tag).
    /// </summary>
    private static AvisoRelacaoTags NovoAviso(
        string codigo,
        string mensagem,
        double? valor,
        double? limite,
        string? tag = null)
    {
        var aviso = Novo(codigo, mensagem, valor, limite);
        return new AvisoRelacaoTags
        {
            Codigo = aviso.Codigo,
            Mensagem = aviso.Mensagem,
            Valor = aviso.Valor,
            Limite = aviso.Limite,
            Tag = tag
        };
    }

    private static AvisoTreinoPerfil Novo(string codigo, string mensagem, double? valor, double? limite) =>
        new()
        {
            Codigo = codigo,
            Mensagem = mensagem,
            Valor = valor.HasValue && double.IsFinite(valor.Value) ? valor : null,
            Limite = limite.HasValue && double.IsFinite(limite.Value) ? limite : null
        };

    private static string F(double valor, string formato = "0.0") =>
        valor.ToString(formato, Numero);

    private static string L(double valor) =>
        valor.ToString("0.##", Numero);
}
