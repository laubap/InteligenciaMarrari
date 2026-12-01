using System.Text;
using IAApi.Services.ImportacaoTecnica;
using Microsoft.AspNetCore.Mvc;

// Importação técnica pela tela (Docs/CONTRATO_TELAS_DEMO.md, A). O corpo é o
// texto do arquivo como veio (aceita comentários //), por isso não há
// [FromBody].
[ApiController]
[Route("api/importacao-tecnica")]
public class ImportacaoTecnicaController : ControllerBase
{
    public const int TamanhoMaximoBytes = 1024 * 1024;

    private readonly ImportacaoTecnicaService _importacao;

    public ImportacaoTecnicaController(ImportacaoTecnicaService importacao)
    {
        _importacao = importacao;
    }

    [HttpPost("{clienteId}/simular")]
    // 200 prévia; 400 corpo vazio ou grande; 422 arquivo com erro; 500 sem migration. Não grava.
    public async Task<IActionResult> Simular(string clienteId)
    {
        var (arquivo, recusa) = await LerCorpoAsync();
        if (recusa is not null)
            return recusa;
        return Responder(await _importacao.SimularAsync(clienteId, arquivo));
    }

    [HttpPost("{clienteId}/aplicar")]
    // 200 resultado; 400; 409 previa_diferente (com a prévia nova); 422; 500.
    public async Task<IActionResult> Aplicar(string clienteId, [FromQuery] string? hash)
    {
        if (string.IsNullOrWhiteSpace(hash))
            return Recusa("hash_ausente", "Informe o hash da prévia.");
        var (arquivo, recusa) = await LerCorpoAsync();
        if (recusa is not null)
            return recusa;
        return Responder(await _importacao.AplicarAsync(clienteId, arquivo, hash));
    }

    private IActionResult Responder(ImportacaoResposta r) => r.Status switch
    {
        ImportacaoStatus.Ok => Ok(r.Resultado is null ? r.Previa : (object)r.Resultado),
        ImportacaoStatus.ArquivoInvalido => UnprocessableEntity(r.Previa),
        ImportacaoStatus.PreviaDiferente => Conflict(new
        {
            erro = "A configuração mudou desde a prévia. Confira a prévia nova antes de aplicar.",
            motivo = "previa_diferente",
            previa = r.Previa
        }),
        _ => StatusCode(StatusCodes.Status500InternalServerError, new
        {
            erro = "O banco não tem as tabelas da configuração técnica (migration pendente). Nada foi gravado.",
            motivo = "banco_sem_migration"
        })
    };

    private async Task<(string Arquivo, IActionResult? Recusa)> LerCorpoAsync()
    {
        using var memoria = new MemoryStream();
        var bloco = new byte[16 * 1024];
        int lidos;
        while ((lidos = await Request.Body.ReadAsync(bloco, HttpContext.RequestAborted)) > 0)
        {
            memoria.Write(bloco, 0, lidos);
            if (memoria.Length > TamanhoMaximoBytes)
                return ("", Recusa("arquivo_grande", "O arquivo passa de 1 MB."));
        }

        memoria.Position = 0;
        using var leitor = new StreamReader(memoria, Encoding.UTF8);
        var texto = await leitor.ReadToEndAsync();
        return string.IsNullOrWhiteSpace(texto)
            ? ("", Recusa("corpo_vazio", "Envie o conteúdo do arquivo."))
            : (texto, null);
    }

    private BadRequestObjectResult Recusa(string motivo, string erro) => BadRequest(new { erro, motivo });
}
