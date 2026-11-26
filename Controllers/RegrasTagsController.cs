using Microsoft.AspNetCore.Mvc;

// Consulta das regras por tag (BACKLOG 43, 44, 45 e 46), só leitura, para a
// tela do IAFront (src/services/regrasTags.ts). O cadastro continua pelo
// cadastrar-regras e, nas relações, pelas rotas de api/relacoes-tags.
[ApiController]
[Route("api/regras-tags")]
public class RegrasTagsController : ControllerBase
{
    private readonly RegrasTagsConsultaService _consulta;

    public RegrasTagsController(RegrasTagsConsultaService consulta)
    {
        _consulta = consulta;
    }

    [HttpGet("{clienteId}")]
    // Endpoint: GET /api/regras-tags/{clienteId}
    // Por tag: somenteRegras, faixaValida, estadoEquipamento, contadorVida,
    // valorCongelado, balancoMassa (cada uma com "ligada" = chave ligada para
    // o cliente) e relacoes. 200, com lista vazia sem regras. Só lê o banco;
    // o Bridge não é chamado.
    public IActionResult Listar(string clienteId)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "clienteId é obrigatório." });

        return Ok(_consulta.Listar(clienteId));
    }
}
