using System.Globalization;
using System.Text;
using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Interpretation;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.Presentation;
using IAApi.Services.AnomalyDetection.Runtime;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace IAApi.Cp300OfflineReplay;

// Reproducao offline da deteccao univariada sobre o historico exportado do
// Bridge (CSV). Isolamento: SQLite em memoria, historico servido do CSV, sem
// Bridge, sem banco real, sem Isolation Forest, sem multivariado. Nao altera
// nenhum codigo de runtime: apenas instancia os servicos de producao.

/// <summary>Parametros de uma execucao.</summary>
public sealed record Cp300ReplayOptions
{
    /// <summary>CSV de entrada: ClienteId,TagName,DataHora,Valor.</summary>
    public required string CsvEntrada { get; init; }

    /// <summary>CSV de saida (uma linha por leitura e detector).</summary>
    public required string CsvSaida { get; init; }

    /// <summary>
    /// Instante T do treino "como em producao": o perfil e treinado com as
    /// leituras de [T - HorasHistorico, T). O replay comeca em T.
    /// Alternativa: TreinoInicio + TreinoFim (nao combinar os dois modos).
    /// </summary>
    public DateTime? InstanteTreino { get; init; }

    /// <summary>
    /// Treino por periodo: o perfil e treinado com as leituras de
    /// [TreinoInicio, TreinoFim). Exige TreinoFim; nao combina com InstanteTreino.
    /// </summary>
    public DateTime? TreinoInicio { get; init; }

    /// <summary>Fim (exclusivo) do treino por periodo.</summary>
    public DateTime? TreinoFim { get; init; }

    /// <summary>
    /// Inicio do replay no modo por periodo. Null = TreinoFim. Nao pode ser
    /// anterior a TreinoFim (o treino nunca ve o trecho reproduzido).
    /// </summary>
    public DateTime? InicioReplay { get; init; }

    /// <summary>
    /// Se false (padrao), o replay e recusado quando o rotulo TAG73 = 1 aparece
    /// no periodo de treino ou na parte anterior ao replay das janelas moveis
    /// usadas pelo baseline por regime. True forca a execucao (com aviso).
    /// </summary>
    public bool PermitirFalhaNoTreino { get; init; }

    /// <summary>appsettings.json de onde saem pesos, limiares e HorasHistorico.</summary>
    public required string AppSettingsPath { get; init; }

    /// <summary>Fim do replay (inclusivo). Null = ate a ultima leitura do CSV.</summary>
    public DateTime? FimReplay { get; init; }

    /// <summary>Cliente usado quando o CSV nao tem a coluna ClienteId.</summary>
    public string? ClienteId { get; init; }

    /// <summary>Tags a reproduzir. Null = todas do CSV, exceto rotulos TAG60-TAG81.</summary>
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>Substitui Bridge:HorasHistorico do appsettings (uso em testes).</summary>
    public int? HorasHistorico { get; init; }

    /// <summary>
    /// Se true, o historico servido a leitura t inclui o proprio ponto t.
    /// Padrao false: nao se sabe se o PSi4 ja devolve o minuto corrente.
    /// </summary>
    public bool HistoricoIncluiLeituraAtual { get; init; }

    /// <summary>
    /// Se true, a consulta por periodo (BuscarHistoricoPorPeriodo) devolve
    /// [inicio, fim), como o GET /historico?inicio&amp;fim do Bridge real
    /// (confirmado em 02/12/2026; BACKLOG 41). Padrao false: [inicio, fim],
    /// o comportamento historico do replay. Nao muda BuscarHistorico (horas).
    /// </summary>
    public bool HistoricoPeriodoFimExclusivo { get; init; }

    /// <summary>
    /// Liga Bridge:HistoricoPeriodoIncluiFim (BACKLOG 41.B) na fonte do replay,
    /// com a mesma funcao do BridgeHistoricoService: a consulta por periodo pede
    /// fim + 1 min e descarta o que passar de fim. Com
    /// --historico-periodo-fim-exclusivo, o periodo volta a ser [inicio, fim].
    /// Padrao false: fonte como antes.
    /// </summary>
    public bool HistoricoPeriodoIncluiFim { get; init; }

    /// <summary>
    /// BACKLOG 41.B: no fim do log, uma linha por tag com relacao entre tags ou
    /// balanco de massa: avaliadas, nao avaliaveis e ultimo motivo (os mesmos
    /// contadores da API). Padrao false: log como antes.
    /// </summary>
    public bool ContadoresRelacaoBalanco { get; init; }

    /// <summary>
    /// Liga AnomalyDetection:RegimeOperacional:IncluirMinutoDaLeitura (correcao A
    /// da tarefa 41) no provider de regime da producao e do detalhamento.
    /// Padrao false: provider construido exatamente como antes.
    /// </summary>
    public bool RegimeIncluiMinutoDaLeitura { get; init; }

    /// <summary>
    /// Liga a chave AnomalyDetection:HistoricoCausal (P31) na preparacao de
    /// producao e na do detalhamento, com a tolerancia padrao. Sem
    /// --historico-inclui-atual o CSV ja serve so pontos anteriores a leitura,
    /// entao o recorte nao remove nada e a saida deve ser identica.
    /// </summary>
    public bool HistoricoCausal { get; init; }

    /// <summary>
    /// Baseline por regime operacional: tag analisada -> tag de regime (estado).
    /// Null ou vazio = sem regime (comportamento anterior). Cada par vira uma
    /// linha em TagsRegimesOperacionaisIa do SQLite em memoria, com os valores
    /// padrao do modelo (Lag 0, tolerancia 2 min, ToleranciaEstado 0,001,
    /// minimo 30 amostras). Rotulos TAG60-TAG81 sao sempre recusados.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Regimes { get; init; }

    /// <summary>
    /// RC-10: liga AnomalyDetection:RegimeCombinado:Habilitado no provider do
    /// replay. So com ela o valor de <see cref="Regimes"/> pode ter varios
    /// componentes ("TAG42+TAG43+TAG46"), <see cref="MapasRegime"/> pode ser
    /// usado e a coluna chave_regime e gravada. False (padrao) = saida igual a
    /// de antes, byte a byte.
    /// </summary>
    public bool RegimeCombinado { get; init; }

    /// <summary>
    /// RC-10: tag de regime -> mapa de estados (sintaxe de
    /// OperationalRegimeStateMap, ex.: "2:2;*:0"). Vale para aquela tag de
    /// regime em todas as configuracoes. Exige <see cref="RegimeCombinado"/>.
    /// </summary>
    public IReadOnlyDictionary<string, string>? MapasRegime { get; init; }

    /// <summary>
    /// BACKLOG 33.C (passo 2): registra o ValorCongeladoDetector (evidencia
    /// independente, "OU" com a media) no ensemble de producao e no de
    /// detalhamento, com a chave ligada so para o cliente do CSV e os
    /// parametros padrao. False (padrao) = saida igual a de antes, byte a byte.
    /// </summary>
    public bool DetectorValorCongelado { get; init; }

    /// <summary>
    /// BACKLOG 43 (A3): registra o EstadoEquipamentoDetector (evidencia
    /// independente, "OU" com a media) nos dois ensembles, com a chave
    /// AnomalyDetection:EstadoEquipamento ligada so para o cliente do CSV. Os
    /// estados de cada tag vem do arquivo de --regras. False (padrao) = saida
    /// igual a de antes, byte a byte.
    /// </summary>
    public bool DetectorEstado { get; init; }

    /// <summary>
    /// BACKLOG 43 (A4): registra o FaixaValidaDetector (evidencia independente,
    /// "OU" com a media) nos dois ensembles, depois do estado, com a chave
    /// AnomalyDetection:FaixaValida ligada so para o cliente do CSV (retencao
    /// padrao 0, decisao 4). A escala de cada tag vem do arquivo de --regras.
    /// False (padrao) = saida igual a de antes, byte a byte.
    /// </summary>
    public bool DetectorFaixa { get; init; }

    /// <summary>
    /// BACKLOG 43 (A2): registra o ContadorVidaDetector (evidencia independente,
    /// "OU" com a media) nos dois ensembles, depois da faixa, com a chave
    /// AnomalyDetection:ContadorVida ligada so para o cliente do CSV (tolerancia
    /// e janela padrao da chave). O contador de cada tag vem do arquivo de
    /// --regras. False (padrao) = saida igual a de antes, byte a byte.
    /// </summary>
    public bool DetectorContadorVida { get; init; }

    /// <summary>
    /// BACKLOG 44: registra o BalancoMassaDetector (evidencia independente,
    /// "OU" com a media) nos dois ensembles, depois do contador, com a chave
    /// AnomalyDetection:BalancoMassa ligada so para o cliente do CSV (janela e
    /// persistencia padrao da chave). O balanco de cada nivel vem do arquivo de
    /// --regras; as vazoes vem do historico do CSV ate a hora da leitura.
    /// False (padrao) = saida igual a de antes, byte a byte.
    /// </summary>
    public bool DetectorBalanco { get; init; }

    /// <summary>
    /// BACKLOG 45: registra o RelacaoTagsDetector (evidencia independente,
    /// "OU" com a media) nos dois ensembles, depois do balanco, com a chave
    /// AnomalyDetection:RelacaoTags ligada so para o cliente do CSV (janela,
    /// persistencia e tolerancia da condicao padrao da chave). As relacoes de
    /// cada tag prevista vem do arquivo de --regras; as entradas e as tags da
    /// condicao vem do historico do CSV ate a hora da leitura.
    /// False (padrao) = saida igual a de antes, byte a byte.
    /// </summary>
    public bool DetectorRelacao { get; init; }

    /// <summary>
    /// BACKLOG 43: tag -> TipoRepresentacao, gravado como TagContextoIa no banco
    /// em memoria (como o cadastro do cliente). A producao e o detalhamento leem
    /// o tipo dali. Vazio (padrao) = sem TagContextoIa, tipo vazio, saida
    /// igual a de antes.
    /// </summary>
    public IReadOnlyDictionary<string, string>? TiposRepresentacao { get; init; }

    /// <summary>
    /// BACKLOG 27.1: JSON de perfis no formato Q3 (ver <see cref="Cp300Perfis"/>).
    /// Substitui so o treino: as linhas do arquivo entram no PerfisIa em
    /// memoria. Nao combina com InstanteTreino/TreinoInicio/TreinoFim e exige
    /// InicioReplay. Null (padrao) = treino de sempre, saida igual a de antes.
    /// </summary>
    public string? PerfisPath { get; init; }

    /// <summary>
    /// BACKLOG 43: mais arquivos de perfis (--perfis repetido), unidos ao de
    /// <see cref="PerfisPath"/>. Uma tag em mais de um arquivo e recusada.
    /// Vazio = comportamento anterior.
    /// </summary>
    public IReadOnlyList<string>? PerfisAdicionais { get; init; }

    /// <summary>
    /// BACKLOG 43 (--regras): arquivo JSON de cadastro das regras por tag
    /// (mesmo formato e mesmo leitor do subcomando cadastrar-regras), carregado
    /// no banco em memoria. So e lido pela deteccao com a chave da regra
    /// ligada; sem chave ligada, a saida nao muda.
    /// </summary>
    public string? RegrasPath { get; init; }

