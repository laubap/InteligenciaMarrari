using System.Globalization;
using System.Text.Json.Serialization;
using IAApi.Services.AnomalyDetection.RegrasTag;

// BACKLOG 45.3: pedido e resposta da prévia da relação entre tags
// (POST api/relacoes-tags/simular) e da rota de estados observados
// (GET api/relacoes-tags/{clienteId}/estados). Nada aqui é gravado.

/// <summary>Corpo do <c>POST api/relacoes-tags/simular</c>.</summary>
public sealed class SimularRelacaoRequest
{
    public string ClienteId { get; set; } = "";

    /// <summary>Relação existente a recalibrar (para comparar com a atual); nulo numa relação nova.</summary>
    public int? RelacaoId { get; set; }

    public string Nome { get; set; } = "";

    public string TagPrevista { get; set; } = "";

    /// <summary>
    /// Tags de entrada; os coeficientes saem da calibração. BACKLOG 46
    /// (T46.4): com expoente opcional, <c>tag^p</c> (p de 0,5 a 3).
    /// </summary>
    public List<string>? Entradas { get; set; }

    /// <summary>BACKLOG 46 (T46.4): τ fixo em minutos (1 a 2000); nulo = relação estática.</summary>
    public double? TauMinutos { get; set; }

    /// <summary><c>queda</c>, <c>subida</c> ou <c>ambos</c> (só com τ); nulo = sem regra de descontinuidade.</summary>
    public string? SentidoDescontinuidade { get; set; }

    /// <summary>Multiplicador do σ do passo (só com o sentido); nulo = o padrão da chave.</summary>
    public double? MultiplicadorDescontinuidade { get; set; }

    /// <summary>Condição de estado opcional (vazia = qualquer estado).</summary>
    public List<ValorEstado>? Condicao { get; set; }

    /// <summary>Período normal, horário local do PC; recorte [Inicio, Fim).</summary>
    public DateTime? Inicio { get; set; }

    public DateTime? Fim { get; set; }
}

/// <summary>Uma tag e um valor de estado (condição pedida ou combinação observada).</summary>
public sealed class ValorEstado
{
    public string Tag { get; set; } = "";

    public double Valor { get; set; }
}

/// <summary>
/// Resposta da prévia. Nunca grava (<see cref="Gravado"/> sempre falso). Com
/// bloqueios, o controller responde <c>400</c> com este corpo, só com os
/// bloqueios (como no D2b-2 do perfil): candidato, série e avisos vazios.
/// Bloqueios, avisos e informações no formato <c>{ codigo, mensagem, valor, limite }</c>.
/// </summary>
public sealed class SimulacaoRelacaoResultado
{
    public string Mensagem { get; set; } = "";

    public bool Gravado { get; } = false;

    public string ClienteId { get; set; } = "";

    public int? RelacaoId { get; set; }

    public string Nome { get; set; } = "";

    public string TagPrevista { get; set; } = "";

    public DateTime Inicio { get; set; }

    public DateTime Fim { get; set; }

    public List<AvisoTreinoPerfil> Bloqueios { get; set; } = [];

    /// <summary>Texto original do Bridge quando a busca falhou; nulo nos outros casos.</summary>
    public string? DetalheBridge { get; set; }

    /// <summary>Id para aplicar exatamente este candidato (45.4). Nulo com bloqueio.</summary>
    public string? SimulacaoId { get; set; }

    public DateTime? ValidaAte { get; set; }

    /// <summary>Carimbo da relação atual que a prévia viu (<c>"sem-relacao"</c> numa relação nova).</summary>
    public string? CarimboAtual { get; set; }

    public CandidatoRelacao? Candidato { get; set; }

    /// <summary>Relação gravada hoje (todas as colunas), quando a prévia é de uma relação existente.</summary>
    public TagRelacaoIa? Atual { get; set; }

