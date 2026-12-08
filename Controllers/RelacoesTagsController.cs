using IAApi.Services.AnomalyDetection.Orchestration;
using Microsoft.AspNetCore.Mvc;

// BACKLOG 45 (plano 45.P): relação entre tags.
// 45.3: estados e prévia (só leitura e cálculo).
// 45.4: lista, consulta, aplicar, voltar, ativar e desativar (gravam, com
// versão na mesma transação). As rotas existentes não mudam; a rota
// api/tags/{tagName}/relacoes (TagRelacoesController) é outra coisa
// (processos e equipamentos da tag).
[ApiController]
[Route("api/relacoes-tags")]
public class RelacoesTagsController : ControllerBase
{
    private readonly RelacaoTagsCalibracaoService _calibracao;
    private readonly RelacaoTagsGravacaoService _gravacao;
    private readonly AvaliacaoRegrasSeriesContadores? _contadores;

    public RelacoesTagsController(
        RelacaoTagsCalibracaoService calibracao,
        RelacaoTagsGravacaoService gravacao,
        AvaliacaoRegrasSeriesContadores? contadores = null)
    {
        _calibracao = calibracao;
        _gravacao = gravacao;
        _contadores = contadores;
    }

    [HttpGet("{clienteId}/status")]
    // Endpoint: GET /api/relacoes-tags/{clienteId}/status
    // BACKLOG 41.B: situação ao vivo das relações e do balanço do cliente,
    // pelos contadores em memória (zeram quando a API reinicia). Só leitura.
    // 200 { desde, itens: [ { tipo, tagPrevista, avaliadas, naoAvaliaveis,
    // ultimaAvaliacao, ultimoResultado, ultimoMotivo, ultimoDetalhe,
    // relacoesAplicaveis, relacoesTotal } ] }; sem contadores, itens vazio.
    public IActionResult Status(string clienteId)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "clienteId é obrigatório." });

        var contadores = _contadores ?? new AvaliacaoRegrasSeriesContadores();
        return Ok(contadores.Status(clienteId));
    }

    [HttpGet("{clienteId}")]
    // Endpoint: GET /api/relacoes-tags/{clienteId}
    // Relações do cliente (resumo, ativa, data da calibração). 200.
    public IActionResult Listar(string clienteId)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "clienteId é obrigatório." });

        return Ok(_gravacao.Listar(clienteId));
    }

    [HttpGet("{clienteId}/{id:int}")]
    // Endpoint: GET /api/relacoes-tags/{clienteId}/{id}
    // Relação com todas as colunas, carimbo e resumo da versão anterior.
    // 200; 404 relacao_inexistente.
    public IActionResult Obter(string clienteId, int id)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "clienteId é obrigatório." });

        var consulta = _gravacao.Consultar(clienteId, id);
        return consulta is null
            ? NotFound(new { erro = "Relação não encontrada para o cliente.", motivo = "relacao_inexistente" })
            : Ok(consulta);
    }

    [HttpPost("aplicar")]
    // Endpoint: POST /api/relacoes-tags/aplicar { clienteId, simulacaoId }
    // Grava exatamente o candidato da prévia, sem nova busca, e deixa a
    // relação ativa. 200; 400 (pedido mal formado ou id de outro cliente);
    // 409 simulacao_desconhecida_ou_vencida / relacao_mudou.
    public IActionResult Aplicar([FromBody] AplicarRelacaoRequest? request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.ClienteId))
            return BadRequest(new { erro = "clienteId é obrigatório." });

        if (!Guid.TryParse(request.SimulacaoId, out var simulacaoId))
            return BadRequest(new { erro = "simulacaoId inválido." });

        return Responder(_gravacao.Aplicar(request.ClienteId, simulacaoId), "aplicado");
    }

    [HttpPost("{clienteId}/{id:int}/restaurar-anterior")]
    // Endpoint: POST /api/relacoes-tags/{clienteId}/{id}/restaurar-anterior { carimboAtual }
    // Alterna entre os dois últimos estados (decisão 4 do D3). 200; 400 sem
    // carimbo; 404 relacao_inexistente / sem_versao_anterior; 409 relacao_mudou.
    public IActionResult RestaurarAnterior(string clienteId, int id, [FromBody] CarimboRelacaoRequest? request)
    {
        var erro = ConferirPedido(clienteId, request);
        return erro ?? Responder(_gravacao.RestaurarAnterior(clienteId, id, request!.CarimboAtual!), "restaurado");
    }

    [HttpPatch("{clienteId}/{id:int}/ativar")]
    // Endpoint: PATCH /api/relacoes-tags/{clienteId}/{id}/ativar { carimboAtual }
    // 200 (alterado = false se já estava ativa); 400; 404; 409.
    public IActionResult Ativar(string clienteId, int id, [FromBody] CarimboRelacaoRequest? request)
    {
        var erro = ConferirPedido(clienteId, request);
        return erro ?? Responder(_gravacao.Ativar(clienteId, id, request!.CarimboAtual!), "ativado");
    }

    [HttpPatch("{clienteId}/{id:int}/desativar")]
    // Endpoint: PATCH /api/relacoes-tags/{clienteId}/{id}/desativar { carimboAtual }
    // Rollback de uma relação nova. 200 (alterado = false se já estava
    // inativa); 400; 404; 409.
    public IActionResult Desativar(string clienteId, int id, [FromBody] CarimboRelacaoRequest? request)
    {
        var erro = ConferirPedido(clienteId, request);
        return erro ?? Responder(_gravacao.Desativar(clienteId, id, request!.CarimboAtual!), "desativado");
    }

    [HttpDelete("{clienteId}/{id:int}")]
    // Endpoint: DELETE /api/relacoes-tags/{clienteId}/{id}?carimboAtual=...
    // BACKLOG 48: só relação inativa. 200; 400 (sem carimbo); 404
    // relacao_inexistente (inclui já apagada); 409 relacao_ativa ou relacao_mudou.
    public IActionResult Apagar(string clienteId, int id, [FromQuery] string? carimboAtual)
    {
        var erro = ConferirPedido(clienteId, new CarimboRelacaoRequest { CarimboAtual = carimboAtual });
        if (erro is not null)
            return erro;

        var r = _gravacao.Apagar(clienteId, id, carimboAtual!);
        return r.Status switch
        {
            GravacaoRelacaoStatus.Gravado => Ok(new
            {
                mensagem = r.Mensagem,
                acao = "apagado",
                clienteId = r.ClienteId,
                id = r.Id,
                tagName = r.TagName,
                nome = r.Nome,
                versaoId = r.VersaoId
            }),
            GravacaoRelacaoStatus.RelacaoAtiva => Conflict(new { erro = r.Mensagem, motivo = "relacao_ativa" }),
            GravacaoRelacaoStatus.RelacaoMudou => Conflict(new { erro = r.Mensagem, motivo = "relacao_mudou" }),
            _ => NotFound(new { erro = r.Mensagem, motivo = "relacao_inexistente" })
        };
    }

    private IActionResult? ConferirPedido(string clienteId, CarimboRelacaoRequest? request)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "clienteId é obrigatório." });

        if (string.IsNullOrWhiteSpace(request?.CarimboAtual))
        {
            return BadRequest(new
            {
                erro = "carimboAtual é obrigatório: envie o carimbo da relação que a tela mostrou " +
                       "(GET da relação ou última gravação)."
            });
        }

        return null;
    }

    private IActionResult Responder(GravacaoRelacaoResultado resultado, string acao) =>
        resultado.Status switch
        {
            GravacaoRelacaoStatus.Gravado => Ok(new
            {
                mensagem = resultado.Mensagem,
                acao,
                alterado = resultado.Alterado,
                simulacaoId = resultado.SimulacaoId,
                clienteId = resultado.Consulta!.ClienteId,
                relacao = resultado.Consulta.Relacao,
                carimbo = resultado.Consulta.Carimbo,
                versaoAnterior = resultado.Consulta.VersaoAnterior
            }),
            GravacaoRelacaoStatus.SimulacaoDeOutroCliente => BadRequest(new { erro = resultado.Mensagem }),
            GravacaoRelacaoStatus.SimulacaoDesconhecidaOuVencida =>
                Conflict(new { erro = resultado.Mensagem, motivo = "simulacao_desconhecida_ou_vencida" }),
            GravacaoRelacaoStatus.RelacaoMudou => Conflict(new { erro = resultado.Mensagem, motivo = "relacao_mudou" }),
            GravacaoRelacaoStatus.RelacaoInexistente => NotFound(new { erro = resultado.Mensagem, motivo = "relacao_inexistente" }),
            _ => NotFound(new { erro = resultado.Mensagem, motivo = "sem_versao_anterior" })
        };

    [HttpGet("{clienteId}/estados")]
    // Endpoint: GET /api/relacoes-tags/{clienteId}/estados?tags=a,b&inicio=...&fim=...
    // Combinações de valores das tags de estado no período [inicio, fim),
    // com minutos e percentual; T45.5: cada valor com o rótulo do cadastro
    // (RotulosEstados; nulo sem rótulo). 200; 400 com erro (pedido mal formado) ou
    // com bloqueios (período, tag proibida, Bridge sem pontos).
    public IActionResult Estados(
        string clienteId,
        [FromQuery] string[]? tags,
        [FromQuery] DateTime? inicio,
        [FromQuery] DateTime? fim)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "clienteId é obrigatório." });

        if (!inicio.HasValue || !fim.HasValue)
            return BadRequest(new { erro = "Informe inicio e fim juntos." });

        // tags=a,b ou tags=a&tags=b.
        var lista = (tags ?? [])
            .SelectMany(t => (t ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToList();

        var resultado = _calibracao.ConsultarEstados(clienteId, lista, inicio.Value, fim.Value);
        return resultado.Bloqueios.Count > 0
            ? BadRequest(resultado)
            : Ok(resultado);
    }

    [HttpGet("{clienteId}/tags-estado")]
    // Endpoint: GET /api/relacoes-tags/{clienteId}/tags-estado
    // T45.4b: tags de estado já cadastradas para o cliente
    // (TagsEstadosEquipamentoIa, com o equipamento, e as dos regimes
    // operacionais). T45.5: com os rótulos dos estados (rotulosEstados; nulo
    // sem rótulos). Só lê o banco; o Bridge não é chamado. 200.
    public IActionResult TagsEstado(string clienteId)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "clienteId é obrigatório." });

        return Ok(_calibracao.ListarTagsEstado(clienteId));
    }

    [HttpPost("simular")]
    // Endpoint: POST /api/relacoes-tags/simular
    // { clienteId, relacaoId?, nome, tagPrevista, entradas[], condicao[{tag, valor}], inicio, fim }
    // Prévia sem gravar: candidato, série, aplicabilidade, folga, estados,
    // avisos e simulacaoId (15 min). 400 com erro (pedido mal formado) ou
    // só com os bloqueios.
    public IActionResult Simular([FromBody] SimularRelacaoRequest? request)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.ClienteId) ||
            string.IsNullOrWhiteSpace(request.TagPrevista) ||
            string.IsNullOrWhiteSpace(request.Nome))
        {
            return BadRequest(new { erro = "clienteId, nome e tagPrevista são obrigatórios." });
        }

        if (request.Entradas is not { Count: > 0 } ||
            request.Entradas.Any(string.IsNullOrWhiteSpace))
        {
            return BadRequest(new { erro = "Informe ao menos uma entrada, sem tag vazia." });
        }

        if (request.Condicao is not null &&
            request.Condicao.Any(c => c is null || string.IsNullOrWhiteSpace(c.Tag)))
        {
            return BadRequest(new { erro = "Condição com tag vazia." });
        }

        if (!request.Inicio.HasValue || !request.Fim.HasValue)
            return BadRequest(new { erro = "Informe inicio e fim juntos." });

        var resultado = _calibracao.Simular(request);
        return resultado.Bloqueios.Count > 0
            ? BadRequest(resultado)
            : Ok(resultado);
    }
}
