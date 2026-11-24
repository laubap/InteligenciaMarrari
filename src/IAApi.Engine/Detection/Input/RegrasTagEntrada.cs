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

    public bool Vazia =>
        ContadorVida is null && EstadoEquipamento is null &&
        FaixaValida is null && ValorCongelado is null &&
        !SomenteEvidenciaIndependente;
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