    /// <summary>Minutos de relógio do período.</summary>
    public int? MinutosPeriodo { get; set; }

    /// <summary>Percentual dos minutos do período com janela avaliável.</summary>
    public double? Aplicabilidade { get; set; }

    /// <summary>Maior |desvio| ÷ tolerância no próprio período.</summary>
    public double? FolgaPeriodo { get; set; }

    public IReadOnlyList<PontoSerieRelacao> Serie { get; set; } = [];

    /// <summary>BACKLOG 46 (T46.4): descontinuidades no período (só com τ; omitido na relação estática).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<DescontinuidadeRelacao>? Descontinuidades { get; set; }

    /// <summary>
    /// Combinações das tags de estado no período: as da condição; sem
    /// condição, as tags de estado do equipamento cadastradas para o cliente.
    /// </summary>
    public List<EstadoObservado> EstadosObservados { get; set; } = [];

    /// <summary>Avisos com o campo <c>tag</c> (T45.4b); bloqueios e informações seguem o formato do D2b-2.</summary>
    public List<AvisoRelacaoTags> Avisos { get; set; } = [];

    public List<AvisoTreinoPerfil> Informacoes { get; set; } = [];
}

/// <summary>
/// Candidato da prévia: o que a 45.4 grava ao aplicar, sem nova busca.
/// Imutável (o mesmo objeto fica guardado no store).
/// </summary>
public sealed record CandidatoRelacao
{
    public string TagPrevista { get; init; } = "";

    public string Nome { get; init; } = "";

    public double Intercepto { get; init; }

    public IReadOnlyList<CoeficienteRelacao> Coeficientes { get; init; } = [];

    /// <summary>Entradas na forma gravada (<c>tag=coeficiente;...</c>, coeficiente em "R").</summary>
    public string Entradas { get; init; } = "";

    /// <summary>Condição na forma gravada (<c>tag=valor;...</c>); nula = qualquer estado.</summary>
    public string? CondicaoEstado { get; init; }

    public double Sigma1Minuto { get; init; }

    public double SigmaJanela { get; init; }

    public double ToleranciaDesvio { get; init; }

    public double Multiplicador { get; init; }

    public int JanelaMinutos { get; init; }

    public int PersistenciaMinutos { get; init; }

    public double? R2 { get; init; }

    public int Pontos { get; init; }

    public int JanelasAvaliaveis { get; init; }

    public DateTime PeriodoInicio { get; init; }

    public DateTime PeriodoFim { get; init; }

