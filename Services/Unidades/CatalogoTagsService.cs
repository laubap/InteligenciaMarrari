using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;

namespace IAApi.Services.Unidades;

/// <summary>Descrição e unidade das tags do cliente, para as telas.</summary>
public interface ICatalogoTags
{
    /// <summary>Tags por nome completo (sem diferenciar maiúsculas); nulo se o Bridge não respondeu.</summary>
    Task<IReadOnlyDictionary<string, BridgeTagDto>?> ObterAsync(string clienteId);
}

/// <summary>
/// Catálogo do Bridge guardado em memória (tem milhares de tags e muda pouco).
/// Falha nunca derruba a tela: devolve nulo e tenta de novo depois de alguns
/// segundos. A detecção não usa.
/// </summary>
public sealed class CatalogoTagsService : ICatalogoTags
{
    private static readonly TimeSpan Validade = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ValidadeFalha = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<string, Guardado> _porCliente = new(StringComparer.OrdinalIgnoreCase);
    private readonly IServiceScopeFactory _escopos;
    private readonly ILogger _logger;
    private readonly TimeProvider _relogio;

    public CatalogoTagsService(
        IServiceScopeFactory escopos,
        ILogger<CatalogoTagsService>? logger = null,
        TimeProvider? relogio = null)
    {
        _escopos = escopos;
        _logger = logger ?? NullLogger<CatalogoTagsService>.Instance;
        _relogio = relogio ?? TimeProvider.System;
    }

    public async Task<IReadOnlyDictionary<string, BridgeTagDto>?> ObterAsync(string clienteId)
    {
        var agora = _relogio.GetUtcNow();
        if (_porCliente.TryGetValue(clienteId, out var guardado) && agora < guardado.ValeAte)
            return guardado.Tags;

        try
        {
            using var escopo = _escopos.CreateScope();
            var lista = await escopo.ServiceProvider.GetRequiredService<BridgeTagsService>()
                .ListarTagsDoCliente(clienteId)
                .WaitAsync(Espera);
            var tags = new Dictionary<string, BridgeTagDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var tag in lista)
                tags.TryAdd(tag.FullName, tag);
            _porCliente[clienteId] = new Guardado(tags, agora + Validade);
            return tags;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Catálogo de tags do cliente {ClienteId} indisponível ({Tipo}); telas sem unidade.",
                clienteId, ex.GetType().Name);
            // Um catálogo antigo ainda serve para a unidade.
            _porCliente[clienteId] = new Guardado(guardado?.Tags, agora + ValidadeFalha);
            return guardado?.Tags;
        }
    }

    private sealed record Guardado(IReadOnlyDictionary<string, BridgeTagDto>? Tags, DateTimeOffset ValeAte);
}

public static class CatalogoTagsExtensions
{
    public static UnidadeTag Unidade(this IReadOnlyDictionary<string, BridgeTagDto>? catalogo, string tag) =>
        UnidadeTag.Ler(catalogo is not null && catalogo.TryGetValue(tag, out var t) ? t.Unidade : null);

    public static string? Descricao(this IReadOnlyDictionary<string, BridgeTagDto>? catalogo, string tag) =>
        catalogo is not null && catalogo.TryGetValue(tag, out var t) && !string.IsNullOrWhiteSpace(t.Descricao)
            ? t.Descricao.Trim()
            : null;
}
