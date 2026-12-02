using IAApi.Services.AnomalyDetection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

[ApiController]
[Route("api/tags/bridge")]
public class BridgeTagsController : ControllerBase
{
    private readonly BridgeTagsService _bridgeTagsService;
    private readonly OperationalRegimeForbiddenTagsOptions _proibidas;

    public BridgeTagsController(
        BridgeTagsService bridgeTagsService,
        IOptions<OperationalRegimeForbiddenTagsOptions> proibidas)
    {
        _bridgeTagsService = bridgeTagsService;
        _proibidas = proibidas.Value;
    }

    /// <summary>
    /// Catálogo do Bridge para as telas, sem as tags da lista
    /// TagsProibidasPorCliente do cliente (rótulos e controle de simulador).
    /// A tag sai se o nome completo ou o nome curto estiver na lista.
    /// Só este endpoint filtra; o catálogo interno (unidade/descrição) não muda.
    /// </summary>
    [HttpGet("{clienteId}")]
    public async Task<IActionResult> ListarTagsDoCliente(string clienteId)
    {
        try
        {
            var tags = await _bridgeTagsService.ListarTagsDoCliente(clienteId);
            return Ok(tags
                .Where(t => !_proibidas.IsForbidden(clienteId, t.FullName) &&
                            !_proibidas.IsForbidden(clienteId, t.Name))
                .ToList());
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
