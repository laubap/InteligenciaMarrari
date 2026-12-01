using Microsoft.AspNetCore.Mvc;
using System.Linq;

// Controller para treinamento, teste e listagem de perfis de tags.
// Ele permite treinar um modelo de perfil para uma tag, testar valores
// contra esse perfil e exibir os perfis existentes.
[ApiController]
[Route("api/tags")]
public class PerfilTagController : ControllerBase
{
    private readonly PerfilTagService _perfilTagService;
    private readonly AppDbContext _context;

    public PerfilTagController(
        PerfilTagService perfilTagService,
        AppDbContext context)
    {
        _perfilTagService = perfilTagService;
        _context = context;
    }

    [HttpPost("treinar-perfil")]
    // Endpoint: POST /api/tags/treinar-perfil
    // Solicita ao serviço que treine um perfil de comportamento para a tag do cliente.
    public IActionResult TreinarPerfil([FromBody] TreinarPerfilRequest request)
    {
        // BACKLOG 37, D2b-1: com simulacaoId (mesmo vazio), o pedido é de
        // gravação do simulado e nunca cai no treino de sempre.
        if (request.SimulacaoId is not null)
        {
            return GravarPerfilSimulado(request);
        }

        // BACKLOG 37, D2a: com Inicio e/ou Fim, só simula (nunca grava).
        // Sem os dois, segue o caminho de sempre, sem nenhuma mudança
        // (Gravar é ignorado ali, como antes).
        if (request.Inicio.HasValue ||
            request.Fim.HasValue)
        {
            if (request.Gravar == true)
            {
                return BadRequest(new
                {
                    erro =
                        "Com período, gravar exige o simulacaoId de uma " +
                        "simulação. Simule com inicio e fim e grave com " +
                        "{ clienteId, tagName, simulacaoId, gravar: true }."
                });
            }

            return SimularPerfil(request);
        }

        var perfil = _perfilTagService.TreinarPerfil(
            request.ClienteId,
            request.TagName,
            OrigemVersaoPerfil.Treino24h
        );

        return Ok(new
        {
            mensagem = "Perfil treinado com sucesso.",

            perfil.ClienteId,
            perfil.TagName,

            perfil.Media,
            perfil.DesvioPadrao,

            perfil.Minimo,
            perfil.Maximo,

            perfil.Amplitude,
            perfil.PercentualZeros,
            perfil.VariacaoMedia,
            perfil.QuantidadePicos,

            perfil.DataTreinamento
        });
    }

