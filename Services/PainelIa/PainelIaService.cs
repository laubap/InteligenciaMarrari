using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.Unidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAApi.Services.PainelIa;

/// <summary>
/// Painel "Configuração da IA" (Docs/CONTRATO_TELAS_DEMO.md, B). Só lê as
/// opções em memória (as mesmas que os detectores usam) e contagens do banco.
/// Não chama o Bridge, não grava e a detecção não usa. Só entra o que a
/// detecção lê.
/// </summary>
public sealed class PainelIaService
{
    private readonly AppDbContext _context;
    private readonly AnomalyDetectionOptions _deteccao;
    private readonly IsolationForestOptions _isolationForest;
    private readonly IsolationForestPersistenceService _modelos;
    private readonly RegrasTagChaves _chaves;
    private readonly HistoricoCausalOptions _historicoCausal;
    private readonly RegimeCombinadoOptions _regimeCombinado;
    private readonly IConfiguration _configuration;

    public PainelIaService(
        AppDbContext context,
        IOptions<AnomalyDetectionOptions> deteccao,
        IOptions<IsolationForestOptions> isolationForest,
        IsolationForestPersistenceService modelos,
        RegrasTagChaves chaves,
        IOptions<HistoricoCausalOptions> historicoCausal,
        IOptions<RegimeCombinadoOptions> regimeCombinado,
        IConfiguration configuration)
    {
        _context = context;
        _deteccao = deteccao.Value;
        _isolationForest = isolationForest.Value;
        _modelos = modelos;
        _chaves = chaves;
        _historicoCausal = historicoCausal.Value;
        _regimeCombinado = regimeCombinado.Value;
        _configuration = configuration;
    }

    public async Task<global::PainelIa> ObterAsync(string clienteId, DateTime? agora = null)
    {
        var cliente = await ClienteBanco.ResolverAsync(_context, clienteId);
        var configuracoes = await _context.TagsIaConfig.AsNoTracking().Where(t => t.ClienteId == cliente && t.IaAtiva).ToListAsync();
        var monitoradas = configuracoes.Select(t => t.TagName).ToHashSet(StringComparer.Ordinal);
        var perfis = await _context.PerfisIa.AsNoTracking().Where(p => p.ClienteId == cliente).Select(p => p.TagName).ToListAsync();
        var regimes = await _context.TagsRegimesOperacionaisIa.AsNoTracking()
            .Where(r => r.ClienteId == cliente && r.Ativo).Select(r => r.TagName).ToListAsync();
        var relacoes = await _context.TagsRelacoesIa.AsNoTracking()
            .Where(r => r.ClienteId == cliente && r.Ativo).Select(r => r.TagName).ToListAsync();

        var detectores = DetectoresDaMedia(monitoradas.Count(t => _modelos.ModeloExiste(cliente, t)));
        detectores.AddRange(await DetectoresDeRegraAsync(cliente, relacoes.Distinct().Count()));

        return new global::PainelIa
        {
            ClienteId = cliente,
            GeradoEm = agora ?? DateTime.Now,
            Resumo = new ResumoPainelIa
            {
                TagsMonitoradas = monitoradas.Count,
                TagsComPerfil = perfis.Count(monitoradas.Contains),
                TagsComRegime = regimes.Count(monitoradas.Contains),
                TagsSomenteRegras = configuracoes.Count(t => t.SomenteEvidenciaIndependente),
                RelacoesAtivas = relacoes.Count,
                DetectoresLigados = detectores.Count(d => d.Ligado),
                DetectoresTotal = detectores.Count
            },
            Chaves =
            [
                new("historicoCausal", "Histórico causal", _historicoCausal.Habilitado,
                    "A IA compara cada leitura só com o que veio antes dela."),
                new("regimeCombinado", "Regime combinado", _regimeCombinado.Habilitado,
                    "O normal pode depender de mais de um equipamento ao mesmo tempo (por exemplo, uma bomba ligada e a outra parada).")
            ],
            Detectores = detectores,
            Decisao =
            [
                new("ensembleThreshold", "Nota para anomalia", "limite", _deteccao.EnsembleThreshold, "de 100",
                    $"{N(_deteccao.EnsembleThreshold)} de 100",
                    "A média ponderada dos detectores do grupo média precisa chegar a esta nota. Detector que não se aplica à tag sai da conta e o peso dele é redistribuído."),
                new("regraConfirma", "Regra confirma sozinha", "chave", true, "", "Sim",
                    "Um detector do grupo regra que confirma já é anomalia, com nota 100, mesmo com a média baixa."),
                Janela("horasHistorico", "Histórico usado", HorasHistorico(), "h", "Quanto do passado é buscado a cada leitura."),
                Janela("intervaloMonitor", "Intervalo de análise", MonitoramentoTagsService.IntervaloMinutos, "min",
                    "Pausa entre uma rodada de análise e a próxima.")
            ]
        };
    }