    // BACKLOG 46 (T46.4): relação dinâmica. Nulos na estática e omitidos no
    // JSON (a resposta da estática fica igual à da 45.3).

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? TauMinutos { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SentidoDescontinuidade { get; init; }

    /// <summary>O do pedido (nulo = o padrão da chave, como na linha gravada).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? MultiplicadorDescontinuidade { get; init; }

    /// <summary>Multiplicador × σ do passo (só informação; não é gravado: o detector recalcula).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? LimiteDescontinuidade { get; init; }

    /// <summary>
    /// Linha solta (nunca adicionada a um contexto) com os valores do
    /// candidato: serve para validar agora e para gravar na 45.4.
    /// </summary>
    public TagRelacaoIa ParaLinha(
        string clienteId,
        string? simulacaoId = null) =>
        new()
        {
            ClienteId = clienteId,
            TagName = TagPrevista,
            Nome = Nome,
            Ativo = true,
            Entradas = Entradas,
            Intercepto = Intercepto,
            Sigma1Minuto = Sigma1Minuto,
            ToleranciaDesvio = ToleranciaDesvio,
            Multiplicador = Multiplicador,
            CondicaoEstado = CondicaoEstado,
            JanelaMinutos = JanelaMinutos,
            PersistenciaMinutos = PersistenciaMinutos,
            PeriodoInicio = PeriodoInicio,
            PeriodoFim = PeriodoFim,
            Pontos = Pontos,
            R2 = R2,
            SimulacaoId = simulacaoId,
            TauMinutos = TauMinutos,
            SentidoDescontinuidade = SentidoDescontinuidade,
            MultiplicadorDescontinuidade = MultiplicadorDescontinuidade
        };

    /// <summary>Texto canônico das entradas a partir dos coeficientes (o parser da 45.1 confere).</summary>
    public static string FormatarEntradas(IEnumerable<CoeficienteRelacao> coeficientes) =>
        EntradasRelacaoMapa.Parse(
                string.Join(";", coeficientes.Select(c =>
                    c.Termo() + "=" + c.Coeficiente.ToString("R", CultureInfo.InvariantCulture))))
            .Formatar();
}

/// <summary>
/// Coeficiente de uma entrada. BACKLOG 46 (T46.4): <see cref="Expoente"/>
/// nulo = 1 (omitido no JSON, como na 45.3).
/// </summary>
public sealed record CoeficienteRelacao(
    string Tag,
    double Coeficiente,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Expoente = null)
{
    /// <summary><c>tag</c> ou <c>tag^p</c>, como no texto gravado.</summary>
    public string Termo() =>
        new EntradaRelacao(Tag, Coeficiente, Expoente ?? 1).Termo();
}

/// <summary>Ponto da série por minuto da prévia (horário local do PC, início do minuto).</summary>
public sealed class PontoSerieRelacao
{
    public DateTime DataHora { get; set; }

    public double? Real { get; set; }

    /// <summary>Nulo quando falta alguma entrada no minuto.</summary>
    public double? Previsto { get; set; }

    public double? Residuo { get; set; }

    /// <summary>Média dos resíduos da janela que termina no minuto; nulo se a janela não é avaliável.</summary>
    public double? Desvio { get; set; }

    public bool NaCondicao { get; set; }

    /// <summary>
    /// BACKLOG 46 (T46.4), só com τ: passo de 1 min
    /// [y(m) − y(m−1)] − [Eq(m) − y(m−1)] / τ (omitido na estática).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Passo { get; set; }

    /// <summary>Só com τ: verdadeiro no minuto de uma descontinuidade (o previsto recomeça no real); omitido nos outros.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Descontinuidade { get; set; }
}

/// <summary>BACKLOG 46 (T46.4): uma descontinuidade no período da prévia.</summary>
public sealed class DescontinuidadeRelacao
{
    public DateTime DataHora { get; set; }

    /// <summary>O passo de 1 min que passou do limite no sentido pedido.</summary>
    public double Passo { get; set; }
}

/// <summary>Uma combinação de valores das tags de estado e quanto tempo ela durou no período.</summary>
public sealed class EstadoObservado
{
    public List<ValorEstado> Valores { get; set; } = [];

    public int Minutos { get; set; }

    /// <summary>Percentual dos minutos do período.</summary>
    public double Percentual { get; set; }
}

/// <summary>Resposta do <c>GET api/relacoes-tags/{clienteId}/estados</c> (só leitura).</summary>
public sealed class EstadosObservadosResultado
{
    public string ClienteId { get; set; } = "";

    public List<string> Tags { get; set; } = [];

    public DateTime Inicio { get; set; }

    public DateTime Fim { get; set; }

    public int? MinutosPeriodo { get; set; }

    /// <summary>Minutos do período em que falta leitura de alguma das tags.</summary>
    public int? MinutosSemLeitura { get; set; }

    /// <summary>T45.5: as combinações com o rótulo de cada valor (tipo próprio; ver <see cref="EstadoObservadoRotulado"/>).</summary>
    public List<EstadoObservadoRotulado> Combinacoes { get; set; } = [];

    public List<AvisoTreinoPerfil> Bloqueios { get; set; } = [];

