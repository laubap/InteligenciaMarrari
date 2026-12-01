using IAApi.Services.DetalheTecnico;
using Microsoft.AspNetCore.Mvc;

// Detalhe técnico da anomalia ou do episódio (Docs/CONTRATO_TELAS_DEMO.md, C).
// Só leitura.
[ApiController]
[Route("api/anomalias")]
public class AnomaliaDetalheTecnicoController : ControllerBase
{
    public const int IntervaloEpisodioPadraoMin = 5;

    private readonly DetalheTecnicoService _detalhe;

    public AnomaliaDetalheTecnicoController(DetalheTecnicoService detalhe)
    {
        _detalhe = detalhe;
    }

    [HttpGet("{id:int}/detalhe-tecnico")]
    // 200; 400 cliente_obrigatorio, escopo_invalido, intervalo_invalido; 404 anomalia_nao_encontrada.
    public async Task<IActionResult> Obter(
        int id,
        [FromQuery] string? clienteId = null,
        [FromQuery] string? escopo = null,
        [FromQuery] int intervaloMin = IntervaloEpisodioPadraoMin)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "Informe o clienteId.", motivo = "cliente_obrigatorio" });
        var pedido = string.IsNullOrWhiteSpace(escopo) ? "episodio" : escopo.Trim().ToLowerInvariant();
        if (pedido is not ("episodio" or "leitura"))
            return BadRequest(new { erro = "O escopo deve ser episodio ou leitura.", motivo = "escopo_invalido" });
        if (intervaloMin is < 1 or > 1440)
            return BadRequest(new { erro = "O intervaloMin deve ficar entre 1 e 1440.", motivo = "intervalo_invalido" });

        var detalhe = await _detalhe.ObterAsync(id, clienteId, pedido == "episodio", intervaloMin);
        return detalhe is null
            ? NotFound(new { erro = "Anomalia não encontrada para o cliente.", motivo = "anomalia_nao_encontrada" })
            : Ok(detalhe);
    }
}
