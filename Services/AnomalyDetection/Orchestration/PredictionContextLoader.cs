using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.EntityFrameworkCore;

namespace IAApi.Services.AnomalyDetection.Orchestration;

public sealed class PredictionContextLoader
{
    private readonly AppDbContext _context;
    private readonly ProcessoAnaliseService _processoAnaliseService;
    private readonly RegrasTagChaves _regras;

    /// <param name="regras">
    /// BACKLOG 43: chaves das regras por tag. Nulo = todas desligadas (nenhuma
    /// consulta às tabelas de regra), como antes.
    /// </param>
    public PredictionContextLoader(
        AppDbContext context,
        ProcessoAnaliseService processoAnaliseService,
        RegrasTagChaves? regras = null)
    {
        _context = context;
        _processoAnaliseService = processoAnaliseService;
        _regras = regras ?? RegrasTagChaves.Desligadas;
    }

    public TagIaConfig? BuscarConfiguracaoAtiva(
        string clienteId,
        string tagName)
    {
        return _context.TagsIaConfig
            .FirstOrDefault(x =>
                x.ClienteId == clienteId &&
                x.TagName == tagName &&
                x.IaAtiva);
    }

    public TagPerfilIa? BuscarPerfil(
        string clienteId,
        string tagName)
    {
        return _context.PerfisIa
            .FirstOrDefault(x =>
                x.ClienteId == clienteId &&
                x.TagName == tagName);
    }

    public PredictionOperationalContextLoadResult
        CarregarContextoOperacional(
            string clienteId,
            string tagName)
    {
        var contexto =
            _context.TagsContextoIa
                .FirstOrDefault(x =>
                    x.ClienteId == clienteId &&
                    x.TagName == tagName);

        var processo =
            _processoAnaliseService.BuscarProcessoDaTag(
                clienteId,
                tagName);

        return new PredictionOperationalContextLoadResult(
            contexto,
            processo);
    }