    public string? DetalheBridge { get; set; }
}

/// <summary>
/// T45.5: valor de uma tag de estado numa combinação da rota
/// <c>estados</c>, com o rótulo do cadastro (<c>RotulosEstados</c> da
/// <c>TagsEstadosEquipamentoIa</c>). <see cref="Rotulo"/> é nulo quando a
/// tag não tem rótulos cadastrados ou o valor não está entre eles. Tipo
/// próprio para não mudar o <see cref="ValorEstado"/>, que também é a
/// condição do pedido da prévia.
/// </summary>
public sealed class ValorEstadoRotulado
{
    public string Tag { get; set; } = "";

    public double Valor { get; set; }

    public string? Rotulo { get; set; }
}

/// <summary>
/// T45.5: o <see cref="EstadoObservado"/> da rota <c>estados</c>, com o
/// rótulo de cada valor. A prévia (<c>simular</c>) continua com o
/// <see cref="EstadoObservado"/>, sem o campo.
/// </summary>
public sealed class EstadoObservadoRotulado
{
    public List<ValorEstadoRotulado> Valores { get; set; } = [];

    public int Minutos { get; set; }

    /// <summary>Percentual dos minutos do período.</summary>
    public double Percentual { get; set; }
}

/// <summary>T45.5: um valor do estado e o seu rótulo no cadastro.</summary>
public sealed class RotuloEstado
{
    public double Valor { get; set; }

    public string Rotulo { get; set; } = "";
}

/// <summary>
/// T45.4b: aviso da prévia da relação. Mesmos campos do
/// <see cref="AvisoTreinoPerfil"/> (código e mensagem sem mudança) mais
/// <see cref="Tag"/>: a tag a que o aviso se refere (<c>buraco</c>,
/// <c>valor_congelado</c>); nula nos avisos que não são de uma tag. Tipo
/// próprio para não acrescentar o campo à resposta do perfil (D2b-2).
/// </summary>
public sealed class AvisoRelacaoTags
{
    public string Codigo { get; set; } = "";

    public string Mensagem { get; set; } = "";

    public double? Valor { get; set; }

    public double? Limite { get; set; }

    public string? Tag { get; set; }
}

/// <summary>
/// T45.4b: uma tag de estado já cadastrada para o cliente, para a tela
/// montar a condição sem buscar no Bridge. Vem de
/// <c>TagsEstadosEquipamentoIa</c> (com o equipamento) e das tags de estado
/// dos regimes operacionais (componente 1 e componentes 2..N).
/// </summary>
public sealed class TagEstadoCadastrada
{
    public string Tag { get; set; } = "";

    /// <summary>Está em <c>TagsEstadosEquipamentoIa</c>.</summary>
    public bool EstadoEquipamento { get; set; }

    /// <summary>Ativa em <c>TagsEstadosEquipamentoIa</c>; nulo se não está lá.</summary>
    public bool? EstadoEquipamentoAtivo { get; set; }

    public int? EquipamentoIaId { get; set; }

    public string? Equipamento { get; set; }

    /// <summary>
    /// T45.5: rótulos de todos os valores do estado (<c>RotulosEstados</c>),
    /// na ordem cadastrada; nulo quando a linha não tem rótulos, quando a
    /// tag só vem de regime ou quando o texto no banco é inválido.
    /// </summary>
    public List<RotuloEstado>? RotulosEstados { get; set; }

    /// <summary>Usada como tag de estado em algum regime operacional do cliente.</summary>
    public bool Regime { get; set; }

    /// <summary>Tags analisadas cujos regimes usam esta tag de estado (ordenadas).</summary>
    public List<string> TagsDosRegimes { get; set; } = [];
}

/// <summary>Resposta do <c>GET api/relacoes-tags/{clienteId}/tags-estado</c> (só leitura do banco).</summary>
public sealed class TagsEstadoResultado
{
    public string ClienteId { get; set; } = "";

    public List<TagEstadoCadastrada> Tags { get; set; } = [];
}
