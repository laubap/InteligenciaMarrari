using System.Globalization;
using IAApi.Services.Unidades;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IAApi.Services.ComparacaoClp;

// Contrato do IAFront (src/services/comparacaoClp.ts). Datas locais sem fuso ("2026-12-02T16:39:00"); tags com o
// nome completo. "avisos" é opcional (o front pode ignorar): diz por que um lado veio vazio.

public sealed class ComparacaoClpResposta
{
    public ResumoComparacaoClp Resumo { get; set; } = new();

    /// <summary><see cref="EventoClpDto"/> e <see cref="EventoIaDto"/>, por início.</summary>
    public List<object> Eventos { get; set; } = [];

    public List<string> Avisos { get; set; } = [];
}

public sealed class ResumoComparacaoClp
{
    public int AlarmesClp { get; set; }
    public int AnomaliasIa { get; set; }
    public int IaAntes { get; set; }
    public int Juntos { get; set; }
    public int ClpAntes { get; set; }
    public int SoIa { get; set; }
    public int SoClp { get; set; }
    public bool Configurado { get; set; }
}

public sealed class EventoClpDto
{
    public string Id { get; set; } = "";
    public string Origem => "CLP";
    public string Inicio { get; set; } = "";
    public string? Fim { get; set; }
    public string Descricao { get; set; } = "";
    public List<string> Pares { get; set; } = [];
    public int? DiferencaMin { get; set; }
    public int Codigo { get; set; }
    public List<string> Tags { get; set; } = [];
}

public sealed class EventoIaDto
{
    public string Id { get; set; } = "";
    public string Origem => "IA";
    public string Inicio { get; set; } = "";
    public string? Fim { get; set; }
    public string Descricao { get; set; } = "";
    public List<string> Pares { get; set; } = [];
    public int? DiferencaMin { get; set; }
    public int AnomaliaId { get; set; }
    public string Tag { get; set; } = "";
    public double? Valor { get; set; }
    public string? Unidade { get; set; }
    public LimiteClpDto? LimiteClp { get; set; }
}

public sealed record LimiteClpDto(double Valor, string Sentido);

/// <summary>
/// Tela IA × alarmes do CLP: o que a IA viu (episódios de anomalia) e o que o CLP alarmou (tags de alarme do
/// arquivo técnico, lidas no histórico do Bridge) no mesmo período, em pares. Só leitura: não grava nada e não
/// muda a detecção. A descrição da IA vem da anomalia gravada, nunca do gabarito do simulador.
/// </summary>
public sealed class ComparacaoClpService
{
    public const int DiasMaximos = 7;

    /// <summary>Mesmo intervalo padrão do episódio do detalhe técnico (AnomaliaDetalheTecnicoController).</summary>
    public const int IntervaloEpisodioMin = 5;

    private const string Formato = "yyyy-MM-dd'T'HH:mm:ss";

    private readonly AppDbContext _context;
    private readonly IHistoricoService _historico;
    private readonly ICatalogoTags _catalogo;

    public ComparacaoClpService(AppDbContext context, IHistoricoService historico, ICatalogoTags catalogo)
    {
        _context = context;
        _historico = historico;
        _catalogo = catalogo;
    }

    /// <summary>Texto do 400, ou nulo se o período vale. Mesmas regras e frases do modo de dados falsos do IAFront.</summary>
    public static string? ValidarPeriodo(DateTime? inicio, DateTime? fim, DateTime agora)
    {
        if (inicio is null || fim is null)
            return "Informe o início e o fim do período.";
        if (fim <= inicio)
            return "O fim do período deve ser depois do início.";
        if (fim > agora)
            return "O fim do período não pode estar no futuro.";
        if (fim.Value - inicio.Value > TimeSpan.FromDays(DiasMaximos))
            return $"O período pode ter no máximo {DiasMaximos} dias.";
        return null;
    }

