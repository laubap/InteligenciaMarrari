using Microsoft.EntityFrameworkCore;

/// <summary>Grafia do cliente como no cadastro das tags (as tabelas comparam exato).</summary>
public static class ClienteBanco
{
    /// <summary>Sem diferenciar maiúsculas; sem tag nenhuma, devolve o pedido como veio.</summary>
    public static async Task<string> ResolverAsync(AppDbContext context, string clienteId)
    {
        var pedido = clienteId.Trim();
        var grafias = await context.TagsIaConfig.AsNoTracking().Select(t => t.ClienteId).Distinct().ToListAsync();
        return grafias.FirstOrDefault(c => c == pedido) ??
               grafias.FirstOrDefault(c => string.Equals(c, pedido, StringComparison.OrdinalIgnoreCase)) ??
               pedido;
    }
}