    private List<DetectorPainelIa> DetectoresDaMedia(int tagsComModelo)
    {
        var o = _deteccao;
        var f = _isolationForest;
        var soma = o.ZScoreWeight + o.MadWeight + o.EwmaWeight + o.RateOfChangeWeight + o.PersistenceWeight + o.LevelShiftWeight + f.Weight;
        DetectorPainelIa Media(string id, string nome, double peso, string descricao, params ParametroPainelIa[] parametros) => new()
        {
            Id = id, Nome = nome, Grupo = "media", Ligado = true, Descricao = descricao, Peso = peso,
            PesoPercentual = soma > 0 ? Math.Round(100 * peso / soma, 1) : 0, Parametros = [.. parametros]
        };

        var floresta = Media("isolationForest", "Isolation Forest", f.Weight,
            "Modelo que aprende o conjunto de leituras normais. Só participa nas tags com modelo treinado.",
            Limite("anomalyThreshold", "Limite", f.AnomalyThreshold, "", "A partir desta nota do modelo, a leitura é considerada diferente do normal."),
            Janela("featureWindowSize", "Janela", f.FeatureWindowSize, "leituras", "Leituras recentes que o modelo observa de cada vez."),
            Janela("minimumHistoryPoints", "Histórico mínimo", f.MinimumHistoryPoints, "leituras", "Com menos que isto, o modelo não é usado."));
        floresta.Ligado = tagsComModelo > 0;
        floresta.MotivoDesligado = tagsComModelo > 0 ? null : "sem_modelo_treinado";
        floresta.TagsComRegra = tagsComModelo;

        return
        [
            Media("zScore", "Z-Score", o.ZScoreWeight, "Mede quanto a leitura se afasta da média normal da tag.",
                Limite("zScoreThreshold", "Limite", o.ZScoreThreshold, "desvios", "A partir desta distância da média, o detector aponta anomalia.")),
            Media("mad", "Mediana e MAD", o.MadWeight,
                "Mede quanto a leitura se afasta da mediana do histórico. Picos isolados do passado atrapalham menos.",
                Limite("madThreshold", "Limite", o.MadThreshold, "desvios", "A partir desta distância da mediana, o detector aponta anomalia.")),
            Media("ewma", "EWMA", o.EwmaWeight, "Acompanha a média recente e percebe desvio pequeno que continua.",
                Limite("ewmaSigmaLimit", "Limite", o.EwmaSigmaLimit, "desvios", "A partir deste desvio da média recente, o detector aponta anomalia."),
                Limite("ewmaLambda", "Peso da leitura nova", o.EwmaLambda, "", "Quanto cada leitura nova pesa na média recente (de 0 a 1).")),
            Media("rateOfChange", "Taxa de variação", o.RateOfChangeWeight, "Percebe quando o valor muda rápido demais.",
                Limite("rateOfChangeThreshold", "Limite", o.RateOfChangeThreshold, "desvios",
                    "A partir desta diferença para a velocidade normal, o detector aponta anomalia.")),
            Media("persistence", "Persistência", o.PersistenceWeight, "Confirma que o desvio continua por várias leituras seguidas.",
                Janela("persistenceMinimumPoints", "Leituras seguidas", o.PersistenceMinimumPoints, "leituras", "Leituras fora do normal, uma atrás da outra, para confirmar."),
                Janela("persistenceMinimumMinutes", "Tempo mínimo", o.PersistenceMinimumMinutes, "min", "Tempo mínimo fora do normal para confirmar.")),
            Media("levelShift", "Mudança de patamar", o.LevelShiftWeight, "Percebe quando o sinal muda de nível e fica no nível novo.",
                Limite("levelShiftThreshold", "Limite", o.LevelShiftThreshold, "desvios", "Diferença mínima entre o nível antigo e o novo."),
                Limite("levelShiftMinimumConsistency", "Consistência", o.LevelShiftMinimumConsistency * 100, "%", "Parte das leituras recentes que precisa estar no nível novo."),
                Janela("levelShiftPreviousWindow", "Janela anterior", o.LevelShiftPreviousWindow, "leituras", "Leituras usadas como referência do nível antigo."),
                Janela("levelShiftRecentWindow", "Janela recente", o.LevelShiftRecentWindow, "leituras", "Leituras usadas para medir o nível novo.")),
            floresta
        ];
    }