    /// <exception cref="HttpRequestException">O Bridge não respondeu (transporte).</exception>
    public async Task<ComparacaoClpResposta> CompararAsync(string clienteRota, DateTime inicio, DateTime fim, DateTime? agora = null)
    {
        var momento = agora ?? DateTime.Now;
        var cliente = await ClienteBanco.ResolverAsync(_context, clienteRota);
        var resposta = new ComparacaoClpResposta();

        ComparacaoClpConfig? config;
        try
        {
            var linha = await _context.ComparacoesClpIa.AsNoTracking()
                .Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).FirstOrDefaultAsync();
            config = ComparacaoClpArquivo.Desserializar(linha?.Conteudo);
        }
        catch (Exception ex) when (SemTabela(ex))
        {
            config = null;
            resposta.Avisos.Add("O banco ainda não tem a tabela da comparação com o CLP (migration T48_ComparacaoClp).");
        }
        if (config is null)
            return resposta; // configurado: false, sem eventos

        resposta.Resumo.Configurado = true;
        string Curto(string tag) =>
            tag.StartsWith(cliente + ".", StringComparison.OrdinalIgnoreCase) ? tag[(cliente.Length + 1)..] : tag;

        // CLP: o estado antes do início vem das leituras dos 10 min anteriores.
        var desde = inicio.AddMinutes(-10);
        var ultimo = LerSerie(cliente, config.TagUltimoAlarme, desde, fim, resposta.Avisos);
        var ativos = LerSerie(cliente, config.TagAlarmesAtivos, desde, fim, resposta.Avisos);
        var alarmes = ComparacaoClpCalculo.ExtrairAlarmes(ultimo, ativos, inicio, fim)
            .Where(a => ComparacaoClpCalculo.EntraNaComparacao(config, a.Codigo))
            .ToList();

        // IA: episódios que começam no período (a busca volta o intervalo do episódio para achar continuações).
        var de = inicio.AddMinutes(-IntervaloEpisodioMin);
        var anomalias = await _context.AnomaliasDetectadas.AsNoTracking()
            .Where(a => a.ClienteId == cliente && a.EhAnomalia && a.DataDeteccao >= de && a.DataDeteccao < fim)
            .Select(a => new AnomaliaIaLida(a.Id, a.TagName, a.DataDeteccao, a.ValorRecebido, a.Mensagem))
            .ToListAsync();
        var episodios = ComparacaoClpCalculo.Episodios(anomalias, IntervaloEpisodioMin, inicio, fim);

        var pares = ComparacaoClpCalculo.Parear(episodios, alarmes, config, Curto);
        var catalogo = await _catalogo.ObterAsync(cliente);

