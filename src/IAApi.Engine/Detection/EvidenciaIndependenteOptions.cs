namespace IAApi.Services.AnomalyDetection;

/// <summary>
/// Chave comum dos detectores de evidência independente
/// (BACKLOG 33, papel <see cref="DetectorEvidenceRole.IndependentEvidence"/>).
///
/// <c>Habilitado</c> é <c>false</c> por padrão e o padrão vem do código:
/// o <c>appsettings.json</c> não tem as seções. <c>ClientesHabilitados</c>
/// vazia significa nenhum cliente.
///
/// Passo 1 da tarefa 33: só a estrutura. Nenhum detector lê estas opções
/// ainda; os passos 2 (valor congelado) e 4 (ruído excessivo) registram
/// o detector na DI só com a chave ligada e usam
/// <see cref="EstaHabilitadoPara"/> para o filtro de cliente.
///
/// Rollback: chave em <c>false</c> (o detector deixa de ser registrado
/// na próxima inicialização).
/// </summary>
public abstract class EvidenciaIndependenteOptions
{
    public bool Habilitado { get; set; }

    public List<string> ClientesHabilitados { get; set; } =
        new();

    /// <summary>
    /// Verdadeiro só com a chave ligada e o cliente na lista
    /// (sem diferenciar maiúsculas/minúsculas, ignorando espaços nas pontas).
    /// </summary>
    public bool EstaHabilitadoPara(
        string? clienteId)
    {
        if (!Habilitado ||
            ClientesHabilitados is null ||
            ClientesHabilitados.Count == 0 ||
            string.IsNullOrWhiteSpace(clienteId))
        {
            return false;
        }

        var cliente = clienteId.Trim();

        foreach (var habilitado in ClientesHabilitados)
        {
            if (habilitado is not null &&
                string.Equals(
                    habilitado.Trim(),
                    cliente,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Erros dos parâmetros próprios do detector (além da lista de
    /// clientes, que o validador comum confere). Vazio = válido.
    /// </summary>
    public virtual IEnumerable<string> ValidarParametros() =>
        [];
}

/// <summary>
/// Seção <c>AnomalyDetection:ValorCongelado</c> (BACKLOG 33.C).
/// Padrões = os do <c>FrozenSensorEvidenceCalculator</c> em
/// <c>RegimeShadowOptions</c> (10 pontos, 10 min, 30 pontos antes, taxa 0,60),
/// mais a guarda de "repouso conhecido" (10 min).
/// </summary>
public sealed class ValorCongeladoOptions :
    EvidenciaIndependenteOptions
{
    public const string SectionName =
        "AnomalyDetection:ValorCongelado";

    /// <summary>Mínimo de leituras idênticas seguidas (inclui a atual).</summary>
    public int MinimoPontos { get; set; } = 10;

    /// <summary>Duração mínima da sequência idêntica (última − primeira leitura).</summary>
    public double MinimoMinutos { get; set; } = 10;

    /// <summary>Leituras antes da sequência usadas para ver se a tag variava.</summary>
    public int JanelaAnteriorPontos { get; set; } = 30;

    /// <summary>
    /// Acima desta fração de passos sem variação antes da sequência, a tag
    /// já era quase constante e não se alarma.
    /// </summary>
    public double TaxaMaximaPassosIguaisAntes { get; set; } = 0.60;

    /// <summary>
    /// Guarda de "repouso conhecido": se o histórico já tem o mesmo valor
    /// parado por pelo menos estes minutos (antes da sequência atual), o
    /// valor é um repouso legítimo (bomba parada, válvula fechada) e não se
    /// alarma.
    /// </summary>
    public double MinutosRepouso { get; set; } = 10;

    public override IEnumerable<string> ValidarParametros()
    {
        if (MinimoPontos < 3)
            yield return "ValorCongelado.MinimoPontos deve ser >= 3.";

        if (!double.IsFinite(MinimoMinutos) || MinimoMinutos <= 0)
            yield return "ValorCongelado.MinimoMinutos deve ser finito e > 0.";

        if (JanelaAnteriorPontos < 3)
            yield return "ValorCongelado.JanelaAnteriorPontos deve ser >= 3.";

        if (!double.IsFinite(TaxaMaximaPassosIguaisAntes) ||
            TaxaMaximaPassosIguaisAntes < 0 ||
            TaxaMaximaPassosIguaisAntes > 1)
            yield return "ValorCongelado.TaxaMaximaPassosIguaisAntes deve estar em [0, 1].";

        if (!double.IsFinite(MinutosRepouso) || MinutosRepouso <= 0)
            yield return "ValorCongelado.MinutosRepouso deve ser finito e > 0.";
    }
}

/// <summary>
/// Seção <c>AnomalyDetection:ContadorVida</c> (BACKLOG 43, A2). Só a chave e
/// padrões genéricos; o contador de cada tag (avanço esperado, volta) vem do
/// cadastro <c>TagsContadoresVidaIa</c>, nunca daqui.
/// </summary>
public sealed class ContadorVidaOptions :
    EvidenciaIndependenteOptions
{
    public const string SectionName =
        "AnomalyDetection:ContadorVida";

    /// <summary>Quanto o avanço pode ficar abaixo do esperado, em %, quando a linha não define.</summary>
    public double ToleranciaPercentualPadrao { get; set; } = 10;

    /// <summary>Janela da média do avanço, em minutos, quando a linha não define.</summary>
    public int JanelaMinutosPadrao { get; set; } = 3;

    public override IEnumerable<string> ValidarParametros()
    {
        if (!double.IsFinite(ToleranciaPercentualPadrao) ||
            ToleranciaPercentualPadrao <= 0 ||
            ToleranciaPercentualPadrao >= 100)
            yield return "ContadorVida.ToleranciaPercentualPadrao deve estar entre 0 e 100 (exclusivos).";

        if (JanelaMinutosPadrao < 1 || JanelaMinutosPadrao > 1440)
            yield return "ContadorVida.JanelaMinutosPadrao deve estar entre 1 e 1440.";
    }
}

/// <summary>
/// Seção <c>AnomalyDetection:EstadoEquipamento</c> (BACKLOG 43, A3). Só a
/// chave: os estados anômalos de cada equipamento vêm do cadastro
/// <c>TagsEstadosEquipamentoIa</c>.
/// </summary>
public sealed class EstadoEquipamentoOptions :
    EvidenciaIndependenteOptions
{
    public const string SectionName =
        "AnomalyDetection:EstadoEquipamento";
}

/// <summary>
/// Seção <c>AnomalyDetection:FaixaValida</c> (BACKLOG 43, A4). Só a chave e o
/// padrão da retenção; a escala de cada instrumento vem do cadastro
/// <c>TagsFaixasValidasIa</c>.
/// </summary>
public sealed class FaixaValidaOptions :
    EvidenciaIndependenteOptions
{
    public const string SectionName =
        "AnomalyDetection:FaixaValida";

    /// <summary>Minutos de alarme depois da última leitura fora da faixa, quando a linha não define (decisão 4: 0).</summary>
    public int RetencaoMinutosPadrao { get; set; }

    public override IEnumerable<string> ValidarParametros()
    {
        if (RetencaoMinutosPadrao < 0 || RetencaoMinutosPadrao > 1440)
            yield return "FaixaValida.RetencaoMinutosPadrao deve estar entre 0 e 1440.";
    }
}

/// <summary>
/// Seção <c>AnomalyDetection:BalancoMassa</c> (BACKLOG 44). Só a chave e
/// padrões genéricos; o balanço de cada reservatório (vazões, coeficiente,
/// tolerância) vem do cadastro <c>TagsBalancosMassaIa</c>, nunca daqui.
/// </summary>
public sealed class BalancoMassaOptions :
    EvidenciaIndependenteOptions
{
    public const string SectionName =
        "AnomalyDetection:BalancoMassa";

    /// <summary>Janela da média do déficit, em minutos, quando a linha não define.</summary>
    public int JanelaMinutosPadrao { get; set; } = 10;

    /// <summary>Avaliações seguidas com déficit para confirmar, quando a linha não define.</summary>
    public int PersistenciaMinutosPadrao { get; set; } = 3;

    public override IEnumerable<string> ValidarParametros()
    {
        if (JanelaMinutosPadrao < 1 || JanelaMinutosPadrao > 1440)
            yield return "BalancoMassa.JanelaMinutosPadrao deve estar entre 1 e 1440.";

        if (PersistenciaMinutosPadrao < 1 || PersistenciaMinutosPadrao > 1440)
            yield return "BalancoMassa.PersistenciaMinutosPadrao deve estar entre 1 e 1440.";
    }
}

/// <summary>
/// Seção <c>AnomalyDetection:RelacaoTags</c> (BACKLOG 45): relação entre tags
/// (tag prevista a partir de outras). Só padrões genéricos; cada relação
/// (entradas, coeficientes, tolerância, condição de estado) vem do cadastro
/// <c>TagsRelacoesIa</c>, nunca daqui.
/// </summary>
public sealed class RelacaoTagsOptions :
    EvidenciaIndependenteOptions
{
    public const string SectionName =
        "AnomalyDetection:RelacaoTags";

    /// <summary>Janela da média do desvio, em minutos, quando a linha não define.</summary>
    public int JanelaMinutosPadrao { get; set; } = 10;

    /// <summary>Avaliações seguidas fora da tolerância para confirmar, quando a linha não define.</summary>
    public int PersistenciaMinutosPadrao { get; set; } = 3;

    /// <summary>
    /// Diferença máxima entre a leitura de uma tag da condição e o valor
    /// cadastrado para o minuto contar como "na condição" (estados são
    /// números inteiros; a mesma tolerância do estado do equipamento).
    /// </summary>
    public double ToleranciaCondicao { get; set; } = 0.001;

    /// <summary>
    /// BACKLOG 46 (T46.2): relação dinâmica, sem memória entre ciclos. O
    /// previsto começa no valor real <c>AquecimentoTaus × τ</c> minutos antes
    /// das janelas avaliadas (5 τ: a diferença inicial cai para e⁻⁵ ≈ 0,7 %).
    /// </summary>
    public double AquecimentoTaus { get; set; } = 5;

    /// <summary>Limite do aquecimento, em minutos (τ grande não busca mais que isto).</summary>
    public int AquecimentoMaximoMinutos { get; set; } = 1440;

    /// <summary>Multiplicador de <c>Sigma1Minuto</c> da descontinuidade, quando a linha não define.</summary>
    public double MultiplicadorDescontinuidadePadrao { get; set; } = 8;

    /// <summary>Minutos em que a relação fica não aplicável a partir de uma descontinuidade.</summary>
    public int BloqueioDescontinuidadeMinutos { get; set; } = 10;

    /// <summary>Minutos de aquecimento do previsto para um τ (pelo menos 1, no máximo o limite).</summary>
    public int MinutosAquecimento(double tauMinutos) =>
        (int)Math.Min(AquecimentoMaximoMinutos, Math.Max(1, Math.Ceiling(AquecimentoTaus * tauMinutos)));

    public override IEnumerable<string> ValidarParametros()
    {
        if (!double.IsFinite(AquecimentoTaus) || AquecimentoTaus < 1 || AquecimentoTaus > 20)
            yield return "RelacaoTags.AquecimentoTaus deve estar entre 1 e 20.";

        if (AquecimentoMaximoMinutos < 1 || AquecimentoMaximoMinutos > 10080)
            yield return "RelacaoTags.AquecimentoMaximoMinutos deve estar entre 1 e 10080.";

        if (!double.IsFinite(MultiplicadorDescontinuidadePadrao) || MultiplicadorDescontinuidadePadrao <= 0)
            yield return "RelacaoTags.MultiplicadorDescontinuidadePadrao deve ser finito e > 0.";

        if (BloqueioDescontinuidadeMinutos < 1 || BloqueioDescontinuidadeMinutos > 1440)
            yield return "RelacaoTags.BloqueioDescontinuidadeMinutos deve estar entre 1 e 1440.";

        if (JanelaMinutosPadrao < 1 || JanelaMinutosPadrao > 1440)
            yield return "RelacaoTags.JanelaMinutosPadrao deve estar entre 1 e 1440.";

        if (PersistenciaMinutosPadrao < 1 || PersistenciaMinutosPadrao > 1440)
            yield return "RelacaoTags.PersistenciaMinutosPadrao deve estar entre 1 e 1440.";

        if (!double.IsFinite(ToleranciaCondicao) || ToleranciaCondicao < 0 || ToleranciaCondicao >= 0.5)
            yield return "RelacaoTags.ToleranciaCondicao deve estar entre 0 e 0,5 (exclusivo).";
    }
}

/// <summary>
/// Seção <c>AnomalyDetection:RuidoExcessivo</c> (BACKLOG 33.R).
/// Os parâmetros do detector entram no passo 4.
/// </summary>
public sealed class RuidoExcessivoOptions :
    EvidenciaIndependenteOptions
{
    public const string SectionName =
        "AnomalyDetection:RuidoExcessivo";
}