    /// <summary>Destino das mensagens da ferramenta (nao do runtime).</summary>
    public TextWriter? Log { get; init; }
}

public sealed record Cp300ReplaySummary(
    int TagsReproduzidas,
    int Leituras,
    int AnomaliasPredictionService,
    int LeiturasComErro,
    int Divergencias,
    IReadOnlyList<string> TagsIgnoradas,
    int HorasHistorico,
    int ValoresDescartados)
{
    /// <summary>Periodo de treino efetivo: [TreinoInicio, TreinoFim).</summary>
    public DateTime TreinoInicio { get; init; }

    public DateTime TreinoFim { get; init; }

    /// <summary>True so no modo --treino-ate com --historico-inclui-atual (o ponto T entra no treino).</summary>
    public bool TreinoIncluiFim { get; init; }

    public DateTime InicioReplay { get; init; }

    /// <summary>Pontos de treino por tag (antes da limpeza IQR).</summary>
    public IReadOnlyDictionary<string, int> PontosTreino { get; init; } = new Dictionary<string, int>();

    /// <summary>Minutos com TAG73 = 1 no treino; null se o CSV nao tem TAG73.</summary>
    public int? MinutosFalhaNoTreino { get; init; }

    /// <summary>
    /// Minutos com TAG73 = 1 na parte anterior ao replay das janelas moveis do
    /// regime ([InicioReplay - HorasHistorico, InicioReplay)); null sem --regime ou sem TAG73.
    /// </summary>
    public int? MinutosFalhaNaJanelaDoRegime { get; init; }

    /// <summary>BACKLOG 27.1: arquivo de --perfis (caminho completo); null sem a opcao.</summary>
    public string? PerfisArquivo { get; init; }

    /// <summary>SHA-256 (hex maiusculo) do arquivo de --perfis; null sem a opcao.</summary>
    public string? PerfisSha256 { get; init; }
}

public static class Cp300Replay
{
    public const string TipoTagPadrao = "";

    public static readonly string[] Colunas =
    [
        "data_hora", "cliente", "tag", "valor",
        "detector", "aplicavel", "participou", "motivo_nao_aplicavel",
        "nota_detector", "peso", "contribuicao",
        "nota_final", "limiar", "decisao_ensemble", "decisao_final",
        "tipo_tag", "confianca_tipo", "roteamento_por_tipo",
        "deadband", "origem_deadband", "confianca_deadband", "origem_baseline",
        "media", "desvio", "pontos_historico",
        "entrada_invalida", "motivo_entrada_invalida", "erro", "conferencia",
        "valor_regime", "motivo_baseline"
    ];

    /// <summary>Coluna extra gravada so com --regime-combinado (RC-10).</summary>
    public const string ColunaChaveRegime = "chave_regime";

    /// <summary>
    /// Colunas da saida: <see cref="Colunas"/> sem --regime-combinado (formato
    /// anterior, inalterado); com a opcao, mais <see cref="ColunaChaveRegime"/> no fim.
    /// </summary>
    public static IReadOnlyList<string> ColunasDaSaida(bool regimeCombinado) =>
        regimeCombinado ? [.. Colunas, ColunaChaveRegime] : Colunas;

    /// <summary>Separador dos componentes do regime combinado em --regime.</summary>
    public const char SeparadorComponentes = '+';

