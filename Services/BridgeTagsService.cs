using System.Text.Json;

// Serviço responsável por consultar as tags de um cliente no Bridge externo.
// Ele faz uma requisição HTTP GET para o endpoint /tags e retorna o JSON cru.
public class BridgeTagsService
{
    private static readonly JsonSerializerOptions OpcoesJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    // O HttpClient vem da DI (AddBridgeServices): endereço de Bridge:BaseUrl
    // e timeout de 100 s (o padrão do .NET de antes, agora explícito).
    public BridgeTagsService(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }

    // Retorna as tags do cliente informado como string JSON.
    public async Task<string> BuscarTagsCliente(string clienteId)
    {
        // Caminho relativo ao BaseAddress; clienteId sem codificação extra,
        // como antes.
        var url =
            $"tags?cliente={clienteId}";

        return await _httpClient.GetStringAsync(url);
    }

    /// <summary>
    /// BACKLOG 40: tags do catálogo que são mesmo do cliente. O Bridge filtra
    /// por "contém" (pedindo PK2 vêm também as do PK29), então aqui ficam só
    /// as de FullName começando com "{clienteId}.", sem diferenciar maiúsculas.
    /// Tag sem FullName sai: não há como provar de que cliente é.
    /// </summary>
    public async Task<List<BridgeTagDto>> ListarTagsDoCliente(string clienteId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clienteId);

        var resposta = JsonSerializer.Deserialize<BridgeTagsResponse>(
            await BuscarTagsCliente(clienteId),
            OpcoesJson);

        var prefixo = $"{clienteId.Trim()}.";

        return (resposta?.Tags ?? [])
            .Where(tag =>
                tag?.FullName?.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
    }
}
