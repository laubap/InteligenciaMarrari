using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/tags/bridge")]
public class BridgeTagsController : ControllerBase
{
    private readonly BridgeTagsService _bridgeTagsService;

    public BridgeTagsController(BridgeTagsService bridgeTagsService)
    {
        _bridgeTagsService = bridgeTagsService;
    }

    [HttpGet("{clienteId}")]
    public async Task<IActionResult> ListarTagsDoCliente(string clienteId)
    {
        try
        {
            return Ok(await _bridgeTagsService.ListarTagsDoCliente(clienteId));
        }
        catch (Exception ex)
        {
            return BadRequest(new
            {
                erro = "Erro ao buscar tags no Bridge.",
                detalhe = ex.Message
            });
        }
    }
}

public class BridgeTagsResponse
{
    public string Cliente { get; set; } = "";
    public int Total { get; set; }
    public List<BridgeTagDto> Tags { get; set; } = new();
}

public class BridgeTagDto
{
    public string FullName { get; set; } = "";
    public string Name { get; set; } = "";
    public string Apelido { get; set; } = "";
    public string Unidade { get; set; } = "";
    public string Descricao { get; set; } = "";
}