    /// <summary>
    /// Converte "TAGx=TAGy" (uma ou mais entradas; cada uma pode ter varios
    /// pares separados por virgula) em tag analisada -> tag de regime.
    /// Com <paramref name="regimeCombinado"/>, TAGy pode ter varios componentes
    /// ("TAG42+TAG43+TAG46"); o valor guardado e "TAG42+TAG43+TAG46" (sem espacos).
    /// Sem a opcao, '+' e recusado.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseRegimes(
        IEnumerable<string> entradas, bool regimeCombinado = false)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entrada in entradas)
        {
            foreach (var par in entrada.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var partes = par.Split('=', StringSplitOptions.TrimEntries);
                if (partes.Length != 2 || partes[0].Length == 0 || partes[1].Length == 0)
                    throw new ArgumentException($"--regime invalido: '{par}'. Formato: TAGx=TAGy");
                var regime = partes[1];
                if (regime.Contains(SeparadorComponentes))
                {
                    if (!regimeCombinado)
                        throw new ArgumentException(
                            $"--regime '{par}': '+' (varios componentes) exige --regime-combinado.");
                    var componentes = regime.Split(SeparadorComponentes, StringSplitOptions.TrimEntries);
                    if (componentes.Any(c => c.Length == 0))
                        throw new ArgumentException(
                            $"--regime invalido: '{par}'. Formato: TAGx=TAGa+TAGb+TAGc");
                    regime = string.Join(SeparadorComponentes, componentes);
                }

                if (!result.TryAdd(partes[0], regime))
                    throw new ArgumentException($"--regime repetido para {partes[0]}.");
            }
        }

        return result;
    }

    /// <summary>
    /// Converte "TAGy=mapa" (uma por entrada; o mapa usa ';' e ':', ex.:
    /// "TAG42=2:2;*:0") em tag de regime -> mapa canonico. Sintaxe do mapa
    /// conferida por OperationalRegimeStateMap.Parse.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseRegimeMapas(IEnumerable<string> entradas)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entrada in entradas)
        {
            var i = entrada.IndexOf('=');
            var tag = i < 0 ? "" : entrada[..i].Trim();
            var texto = i < 0 ? "" : entrada[(i + 1)..].Trim();
            if (tag.Length == 0 || texto.Length == 0)
                throw new ArgumentException($"--regime-mapa invalido: '{entrada}'. Formato: TAGy=2:2;*:0");
            OperationalRegimeStateMap mapa;
            try
            {
                mapa = OperationalRegimeStateMap.Parse(texto);
            }
            catch (FormatException ex)
            {
                throw new ArgumentException($"--regime-mapa {tag}: {ex.Message}", ex);
            }

            if (!result.TryAdd(tag, mapa.ToString()))
                throw new ArgumentException($"--regime-mapa repetido para {tag}.");
        }

        return result;
    }

    /// <summary>Componentes de um valor de <see cref="Cp300ReplayOptions.Regimes"/>, na ordem.</summary>
    internal static string[] Componentes(string regime) =>
        regime.Split(SeparadorComponentes, StringSplitOptions.TrimEntries);

    /// <summary>
    /// Recusa rotulo do simulador como tag analisada ou em qualquer componente
    /// do regime, regime igual a propria tag, componente repetido, tag analisada
    /// fora do replay e componente ausente do CSV. Sem --regime-combinado,
    /// recusa '+' e --regime-mapa; com ela, recusa mapa de tag que nao e componente.
    /// Sem <paramref name="tags"/> e <paramref name="dataset"/> (subcomando
    /// cadastrar-regimes, RC-12), as duas checagens que dependem do CSV sao
    /// puladas; as demais, e a ordem delas, sao as mesmas.
    /// </summary>
    internal static void ValidateRegimes(
        IReadOnlyDictionary<string, string> regimes, IReadOnlyDictionary<string, string> mapas,
        bool regimeCombinado, IReadOnlyCollection<string>? tags, Cp300Dataset? dataset)
    {
        if (!regimeCombinado)
        {
            if (mapas.Count > 0)
                throw new ArgumentException("--regime-mapa exige --regime-combinado.");
            var combinado = regimes.FirstOrDefault(p => p.Value.Contains(SeparadorComponentes));
            if (combinado.Key is not null)
                throw new ArgumentException(
                    $"--regime {combinado.Key}={combinado.Value}: '+' (varios componentes) exige --regime-combinado.");
        }

        foreach (var (alvo, regime) in regimes)
        {
            var componentes = Componentes(regime);
            if (componentes.Any(c => c.Length == 0))
                throw new ArgumentException($"--regime invalido: '{alvo}={regime}'.");
            for (var k = 0; k < componentes.Length; k++)
            {
                var componente = componentes[k];
                var posicao = componentes.Length > 1 ? $" (componente {k + 1})" : "";
                if (IsLabelTag(componente))
                    throw new InvalidOperationException(
                        $"{componente}{posicao} e rotulo do simulador (TAG60-TAG81) e nunca pode ser tag de regime.");
            }

            if (IsLabelTag(alvo))
                throw new InvalidOperationException(
                    $"{alvo} e rotulo do simulador (TAG60-TAG81) e nunca pode ser entrada da IA.");
            if (componentes.Any(c => string.Equals(alvo, c, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"{alvo} nao pode ser tag de regime de si mesma.");
            if (componentes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != componentes.Length)
                throw new InvalidOperationException($"--regime {alvo}={regime}: componente repetido.");
            if (tags is not null && !tags.Contains(alvo, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException($"--regime: {alvo} nao esta entre as tags reproduzidas.");
            foreach (var componente in componentes)
            {
                if (dataset is not null && !dataset.Readings.ContainsKey(componente))
                    throw new InvalidOperationException($"--regime: tag de regime {componente} nao existe no CSV.");
            }
        }

        foreach (var (tag, texto) in mapas)
        {
            if (!OperationalRegimeStateMap.TryParse(texto, out _, out var erro))
                throw new ArgumentException($"--regime-mapa {tag}: {erro}");
            if (!regimes.Values.SelectMany(Componentes).Contains(tag, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"--regime-mapa {tag}: a tag nao e componente de nenhum --regime.");
        }
    }

    /// <summary>Nome da tag como aparece no CSV (o --regime nao diferencia caixa).</summary>
    private static string NomeNoCsv(Cp300Dataset dataset, string tag) =>
        dataset.Readings.Keys.First(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Monta as linhas de TagsRegimesOperacionaisIa (e, com o regime combinado,
    /// os componentes 2..N de TagsRegimesComponentesIa) de cada --regime, com os
    /// valores padrao do modelo. Usada pelo replay (banco em memoria) e pelo
    /// subcomando cadastrar-regimes (RC-12), para que as linhas gravadas no
    /// banco sejam as mesmas que o replay usa. Nao grava nada.
    /// Sem o regime combinado: so a linha principal, sem mapa (caminho atual).
    /// Com ele: componente 1 na linha principal (com MapaEstados), 2..N nos
    /// componentes (Ordem 2..N), como a configuracao alvo de §6.2.
    /// </summary>
    internal static List<(string Alvo, TagRegimeOperacionalIa Configuracao, List<TagRegimeComponenteIa> Extras)> MontarConfiguracoesRegime(
        string clienteId, IReadOnlyDictionary<string, string> regimes, IReadOnlyDictionary<string, string> mapas,
        bool regimeCombinado, Func<string, string> nomeAlvo, Func<string, string> nomeRegime)
    {
        var configuracoes = new List<(string Alvo, TagRegimeOperacionalIa Configuracao, List<TagRegimeComponenteIa> Extras)>();
        foreach (var (alvo, regime) in regimes)
        {
            var nome = nomeAlvo(alvo);
            if (!regimeCombinado)
            {
                configuracoes.Add((nome, new TagRegimeOperacionalIa
                {
                    ClienteId = clienteId, TagName = nome, TagRegime = nomeRegime(regime), Ativo = true
                }, []));
                continue;
            }

            var nomes = Componentes(regime).Select(nomeRegime).ToArray();
            var configuracao = new TagRegimeOperacionalIa
            {
                ClienteId = clienteId, TagName = nome, TagRegime = nomes[0], Ativo = true,
                MapaEstados = mapas.GetValueOrDefault(nomes[0])
            };
            var extras = nomes.Skip(1).Select((componente, k) => new TagRegimeComponenteIa
            {
                Ordem = k + 2, TagRegime = componente, MapaEstados = mapas.GetValueOrDefault(componente)
            }).ToList();
            configuracoes.Add((nome, configuracao, extras));
        }

        return configuracoes;
    }

    public static async Task<Cp300ReplaySummary> RunAsync(Cp300ReplayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var log = options.Log ?? TextWriter.Null;

        var (detectionOptions, horasHistorico) = LoadSettings(options);
        var dataset = Cp300Csv.Load(options.CsvEntrada, options.ClienteId);
        var tags = SelectTags(dataset, options.Tags);
        if (tags.Count == 0)
            throw new InvalidOperationException("Nenhuma tag para reproduzir.");

        // BACKLOG 27.1: --perfis troca o treino pelos perfis do arquivo.
        Cp300PerfisArquivo? perfisArquivo = null;
        var semPerfil = new List<string>();
        if (options.PerfisPath is not null)
        {
            perfisArquivo = Cp300Perfis.Ler(options.PerfisPath, dataset.ClienteId);
            // BACKLOG 43: --perfis repetido = uniao dos arquivos (sem tag repetida).
            if (options.PerfisAdicionais is { Count: > 0 } adicionais)
                perfisArquivo = Cp300Perfis.Unir(
                    [perfisArquivo, .. adicionais.Select(p => Cp300Perfis.Ler(p, dataset.ClienteId))]);
            tags = FiltrarTagsComPerfil(tags, perfisArquivo, options.Tags is { Count: > 0 }, semPerfil);
        }

        var regimes = options.Regimes ?? new Dictionary<string, string>();
        var mapas = options.MapasRegime ?? new Dictionary<string, string>();
        var regimeCombinado = options.RegimeCombinado;
        ValidateRegimes(regimes, mapas, regimeCombinado, tags, dataset);

        var clienteId = dataset.ClienteId;
        var periodo = ResolveTrainingPeriod(options, horasHistorico);
        var t0 = periodo.InicioReplay;
        var fim = options.FimReplay ?? dataset.Readings.Values.Max(r => r[^1].DataHora);
        if (fim < t0)
            throw new InvalidOperationException("O fim do replay e anterior ao inicio do replay.");

        log.WriteLine($"Cliente: {clienteId} | Tags: {tags.Count} | Janela: {horasHistorico} h");
        int? minutosFalhaTreino = null;
        if (perfisArquivo is not null)
        {
            log.WriteLine($"Perfis (--perfis): {perfisArquivo.Caminho} | SHA-256 {perfisArquivo.Sha256} | " +
                          $"{perfisArquivo.PorTag.Count} perfis no arquivo; treino nao executado | Replay: [{t0:O}, {fim:O}]");
            log.WriteLine("Trava TAG73 (treino): nao se aplica (--perfis; nenhum treino).");
        }
        else
        {
            log.WriteLine($"Treino ({periodo.Modo}): [{periodo.Inicio:O}, {periodo.Fim:O}{(periodo.IncluiFim ? "]" : ")")} " +
                          $"| Replay: [{t0:O}, {fim:O}]");

            // Trava do gabarito: nunca treinar sobre falha rotulada sem pedir.
            minutosFalhaTreino = CountLabelMinutes(dataset, periodo.Inicio, periodo.Fim, periodo.IncluiFim);
            CheckLabel(log, "treino", minutosFalhaTreino, periodo.Inicio, periodo.Fim, options.PermitirFalhaNoTreino);
        }

        int? minutosFalhaRegime = null;
        if (regimes.Count > 0)
        {
            // Producao: o baseline por regime e recalculado a cada leitura sobre o
            // historico movel [t - HorasHistorico, t). A parte anterior ao replay
            // dessas janelas e [InicioReplay - HorasHistorico, InicioReplay).
            var janelaInicio = t0.AddHours(-horasHistorico);
            log.WriteLine($"Regime: baseline movel de {horasHistorico} h (producao), independente do periodo de treino. " +
                          $"Primeira janela [{janelaInicio:O}, {t0:O}), ultima [{fim.AddHours(-horasHistorico):O}, {fim:O}); " +
                          $"dados anteriores ao replay usados: [{janelaInicio:O}, {t0:O}).");
            minutosFalhaRegime = CountLabelMinutes(dataset, janelaInicio, t0, inclusiveEnd: false);
            CheckLabel(log, "janela movel do regime (antes do replay)", minutosFalhaRegime,
                janelaInicio, t0, options.PermitirFalhaNoTreino);
            var noReplay = CountLabelMinutes(dataset, t0, fim, inclusiveEnd: true);
            if (noReplay is > 0)
                log.WriteLine($"Regime: {noReplay} min com TAG73 = 1 dentro do replay entrarao nas janelas moveis " +
                              "das leituras seguintes (comportamento de producao; e o cenario em teste).");
        }
        log.WriteLine($"Pesos (appsettings): Z={detectionOptions.ZScoreWeight} MAD={detectionOptions.MadWeight} " +
                      $"EWMA={detectionOptions.EwmaWeight} RoC={detectionOptions.RateOfChangeWeight} " +
                      $"Persist={detectionOptions.PersistenceWeight} LevelShift={detectionOptions.LevelShiftWeight} " +
                      $"Limiar={detectionOptions.EnsembleThreshold} | Isolation Forest: desligado");

        // Linha so com a opcao ligada: sem ela, o log fica identico ao de antes (Compare-Replay).
        if (options.HistoricoPeriodoFimExclusivo)
            log.WriteLine("Historico por periodo: fim exclusivo [inicio, fim), como o Bridge real (BACKLOG 41).");
        if (options.HistoricoPeriodoIncluiFim)
            log.WriteLine("Historico por periodo: Bridge:HistoricoPeriodoIncluiFim ligada (pede fim + 1 min, descarta o que passar de fim; BACKLOG 41.B).");
        if (options.RegimeIncluiMinutoDaLeitura)
            log.WriteLine("Regime: AnomalyDetection:RegimeOperacional:IncluirMinutoDaLeitura ligada (correcao A, BACKLOG 41).");
        var history = new CsvHistorySource(dataset.Readings, horasHistorico, options.HistoricoIncluiLeituraAtual,
            options.HistoricoPeriodoFimExclusivo, options.HistoricoPeriodoIncluiFim);

        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(dbOptions);
        await db.Database.EnsureCreatedAsync();

        // Sem TagContextoIa: o tipo fica no padrao de producao (vazio) e a
        // classificacao real decide o roteamento.
        foreach (var tag in tags)
            db.TagsIaConfig.Add(new TagIaConfig { ClienteId = clienteId, TagName = tag, IaAtiva = true });
        // BACKLOG 43 (--tipo-representacao): contexto da tag como no cadastro do cliente.
        var tiposNoReplay = GravarTiposRepresentacao(db, options.TiposRepresentacao, clienteId, tags, log);
        // Baseline por regime: mesma tabela lida por OperationalRegimeBaselineProvider
        // em producao, com os valores padrao do modelo.
        if (regimeCombinado)
            log.WriteLine("Regime combinado: ligado (AnomalyDetection:RegimeCombinado:Habilitado = true no replay; " +
                          "rotulos TAG60-TAG81 na lista de tags proibidas do cliente).");
        // BACKLOG 33.C: so com --detector-congelado (sem a opcao, nada muda).
        var valorCongelado = options.DetectorValorCongelado
            ? new ValorCongeladoOptions { Habilitado = true, ClientesHabilitados = [clienteId] }
            : null;
        if (valorCongelado is not null)
            log.WriteLine("Detector de valor congelado: ligado (AnomalyDetection:ValorCongelado:Habilitado = true no replay, " +
                          $"cliente {clienteId}; {valorCongelado.MinimoPontos} pontos, {valorCongelado.MinimoMinutos:G} min, " +
                          $"repouso {valorCongelado.MinutosRepouso:G} min).");
        // BACKLOG 43 (A3): so com --detector-estado (sem a opcao, nada muda).
        var estadoEquipamento = options.DetectorEstado
            ? new EstadoEquipamentoOptions { Habilitado = true, ClientesHabilitados = [clienteId] }
            : null;
        if (estadoEquipamento is not null)
            log.WriteLine("Detector de estado do equipamento: ligado (AnomalyDetection:EstadoEquipamento:Habilitado = true no replay, " +
                          $"cliente {clienteId}; estados de cada tag vem de --regras).");
        // BACKLOG 43 (A4): so com --detector-faixa (sem a opcao, nada muda).
        var faixaValida = options.DetectorFaixa
            ? new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [clienteId] }
            : null;
        if (faixaValida is not null)
            log.WriteLine("Detector de faixa valida: ligado (AnomalyDetection:FaixaValida:Habilitado = true no replay, " +
                          $"cliente {clienteId}; retencao padrao {faixaValida.RetencaoMinutosPadrao} min; escala de cada tag vem de --regras).");
        // BACKLOG 43 (A2): so com --detector-contador-vida (sem a opcao, nada muda).
        var contadorVida = options.DetectorContadorVida
            ? new ContadorVidaOptions { Habilitado = true, ClientesHabilitados = [clienteId] }
            : null;
        if (contadorVida is not null)
            log.WriteLine("Detector de contador de vida: ligado (AnomalyDetection:ContadorVida:Habilitado = true no replay, " +
                          $"cliente {clienteId}; tolerancia padrao {contadorVida.ToleranciaPercentualPadrao:G} %, " +
                          $"janela padrao {contadorVida.JanelaMinutosPadrao} min; contador de cada tag vem de --regras).");
        // BACKLOG 44: so com --detector-balanco (sem a opcao, nada muda).
        var balancoMassa = options.DetectorBalanco
            ? new BalancoMassaOptions { Habilitado = true, ClientesHabilitados = [clienteId] }
            : null;
        if (balancoMassa is not null)
            log.WriteLine("Detector de balanco de massa: ligado (AnomalyDetection:BalancoMassa:Habilitado = true no replay, " +
                          $"cliente {clienteId}; janela padrao {balancoMassa.JanelaMinutosPadrao} min, " +
                          $"persistencia padrao {balancoMassa.PersistenciaMinutosPadrao}; balanco de cada nivel vem de --regras).");
        // BACKLOG 45: so com --detector-relacao (sem a opcao, nada muda).
        var relacaoTags = options.DetectorRelacao
            ? new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [clienteId] }
            : null;
        if (relacaoTags is not null)
            log.WriteLine("Detector de relacao entre tags: ligado (AnomalyDetection:RelacaoTags:Habilitado = true no replay, " +
                          $"cliente {clienteId}; janela padrao {relacaoTags.JanelaMinutosPadrao} min, " +
                          $"persistencia padrao {relacaoTags.PersistenciaMinutosPadrao}, tolerancia da condicao " +
                          $"{relacaoTags.ToleranciaCondicao.ToString("G", CultureInfo.InvariantCulture)}; relacoes de cada tag vem de --regras).");
        var evidencias = new EvidenciasDeRegra(estadoEquipamento, faixaValida, contadorVida)
        {
            Balanco = balancoMassa,
            Relacao = relacaoTags
        };
        // RC-10: componente 1 na linha principal (com MapaEstados), 2..N na
        // tabela de componentes, como a configuracao alvo de §6.2. A montagem e
        // compartilhada com o subcomando cadastrar-regimes (RC-12).
        var configuracoes = MontarConfiguracoesRegime(
            clienteId, regimes, mapas, regimeCombinado,
            alvo => tags.First(t => string.Equals(t, alvo, StringComparison.OrdinalIgnoreCase)),
            tag => NomeNoCsv(dataset, tag));
        foreach (var (nomeAlvo, configuracao, extras) in configuracoes)
        {
            db.TagsRegimesOperacionaisIa.Add(configuracao);
            if (!regimeCombinado)
            {
                log.WriteLine($"Regime: {nomeAlvo} <- {configuracao.TagRegime}");
                continue;
            }

            string[] nomes = [configuracao.TagRegime, .. extras.Select(e => e.TagRegime)];
            log.WriteLine($"Regime: {nomeAlvo} <- {string.Join(SeparadorComponentes, nomes)}" +
                          $" | mapas: {string.Join(" ", nomes.Select(n => $"{n}={mapas.GetValueOrDefault(n) ?? "(sem)"}"))}");
            if (nomes.Length == 1 && configuracao.MapaEstados is not null)
                log.WriteLine($"AVISO Regime {nomeAlvo}: 1 componente; o runtime segue o caminho atual e ignora o mapa de {nomes[0]}.");
        }

        await db.SaveChangesAsync();
        if (configuracoes.Any(c => c.Extras.Count > 0))
        {
            foreach (var (_, configuracao, extras) in configuracoes)
            {
                foreach (var extra in extras)
                {
                    extra.ConfiguracaoId = configuracao.Id;
                    db.TagsRegimesComponentesIa.Add(extra);
                }
            }

            await db.SaveChangesAsync();
        }

        // BACKLOG 43: regras por tag do arquivo (--regras), com o mesmo leitor
        // e a mesma montagem do cadastrar-regras. Sem a opcao, nada muda.
        if (options.RegrasPath is not null)
            await CarregarRegrasAsync(db, options.RegrasPath, clienteId, tags, log);
        var regrasChaves = ChavesDasRegras(clienteId, valorCongelado, evidencias);

        // Treino com o PerfilTagService real. Modo --treino-ate: historico = ultimas
        // HorasHistorico horas antes de T (como em producao). Modo por periodo:
        // historico = [TreinoInicio, TreinoFim).
        var ignoradas = new List<string>();
        var treinadas = new List<string>();
        var pontosTreino = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (perfisArquivo is not null)
        {
            // BACKLOG 27.1: em vez do treino, os perfis do arquivo (copias com o
            // nome da tag do CSV) entram no PerfisIa em memoria. A deteccao le
            // dali do mesmo jeito que le o perfil treinado.
            foreach (var tag in tags)
                db.PerfisIa.Add(perfisArquivo.CopiaPara(tag, clienteId));
            await db.SaveChangesAsync();
            foreach (var tag in tags)
            {
                var perfil = perfisArquivo.Buscar(tag)!;
                treinadas.Add(tag);
                log.WriteLine($"Perfil {tag}: (arquivo) media={Fmt(perfil.Media)} desvio={Fmt(perfil.DesvioPadrao)} " +
                              $"deadband={Fmt(perfil.VariacaoMinimaRelevante)} confianca={Fmt(perfil.ConfiancaDeadband)} " +
                              $"usados={perfil.TotalRegistrosUsados} outliers={perfil.TotalOutliersRemovidos}");
            }

            foreach (var tag in semPerfil)
                ignoradas.Add($"{tag}: sem perfil em --perfis");
            foreach (var nome in perfisArquivo.PorTag.Keys.Where(k => !tags.Contains(k, StringComparer.OrdinalIgnoreCase))
                         .Order(StringComparer.Ordinal))
                log.WriteLine($"Perfis: {nome} esta no arquivo e fica fora do replay.");
        }
        else
        {
            IHistoricoService trainingHistory;
            if (periodo.PorPeriodo)
            {
                trainingHistory = new FixedWindowHistorySource(dataset.Readings, periodo.Inicio, periodo.Fim);
            }
            else
            {
                history.Clock = t0;
                trainingHistory = history;
            }

            var trainer = new PerfilTagService(trainingHistory, db, new HistoricoLimpezaService());
            foreach (var tag in tags)
            {
                var pontos = trainingHistory.BuscarHistorico(clienteId, tag, TipoTagPadrao).Count;
                pontosTreino[tag] = pontos;
                try
                {
                    var perfil = trainer.TreinarPerfil(clienteId, tag);
                    perfil.DataTreinamento = periodo.Fim;
                    await db.SaveChangesAsync();
                    treinadas.Add(tag);
                    log.WriteLine($"Perfil {tag}: pontos_treino={pontos} media={Fmt(perfil.Media)} desvio={Fmt(perfil.DesvioPadrao)} " +
                                  $"deadband={Fmt(perfil.VariacaoMinimaRelevante)} usados={perfil.TotalRegistrosUsados} " +
                                  $"outliers={perfil.TotalOutliersRemovidos}");
                }
                catch (Exception ex)
                {
                    ignoradas.Add($"{tag}: treino falhou ({ex.Message})");
                    log.WriteLine($"Perfil {tag}: pontos_treino={pontos} NAO treinado ({ex.Message})");
                }
            }
        }

        // Relatorio por regime: pontos da tag analisada em cada estado da tag de
        // regime, no periodo de treino e na primeira janela movel do regime.
        // Alinhamento simplificado (ultimo estado ate 2 min antes, lag 0, como os
        // padroes do modelo); a selecao real e feita pelo OperationalRegimeHistoryResolver.
        foreach (var (alvo, regime) in regimes)
        {
            var nomeAlvo = tags.First(t => string.Equals(t, alvo, StringComparison.OrdinalIgnoreCase));
            var componentes = Componentes(regime).Select(c => NomeNoCsv(dataset, c)).ToArray();
            if (componentes.Length > 1)
            {
                // RC-10: cobertura por chave de regime (so com --regime-combinado).
                var descricao = string.Join(SeparadorComponentes, componentes);
                log.WriteLine($"Regime {nomeAlvo} <- {descricao}, pontos por chave no treino: " +
                              FormatKeyCounts(dataset, nomeAlvo, componentes, mapas, periodo.Inicio, periodo.Fim));
                log.WriteLine($"Regime {nomeAlvo} <- {descricao}, pontos por chave na primeira janela movel: " +
                              FormatKeyCounts(dataset, nomeAlvo, componentes, mapas, t0.AddHours(-horasHistorico), t0));
                continue;
            }

            var nomeRegime = componentes[0];
            log.WriteLine($"Regime {nomeAlvo} <- {nomeRegime}, pontos por estado no treino: " +
                          FormatStateCounts(dataset, nomeAlvo, nomeRegime, periodo.Inicio, periodo.Fim));
            log.WriteLine($"Regime {nomeAlvo} <- {nomeRegime}, pontos por estado na primeira janela movel: " +
                          FormatStateCounts(dataset, nomeAlvo, nomeRegime, t0.AddHours(-horasHistorico), t0));
        }

        var regimeCombinadoCliente = regimeCombinado ? clienteId : null;
        // BACKLOG 41.B: os contadores da API, sem linha por leitura (resumo no fim, com a opcao).
        var contadoresRegras = new AvaliacaoRegrasSeriesContadores { LogarCadaAvaliacao = false };
        var production = BuildPredictionService(db, history, detectionOptions, regimes.Count > 0, options.HistoricoCausal,
            regimeCombinadoCliente, valorCongelado, evidencias, regrasChaves, options.RegimeIncluiMinutoDaLeitura,
            contadoresRegras);
        // Detalhamento: as mesmas regras que o PredictionService le.
        var detailContext = new PredictionContextLoader(db, new ProcessoAnaliseService(db), regrasChaves);
        // Detalhamento: mesmas classes de producao, instancias separadas, sobre
        // o mesmo DetectorInput. A decisao oficial continua vindo do PredictionService.
        var detailPreparation = BuildPreparation(db, history, regimes.Count > 0, options.HistoricoCausal,
            regimeCombinadoCliente, options.RegimeIncluiMinutoDaLeitura);
        var detailEnsemble = BuildEnsemble(detectionOptions, valorCongelado, evidencias);
        var detailSeries = new SeriesRegrasService(history, regrasChaves);
        var resolver = new TagBehaviorProfileResolver();

        var readings = treinadas
            .SelectMany(tag => dataset.Readings[tag]
                .Where(r => r.DataHora >= t0 && r.DataHora <= fim)
                .Select(r => (Tag: tag, Reading: r)))
            .OrderBy(x => x.Reading.DataHora)
            .ThenBy(x => x.Tag, StringComparer.Ordinal)
            .ToList();

        var leituras = 0;
        var anomalias = 0;
        var erros = 0;
        var divergencias = 0;

        var outputDir = Path.GetDirectoryName(Path.GetFullPath(options.CsvSaida));
        if (!string.IsNullOrEmpty(outputDir))
            Directory.CreateDirectory(outputDir);
        await using var writer = new StreamWriter(options.CsvSaida, false, new UTF8Encoding(true));
        await writer.WriteLineAsync(string.Join(',', ColunasDaSaida(regimeCombinado)));

        foreach (var (tag, reading) in readings)
        {
            leituras++;
            history.Clock = reading.DataHora;
            var request = new AnomaliaRequest
            {
                ClienteId = clienteId,
                TagName = tag,
                Valor = reading.Valor,
                DataHora = reading.DataHora
            };

            var row = new ReadingRow(reading.DataHora, clienteId, tag, reading.Valor, regimeCombinado);

            AnomaliaResponse? response = null;
            try
            {
                response = await production.Detectar(request);
                row.DecisaoFinal = response.EhAnomalia;
                if (response.EhAnomalia)
                    anomalias++;
            }
            catch (Exception ex)
            {
                row.Erro = "PredictionService: " + ex.Message;
            }

            try
            {
                var perfil = await db.PerfisIa.AsNoTracking()
                    .SingleAsync(p => p.ClienteId == clienteId && p.TagName == tag);
                var prepared = await detailPreparation.PrepararAsync(
                    request, perfil, tiposNoReplay.GetValueOrDefault(tag) ?? TipoTagPadrao, reading.DataHora);
                prepared.EntradaDetector.Regras = detailSeries.Completar(
                    detailContext.CarregarRegras(clienteId, tag), clienteId, tag, reading.DataHora);
                FillDetail(row, prepared, detailEnsemble, resolver);
            }
            catch (Exception ex)
            {
                row.Erro = row.Erro is null
                    ? "Detalhamento: " + ex.Message
                    : row.Erro + " | Detalhamento: " + ex.Message;
            }

            row.Conferencia = Check(row, response);
            if (row.Erro is not null)
                erros++;
            if (row.Conferencia.StartsWith("divergente", StringComparison.Ordinal))
                divergencias++;

            foreach (var line in row.ToCsvLines())
                await writer.WriteLineAsync(line);
        }

        var summary = new Cp300ReplaySummary(treinadas.Count, leituras, anomalias, erros, divergencias,
            ignoradas, horasHistorico, dataset.DiscardedValues)
        {
            TreinoInicio = periodo.Inicio,
            TreinoFim = periodo.Fim,
            TreinoIncluiFim = periodo.IncluiFim,
            InicioReplay = t0,
            PontosTreino = pontosTreino,
            MinutosFalhaNoTreino = minutosFalhaTreino,
            MinutosFalhaNaJanelaDoRegime = minutosFalhaRegime,
            PerfisArquivo = perfisArquivo?.Caminho,
            PerfisSha256 = perfisArquivo?.Sha256
        };
        log.WriteLine($"Leituras: {leituras} | Anomalias: {anomalias} | Erros: {erros} | " +
                      $"Divergencias: {divergencias} | Valores descartados no CSV: {dataset.DiscardedValues}");
        if (options.ContadoresRelacaoBalanco)
        {
            var situacoes = contadoresRegras.Situacoes();
            if (situacoes.Count == 0)
                log.WriteLine("Contadores de relacao/balanco: nenhuma tag com relacao entre tags ou balanco de massa.");
            foreach (var situacao in situacoes)
                log.WriteLine(AvaliacaoRegrasSeriesContadores.Resumo(situacao));
        }
        return summary;
    }

    private static (AnomalyDetectionOptions Options, int Horas) LoadSettings(Cp300ReplayOptions options)
    {
        var path = Path.GetFullPath(options.AppSettingsPath);
        if (!File.Exists(path))
            throw new FileNotFoundException("appsettings nao encontrado.", path);

        // Somente as secoes de deteccao e a janela de historico sao lidas.
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(path, optional: false, reloadOnChange: false)
            .Build();

        var detection = new AnomalyDetectionOptions();
        configuration.GetSection("AnomalyDetection").Bind(detection);
        var validation = new AnomalyDetectionOptionsValidator().Validate(null, detection);
        if (validation.Failed)
            throw new InvalidOperationException("AnomalyDetection invalido: " + validation.FailureMessage);

        // Mesma regra de BridgeHistoricoService.BuscarHistorico.
        var horas = options.HorasHistorico;
        if (horas is null)
        {
            var texto = configuration["Bridge:HorasHistorico"] ?? "24";
            horas = int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out var h) && h > 0
                ? h
                : 24;
        }
        else if (horas <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options.HorasHistorico));
        }

        return (detection, horas.Value);
    }

    /// <summary>Tag de gabarito "anomalia ativa" do simulador CP300.</summary>
    public const string LabelActiveTag = "TAG73";

    private sealed record TrainingPeriod(
        DateTime Inicio, DateTime Fim, bool IncluiFim, DateTime InicioReplay, bool PorPeriodo)
    {
        public string Modo => PorPeriodo ? "periodo escolhido" : "ultimas horas antes de --treino-ate";
    }

    private static TrainingPeriod ResolveTrainingPeriod(Cp300ReplayOptions options, int horasHistorico)
    {
        if (options.PerfisPath is not null)
        {
            // BACKLOG 27.1: sem treino. O "periodo" fica vazio em InicioReplay.
            if (options.InstanteTreino is not null || options.TreinoInicio is not null || options.TreinoFim is not null)
                throw new ArgumentException(
                    "--perfis substitui o treino: nao combina com --treino-ate nem com --treino-inicio/--treino-fim.");
            if (options.InicioReplay is not DateTime inicioReplay)
                throw new ArgumentException("--perfis exige --inicio (sem treino, nao ha de onde tirar o inicio do replay).");
            return new TrainingPeriod(inicioReplay, inicioReplay, false, inicioReplay, false);
        }

        var porPeriodo = options.TreinoInicio is not null || options.TreinoFim is not null;
        if (porPeriodo)
        {
            if (options.InstanteTreino is not null)
                throw new ArgumentException("Use --treino-ate OU --treino-inicio/--treino-fim, nao os dois.");
            if (options.TreinoInicio is not DateTime inicio || options.TreinoFim is not DateTime fimTreino)
                throw new ArgumentException("--treino-inicio e --treino-fim devem ser informados juntos.");
            if (fimTreino <= inicio)
                throw new ArgumentException("--treino-fim deve ser posterior a --treino-inicio.");
            var inicioReplay = options.InicioReplay ?? fimTreino;
            if (inicioReplay < fimTreino)
                throw new ArgumentException("--inicio nao pode ser anterior a --treino-fim (o treino veria o replay).");
            return new TrainingPeriod(inicio, fimTreino, false, inicioReplay, true);
        }

        if (options.InstanteTreino is not DateTime t0)
            throw new ArgumentException("Informe --treino-ate ou --treino-inicio/--treino-fim.");
        if (options.InicioReplay is not null)
            throw new ArgumentException("--inicio so vale com --treino-inicio/--treino-fim; com --treino-ate o replay comeca em T.");
        // Mesmo recorte de CsvHistorySource.BuscarHistorico com Clock = T.
        return new TrainingPeriod(t0.AddHours(-horasHistorico), t0, options.HistoricoIncluiLeituraAtual, t0, false);
    }

    /// <summary>Minutos com TAG73 = 1 no intervalo; null se o CSV nao tem TAG73.</summary>
    internal static int? CountLabelMinutes(Cp300Dataset dataset, DateTime inicio, DateTime fim, bool inclusiveEnd)
    {
        var key = dataset.Readings.Keys.FirstOrDefault(
            k => string.Equals(k, LabelActiveTag, StringComparison.OrdinalIgnoreCase));
        if (key is null)
            return null;

        return dataset.Readings[key].Count(r =>
            r.DataHora >= inicio && (inclusiveEnd ? r.DataHora <= fim : r.DataHora < fim) && r.Valor >= 0.5f);
    }

    internal static void CheckLabel(TextWriter log, string onde, int? minutos, DateTime inicio, DateTime fim, bool permitir)
    {
        if (minutos is null)
        {
            log.WriteLine($"Trava TAG73 ({onde}): TAG73 ausente no CSV, nao verificada.");
            return;
        }

        if (minutos == 0)
        {
            log.WriteLine($"Trava TAG73 ({onde}): 0 min com TAG73 = 1 em [{inicio:O}, {fim:O}).");
            return;
        }

        var mensagem = $"{minutos} min com TAG73 = 1 (falha rotulada) em [{inicio:O}, {fim:O}) ({onde}).";
        if (!permitir)
            throw new InvalidOperationException(
                $"Treino recusado: {mensagem} Escolha outro periodo ou use --permitir-falha-no-treino.");
        log.WriteLine($"AVISO Trava TAG73 ({onde}): {mensagem} Forcado por --permitir-falha-no-treino.");
    }

    private static string FormatStateCounts(
        Cp300Dataset dataset, string alvo, string regime, DateTime inicio, DateTime fim)
    {
        var estados = dataset.Readings[regime];
        var contagem = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var semEstado = 0;
        var j = 0;
        foreach (var leitura in dataset.Readings[alvo])
        {
            if (leitura.DataHora < inicio || leitura.DataHora >= fim)
                continue;
            while (j + 1 < estados.Length && estados[j + 1].DataHora <= leitura.DataHora)
                j++;
            if (estados.Length == 0 || estados[j].DataHora > leitura.DataHora ||
                (leitura.DataHora - estados[j].DataHora).TotalMinutes > 2)
            {
                semEstado++;
                continue;
            }

            var chave = Fmt(estados[j].Valor);
            contagem[chave] = contagem.GetValueOrDefault(chave) + 1;
        }

        var partes = contagem.Select(p => $"{p.Key}={p.Value}").ToList();
        if (semEstado > 0)
            partes.Add($"sem_estado={semEstado}");
        return partes.Count == 0 ? "nenhum ponto" : string.Join(' ', partes);
    }

    /// <summary>
    /// RC-10: pontos da tag analisada por chave de regime (formato de
    /// OperationalRegimeKey, valores mapeados) e valores fora do mapa por
    /// componente. Mesmo alinhamento simplificado de FormatStateCounts (ultimo
    /// estado ate 2 min antes, lag 0) e ToleranciaEstado padrao do modelo; a
    /// selecao real e do resolver (sem mapa, ele compara com tolerancia, nao exato).
    /// </summary>
    private static string FormatKeyCounts(
        Cp300Dataset dataset, string alvo, IReadOnlyList<string> componentes,
        IReadOnlyDictionary<string, string> mapas, DateTime inicio, DateTime fim)
    {
        var tolerancia = new TagRegimeComponenteIa().ToleranciaEstado;
        var series = componentes.Select(c => dataset.Readings[c]).ToArray();
        var parsed = componentes
            .Select(c => mapas.TryGetValue(c, out var texto) ? OperationalRegimeStateMap.Parse(texto) : null)
            .ToArray();
        var cursores = new int[componentes.Count];
        var contagem = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var foraDoMapa = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var semEstado = 0;
        var valores = new OperationalRegimeKeyComponent[componentes.Count];
        var fora = new List<string>();
        foreach (var leitura in dataset.Readings[alvo])
        {
            if (leitura.DataHora < inicio || leitura.DataHora >= fim)
                continue;

            var alinhado = true;
            fora.Clear();
            for (var k = 0; k < componentes.Count; k++)
            {
                var estados = series[k];
                var j = cursores[k];
                while (j + 1 < estados.Length && estados[j + 1].DataHora <= leitura.DataHora)
                    j++;
                cursores[k] = j;
                if (estados.Length == 0 || estados[j].DataHora > leitura.DataHora ||
                    (leitura.DataHora - estados[j].DataHora).TotalMinutes > 2)
                {
                    alinhado = false;
                    break;
                }

                double valor = estados[j].Valor;
                if (parsed[k] is { } mapa)
                {
                    var mapeado = mapa.Apply(valor, tolerancia);
                    if (mapeado.Status == OperationalRegimeStateMapStatus.OutOfMap)
                        fora.Add($"{componentes[k]}={OperationalRegimeKey.FormatValue(valor)}");
                    valor = mapeado.MappedValue;
                }

                valores[k] = new OperationalRegimeKeyComponent(componentes[k], valor);
            }

            if (!alinhado)
            {
                semEstado++;
                continue;
            }

            var chave = OperationalRegimeKey.Build(valores);
            contagem[chave] = contagem.GetValueOrDefault(chave) + 1;
            foreach (var f in fora)
                foraDoMapa[f] = foraDoMapa.GetValueOrDefault(f) + 1;
        }

        var partes = contagem.Select(p => $"{p.Key} ({p.Value})").ToList();
        if (semEstado > 0)
            partes.Add($"sem_estado ({semEstado})");
        var texto = partes.Count == 0 ? "nenhum ponto" : string.Join(", ", partes);
        return texto + " | fora do mapa: " +
               (foraDoMapa.Count == 0 ? "nenhum" : string.Join(", ", foraDoMapa.Select(p => $"{p.Key} ({p.Value})")));
    }

    /// <summary>
    /// BACKLOG 27.1 (decisao 3): com --tags, toda tag pedida precisa de perfil
    /// no arquivo (senao, erro). Sem --tags, ficam as tags do CSV com perfil;
    /// as outras vao para <paramref name="semPerfil"/>.
    /// </summary>
    private static List<string> FiltrarTagsComPerfil(
        List<string> tags, Cp300PerfisArquivo perfis, bool explicitas, List<string> semPerfil)
    {
        var faltando = tags.Where(t => perfis.Buscar(t) is null).ToList();
        if (explicitas && faltando.Count > 0)
            throw new ArgumentException(
                $"--perfis: sem perfil no arquivo para {string.Join(", ", faltando)} (pedidas em --tags).");
        semPerfil.AddRange(faltando);
        var result = tags.Where(t => perfis.Buscar(t) is not null).ToList();
        if (result.Count == 0)
            throw new ArgumentException("--perfis: nenhuma tag do CSV tem perfil no arquivo.");
        return result;
    }

    internal static List<string> SelectTags(Cp300Dataset dataset, IReadOnlyList<string>? requested)
    {
        if (requested is null || requested.Count == 0)
        {
            return dataset.Readings.Keys
                .Where(tag => !IsLabelTag(tag))
                .OrderBy(tag => tag, StringComparer.Ordinal)
                .ToList();
        }

        var result = new List<string>();
        foreach (var tag in requested)
        {
            if (IsLabelTag(tag))
                throw new InvalidOperationException(
                    $"{tag} e rotulo do simulador (TAG60-TAG81) e nunca pode ser entrada da IA.");
            if (!dataset.Readings.ContainsKey(tag))
                throw new InvalidOperationException($"Tag {tag} nao existe no CSV.");
            result.Add(tag);
        }

        return result;
    }

    /// <summary>TAG60-TAG81 sao gabarito do simulador CP300.</summary>
    public static bool IsLabelTag(string tag)
    {
        var name = tag.Contains('.') ? tag[(tag.LastIndexOf('.') + 1)..] : tag;
        return name.StartsWith("TAG", StringComparison.OrdinalIgnoreCase) &&
               int.TryParse(name.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out var n) &&
               n is >= 60 and <= 81;
    }

    /// <summary>
    /// BACKLOG 43: opcoes dos detectores de regra ligados no replay (nula =
    /// chave desligada). A ordem de registro segue a DI: estado, faixa, contador.
    /// </summary>
    private sealed record EvidenciasDeRegra(
        EstadoEquipamentoOptions? Estado,
        FaixaValidaOptions? Faixa,
        ContadorVidaOptions? Contador)
    {
        /// <summary>BACKLOG 44: --detector-balanco (depois do contador).</summary>
        public BalancoMassaOptions? Balanco { get; init; }

        /// <summary>BACKLOG 45: --detector-relacao (depois do balanco).</summary>
        public RelacaoTagsOptions? Relacao { get; init; }
    }

    private static IAnomalyDetector[] BuildDetectors(
        AnomalyDetectionOptions options, ValorCongeladoOptions? valorCongelado, EvidenciasDeRegra evidencias)
    {
        // Mesma ordem de LegacyAnomalyDetectionServiceCollectionExtensions.
        IAnomalyDetector[] legados =
        [
            new StatisticalDetector(options),
            new MadDetector(options),
            new EwmaDetector(options),
            new RateOfChangeDetector(options),
            new PersistenceDetector(options),
            new LevelShiftDetector(options)
        ];

        // BACKLOG 33.C e 43 (A2, A3, A4): como na DI, so com a chave ligada (depois
        // dos legados; congelado, estado, faixa e contador, nesta ordem).
        IAnomalyDetector[] detectores = valorCongelado is null
            ? legados
            : [.. legados, new ValorCongeladoDetector(valorCongelado, new TagBehaviorProfileResolver())];
        if (evidencias.Estado is not null)
            detectores = [.. detectores, new EstadoEquipamentoDetector(evidencias.Estado)];
        if (evidencias.Faixa is not null)
            detectores = [.. detectores, new FaixaValidaDetector(evidencias.Faixa)];
        if (evidencias.Contador is not null)
            detectores = [.. detectores, new ContadorVidaDetector(evidencias.Contador)];
        if (evidencias.Balanco is not null)
            detectores = [.. detectores, new BalancoMassaDetector(evidencias.Balanco)];
        if (evidencias.Relacao is not null)
            detectores = [.. detectores, new RelacaoTagsDetector(evidencias.Relacao)];
        return detectores;
    }

    private static EnsembleDetectionService BuildEnsemble(
        AnomalyDetectionOptions options, ValorCongeladoOptions? valorCongelado, EvidenciasDeRegra evidencias) =>
        new(BuildDetectors(options, valorCongelado, evidencias), Options.Create(options),
            new TagBehaviorProfileResolver(), new DetectorApplicabilityPolicy());

    /// <summary>
    /// Preparacao de producao. Com regime, recebe o OperationalRegimeBaselineProvider
    /// real (mesmo banco em memoria e mesmo historico do CSV); sem regime, fica como antes.
    /// </summary>
    private static PredictionDetectionPreparationService BuildPreparation(
        AppDbContext db, CsvHistorySource history, bool comRegime, bool historicoCausal,
        string? regimeCombinadoCliente, bool regimeIncluiMinuto)
    {
        var causal = historicoCausal
            ? Options.Create(new HistoricoCausalOptions { Habilitado = true })
            : null;

        if (!comRegime)
            return new PredictionDetectionPreparationService(history, historicoCausal: causal);

        var baselineService = new OperationalRegimeBaselineService(
            new OperationalRegimeHistoryResolver(),
            new TagProfileStatisticsCalculator(new HistoricoLimpezaService()));
        // Sem --regime-combinado: provider construido exatamente como antes
        // (chave desligada, lista de tags proibidas vazia).
        // Correcao A (tarefa 41) so com --regime-inclui-minuto-leitura; sem ela, como antes.
        var provider = regimeCombinadoCliente is null
            ? regimeIncluiMinuto
                ? new OperationalRegimeBaselineProvider(db, history, baselineService,
                    Options.Create(new OperationalRegimeForbiddenTagsOptions { IncluirMinutoDaLeitura = true }))
                : new OperationalRegimeBaselineProvider(db, history, baselineService)
            : new OperationalRegimeBaselineProvider(
                db,
                history,
                baselineService,
                Options.Create(new OperationalRegimeForbiddenTagsOptions
                {
                    // Defesa extra: o replay ja recusa rotulos em ValidateRegimes.
                    TagsProibidasPorCliente = new Dictionary<string, List<string>>
                    {
                        [regimeCombinadoCliente] = Enumerable.Range(60, 22).Select(n => $"TAG{n}").ToList()
                    },
                    IncluirMinutoDaLeitura = regimeIncluiMinuto
                }),
                Options.Create(new RegimeCombinadoOptions { Habilitado = true }));
        return new PredictionDetectionPreparationService(history, provider, historicoCausal: causal);
    }

    /// <summary>
    /// BACKLOG 43 (--tipo-representacao): grava o TagContextoIa (so o
    /// TipoRepresentacao) das tags do replay, como o cadastro do cliente. Rotulos
    /// TAG60-TAG81 sao recusados; tags fora do replay ficam de fora, com aviso no
    /// log. Devolve tag do replay -> tipo (vazio sem a opcao).
    /// </summary>
    private static Dictionary<string, string> GravarTiposRepresentacao(
        AppDbContext db, IReadOnlyDictionary<string, string>? tipos, string clienteId, IReadOnlyList<string> tags,
        TextWriter log)
    {
        var noReplay = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (tipos is null || tipos.Count == 0)
            return noReplay;

        foreach (var (tag, tipo) in tipos.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (IsLabelTag(tag))
                throw new ArgumentException($"--tipo-representacao: {tag} e rotulo do simulador e nao pode ser entrada da IA.");
            var nome = tags.FirstOrDefault(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
            if (nome is null)
            {
                log.WriteLine($"Tipo (--tipo-representacao): {tag} fica fora do replay.");
                continue;
            }

            db.TagsContextoIa.Add(new TagContextoIa { ClienteId = clienteId, TagName = nome, TipoRepresentacao = tipo });
            noReplay[nome] = tipo;
            log.WriteLine($"Tipo (--tipo-representacao): {nome} = {tipo} (TagContextoIa.TipoRepresentacao)");
        }

        return noReplay;
    }

    /// <summary>
    /// BACKLOG 43: le o arquivo de regras (mesmo leitor do cadastrar-regras),
    /// separa as tags que estao fora do replay, cria os equipamentos citados
    /// no banco em memoria e grava as linhas com a mesma montagem do cadastro.
    /// Rotulos do simulador (TAG60-TAG81) sao recusados, como em todo o replay.
    /// </summary>
    private static async Task CarregarRegrasAsync(
        AppDbContext db, string regrasPath, string clienteId, IReadOnlyList<string> tags, TextWriter log)
    {
        var caminho = Path.GetFullPath(regrasPath);
        var plano = IAApi.Services.AnomalyDetection.RegrasTag.RegrasTagArquivo.LerArquivo(caminho, clienteId, IsLabelTag);
        var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(caminho)));

        var noReplay = new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase);
        var filtrado = plano with
        {
            ContadoresVida = plano.ContadoresVida.Where(l => noReplay.Contains(l.TagName)).ToList(),
            EstadosEquipamento = plano.EstadosEquipamento.Where(e => noReplay.Contains(e.Linha.TagName)).ToList(),
            FaixasValidas = plano.FaixasValidas.Where(l => noReplay.Contains(l.TagName)).ToList(),
            ValoresCongelados = plano.ValoresCongelados.Where(l => noReplay.Contains(l.TagName)).ToList(),
            SomenteEvidenciaIndependente = plano.SomenteEvidenciaIndependente.Where(l => noReplay.Contains(l.TagName)).ToList(),
            // BACKLOG 44: nivel no replay (as vazoes vem do historico do CSV).
            BalancosMassa = plano.BalancosMassa.Where(b => noReplay.Contains(b.Linha.TagName)).ToList(),
            // BACKLOG 45: tag prevista no replay (entradas e condicao vem do historico do CSV).
            Relacoes = plano.Relacoes.Where(r => noReplay.Contains(r.Linha.TagName)).ToList()
        };

        // Equipamentos so existem no banco em memoria; o nome vem do arquivo.
        foreach (var nome in filtrado.EstadosEquipamento.Select(e => e.Equipamento)
                     .Concat(filtrado.BalancosMassa.Select(b => b.Equipamento).OfType<string>())
                     .Concat(filtrado.Relacoes.Select(r => r.Equipamento).OfType<string>())
                     .Distinct(StringComparer.OrdinalIgnoreCase))
            db.EquipamentosIa.Add(new EquipamentoIa { ClienteId = clienteId, Nome = nome });
        await db.SaveChangesAsync();

        var linhas = await CadastroRegrasTag.MontarLinhasAsync(db, clienteId, filtrado, IsLabelTag, TextWriter.Null);
        db.TagsContadoresVidaIa.AddRange(linhas.ContadoresVida);
        db.TagsEstadosEquipamentoIa.AddRange(linhas.EstadosEquipamento);
        db.TagsFaixasValidasIa.AddRange(linhas.FaixasValidas);
        db.TagsValoresCongeladosIa.AddRange(linhas.ValoresCongelados);
        db.TagsBalancosMassaIa.AddRange(linhas.BalancosMassa);
        // BACKLOG 45: relacoes so no banco em memoria (o cadastrar-regras as recusa;
        // no banco real, so pela API). Nome da tag como no arquivo (= nome no CSV).
        var relacoes = new List<TagRelacaoIa>();
        // BACKLOG 46 (T46.2): relacoes dinamicas (tauMinutos/sentidoDescontinuidade)
        // gravadas como as outras; o detector as avalia.
        foreach (var (linha, equipamento) in filtrado.Relacoes)
        {
            if (equipamento is not null)
                linha.EquipamentoIaId = (await db.EquipamentosIa.AsNoTracking()
                    .Where(e => e.ClienteId == clienteId)
                    .ToListAsync())
                    .Single(e => string.Equals(e.Nome, equipamento, StringComparison.OrdinalIgnoreCase)).Id;
            relacoes.Add(linha);
        }

        db.TagsRelacoesIa.AddRange(relacoes);
        // A5: mesma gravacao do cadastrar-regras (TagsIaConfig.SomenteEvidenciaIndependente).
        await CadastroRegrasTag.DefinirSomenteEvidenciaAsync(db, clienteId, linhas.SomenteEvidencia);
        await db.SaveChangesAsync();

        // Sem a opcao no arquivo, a linha do log fica igual a de antes.
        log.WriteLine($"Regras (--regras): {caminho} | SHA-256 {sha} | carregadas: contador de vida {linhas.ContadoresVida.Count}, " +
                      $"estado do equipamento {linhas.EstadosEquipamento.Count}, faixa valida {linhas.FaixasValidas.Count}, " +
                      $"ajuste do valor congelado {linhas.ValoresCongelados.Count}" +
                      (linhas.SomenteEvidencia.Count > 0
                          ? $", so evidencia independente {linhas.SomenteEvidencia.Count} ({string.Join(",", linhas.SomenteEvidencia)})"
                          : "") +
                      // BACKLOG 44: sem balanco no arquivo, a linha fica igual a de antes.
                      (linhas.BalancosMassa.Count > 0
                          ? $", balanco de massa {linhas.BalancosMassa.Count} (" +
                            string.Join(" ", linhas.BalancosMassa.Select(b => $"{b.TagName}: {b.Fluxos}")) + ")"
                          : "") +
                      // BACKLOG 45: sem relacao no arquivo, a linha fica igual a de antes.
                      (relacoes.Count > 0
                          ? $", relacao entre tags {relacoes.Count} (" +
                            string.Join(" ", relacoes.Select(r =>
                                $"{r.TagName} [{r.Nome}]: {r.Entradas}" + (r.CondicaoEstado is null ? "" : $" se {r.CondicaoEstado}"))) + ")"
                          : ""));
        // Sem as secoes no arquivo, o log fica igual ao de antes.
        if (plano.TiposTag.Count + plano.EquipamentosTag.Count + plano.Regimes.Count > 0)
            log.WriteLine($"AVISO Regras: tiposTag ({plano.TiposTag.Count}), equipamentosTag ({plano.EquipamentosTag.Count}) e regimes ({plano.Regimes.Count}) do arquivo nao sao usados " +
                          "pelo --regras; use --tipo-representacao e --regime.");
        foreach (var fora in plano.Tags.Concat(plano.Relacoes.Select(r => r.Linha.TagName))
                     .Where(t => !noReplay.Contains(t)).Distinct(StringComparer.OrdinalIgnoreCase)
                     .Order(StringComparer.Ordinal))
            log.WriteLine($"Regras: {fora} esta no arquivo e fica fora do replay.");
    }

    /// <summary>
    /// BACKLOG 43: chaves das regras no replay. O valor congelado
    /// (--detector-congelado), o estado do equipamento (--detector-estado), a
    /// faixa valida (--detector-faixa) e o contador de vida
    /// (--detector-contador-vida) podem estar ligados.
    /// </summary>
    private static IAApi.Services.AnomalyDetection.RegrasTag.RegrasTagChaves ChavesDasRegras(
        string clienteId, ValorCongeladoOptions? valorCongelado, EvidenciasDeRegra evidencias) =>
        new(valorCongelado: valorCongelado,
            contadorVida: evidencias.Contador,
            estadoEquipamento: evidencias.Estado,
            faixaValida: evidencias.Faixa,
            balancoMassa: evidencias.Balanco,
            relacaoTags: evidencias.Relacao,
            proibidas: new OperationalRegimeForbiddenTagsOptions
            {
                TagsProibidasPorCliente = new Dictionary<string, List<string>>
                {
                    [clienteId] = Enumerable.Range(60, 22).Select(n => $"TAG{n}").ToList()
                }
            });

    private static PredictionService BuildPredictionService(
        AppDbContext db, CsvHistorySource history, AnomalyDetectionOptions options, bool comRegime,
        bool historicoCausal, string? regimeCombinadoCliente, ValorCongeladoOptions? valorCongelado,
        EvidenciasDeRegra evidencias, IAApi.Services.AnomalyDetection.RegrasTag.RegrasTagChaves regrasChaves,
        bool regimeIncluiMinuto, AvaliacaoRegrasSeriesContadores contadoresRegras)
    {
        var ensemble = BuildEnsemble(options, valorCongelado, evidencias);
        var interpretation = new PredictionInterpretationService(
            new AnomalyInterpretationContextBuilder(new TagContextoIaService(db)),
            new OfflineInterpretation());
        var runtimeContext = new RuntimeFunctionalDecisionContextProvider(
            new RuntimeFunctionalDecisionStateStore(), Options.Create(options));
        // Runtime desligado = decisao legada do ensemble (caso do PK2, fora do canario).
        var runtimeDecision = new PredictionRuntimeDecisionService(
            new RuntimeFunctionalDecisionCandidateFactory(),
            new RuntimeAnomalyDecisionResolver(),
            new RuntimeAnomalyDecisionOptions { Enabled = false },
            new RuntimeDecisionMetrics());
        var decision = new PredictionDecisionOrchestrationService(
            ensemble, interpretation, runtimeContext, runtimeDecision);
        // BridgeValorAtualService nulo: sem TagDependenciaIa no banco em memoria,
        // nada e consultado; se fosse, falharia em vez de acessar o Bridge.
        var postDecision = new PredictionPostDecisionAnalysisService(
            new AnaliseRelacionadasService(db, null!),
            new PredictionRiskAnalysisService(new RiskScoreService(), new ExplicacaoRiscoService()),
            new PredictionTrendAnalysisService(new TendenciaRiscoService(db), new TendenciaValorService(history)),
            new FeedbackAnomaliaAnaliseService(db));
        var finalization = new PredictionFinalizationService(
            new AnomaliaHistoricoService(db),
            new PredictionResponseBuilder(new PredictionDependencyMapper(new InterpretacaoDependenciasService())));

        return new PredictionService(
            new PredictionContextLoader(db, new ProcessoAnaliseService(db), regrasChaves),
            postDecision, finalization, decision,
            BuildPreparation(db, history, comRegime, historicoCausal, regimeCombinadoCliente, regimeIncluiMinuto),
            multivariateShadowRuntimeCoordinator: null,
            // BACKLOG 44 e 45: series das regras pelo historico do CSV (sem balanco
            // nem relacao lidos, nada e consultado).
            seriesRegras: new SeriesRegrasService(history, regrasChaves),
            avaliacaoRegrasSeries: contadoresRegras);
    }

    private static void FillDetail(
        ReadingRow row,
        PredictionDetectionPreparationResult prepared,
        EnsembleDetectionService ensemble,
        TagBehaviorProfileResolver resolver)
    {
        var input = prepared.EntradaDetector;
        row.Media = input.MediaHistorica;
        row.Desvio = input.DesvioPadraoHistorico;
        row.PontosHistorico = input.Historico.Count;
        row.OrigemBaseline = prepared.BaselineEfetivo?.Kind.ToString() ?? "desconhecida";
        row.ValorRegime = prepared.BaselineEfetivo?.RegimeValue;
        row.MotivoBaseline = prepared.BaselineEfetivo?.Reason;
        row.ChaveRegime = prepared.BaselineEfetivo?.RegimeKey;

        var protection = BaselineProtectionProfile.Build(input, input.MediaHistorica);
        row.Deadband = protection.Deadband;
        row.OrigemDeadband = protection.DeadbandSource;
        row.ConfiancaDeadband = protection.DeadbandConfidence;

        var validation = DetectionInputValidator.Validate(input);
        row.EntradaInvalida = !validation.IsValid;
        if (!validation.IsValid)
            row.MotivoEntradaInvalida = string.Join(" | ", validation.Errors);
        else
        {
            var profile = input.ObterPerfilComportamental(resolver);
            row.TipoTag = profile.Type.ToString();
            row.ConfiancaTipo = profile.Confidence;
            row.RoteamentoPorTipo = profile.IsHighConfidence(DetectorApplicabilityPolicy.MinimumRoutingConfidence);
        }

        var result = ensemble.Detectar(input);
        row.NotaFinal = result.ScoreNormalizado;
        row.ScoreEnsemble = result.Score;
        row.DecisaoEnsemble = result.EhAnomalia;
        if (result.Metricas is not null)
        {
            if (result.Metricas.TryGetValue("limiteEnsemble", out var limiar))
                row.Limiar = limiar;
            if (result.Metricas.TryGetValue("somaPesosAplicaveis", out var soma))
                row.SomaPesos = soma;
            // BACKLOG 33: com evidencia independente aplicavel, a nota final pode
            // ser o maximo entre a media e a nota do detector ("OU"); as
            // contribuicoes reconstroem a media. Sem ela, a metrica nao existe.
            if (result.Metricas.TryGetValue("scoreMediaPonderada", out var media))
                row.MediaPonderada = media;
        }

        foreach (var detail in result.DetalhesDetectores ?? [])
        {
            var participou = detail.ParticipatedInAggregation == true;
            row.Detectores.Add(new DetectorRow(
                detail.Nome,
                detail.Aplicavel,
                participou,
                detail.Aplicavel ? null : detail.NonApplicabilityReasonCode ?? detail.ExecutionReasonCode,
                detail.ScoreNormalizado,
                detail.ConfiguredWeight ?? detail.Peso,
                participou && row.SomaPesos > 0
                    ? detail.ScoreNormalizado * detail.Peso / row.SomaPesos.Value
                    : 0));
        }
    }

    private static string Check(ReadingRow row, AnomaliaResponse? response)
    {
        if (response is null || row.DecisaoEnsemble is null)
            return "nao_conferido";

        var problemas = new List<string>();
        if (response.EhAnomalia != row.DecisaoEnsemble)
            problemas.Add("decisao");
        if (row.ScoreEnsemble is double score && Math.Abs(response.Score - score) > 1e-4)
            problemas.Add("nota");
        if (row.NotaFinal is double final && row.Detectores.Count > 0 && row.SomaPesos > 0)
        {
            var soma = row.Detectores.Sum(d => d.Contribuicao);
            // BACKLOG 33: com "OU", as contribuicoes somam a media, nao a nota final.
            var alvo = row.MediaPonderada ?? final;
            if (Math.Abs(soma - alvo) > 1e-6)
                problemas.Add("soma_contribuicoes");
        }

        return problemas.Count == 0 ? "ok" : "divergente:" + string.Join('+', problemas);
    }

    internal static string Fmt(double? value) =>
        value is double v ? v.ToString("G9", CultureInfo.InvariantCulture) : "";

    private sealed class OfflineInterpretation : IAnomalyInterpretationService
    {
        public Task<AnomalyInterpretationResult> InterpretarAsync(
            AnomalyInterpretationContext context,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new AnomalyInterpretationResult
            {
                Resumo = "Replay offline CP300",
                InterpretacaoTecnica = "Replay offline CP300",
                Severidade = "Desconhecida",
                ModeloUtilizado = "Replay"
            });
    }

    private sealed record DetectorRow(
        string Nome, bool Aplicavel, bool Participou, string? MotivoNaoAplicavel,
        double Nota, double Peso, double Contribuicao);

    private sealed class ReadingRow(DateTime dataHora, string cliente, string tag, float valor, bool comChaveRegime)
    {
        public List<DetectorRow> Detectores { get; } = [];
        public double? NotaFinal { get; set; }
        public double? ScoreEnsemble { get; set; }
        public double? Limiar { get; set; }
        public double? SomaPesos { get; set; }
        /// <summary>BACKLOG 33: media ponderada antes do "OU" (nao vai para o CSV).</summary>
        public double? MediaPonderada { get; set; }
        public bool? DecisaoEnsemble { get; set; }
        public bool? DecisaoFinal { get; set; }
        public string? TipoTag { get; set; }
        public double? ConfiancaTipo { get; set; }
        public bool? RoteamentoPorTipo { get; set; }
        public double? Deadband { get; set; }
        public string? OrigemDeadband { get; set; }
        public double? ConfiancaDeadband { get; set; }
        public string? OrigemBaseline { get; set; }
        public double? ValorRegime { get; set; }
        public string? MotivoBaseline { get; set; }
        public string? ChaveRegime { get; set; }
        public double? Media { get; set; }
        public double? Desvio { get; set; }
        public int? PontosHistorico { get; set; }
        public bool? EntradaInvalida { get; set; }
        public string? MotivoEntradaInvalida { get; set; }
        public string? Erro { get; set; }
        public string Conferencia { get; set; } = "nao_conferido";

        public IEnumerable<string> ToCsvLines()
        {
            if (Detectores.Count == 0)
            {
                yield return Line(null);
                yield break;
            }

            foreach (var detector in Detectores)
                yield return Line(detector);
        }

        private string Line(DetectorRow? d)
        {
            string[] fields =
            [
                dataHora.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
                cliente, tag, Fmt(valor),
                d?.Nome ?? "", Bool(d?.Aplicavel), Bool(d?.Participou), d?.MotivoNaoAplicavel ?? "",
                Fmt(d?.Nota), Fmt(d?.Peso), Fmt(d?.Contribuicao),
                Fmt(NotaFinal), Fmt(Limiar), Bool(DecisaoEnsemble), Bool(DecisaoFinal),
                TipoTag ?? "", Fmt(ConfiancaTipo), Bool(RoteamentoPorTipo),
                Fmt(Deadband), OrigemDeadband ?? "", Fmt(ConfiancaDeadband), OrigemBaseline ?? "",
                Fmt(Media), Fmt(Desvio), PontosHistorico?.ToString(CultureInfo.InvariantCulture) ?? "",
                Bool(EntradaInvalida), MotivoEntradaInvalida ?? "", Erro ?? "", Conferencia,
                Fmt(ValorRegime), MotivoBaseline ?? ""
            ];
            // chave_regime so com --regime-combinado (sem ela, formato anterior).
            string[] todos = comChaveRegime ? [.. fields, ChaveRegime ?? ""] : fields;
            return string.Join(',', todos.Select(Cp300Csv.Escape));
        }

        private static string Bool(bool? value) => value is null ? "" : value.Value ? "1" : "0";
    }
}