    private IActionResult SimularPerfil(TreinarPerfilRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ClienteId) ||
            string.IsNullOrWhiteSpace(request.TagName))
        {
            return BadRequest(new
            {
                erro = "clienteId e tagName são obrigatórios."
            });
        }

        if (!request.Inicio.HasValue ||
            !request.Fim.HasValue)
        {
            return BadRequest(new
            {
                erro = "Informe inicio e fim juntos."
            });
        }

        var resultado =
            _perfilTagService.SimularPerfilPorPeriodo(
                request.ClienteId,
                request.TagName,
                request.Inicio.Value,
                request.Fim.Value);

        if (resultado.Bloqueios.Count > 0)
        {
            return BadRequest(resultado);
        }

        return Ok(resultado);
    }

    // BACKLOG 37, D2b-1: grava exatamente o candidato da simulação.
    // 409: id desconhecido/vencido/usado ou perfil atual mudado.
    // 400: pedido mal formado ou id de outra tag/cliente.
    private IActionResult GravarPerfilSimulado(TreinarPerfilRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ClienteId) ||
            string.IsNullOrWhiteSpace(request.TagName))
        {
            return BadRequest(new
            {
                erro = "clienteId e tagName são obrigatórios."
            });
        }

        if (request.Inicio.HasValue ||
            request.Fim.HasValue)
        {
            return BadRequest(new
            {
                erro =
                    "Não envie inicio e fim junto com simulacaoId: a " +
                    "gravação usa o período da simulação."
            });
        }

        if (request.Gravar != true)
        {
            return BadRequest(new
            {
                erro = "Para gravar a simulação, envie gravar: true."
            });
        }

        if (!Guid.TryParse(
                request.SimulacaoId,
                out var simulacaoId))
        {
            return BadRequest(new
            {
                erro = "simulacaoId inválido."
            });
        }

        var resultado =
            _perfilTagService.GravarPerfilSimulado(
                request.ClienteId,
                request.TagName,
                simulacaoId);

        return resultado.Status switch
        {
            GravacaoPerfilSimuladoStatus.Gravado =>
                Ok(new
                {
                    mensagem = resultado.Mensagem,
                    gravado = true,
                    simulacaoId = resultado.SimulacaoId,
                    clienteId = resultado.ClienteId,
                    tagName = resultado.TagName,
                    inicio = resultado.Inicio,
                    fim = resultado.Fim,
                    perfil = resultado.Perfil,
                    carimboPerfilAtual = resultado.CarimboPerfilAtual
                }),

            GravacaoPerfilSimuladoStatus.SimulacaoDeOutraTag =>
                BadRequest(new
                {
                    erro = resultado.Mensagem
                }),

            GravacaoPerfilSimuladoStatus.PerfilAtualMudou =>
                Conflict(new
                {
                    erro = resultado.Mensagem,
                    motivo = "perfil_atual_mudou"
                }),

            _ =>
                Conflict(new
                {
                    erro = resultado.Mensagem,
                    motivo = "simulacao_desconhecida_ou_vencida"
                })
        };
    }

    [HttpPost("testar-perfil")]
    // Endpoint: POST /api/tags/testar-perfil
    // Verifica se o valor atual da tag está dentro do intervalo esperado
    // com base no perfil já treinado. Retorna se é anomalia.
    public IActionResult TestarPerfil([FromBody] TestarPerfilRequest request)
    {
        var perfil = _context.PerfisIa
            .FirstOrDefault(x =>
                x.ClienteId == request.ClienteId &&
                x.TagName == request.TagName);

        if (perfil == null)
        {
            return NotFound(new
            {
                erro = "Perfil da tag não encontrado. Treine a tag primeiro."
            });
        }

        var limiteInferior =
            perfil.Media - (3 * perfil.DesvioPadrao);

        var limiteSuperior =
            perfil.Media + (3 * perfil.DesvioPadrao);

        var ehAnomalia =
            request.Valor < limiteInferior ||
            request.Valor > limiteSuperior;

        return Ok(new
        {
            request.ClienteId,
            request.TagName,
            valorAtual = request.Valor,

            perfil.Media,
            perfil.DesvioPadrao,

            perfil.Minimo,
            perfil.Maximo,

            perfil.Amplitude,
            perfil.PercentualZeros,
            perfil.VariacaoMedia,
            perfil.QuantidadePicos,

            limiteInferior,
            limiteSuperior,

            ehAnomalia,

            mensagem = ehAnomalia
                ? "Anômalia detectada. Valor fora do comportamento esperado da tag."
                : "Valor dentro do comportamento esperado da tag."
        });
    }

    [HttpGet("perfis")]
    // Endpoint: GET /api/tags/perfis
    // Retorna a lista de todos os perfis de tag treinados no sistema.
    public IActionResult ListarPerfis()
    {
        var perfis = _context.PerfisIa
            .OrderBy(x => x.ClienteId)
            .ThenBy(x => x.TagName)
            .Select(x => new
            {
                x.Id,
                x.ClienteId,
                x.TagName,
                x.Media,
                x.DesvioPadrao,
                x.Minimo,
                x.Maximo,
                x.Amplitude,
                x.PercentualZeros,
                x.VariacaoMedia,
                x.QuantidadePicos,
                x.TotalRegistrosHistorico,
                x.TotalRegistrosUsados,
                x.TotalOutliersRemovidos,
                x.DataTreinamento
            })
            .ToList();

        return Ok(perfis);
    }

    [HttpGet("perfis/{clienteId}/{tagName}")]
    // Endpoint: GET /api/tags/perfis/{clienteId}/{tagName}
    // BACKLOG 37, D3b: perfil completo de uma tag (todas as colunas de
    // PerfisIa), o carimbo dele e o resumo da versão anterior (nulo se não
    // houver). 404 sem perfil.
    public IActionResult ObterPerfil(string clienteId, string tagName)
    {
        if (string.IsNullOrWhiteSpace(clienteId) ||
            string.IsNullOrWhiteSpace(tagName))
        {
            return BadRequest(new
            {
                erro = "clienteId e tagName são obrigatórios."
            });
        }

        var consulta =
            _perfilTagService.ConsultarPerfil(
                clienteId,
                tagName);

        if (consulta is null)
        {
            return NotFound(new
            {
                erro = "Perfil da tag não encontrado. Treine a tag primeiro.",
                motivo = "sem_perfil_atual"
            });
        }

        return Ok(new
        {
            clienteId = consulta.ClienteId,
            tagName = consulta.TagName,
            perfil = consulta.Perfil,
            carimbo = consulta.Carimbo,
            versaoAnterior = consulta.VersaoAnterior
        });
    }

    [HttpPost("perfis/{clienteId}/{tagName}/restaurar-anterior")]
    // Endpoint: POST /api/tags/perfis/{clienteId}/{tagName}/restaurar-anterior
    // BACKLOG 37, D3b ("voltar ao anterior"): corpo { carimboAtual }.
    // 200 com o mesmo formato do GET; 400 sem carimboAtual; 404 sem perfil
    // ou sem versão anterior; 409 se o carimbo não bate.
    public IActionResult RestaurarAnterior(
        string clienteId,
        string tagName,
        [FromBody] RestaurarPerfilAnteriorRequest request)
    {
        if (string.IsNullOrWhiteSpace(clienteId) ||
            string.IsNullOrWhiteSpace(tagName))
        {
            return BadRequest(new
            {
                erro = "clienteId e tagName são obrigatórios."
            });
        }

        if (string.IsNullOrWhiteSpace(request?.CarimboAtual))
        {
            return BadRequest(new
            {
                erro =
                    "carimboAtual é obrigatório: envie o carimbo do perfil " +
                    "que a tela mostrou (GET do perfil ou última gravação)."
            });
        }

        var resultado =
            _perfilTagService.RestaurarAnterior(
                clienteId,
                tagName,
                request.CarimboAtual);

        return resultado.Status switch
        {
            RestauracaoPerfilStatus.Restaurado =>
                Ok(new
                {
                    mensagem = resultado.Mensagem,
                    restaurado = true,
                    clienteId = resultado.Consulta!.ClienteId,
                    tagName = resultado.Consulta.TagName,
                    perfil = resultado.Consulta.Perfil,
                    carimbo = resultado.Consulta.Carimbo,
                    versaoAnterior = resultado.Consulta.VersaoAnterior
                }),

            RestauracaoPerfilStatus.PerfilAtualMudou =>
                Conflict(new
                {
                    erro = resultado.Mensagem,
                    motivo = "perfil_atual_mudou"
                }),

            RestauracaoPerfilStatus.SemPerfilAtual =>
                NotFound(new
                {
                    erro = resultado.Mensagem,
                    motivo = "sem_perfil_atual"
                }),

            _ =>
                NotFound(new
                {
                    erro = resultado.Mensagem,
                    motivo = "sem_versao_anterior"
                })
        };
    }


    [HttpPost("retreinar-perfil")]
    // Endpoint: POST /api/tags/retreinar-perfil
    // Reexecuta o treinamento do perfil para a tag informada.
    public IActionResult RetreinarPerfil([FromBody] TreinarPerfilRequest request)
{
    // BACKLOG 37, D3a: mesmo treino; só a origem da versão guardada muda
    // (retreino_24h), para saber se este endpoint ainda é usado.
    var perfil = _perfilTagService.TreinarPerfil(
        request.ClienteId,
        request.TagName,
        OrigemVersaoPerfil.Retreino24h
    );

    return Ok(new
    {
        mensagem = "Perfil retreinado com sucesso.",
        perfil.ClienteId,
        perfil.TagName,
        perfil.Media,
        perfil.DesvioPadrao,
        perfil.Minimo,
        perfil.Maximo,
        perfil.Amplitude,
        perfil.PercentualZeros,
        perfil.VariacaoMedia,
        perfil.QuantidadePicos,
        perfil.TotalRegistrosHistorico,
        perfil.TotalRegistrosUsados,
        perfil.TotalOutliersRemovidos,
        perfil.DataTreinamento
    });
}

