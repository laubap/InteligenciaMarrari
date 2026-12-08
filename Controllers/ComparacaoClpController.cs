using System.Globalization;
using IAApi.Services.ComparacaoClp;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Tela IA × alarmes do CLP (contrato do IAFront, src/services/comparacaoClp.ts):
///   GET /api/comparacao-clp/{clienteId}?inicio=2026-12-02T15:00:00&amp;fim=2026-12-02T18:00:00
/// Datas em horário local, sem fuso. Período inválido (faltando, fim &lt;= início, fim no futuro, mais de 7 dias):
/// 400 { erro }. Bridge fora do ar: 502 { erro }. Cliente sem a seção comparacaoClp no arquivo técnico:
/// 200 com resumo.configurado = false e nenhum evento. Só leitura; não muda a detecção.
/// </summary>
[ApiController]
[Route("api/comparacao-clp")]
public class ComparacaoClpController : ControllerBase
{
    private static readonly string[] Formatos = ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF"];

    private readonly ComparacaoClpService _comparacao;

    public ComparacaoClpController(ComparacaoClpService comparacao)
    {
        _comparacao = comparacao;
    }

    [HttpGet("{clienteId}")]
    [ProducesResponseType(typeof(ComparacaoClpResposta), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Comparar(string clienteId, [FromQuery] string? inicio, [FromQuery] string? fim)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            return BadRequest(new { erro = "Informe o cliente." });

        var de = Ler(inicio);
        var ate = Ler(fim);
        if ((inicio is not null && de is null) || (fim is not null && ate is null))
            return BadRequest(new { erro = "Datas no formato AAAA-MM-DDTHH:mm:ss, em horário local, sem fuso." });
        if (ComparacaoClpService.ValidarPeriodo(de, ate, DateTime.Now) is { } erro)
            return BadRequest(new { erro });

        try
        {
            return Ok(await _comparacao.CompararAsync(clienteId.Trim(), de!.Value, ate!.Value));
        }
        catch (Exception ex) when (ComparacaoClpService.FalhaDeTransporte(ex))
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new { erro = "O Bridge não respondeu; não foi possível ler os alarmes do CLP." });
        }
    }

    private static DateTime? Ler(string? texto) =>
        DateTime.TryParseExact(texto?.Trim(), Formatos, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
            ? DateTime.SpecifyKind(t, DateTimeKind.Unspecified)
            : null;
}