    private async Task<List<DetectorPainelIa>> DetectoresDeRegraAsync(string cliente, int tagsComRelacao)
    {
        DetectorPainelIa Regra(string id, string nome, EvidenciaIndependenteOptions opcoes, int? tags, string descricao,
            params ParametroPainelIa[] parametros)
        {
            var ligado = opcoes.EstaHabilitadoPara(cliente);
            return new DetectorPainelIa
            {
                Id = id, Nome = nome, Grupo = "regra", Ligado = ligado,
                MotivoDesligado = ligado ? null : opcoes.Habilitado ? "cliente_fora_da_lista" : "chave_desligada",
                Descricao = descricao, TagsComRegra = tags, Parametros = [.. parametros]
            };
        }

        const string seVazia = " Vale quando a regra da tag não define outro valor.";
        var (c, v, b, r, f) = (_chaves.ContadorVida, _chaves.ValorCongelado, _chaves.BalancoMassa, _chaves.RelacaoTags, _chaves.FaixaValida);
        return
        [
            Regra("valorCongelado", "Valor congelado", v, null, "Percebe quando o valor para de mudar numa tag que costuma variar.",
                Janela("minimoMinutos", "Tempo parado", v.MinimoMinutos, "min", "Tempo com o mesmo valor para confirmar." + seVazia),
                Janela("minimoPontos", "Leituras iguais", v.MinimoPontos, "leituras", "Leituras iguais seguidas para confirmar." + seVazia),
                Janela("janelaAnteriorPontos", "Leituras anteriores", v.JanelaAnteriorPontos, "leituras", "Leituras de antes, usadas para ver se a tag variava." + seVazia),
                Limite("taxaMaximaPassosIguaisAntes", "Repetição aceita antes", v.TaxaMaximaPassosIguaisAntes * 100, "%", "Se a tag já repetia mais que isto, parar é normal e não avisa." + seVazia),
                Janela("minutosRepouso", "Repouso conhecido", v.MinutosRepouso, "min", "Valor em que a tag já ficou parada por este tempo é repouso normal (bomba parada, por exemplo)." + seVazia)),
            Regra("contadorVida", "Contador de vida", c,
                await _context.TagsContadoresVidaIa.CountAsync(x => x.ClienteId == cliente && x.Ativo),
                "Confere se o contador de vida do equipamento continua avançando no ritmo esperado.",
                Limite("toleranciaPercentualPadrao", "Tolerância", c.ToleranciaPercentualPadrao, "%", "Quanto o avanço pode ficar abaixo do esperado." + seVazia),
                Janela("janelaMinutosPadrao", "Janela", c.JanelaMinutosPadrao, "min", "O avanço é a média destes minutos." + seVazia)),
            Regra("estadoEquipamento", "Estado do equipamento", _chaves.EstadoEquipamento,
                await _context.TagsEstadosEquipamentoIa.CountAsync(x => x.ClienteId == cliente && x.Ativo),
                "Avisa quando o equipamento entra num estado cadastrado como anormal, como Falha."),
            Regra("faixaValida", "Faixa válida", f,
                await _context.TagsFaixasValidasIa.CountAsync(x => x.ClienteId == cliente && x.Ativo),
                "Avisa quando a leitura está no limite ou fora da escala do instrumento, sinal de falha do sensor.",
                Janela("retencaoMinutosPadrao", "Aviso depois", f.RetencaoMinutosPadrao, "min", "Tempo em que o aviso continua depois da última leitura inválida." + seVazia)),
            Regra("balancoMassa", "Balanço de massa", b,
                await _context.TagsBalancosMassaIa.CountAsync(x => x.ClienteId == cliente && x.Ativo),
                "Compara a variação do nível com o que entra e o que sai, para perceber vazamento ou erro de medição.",
                Janela("janelaMinutosPadrao", "Janela", b.JanelaMinutosPadrao, "min", "A diferença é a média destes minutos." + seVazia),
                Janela("persistenciaMinutosPadrao", "Confirmações", b.PersistenciaMinutosPadrao, "avaliações", "Avaliações seguidas com diferença para confirmar." + seVazia)),
            Regra("relacaoTags", "Relação entre tags", r, tagsComRelacao,
                "Calcula o valor esperado da tag a partir de outras e compara com o medido.",
                Janela("janelaMinutosPadrao", "Janela", r.JanelaMinutosPadrao, "min", "O desvio é a média destes minutos." + seVazia),
                Janela("persistenciaMinutosPadrao", "Confirmações", r.PersistenciaMinutosPadrao, "avaliações", "Avaliações seguidas fora da tolerância para confirmar." + seVazia))
        ];
    }

    // O mesmo padrão do BridgeHistoricoService.
    private int HorasHistorico() =>
        int.TryParse(_configuration["Bridge:HorasHistorico"], System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var horas) && horas > 0
            ? horas
            : 24;

    private static ParametroPainelIa Limite(string id, string nome, double valor, string unidade, string descricao) =>
        new(id, nome, "limite", valor, unidade, Texto(valor, unidade), descricao);

    private static ParametroPainelIa Janela(string id, string nome, double valor, string unidade, string descricao) =>
        new(id, nome, "janela", valor, unidade, Texto(valor, unidade), descricao);

    private static string Texto(double valor, string unidade) => unidade.Length == 0 ? N(valor) : $"{N(valor)} {unidade}";

    private static string N(double valor) => UnidadeTag.Numero(valor);
}