[HttpGet("visao-cliente")]
public IActionResult ListarTagsVisaoCliente()
{
    var tags = _context.PerfisIa
        .OrderBy(x => x.ClienteId)
        .ThenBy(x => x.TagName)
        .Select(perfil => new
        {
            perfil.Id,
            perfil.ClienteId,
            perfil.TagName,

            perfilTreinado = true,
            // Tag desativada (POST /api/tags/configurar) aparece como inativa.
            monitoramentoIa = _context.TagsIaConfig.Any(t =>
                t.ClienteId == perfil.ClienteId &&
                t.TagName == perfil.TagName &&
                t.IaAtiva),

            ultimoValor = _context.AnomaliasDetectadas
                .Where(a =>
                    a.ClienteId == perfil.ClienteId &&
                    a.TagName == perfil.TagName)
                .OrderByDescending(a => a.DataDeteccao)
                .Select(a => (double?)a.ValorRecebido)
                .FirstOrDefault(),

            status = _context.AnomaliasDetectadas
                .Where(a =>
                    a.ClienteId == perfil.ClienteId &&
                    a.TagName == perfil.TagName)
                .OrderByDescending(a => a.DataDeteccao)
                .Select(a =>
                    a.EhAnomalia
                        ? "anomala"
                        : "normal")
                .FirstOrDefault() ?? "sem_analise",

            mensagemIA = _context.AnomaliasDetectadas
                .Where(a =>
                    a.ClienteId == perfil.ClienteId &&
                    a.TagName == perfil.TagName)
                .OrderByDescending(a => a.DataDeteccao)
                .Select(a => a.Mensagem)
                .FirstOrDefault() ?? "Tag treinada, mas ainda sem análise recente.",

            ultimaAnalise = _context.AnomaliasDetectadas
                .Where(a =>
                    a.ClienteId == perfil.ClienteId &&
                    a.TagName == perfil.TagName)
                .OrderByDescending(a => a.DataDeteccao)
                .Select(a => (DateTime?)a.DataDeteccao)
                .FirstOrDefault(),

            equipamento = _context.EquipamentoTagsIa
                .Where(e =>
                    e.ClienteId == perfil.ClienteId &&
                    e.TagName == perfil.TagName)
                .Select(e => e.EquipamentoIa != null ? e.EquipamentoIa.Nome : null)
                .FirstOrDefault(),

            processo = _context.ProcessoTagsIa
                .Where(p =>
                    p.ClienteId == perfil.ClienteId &&
                    p.TagName == perfil.TagName)
                .Select(p => p.ProcessoIa != null ? p.ProcessoIa.Nome : null)
                .FirstOrDefault(),

            descricao = _context.TagsContextoIa
                .Where(c =>
                    c.ClienteId == perfil.ClienteId &&
                    c.TagName == perfil.TagName)
                .Select(c => c.Descricao)
                .FirstOrDefault(),

            criticidade = _context.TagsContextoIa
                .Where(c =>
                    c.ClienteId == perfil.ClienteId &&
                    c.TagName == perfil.TagName)
                .Select(c => c.Criticidade)
                .FirstOrDefault(),

            impactos = _context.TagsContextoIa
                .Where(c =>
                    c.ClienteId == perfil.ClienteId &&
                    c.TagName == perfil.TagName)
                .Select(c => c.Impactos)
                .FirstOrDefault(),

            acoesRecomendadas = _context.TagsContextoIa
                .Where(c =>
                    c.ClienteId == perfil.ClienteId &&
                    c.TagName == perfil.TagName)
                .Select(c => c.AcoesRecomendadas)
                .FirstOrDefault()
        })
        .ToList();

    return Ok(tags);
}
}

public class TreinarPerfilRequest
{
    // Payload usado para treinar/retreinar o perfil de uma tag.
    public string ClienteId { get; set; } = "";
    public string TagName { get; set; } = "";

    // BACKLOG 37, D2a: período opcional, em horário local do PC (valores
    // com fuso são convertidos). Com eles o endpoint só simula, com recorte
    // [Inicio, Fim). Sem eles, o comportamento é o de sempre.
    public DateTime? Inicio { get; set; }
    public DateTime? Fim { get; set; }

    // BACKLOG 37, D2b-1: gravar o candidato de uma simulação. Os dois
    // juntos e sem período: { clienteId, tagName, simulacaoId, gravar: true }.
    // Sem simulacaoId e sem período, Gravar é ignorado (caminho de sempre).
    // SimulacaoId é texto para que um id mal formado dê 400 com mensagem.
    public string? SimulacaoId { get; set; }
    public bool? Gravar { get; set; }
}

public class TestarPerfilRequest
{
    // Payload usado para testar um valor atual contra o perfil treinado.
    public string ClienteId { get; set; } = "";
    public string TagName { get; set; } = "";
    public double Valor { get; set; }
}