    /// <summary>
    /// BACKLOG 43 (G0 parte 2): regras cadastradas para a tag, só das chaves
    /// ligadas para o cliente e só as linhas ativas (o ajuste do valor
    /// congelado vem mesmo inativo, porque <c>Ativo = false</c> desliga o
    /// detector na tag). Nulo quando nenhuma chave está ligada para o cliente
    /// (sem nenhuma consulta), a tag é proibida no cliente ou não há regra.
    ///
    /// Falha ao ler ou linha inválida no banco ⇒ a regra não é aplicada
    /// (nunca derruba a avaliação nem inventa regra).
    /// </summary>
    public RegrasTagEntrada? CarregarRegras(
        string clienteId,
        string tagName)
    {
        if (!_regras.AlgumaPara(clienteId) ||
            _regras.TagProibida(clienteId, tagName))
        {
            return null;
        }

        try
        {
            var contador =
                _regras.ContadorVidaPara(clienteId)
                    ? _context.TagsContadoresVidaIa.AsNoTracking()
                        .Where(x => x.ClienteId == clienteId && x.TagName == tagName && x.Ativo)
                        .Select(x => new RegraContadorVida(
                            x.AvancoEsperadoPorMinuto, x.ValorMaximo, x.ToleranciaPercentual, x.JanelaMinutos))
                        .FirstOrDefault()
                    : null;

            RegraEstadoEquipamento? estado = null;
            if (_regras.EstadoEquipamentoPara(clienteId))
            {
                var linha = _context.TagsEstadosEquipamentoIa.AsNoTracking()
                    .Where(x => x.ClienteId == clienteId && x.TagName == tagName && x.Ativo)
                    .Select(x => new { x.EstadosAnomalos, x.ToleranciaEstado, Equipamento = x.EquipamentoIa!.Nome })
                    .FirstOrDefault();
                if (linha is not null &&
                    EstadosAnomalosMapa.TryParse(linha.EstadosAnomalos, out var mapa, out _))
                {
                    estado = new RegraEstadoEquipamento(linha.Equipamento, mapa!, linha.ToleranciaEstado);
                }
            }

            var faixa =
                _regras.FaixaValidaPara(clienteId)
                    ? _context.TagsFaixasValidasIa.AsNoTracking()
                        .Where(x => x.ClienteId == clienteId && x.TagName == tagName && x.Ativo)
                        .Select(x => new RegraFaixaValida(
                            x.Minimo, x.Maximo, x.MinimoIndicaFalha, x.MaximoIndicaFalha, x.Tolerancia, x.RetencaoMinutos))
                        .FirstOrDefault()
                    : null;

            var congelado =
                _regras.ValorCongeladoPara(clienteId)
                    ? _context.TagsValoresCongeladosIa.AsNoTracking()
                        .Where(x => x.ClienteId == clienteId && x.TagName == tagName)
                        .Select(x => new AjusteValorCongelado(
                            x.Ativo, x.MinimoPontos, x.MinimoMinutos, x.ToleranciaIgualdade, x.MinutosRepouso,
                            x.JanelaAnteriorPontos, x.TaxaMaximaPassosIguaisAntes))
                        .FirstOrDefault()
                    : null;

            // BACKLOG 43 (A5): "só evidência independente" fica no TagIaConfig
            // da tag; só é lida aqui, com alguma chave de regra ligada.
            var somenteEvidencia =
                _context.TagsIaConfig.AsNoTracking()
                    .Where(x => x.ClienteId == clienteId && x.TagName == tagName)
                    .Select(x => x.SomenteEvidenciaIndependente)
                    .FirstOrDefault();

            // BACKLOG 44: balanço de massa (a tag é o nível). Sem as séries das
            // vazões: o PredictionService as busca depois. Vazão na lista de
            // tags proibidas do cliente ⇒ a regra não é aplicada.
            RegraBalancoMassa? balanco = null;
            if (_regras.BalancoMassaPara(clienteId))
            {
                var linha = _context.TagsBalancosMassaIa.AsNoTracking()
                    .Where(x => x.ClienteId == clienteId && x.TagName == tagName && x.Ativo)
                    .Select(x => new
                    {
                        x.Fluxos, x.Coeficiente, x.Vies, x.ToleranciaDeficit, x.SaltoMaximoPorMinuto,
                        x.JanelaMinutos, x.PersistenciaMinutos, x.NivelMinimoAplicavel, x.NivelMaximoAplicavel,
                        Equipamento = x.EquipamentoIa != null ? x.EquipamentoIa.Nome : null
                    })
                    .FirstOrDefault();
                if (linha is not null &&
                    FluxosBalancoMapa.TryParse(linha.Fluxos, out var fluxos, out _))
                {
                    var proibida = fluxos!.Fluxos.FirstOrDefault(f => _regras.TagProibida(clienteId, f.Tag));
                    if (proibida is not null)
                    {
                        Console.WriteLine(
                            $"BALANCO DE MASSA NAO APLICADO (vazao proibida) Cliente={clienteId} Tag={tagName} Vazao={proibida.Tag}");
                    }
                    else
                    {
                        balanco = new RegraBalancoMassa(
                            fluxos, linha.Coeficiente, linha.Vies, linha.ToleranciaDeficit, linha.SaltoMaximoPorMinuto,
                            linha.JanelaMinutos, linha.PersistenciaMinutos, linha.NivelMinimoAplicavel,
                            linha.NivelMaximoAplicavel, linha.Equipamento);
                    }
                }
            }

            // BACKLOG 45: relações em que a tag é a prevista (linhas ativas, em
            // ordem de Id). Sem as séries das entradas e da condição: o
            // PredictionService as busca depois. Linha inválida no banco ou com
            // entrada ou tag da condição proibida no cliente ⇒ só ela não é aplicada.
            var relacoes = new List<RegraRelacaoTags>();
            if (_regras.RelacaoTagsPara(clienteId))
            {
                var linhas = LerRelacoes(clienteId, tagName);
                foreach (var linha in linhas)
                {
                    CondicaoEstadoMapa? condicao = null;
                    if (!EntradasRelacaoMapa.TryParse(linha.Entradas, out var entradas, out _) ||
                        (linha.CondicaoEstado is not null &&
                         !CondicaoEstadoMapa.TryParse(linha.CondicaoEstado, out condicao, out _)) ||
                        !(double.IsFinite(linha.ToleranciaDesvio) && linha.ToleranciaDesvio > 0) ||
                        !double.IsFinite(linha.Intercepto) ||
                        linha.JanelaMinutos is < 1 || linha.PersistenciaMinutos is < 1 ||
                        !DinamicaValida(linha))
                    {
                        Console.WriteLine(
                            $"RELACAO ENTRE TAGS NAO APLICADA (linha invalida) Cliente={clienteId} Tag={tagName} Relacao={linha.Nome}");
                        continue;
                    }

                    var regra = new RegraRelacaoTags(
                        linha.Nome, entradas!, linha.Intercepto, linha.ToleranciaDesvio, condicao,
                        linha.JanelaMinutos, linha.PersistenciaMinutos, linha.Equipamento)
                    {
                        // BACKLOG 46 (T46.2): nulos na relação estática (caminho da 45 sem mudança).
                        TauMinutos = linha.TauMinutos,
                        SentidoDescontinuidade = linha.SentidoDescontinuidade,
                        LimiteDescontinuidade = linha.SentidoDescontinuidade is null
                            ? null
                            : (linha.MultiplicadorDescontinuidade ?? _regras.RelacaoTags.MultiplicadorDescontinuidadePadrao) *
                              linha.Sigma1Minuto
                    };
                    var proibida = regra.TagsAuxiliares.FirstOrDefault(t => _regras.TagProibida(clienteId, t));
                    if (proibida is not null)
                    {
                        Console.WriteLine(
                            $"RELACAO ENTRE TAGS NAO APLICADA (tag proibida) Cliente={clienteId} Tag={tagName} Relacao={linha.Nome} TagProibida={proibida}");
                        continue;
                    }

                    relacoes.Add(regra);
                }
            }

            var regras = new RegrasTagEntrada(contador, estado, faixa, congelado)
            {
                SomenteEvidenciaIndependente = somenteEvidencia,
                BalancoMassa = balanco,
                // Sem relação: o vazio padrão (resultado igual ao de antes da BACKLOG 45).
                Relacoes = relacoes.Count == 0 ? Array.Empty<RegraRelacaoTags>() : relacoes
            };
            return regras.Vazia ? null : regras;
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"REGRAS DA TAG NAO LIDAS (regra nao aplicada) Cliente={clienteId} Tag={tagName} Erro={ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// BACKLOG 45/46: linhas ativas da relação da tag prevista, em ordem de Id.
    /// Lê as colunas da T46 (relação dinâmica); num banco com a T45 e sem a
    /// T46, a consulta falha no banco e cai na leitura da T45 (todas as
    /// relações estáticas, como antes), sem derrubar as outras regras da tag.
    /// </summary>
    private List<LinhaRelacaoLida> LerRelacoes(string clienteId, string tagName)
    {
        var consulta = _context.TagsRelacoesIa.AsNoTracking()
            .Where(x => x.ClienteId == clienteId && x.TagName == tagName && x.Ativo)
            .OrderBy(x => x.Id);
        try
        {
            return consulta
                .Select(x => new LinhaRelacaoLida(
                    x.Nome, x.Entradas, x.Intercepto, x.Sigma1Minuto, x.ToleranciaDesvio, x.CondicaoEstado,
                    x.JanelaMinutos, x.PersistenciaMinutos, x.EquipamentoIa != null ? x.EquipamentoIa.Nome : null,
                    x.TauMinutos, x.SentidoDescontinuidade, x.MultiplicadorDescontinuidade))
                .ToList();
        }
        catch (System.Data.Common.DbException ex)
        {
            Console.WriteLine(
                $"RELACAO ENTRE TAGS: COLUNAS DA T46 NAO LIDAS (relacoes lidas como estaticas) Cliente={clienteId} Tag={tagName} Erro={ex.Message}");
            return consulta
                .Select(x => new LinhaRelacaoLida(
                    x.Nome, x.Entradas, x.Intercepto, x.Sigma1Minuto, x.ToleranciaDesvio, x.CondicaoEstado,
                    x.JanelaMinutos, x.PersistenciaMinutos, x.EquipamentoIa != null ? x.EquipamentoIa.Nome : null,
                    null, null, null))
                .ToList();
        }
    }

    /// <summary>BACKLOG 46: τ, sentido e limite coerentes (a linha inválida fica de fora).</summary>
    private static bool DinamicaValida(LinhaRelacaoLida linha)
    {
        if (linha.TauMinutos is null)
            return linha.SentidoDescontinuidade is null;
        if (!(double.IsFinite(linha.TauMinutos.Value) &&
              linha.TauMinutos.Value >= RegrasTagValidacao.TauMinimoMinutos &&
              linha.TauMinutos.Value <= RegrasTagValidacao.TauMaximoMinutos))
            return false;
        if (linha.SentidoDescontinuidade is null)
            return linha.MultiplicadorDescontinuidade is null;
        var multiplicadorOk = linha.MultiplicadorDescontinuidade is not { } m || (double.IsFinite(m) && m > 0);
        return SentidoDescontinuidadeRelacao.EhValido(linha.SentidoDescontinuidade) &&
               double.IsFinite(linha.Sigma1Minuto) && linha.Sigma1Minuto > 0 && multiplicadorOk;
    }

    private sealed record LinhaRelacaoLida(
        string Nome,
        string Entradas,
        double Intercepto,
        double Sigma1Minuto,
        double ToleranciaDesvio,
        string? CondicaoEstado,
        int? JanelaMinutos,
        int? PersistenciaMinutos,
        string? Equipamento,
        double? TauMinutos,
        string? SentidoDescontinuidade,
        double? MultiplicadorDescontinuidade);
}

public sealed record PredictionOperationalContextLoadResult(
    TagContextoIa? Contexto,
    ProcessoIa? Processo);
