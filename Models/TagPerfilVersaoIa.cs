// BACKLOG 37, D3a (27.3b; Docs/PLANO_PRODUTO.md §3.4 e §9.2): versão de um
// perfil de tag. Cada linha é a cópia COMPLETA da linha de PerfisIa que uma
// gravação ia sobrescrever, guardada na mesma transação da gravação.
//
// Os metadados (Origem, PeriodoInicio, PeriodoFim, SimulacaoId e
// DataVersao) descrevem a OPERAÇÃO que substituiu o conteúdo guardado, e não
// a origem do próprio conteúdo (decisão (a) da responsável, 17/11).
//
// A detecção não lê esta tabela: a predição continua lendo só PerfisIa.
public class TagPerfilVersaoIa
{
    public int Id { get; set; }

    // Id da linha de PerfisIa copiada. Sem FK: o reset do DevController
    // apaga PerfisIa, e uma FK bloquearia o reset ou apagaria o histórico.
    public int PerfilIaId { get; set; }

    // ----- Cópia de todas as colunas de PerfisIa (menos Id) -----

    public string ClienteId { get; set; } = "";

    public string TagName { get; set; } = "";

    public double Media { get; set; }

    public double DesvioPadrao { get; set; }

    public double Minimo { get; set; }

    public double Maximo { get; set; }

    public double Amplitude { get; set; }

    public double PercentualZeros { get; set; }

    public double VariacaoMedia { get; set; }

    public int QuantidadePicos { get; set; }

    public int TotalRegistrosHistorico { get; set; }

    public int TotalRegistrosUsados { get; set; }

    public int TotalOutliersRemovidos { get; set; }

    public double VariacaoMinimaRelevante { get; set; }

    public double DeadbandSugerido { get; set; }

    public double ConfiancaDeadband { get; set; }

    public bool VariacaoMinimaCalculadaAutomaticamente { get; set; }

    public string? JustificativaDeadbandSugerido { get; set; }

    public DateTime DataTreinamento { get; set; }

    // ----- Metadados da operação que substituiu este conteúdo -----

    // Um dos valores de OrigemVersaoPerfil.
    public string Origem { get; set; } = "";

    // Período da gravação simulada; nulo no treino de 24 h e no voltar.
    public DateTime? PeriodoInicio { get; set; }

    public DateTime? PeriodoFim { get; set; }

    // Simulação gravada; nulo quando não houver.
    public string? SimulacaoId { get; set; }

    // Quando a versão foi guardada (horário local do PC).
    public DateTime DataVersao { get; set; }

    /// <summary>
    /// Copia todas as colunas de <paramref name="perfil"/>. Chamar
    /// <b>antes</b> de alterar o perfil. Um teste por reflexão falha se
    /// <see cref="TagPerfilIa"/> ganhar coluna que esta cópia não leva.
    /// </summary>
    public static TagPerfilVersaoIa CopiarDe(
        TagPerfilIa perfil,
        string origem,
        DateTime? periodoInicio,
        DateTime? periodoFim,
        string? simulacaoId,
        DateTime dataVersao)
    {
        ArgumentNullException.ThrowIfNull(
            perfil);

        if (!OrigemVersaoPerfil.EhValida(
                origem))
        {
            throw new ArgumentException(
                $"Origem de versão desconhecida: '{origem}'.",
                nameof(origem));
        }

        return new TagPerfilVersaoIa
        {
            PerfilIaId = perfil.Id,
            ClienteId = perfil.ClienteId,
            TagName = perfil.TagName,
            Media = perfil.Media,
            DesvioPadrao = perfil.DesvioPadrao,
            Minimo = perfil.Minimo,
            Maximo = perfil.Maximo,
            Amplitude = perfil.Amplitude,
            PercentualZeros = perfil.PercentualZeros,
            VariacaoMedia = perfil.VariacaoMedia,
            QuantidadePicos = perfil.QuantidadePicos,
            TotalRegistrosHistorico = perfil.TotalRegistrosHistorico,
            TotalRegistrosUsados = perfil.TotalRegistrosUsados,
            TotalOutliersRemovidos = perfil.TotalOutliersRemovidos,
            VariacaoMinimaRelevante = perfil.VariacaoMinimaRelevante,
            DeadbandSugerido = perfil.DeadbandSugerido,
            ConfiancaDeadband = perfil.ConfiancaDeadband,
            VariacaoMinimaCalculadaAutomaticamente = perfil.VariacaoMinimaCalculadaAutomaticamente,
            JustificativaDeadbandSugerido = perfil.JustificativaDeadbandSugerido,
            DataTreinamento = perfil.DataTreinamento,
            Origem = origem,
            PeriodoInicio = periodoInicio,
            PeriodoFim = periodoFim,
            SimulacaoId = simulacaoId,
            DataVersao = dataVersao
        };
    }

    /// <summary>
    /// O conteúdo guardado como um <see cref="TagPerfilIa"/> solto (com
    /// <c>Id = PerfilIaId</c>), para comparar pelo carimbo e, no D3b,
    /// restaurar.
    /// </summary>
    public TagPerfilIa ParaPerfil() =>
        new()
        {
            Id = PerfilIaId,
            ClienteId = ClienteId,
            TagName = TagName,
            Media = Media,
            DesvioPadrao = DesvioPadrao,
            Minimo = Minimo,
            Maximo = Maximo,
            Amplitude = Amplitude,
            PercentualZeros = PercentualZeros,
            VariacaoMedia = VariacaoMedia,
            QuantidadePicos = QuantidadePicos,
            TotalRegistrosHistorico = TotalRegistrosHistorico,
            TotalRegistrosUsados = TotalRegistrosUsados,
            TotalOutliersRemovidos = TotalOutliersRemovidos,
            VariacaoMinimaRelevante = VariacaoMinimaRelevante,
            DeadbandSugerido = DeadbandSugerido,
            ConfiancaDeadband = ConfiancaDeadband,
            VariacaoMinimaCalculadaAutomaticamente = VariacaoMinimaCalculadaAutomaticamente,
            JustificativaDeadbandSugerido = JustificativaDeadbandSugerido,
            DataTreinamento = DataTreinamento
        };
}

/// <summary>
/// Valores de <see cref="TagPerfilVersaoIa.Origem"/> (decisão de 17/11:
/// quatro origens separadas). Validados no código, sem CHECK no banco, para
/// que um valor novo (P2) não exija migration.
/// </summary>
public static class OrigemVersaoPerfil
{
    /// <summary>Gravação do simulado (<c>simulacaoId</c> + <c>gravar: true</c>).</summary>
    public const string Gravacao = "gravacao";

    /// <summary><c>POST /api/tags/treinar-perfil</c> sem período.</summary>
    public const string Treino24h = "treino_24h";

    /// <summary><c>POST /api/tags/retreinar-perfil</c>.</summary>
    public const string Retreino24h = "retreino_24h";

    /// <summary>"Voltar ao anterior" (D3b).</summary>
    public const string Restauracao = "restauracao";

    public static bool EhValida(
        string? origem) =>
        origem is Gravacao or Treino24h or Retreino24h or Restauracao;
}
