using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// Controller para gerenciar configurações de IA por tag.
// Ele permite criar, atualizar, listar, buscar e remover configurações
// de ativação de IA para uma tag específica de um cliente.
[ApiController]
[Route("api/tags")]
public class TagConfigController : ControllerBase
{
    private readonly AppDbContext _context;

    public TagConfigController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost("configurar")]
    // Endpoint: POST /api/tags/configurar
    // Cria ou atualiza a configuração de IA para a tag informada. Numa tag já
    // cadastrada só muda iaAtiva: é a rota de desativar e reativar.
    public IActionResult ConfigurarTag([FromBody] TagIaConfig config)
    {
        var existente = _context.TagsIaConfig
            .FirstOrDefault(x =>
                x.ClienteId == config.ClienteId &&
                x.TagName == config.TagName);

        if (existente != null)
        {
            existente.IaAtiva = config.IaAtiva;

            _context.SaveChanges();

            return Ok(new
            {
                mensagem = "Configuração atualizada com sucesso."
            });
        }

        _context.TagsIaConfig.Add(config);
        _context.SaveChanges();

        return Ok(new
        {
            mensagem = "Configuração criada com sucesso."
        });
    }

    [HttpGet]
    // Endpoint: GET /api/tags
    // Retorna todas as configurações de IA de tags.
    public IActionResult Listar()
    {
        return Ok(_context.TagsIaConfig.ToList());
    }

    [HttpGet("{clienteId}/{tagName}")]
    // Endpoint: GET /api/tags/{clienteId}/{tagName}
    // Retorna a configuração de IA para a tag específica do cliente.
    public IActionResult Buscar(string clienteId, string tagName)
    {
        var config = _context.TagsIaConfig
            .FirstOrDefault(x =>
                x.ClienteId == clienteId &&
                x.TagName == tagName);

        if (config == null)
            return NotFound();

        return Ok(config);
    }

    [HttpDelete("{clienteId}/{tagName}")]
    // Endpoint: DELETE /api/tags/{clienteId}/{tagName}
    // Apaga a tag só se não houver nada ligado a ela (UsoDaTag); senão 409 com
    // a lista, e nada muda. Para tirar da IA guardando o histórico:
    // POST /api/tags/configurar com iaAtiva = false.
    public async Task<IActionResult> Remover(string clienteId, string tagName)
    {
        var cliente = await ClienteBanco.ResolverAsync(_context, clienteId);

        // A conferência e a remoção na mesma transação (nada entra no meio).
        await using var transacao = await _context.Database.BeginTransactionAsync();

        var config = await _context.TagsIaConfig
            .FirstOrDefaultAsync(x =>
                x.ClienteId == cliente &&
                x.TagName == tagName);

        if (config == null)
            return NotFound(new
            {
                erro = "Esta tag não está cadastrada.",
                motivo = "tag_nao_cadastrada"
            });

        var itens = await UsoDaTag.ListarAsync(_context, cliente, tagName);

        if (itens.Count > 0)
            return Conflict(new
            {
                erro = "A tag não pode ser apagada: já tem configuração ou histórico. Para tirá-la da IA, desative.",
                motivo = "tag_em_uso",
                itens
            });

        _context.TagsIaConfig.Remove(config);
        await _context.SaveChangesAsync();
        await transacao.CommitAsync();

        return Ok(new
        {
            mensagem = "Configuração removida."
        });
    }
}
