using IAApi.Services.AnomalyDetection.RegrasTag;

namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// BACKLOG 43 (G0 parte 2): regras cadastradas para a tag da leitura, já
/// lidas do banco (tabelas da migration T43) e só as ativas. Vai para o
/// detector em <see cref="DetectorInput.Regras"/>.
///
/// Tudo vem do cadastro do cliente: nenhum nome de tag, estado ou limite
/// fica no código. Com as chaves das regras desligadas (padrão), nada é
/// lido e <see cref="DetectorInput.Regras"/> fica nulo.
/// </summary>
public sealed record RegrasTagEntrada(
    RegraContadorVida? ContadorVida,
    RegraEstadoEquipamento? EstadoEquipamento,
    RegraFaixaValida? FaixaValida,
    AjusteValorCongelado? ValorCongelado)
{
    /// <summary>
    /// BACKLOG 43 (A5): a tag é avaliada só pelos detectores de evidência
    /// independente (<see cref="IDetectorDeEvidenciaIndependente"/>); os da
    /// média ficam bloqueados pela política de aplicabilidade. Vem de
    /// <c>TagsIaConfig.SomenteEvidenciaIndependente</c>; só é lida com alguma
    /// chave de regra ligada para o cliente (senão, as regras ficam nulas e
    /// nada muda).
    /// </summary>
    public bool SomenteEvidenciaIndependente { get; init; }

    /// <summary>
    /// BACKLOG 44: balanço de massa em que a tag é o nível (linha ativa de
    /// <c>TagsBalancosMassaIa</c>). As séries das vazões são preenchidas pelo
    /// <c>PredictionService</c> depois da leitura do cadastro.
    /// </summary>
    public RegraBalancoMassa? BalancoMassa { get; init; }

    /// <summary>
    /// BACKLOG 45: relações em que a tag é a prevista (linhas ativas de
    /// <c>TagsRelacoesIa</c>, uma por condição de estado, em ordem de Id). As
    /// séries das entradas e da condição são preenchidas pelo
    /// <c>PredictionService</c> depois da leitura do cadastro.
    /// </summary>
    public IReadOnlyList<RegraRelacaoTags> Relacoes { get; init; } = Array.Empty<RegraRelacaoTags>();

    public bool Vazia =>
        ContadorVida is null && EstadoEquipamento is null &&
        FaixaValida is null && ValorCongelado is null &&
        BalancoMassa is null && Relacoes.Count == 0 &&
        !SomenteEvidenciaIndependente;
}

/// <summary>
/// BACKLOG 45: relação entre tags cadastrada para a tag prevista. Campos nulos
/// = padrão da chave <c>AnomalyDetection:RelacaoTags</c> (janela,
/// persistência) ou sem a regra (condição: vale em qualquer estado;
/// equipamento).
/// </summary>
public sealed record RegraRelacaoTags(
    string Nome,
    EntradasRelacaoMapa Entradas,
    double Intercepto,
    double ToleranciaDesvio,
    CondicaoEstadoMapa? Condicao,
    int? JanelaMinutos,
    int? PersistenciaMinutos,
    string? Equipamento)
{
    /// <summary>Tags lidas no histórico: as entradas e as da condição, sem repetir.</summary>
    public IEnumerable<string> TagsAuxiliares =>
        Entradas.Entradas.Select(e => e.Tag)
            .Concat(Condicao?.Condicoes.Select(c => c.Tag) ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Histórico de cada tag auxiliar (entrada ou condição → pontos até a hora
    /// da leitura, nunca depois). Nulo = ainda não buscado ou a busca falhou
    /// (ver <see cref="FalhaSeries"/>): a relação fica não aplicável.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<HistoricoDetectorPoint>>? Series { get; init; }

    /// <summary>Motivo de as séries não estarem disponíveis (busca falhou).</summary>
    public string? FalhaSeries { get; init; }

    /// <summary>
    /// BACKLOG 46 (T46.2): constante de tempo em minutos. Nula = relação
    /// estática (o caminho da BACKLOG 45, sem nenhuma mudança).
    /// </summary>
    public double? TauMinutos { get; init; }

    /// <summary>BACKLOG 46: sentido da descontinuidade (<c>queda</c>, <c>subida</c>, <c>ambos</c>); nulo = desligada.</summary>
    public string? SentidoDescontinuidade { get; init; }

    /// <summary>BACKLOG 46: limite do passo de 1 min, na unidade da prevista (multiplicador × Sigma1Minuto).</summary>
    public double? LimiteDescontinuidade { get; init; }
}

/// <summary>
/// BACKLOG 44: balanço de massa cadastrado para a tag de nível. Campos nulos =
/// padrão da chave <c>AnomalyDetection:BalancoMassa</c> (janela, persistência)
/// ou sem a regra (salto, limites de nível, equipamento).
/// </summary>
public sealed record RegraBalancoMassa(
    FluxosBalancoMapa Fluxos,
    double Coeficiente,
    double Vies,
    double ToleranciaDeficit,
    double? SaltoMaximoPorMinuto,
    int? JanelaMinutos,
    int? PersistenciaMinutos,
    double? NivelMinimoAplicavel,
    double? NivelMaximoAplicavel,
    string? Equipamento)
{
    /// <summary>
    /// Histórico de cada vazão (tag de <see cref="Fluxos"/> → pontos até a hora
    /// da leitura, nunca depois). Nulo = ainda não buscado ou a busca falhou
    /// (ver <see cref="FalhaVazoes"/>): o detector fica não aplicável.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<HistoricoDetectorPoint>>? Vazoes { get; init; }

    /// <summary>Motivo de as vazões não estarem disponíveis (busca falhou).</summary>
    public string? FalhaVazoes { get; init; }
}

/// <summary>A tag é um contador de vida (linha ativa de <c>TagsContadoresVidaIa</c>).</summary>
public sealed record RegraContadorVida(
    double AvancoEsperadoPorMinuto,
    double? ValorMaximo,
    double? ToleranciaPercentual,
    int? JanelaMinutos);

/// <summary>A tag é o estado de um equipamento (linha ativa de <c>TagsEstadosEquipamentoIa</c>).</summary>
public sealed record RegraEstadoEquipamento(
    string Equipamento,
    EstadosAnomalosMapa Estados,
    double ToleranciaEstado);

/// <summary>Escala física do instrumento (linha ativa de <c>TagsFaixasValidasIa</c>).</summary>
public sealed record RegraFaixaValida(
    double Minimo,
    double Maximo,
    bool MinimoIndicaFalha,
    bool MaximoIndicaFalha,
    double Tolerancia,
    int? RetencaoMinutos);

/// <summary>
/// Ajuste do detector de valor congelado para a tag (linha de
/// <c>TagsValoresCongeladosIa</c>, ativa ou não: <see cref="Ativo"/> = false
/// desliga o detector na tag). Campos nulos = padrão da chave. Lido pelo
/// detector só na A1.2.
/// </summary>
public sealed record AjusteValorCongelado(
    bool Ativo,
    int? MinimoPontos,
    double? MinimoMinutos,
    double? ToleranciaIgualdade,
    double? MinutosRepouso,
    int? JanelaAnteriorPontos,
    double? TaxaMaximaPassosIguaisAntes);