internal sealed record Cp300Dataset(
    string ClienteId,
    IReadOnlyDictionary<string, LeituraBruta[]> Readings,
    int DiscardedValues);

/// <summary>
/// Leitura do CSV gerado por Export-Cp300Historico.ps1.
/// Cabecalho: ClienteId,TagName,DataHora,Valor (ClienteId opcional).
/// DataHora sem fuso, como o Bridge entrega. Valor com ponto decimal.
/// Valores nao numericos/NaN/Infinity sao descartados e duplicados por
/// horario ficam com o ultimo, como em BridgeHistoricoService.ConverterHistorico.
/// </summary>
internal static class Cp300Csv
{
    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFFF"
    ];

    public static Cp300Dataset Load(string path, string? clienteOverride)
    {
        using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var header = reader.ReadLine() ?? throw new InvalidDataException("CSV vazio.");
        var columns = Split(header).Select(c => c.Trim()).ToArray();
        int Index(string name) => Array.FindIndex(columns, c => c.Equals(name, StringComparison.OrdinalIgnoreCase));
        var iCliente = Index("ClienteId");
        var iTag = Index("TagName");
        var iData = Index("DataHora");
        var iValor = Index("Valor");
        if (iTag < 0 || iData < 0 || iValor < 0)
            throw new InvalidDataException("Cabecalho esperado: ClienteId,TagName,DataHora,Valor.");

        var clientes = new HashSet<string>(StringComparer.Ordinal);
        var series = new Dictionary<string, SortedDictionary<DateTime, float>>(StringComparer.Ordinal);
        var discarded = 0;
        var lineNumber = 1;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var fields = Split(line);
            if (fields.Count <= Math.Max(iTag, Math.Max(iData, iValor)))
                throw new InvalidDataException($"Linha {lineNumber}: colunas insuficientes.");

            if (iCliente >= 0 && !string.IsNullOrWhiteSpace(fields[iCliente]))
                clientes.Add(fields[iCliente].Trim());

            var tag = fields[iTag].Trim();
            if (!DateTime.TryParseExact(fields[iData].Trim(), DateFormats, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var dataHora))
                throw new InvalidDataException(
                    $"Linha {lineNumber}: DataHora '{fields[iData]}' invalida (use yyyy-MM-ddTHH:mm:ss, sem fuso).");

            if (!float.TryParse(fields[iValor].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture,
                    out var valor) || float.IsNaN(valor) || float.IsInfinity(valor))
            {
                discarded++;
                continue;
            }

            if (!series.TryGetValue(tag, out var points))
                series[tag] = points = new SortedDictionary<DateTime, float>();
            points[dataHora] = valor;
        }

        string cliente;
        if (!string.IsNullOrWhiteSpace(clienteOverride))
            cliente = clienteOverride.Trim();
        else if (clientes.Count == 1)
            cliente = clientes.First();
        else if (clientes.Count == 0)
            throw new InvalidDataException("CSV sem ClienteId: informe --cliente.");
        else
            throw new InvalidDataException("CSV com mais de um ClienteId: informe --cliente.");

        var readings = series.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Select(p => new LeituraBruta { DataHora = p.Key, Valor = p.Value }).ToArray(),
            StringComparer.Ordinal);

        return new Cp300Dataset(cliente, readings, discarded);
    }

    public static string Escape(string value) =>
        value.IndexOfAny([',', '"', '\n', '\r']) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;

    internal static List<string> Split(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else current.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }

        fields.Add(current.ToString());
        return fields;
    }
}

