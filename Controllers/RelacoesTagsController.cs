using Microsoft.AspNetCore.Mvc;

// BACKLOG 45.3: calibração e prévia da relação entre tags (plano 45.P).
// Só leitura e cálculo: nenhuma rota daqui grava (aplicar, versões, voltar,
// ativar e desativar são a 45.4). As rotas existentes não mudam; a rota
// api/tags/{tagName}/relacoes (TagRelacoesController) é outra coisa
// (processos e equipamentos da tag).
[ApiController]
[Route("api/relacoes-tags")]
public class RelacoesTagsController : ControllerBase
{
    private readonly RelacaoTagsCalibracaoService _calibracao;

    public RelacoesTagsController(RelacaoTagsCalibracaoService calibracao)
    {
        _calibracao = calibracao;
    }

    [HttpGet("{clienteId}/estados")]
    // Endpoint: GET /api/relacoes-tags/{clienteId}/estados?tags=a,b&inicio=...&fim=...
    // Combinações de valores das tags de estado no período [inicio, fim),
    // com minutos e percentual. 200; 400 com erro (pedido mal formado) ou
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
