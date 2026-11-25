using IAApi.Configuration.RelacaoTags;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAApi.Tests.RelacaoTags;

// BACKLOG 45.3: ambiente dos testes da calibração e da prévia. Tudo offline:
// SQLite em memória (EnsureCreated, com as tabelas da T45) e histórico falso
// por tag. Não toca o Bridge nem banco real. Nomes de tag fictícios.
internal sealed class RelacaoTagsAmbiente : IAsyncDisposable
{
    public const string Cliente = "CLI-TESTE";

    private readonly SqliteConnection _conexao;

    private RelacaoTagsAmbiente(
        SqliteConnection conexao,
        AppDbContext contexto,
        HistoricoPorTag historico,
        RelacaoTagsCalibracaoOptions opcoes,
        OperationalRegimeForbiddenTagsOptions proibidas)
    {
        _conexao = conexao;
        Contexto = contexto;
        Historico = historico;
        Opcoes = opcoes;
        Proibidas = proibidas;
        Store = new SimulacaoRelacaoStore();
    }

    public AppDbContext Contexto { get; }

    public HistoricoPorTag Historico { get; }

    public RelacaoTagsCalibracaoOptions Opcoes { get; }

    public OperationalRegimeForbiddenTagsOptions Proibidas { get; }

    public SimulacaoRelacaoStore Store { get; }

    /// <summary>Padrões da chave da detecção (janela 10, persistência 3), desligada.</summary>
    public RelacaoTagsOptions Chave { get; } = new();

    public RelacaoTagsCalibracaoService Servico =>
        new(
            Historico,
            Contexto,
            new RegrasTagChaves(proibidas: Proibidas, relacaoTags: Chave),
            Store,
            Options.Create(Opcoes));

    /// <summary>45.4: gravações sobre o mesmo banco e o mesmo store.</summary>
    public RelacaoTagsGravacaoService Gravacao =>
        new(Contexto, Store, Logger);

    public LoggerDeTesteRelacao Logger { get; } = new();

    public static async Task<RelacaoTagsAmbiente> CriarAsync(
        RelacaoTagsCalibracaoOptions? opcoes = null)
    {
        var conexao = new SqliteConnection("Data Source=:memory:");
        await conexao.OpenAsync();
        var contexto = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conexao).Options);
        await contexto.Database.EnsureCreatedAsync();
        return new RelacaoTagsAmbiente(
            conexao,
            contexto,
            new HistoricoPorTag(),
            opcoes ?? new RelacaoTagsCalibracaoOptions(),
            new OperationalRegimeForbiddenTagsOptions());
    }

    public async ValueTask DisposeAsync()
    {
        await Contexto.DisposeAsync();
        await _conexao.DisposeAsync();
    }
}

/// <summary>Logger que guarda as mensagens de erro (para conferir o log da migration).</summary>
internal sealed class LoggerDeTesteRelacao : Microsoft.Extensions.Logging.ILogger<RelacaoTagsGravacaoService>
{
    public List<string> Erros { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

    public void Log<TState>(
        Microsoft.Extensions.Logging.LogLevel logLevel,
        Microsoft.Extensions.Logging.EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (logLevel >= Microsoft.Extensions.Logging.LogLevel.Error)
            Erros.Add(formatter(state, exception));
    }
}

/// <summary>
/// Imita o Bridge por tag: período com início e fim inclusivos e
/// <see cref="InvalidOperationException"/> quando a tag não tem nenhum ponto.
/// </summary>
internal sealed class HistoricoPorTag : IHistoricoService
{
    private readonly Dictionary<string, List<LeituraBruta>> _leituras = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Buscas { get; } = [];

    public int Chamadas => Buscas.Count;

    public void Definir(string tag, IEnumerable<LeituraBruta> leituras) =>
        _leituras[tag] = leituras.ToList();

    public void Definir(string tag, DateTime inicio, IReadOnlyList<double?> valores)
    {
        var lista = new List<LeituraBruta>();
        for (var i = 0; i < valores.Count; i++)
        {
            if (valores[i] is { } v)
                lista.Add(new LeituraBruta { DataHora = inicio.AddMinutes(i), Valor = (float)v });
        }

        _leituras[tag] = lista;
    }

    public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) =>
        throw new InvalidOperationException("A calibração não usa o histórico recente.");

    public List<LeituraBruta> BuscarHistoricoPorPeriodo(string clienteId, string tagName, DateTime inicio, DateTime fim)
    {
        Buscas.Add(tagName);
        var resultado = _leituras.TryGetValue(tagName, out var lista)
            ? lista.Where(l => l.DataHora >= inicio && l.DataHora <= fim).ToList()
            : [];
        if (resultado.Count == 0)
            throw new InvalidOperationException($"Nenhuma leitura foi encontrada para {tagName}.");
        return resultado;
    }
}

/// <summary>Séries sintéticas determinísticas para a calibração.</summary>
internal static class SeriesSinteticas
{
    public const string Prevista = "PREV";
    public const string EntradaA = "ENT_A";
    public const string EntradaB = "ENT_B";
    public const string Estado1 = "EST_1";
    public const string Estado2 = "EST_2";

    public const double B0 = 3;
    public const double BA = 2;
    public const double BB = -0.5;

    /// <summary>Ruído pseudoaleatório em [−1, 1], determinístico.</summary>
    public static double Ruido(int i)
    {
        unchecked
        {
            var x = (uint)(i * 2654435761u + 12345u);
            x ^= x >> 13;
            x *= 1274126177u;
            x ^= x >> 16;
            return x / (double)uint.MaxValue * 2 - 1;
        }
    }

    public static double A(int i) => 50 + 10 * Math.Sin(i / 37.0) + (i % 11) * 0.7;

    public static double B(int i) => 400 + 5 * Math.Cos(i / 53.0) + (i % 7) * 0.4;

    /// <summary>
    /// Prevista = 3 + 2·A − 0,5·B + ruído·<paramref name="amplitudeRuido"/>,
    /// com A, B e a prevista em float (como o <see cref="LeituraBruta"/>).
    /// </summary>
    public static void Preencher(
        HistoricoPorTag historico,
        DateTime inicio,
        int minutos,
        double amplitudeRuido = 0.5)
    {
        var a = new double?[minutos];
        var b = new double?[minutos];
        var y = new double?[minutos];
        for (var i = 0; i < minutos; i++)
        {
            var va = (double)(float)A(i);
            var vb = (double)(float)B(i);
            a[i] = va;
            b[i] = vb;
            y[i] = B0 + BA * va + BB * vb + amplitudeRuido * Ruido(i);
        }

        historico.Definir(EntradaA, inicio, a);
        historico.Definir(EntradaB, inicio, b);
        historico.Definir(Prevista, inicio, y);
    }

    public static SimularRelacaoRequest Pedido(
        DateTime inicio,
        DateTime fim,
        string nome = "relação de teste",
        IEnumerable<string>? entradas = null,
        IEnumerable<(string Tag, double Valor)>? condicao = null,
        int? relacaoId = null) =>
        new()
        {
            ClienteId = RelacaoTagsAmbiente.Cliente,
            RelacaoId = relacaoId,
            Nome = nome,
            TagPrevista = Prevista,
            Entradas = (entradas ?? [EntradaA, EntradaB]).ToList(),
            Condicao = condicao?.Select(c => new ValorEstado { Tag = c.Tag, Valor = c.Valor }).ToList(),
            Inicio = inicio,
            Fim = fim
        };
}
