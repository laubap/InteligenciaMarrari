using System.Collections.Concurrent;
using System.Globalization;

namespace IAApi.Services.AnomalyDetection.Orchestration;

/// <summary>
/// Situação do baseline por regime de uma tag com regime ativo, desde que a
/// API subiu.
/// </summary>
/// <param name="Aplicadas">Leituras em que o regime foi aplicado.</param>
/// <param name="NaoAplicadas">Leituras em que o regime não foi aplicado (caíram no perfil global).</param>
/// <param name="Falhas">Leituras em que a resolução do regime lançou exceção (também caíram no perfil global).</param>
/// <param name="UltimaLeitura">Hora da última leitura que passou pelo contador.</param>
/// <param name="UltimaAplicada">Se o regime foi aplicado na última leitura.</param>
/// <param name="UltimaQueda">Hora da última leitura sem regime (nula se nunca).</param>
/// <param name="UltimoMotivo">Motivo da última leitura sem regime.</param>
/// <param name="UltimoRegime">Valor do regime na última leitura sem regime, se conhecido.</param>
/// <param name="UltimaChave">Chave do regime combinado na última leitura sem regime, se houver.</param>
/// <param name="UltimasAmostras">Amostras do estado nas 24 h na última leitura sem regime.</param>
/// <param name="QuedasSeguidas">Leituras sem regime seguidas até a última (0 se a última aplicou).</param>
public sealed record RegimeBaselineSituacao(
    string ClienteId,
    string TagName,
    long Aplicadas,
    long NaoAplicadas,
    long Falhas,
    DateTime UltimaLeitura,
    bool UltimaAplicada,
    DateTime? UltimaQueda,
    string? UltimoMotivo,
    double? UltimoRegime,
    string? UltimaChave,
    int? UltimasAmostras,
    int QuedasSeguidas);

/// <summary>
/// Passo 0 (07/12): contadores em memória do baseline por regime, por cliente
/// e tag, para deixar visível quando uma tag com regime ativo cai no perfil
/// global (por exemplo, estado com menos amostras que o mínimo nas últimas
/// 24 h). Só conta tags com regime ativo; tags sem regime ou com regime
/// desativado não entram.
///
/// Só observa: é chamado depois de o baseline ser escolhido e não muda a
/// decisão. Singleton; zera quando a API reinicia.
/// </summary>
public sealed class RegimeBaselineContadores
{
    /// <summary>Motivo registrado quando a resolução do regime lança exceção.</summary>
    public const string MotivoFalha = "Falha ao resolver o regime operacional.";

    private readonly ConcurrentDictionary<(string Cliente, string Tag), Estado> _estados = new();

    /// <summary>Quando os contadores começaram (a API ligou). Horário local.</summary>
    public DateTime Desde { get; init; } = DateTime.Now;

    /// <summary>Leitura em que o regime foi aplicado.</summary>
    public RegimeBaselineSituacao RegistrarAplicado(
        string clienteId,
        string tagName,
        DateTime dataHoraLeitura) =>
        Atualizar(clienteId, tagName, dataHoraLeitura, estado =>
        {
            estado.Aplicadas++;
            estado.UltimaAplicada = true;
            estado.QuedasSeguidas = 0;
        });

    /// <summary>Leitura de tag com regime ativo em que o regime não foi aplicado.</summary>
    public RegimeBaselineSituacao RegistrarNaoAplicado(
        string clienteId,
        string tagName,
        DateTime dataHoraLeitura,
        string motivo,
        double? regime,
        string? chave,
        int amostras) =>
        Atualizar(clienteId, tagName, dataHoraLeitura, estado =>
        {
            estado.NaoAplicadas++;
            Queda(estado, dataHoraLeitura, motivo, regime, chave, amostras);
        });

    /// <summary>Leitura em que a resolução do regime lançou exceção.</summary>
    public RegimeBaselineSituacao RegistrarFalha(
        string clienteId,
        string tagName,
        DateTime dataHoraLeitura,
        string detalhe) =>
        Atualizar(clienteId, tagName, dataHoraLeitura, estado =>
        {
            estado.Falhas++;
            Queda(estado, dataHoraLeitura, $"{MotivoFalha} {detalhe}", null, null, null);
        });

    /// <summary>Fotografia dos contadores, ordenada por cliente e tag.</summary>
    public IReadOnlyList<RegimeBaselineSituacao> Situacoes() =>
        _estados
            .Select(par => par.Value.Fotografia(par.Key.Cliente, par.Key.Tag))
            .OrderBy(s => s.ClienteId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.TagName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Uma linha por situação, no formato do log.</summary>
    public static string Resumo(RegimeBaselineSituacao s) =>
        $"BASELINE POR REGIME RESUMO Cliente={s.ClienteId} Tag={s.TagName} " +
        $"aplicadas={s.Aplicadas} nao_aplicadas={s.NaoAplicadas} falhas={s.Falhas} " +
        $"quedas_seguidas={s.QuedasSeguidas} " +
        $"ultima_queda={(s.UltimaQueda is DateTime q ? q.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : "-")} " +
        $"ultimo_motivo={(s.UltimoMotivo is null ? "-" : $"\"{s.UltimoMotivo}\"")}";

    private static void Queda(
        Estado estado,
        DateTime dataHoraLeitura,
        string motivo,
        double? regime,
        string? chave,
        int? amostras)
    {
        estado.UltimaAplicada = false;
        estado.QuedasSeguidas++;
        estado.UltimaQueda = dataHoraLeitura;
        estado.UltimoMotivo = motivo;
        estado.UltimoRegime = regime;
        estado.UltimaChave = chave;
        estado.UltimasAmostras = amostras;
    }

    private RegimeBaselineSituacao Atualizar(
        string clienteId,
        string tagName,
        DateTime dataHoraLeitura,
        Action<Estado> mudar)
    {
        var estado = _estados.GetOrAdd((clienteId, tagName), _ => new Estado());
        lock (estado)
        {
            estado.UltimaLeitura = dataHoraLeitura;
            mudar(estado);
            return estado.Fotografia(clienteId, tagName);
        }
    }

    private sealed class Estado
    {
        public long Aplicadas;
        public long NaoAplicadas;
        public long Falhas;
        public DateTime UltimaLeitura;
        public bool UltimaAplicada;
        public DateTime? UltimaQueda;
        public string? UltimoMotivo;
        public double? UltimoRegime;
        public string? UltimaChave;
        public int? UltimasAmostras;
        public int QuedasSeguidas;

        public RegimeBaselineSituacao Fotografia(string clienteId, string tagName)
        {
            lock (this)
            {
                return new RegimeBaselineSituacao(
                    clienteId, tagName, Aplicadas, NaoAplicadas, Falhas, UltimaLeitura,
                    UltimaAplicada, UltimaQueda, UltimoMotivo, UltimoRegime, UltimaChave,
                    UltimasAmostras, QuedasSeguidas);
            }
        }
    }
}