        var idsClp = new List<string>();
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var a in alarmes)
        {
            var id = $"clp-{a.Codigo:00}-{a.Inicio:yyyyMMddHHmm}";
            for (var n = 2; !vistos.Add(id); n++)
                id = $"clp-{a.Codigo:00}-{a.Inicio:yyyyMMddHHmm}-{n}";
            idsClp.Add(id);
        }
        string IdIa(int i) => $"ia-{episodios[i].AnomaliaId}";

        var eventos = new List<(DateTime Inicio, int Ordem, object Evento)>();
        for (var c = 0; c < alarmes.Count; c++)
        {
            var a = alarmes[c];
            var meus = pares.Where(p => p.Clp == c).ToList();
            var codigo = config.Codigo(a.Codigo);
            eventos.Add((a.Inicio, 0, new EventoClpDto
            {
                Id = idsClp[c],
                Inicio = Texto(a.Inicio)!,
                Fim = Texto(a.Fim),
                Codigo = a.Codigo,
                Descricao = codigo?.Descricao ?? (a.Codigo == 0
                    ? "Alarme sem código (o CLP só publica o último código)"
                    : $"Código {a.Codigo:00} (fora da tabela do arquivo técnico)"),
                Tags = codigo?.Tags.ToList() ?? [],
                Pares = meus.Select(p => IdIa(p.Ia)).ToList(),
                // Vários pares: o da anomalia mais cedo (a maior antecedência da IA).
                DiferencaMin = meus.Count == 0 ? null : meus.Max(p => p.DiferencaMin)
            }));
        }

        for (var i = 0; i < episodios.Count; i++)
        {
            var e = episodios[i];
            var meus = pares.Where(p => p.Ia == i).ToList();
            var u = catalogo.Unidade(e.Tag);
            var limite = config.Limites.FirstOrDefault(l => string.Equals(Curto(l.Tag), Curto(e.Tag), StringComparison.OrdinalIgnoreCase));
            var aberto = (momento - e.Ultima).TotalMinutes <= IntervaloEpisodioMin;
            eventos.Add((e.Inicio, 1, new EventoIaDto
            {
                Id = IdIa(i),
                Inicio = Texto(e.Inicio)!,
                Fim = aberto ? null : Texto(ComparacaoClpCalculo.Minuto(e.Ultima)),
                AnomaliaId = e.AnomaliaId,
                Tag = e.Tag,
                Descricao = string.IsNullOrWhiteSpace(e.Mensagem) ? $"Anomalia na {Curto(e.Tag)}." : e.Mensagem.Trim(),
                Valor = Math.Round(u.Converter(e.Valor), 6),
                Unidade = string.IsNullOrWhiteSpace(u.Base) ? null : u.Base,
                LimiteClp = limite is null ? null : new LimiteClpDto(Math.Round(u.Converter(limite.Valor), 6), limite.Sentido),
                Pares = meus.Select(p => idsClp[p.Clp]).ToList(),
                // Vários pares: em relação ao primeiro alarme (o mais cedo) = a menor diferença.
                DiferencaMin = meus.Count == 0 ? null : meus.Min(p => p.DiferencaMin)
            }));
        }

        resposta.Eventos = eventos.OrderBy(x => x.Inicio).ThenBy(x => x.Ordem).Select(x => x.Evento).ToList();

        var difIa = episodios.Select((_, i) => pares.Where(p => p.Ia == i).Select(p => (int?)p.DiferencaMin).Min()).ToList();
        resposta.Resumo.AlarmesClp = alarmes.Count;
        resposta.Resumo.AnomaliasIa = episodios.Count;
        resposta.Resumo.IaAntes = difIa.Count(d => d > 0);
        resposta.Resumo.Juntos = difIa.Count(d => d == 0);
        resposta.Resumo.ClpAntes = difIa.Count(d => d < 0);
        resposta.Resumo.SoIa = difIa.Count(d => d is null);
        resposta.Resumo.SoClp = alarmes.Where((_, c) => pares.All(p => p.Clp != c)).Count();
        return resposta;
    }

    /// <summary>Período sem leitura: série vazia com aviso. Falha de transporte sobe (o controller devolve 502).</summary>
    private List<(DateTime, double)> LerSerie(string cliente, string tag, DateTime de, DateTime ate, List<string> avisos)
    {
        try
        {
            return _historico.BuscarHistoricoPorPeriodo(cliente, tag, de, ate)
                .Select(l => (l.DataHora, (double)l.Valor))
                .ToList();
        }
        catch (Exception ex) when (!FalhaDeTransporte(ex))
        {
            avisos.Add($"Sem leituras de {tag} no período; os alarmes do CLP podem estar incompletos ({ex.Message}).");
            return [];
        }
    }

    public static bool FalhaDeTransporte(Exception ex) =>
        ex is OperationCanceledException or HttpRequestException ||
        ex.InnerException is OperationCanceledException or HttpRequestException;

    private static string? Texto(DateTime? t) => t?.ToString(Formato, CultureInfo.InvariantCulture);

    private static bool SemTabela(Exception ex)
    {
        for (var atual = ex; atual is not null; atual = atual.InnerException)
            if (atual is SqliteException s && s.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