/// <summary>
/// IHistoricoService offline. BuscarHistorico devolve a janela de
/// HorasHistorico horas que termina no relogio atual (a leitura em replay),
/// imitando GET /historico?horas=N do Bridge. BuscarHistoricoPorPeriodo serve
/// [inicio, fim] por padrao; com periodoFimExclusivo, [inicio, fim), como o
/// GET /historico?inicio&amp;fim do Bridge real (BACKLOG 41).
/// </summary>
internal sealed class CsvHistorySource(
    IReadOnlyDictionary<string, LeituraBruta[]> readings,
    int horas,
    bool incluiLeituraAtual,
    bool periodoFimExclusivo = false,
    bool periodoIncluiFim = false) : IHistoricoService
{
    public DateTime Clock { get; set; }

    public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag)
    {
        var inicio = Clock.AddHours(-horas);
        return Slice(tagName, inicio, Clock, incluiLeituraAtual);
    }

    public List<LeituraBruta> BuscarHistoricoPorPeriodo(
        string clienteId, string tagName, DateTime inicio, DateTime fim)
    {
        // BACKLOG 41.B: a mesma regra do BridgeHistoricoService (fim pedido e corte em fim).
        var fimPedido = BridgeHistoricoService.FimPedidoAoBridge(fim, periodoIncluiFim);
        var pontos = Slice(tagName, inicio, fimPedido, inclusiveEnd: !periodoFimExclusivo);
        return periodoIncluiFim
            ? pontos.Where(p => BridgeHistoricoService.DentroDoPeriodo(p.DataHora, inicio, fim)).ToList()
            : pontos;
    }

    private List<LeituraBruta> Slice(string tag, DateTime inicio, DateTime fim, bool inclusiveEnd)
    {
        if (!readings.TryGetValue(tag, out var series))
            return [];

        var start = LowerBound(series, inicio);
        var result = new List<LeituraBruta>();
        for (var i = start; i < series.Length; i++)
        {
            var t = series[i].DataHora;
            if (t > fim || (!inclusiveEnd && t == fim))
                break;
            // Copia: o runtime nao deve conseguir alterar a serie de origem.
            result.Add(new LeituraBruta { DataHora = t, Valor = series[i].Valor });
        }

        return result;
    }

    internal static int LowerBound(LeituraBruta[] series, DateTime value)
    {
        int lo = 0, hi = series.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (series[mid].DataHora < value) lo = mid + 1;
            else hi = mid;
        }

        return lo;
    }
}

/// <summary>
/// IHistoricoService do treino por periodo: BuscarHistorico devolve sempre
/// [inicio, fim) da tag, independente de relogio. Usado so pelo PerfilTagService
/// no modo --treino-inicio/--treino-fim; a deteccao continua com CsvHistorySource.
/// </summary>
internal sealed class FixedWindowHistorySource(
    IReadOnlyDictionary<string, LeituraBruta[]> readings,
    DateTime inicio,
    DateTime fim) : IHistoricoService
{
    public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag)
    {
        if (!readings.TryGetValue(tagName, out var series))
            return [];

        var result = new List<LeituraBruta>();
        for (var i = CsvHistorySource.LowerBound(series, inicio); i < series.Length && series[i].DataHora < fim; i++)
            result.Add(new LeituraBruta { DataHora = series[i].DataHora, Valor = series[i].Valor });
        return result;
    }

    public List<LeituraBruta> BuscarHistoricoPorPeriodo(
        string clienteId, string tagName, DateTime inicio, DateTime fim)
        => throw new InvalidOperationException("O treino por periodo nao consulta historico por periodo.");
}
