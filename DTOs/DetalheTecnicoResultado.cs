using IAApi.Services.Unidades;

// Detalhe técnico da anomalia ou do episódio (Docs/CONTRATO_TELAS_DEMO.md, C).

public sealed class DetalheTecnicoAnomalia
{
    public int Id { get; set; }
    public string ClienteId { get; set; } = "";
    public string Escopo { get; set; } = "";
    public bool DetalheDisponivel { get; set; }
    public bool UnidadesDisponiveis { get; set; }
    public TagDetalhe Tag { get; set; } = null!;
    public bool EhAnomalia { get; set; }
    public DateTime? DataHoraLeitura { get; set; }
    public DateTime DataDeteccao { get; set; }
    public EpisodioDetalhe? Episodio { get; set; }
    public string Mensagem { get; set; } = "";
    public double Nota { get; set; }
    public double? NotaMinima { get; set; }
    public double? NotaMedia { get; set; }
    public string? OrigemDecisao { get; set; }
    public Medida Medido { get; set; } = null!;
    public FaixaNormalDetalhe? FaixaNormal { get; set; }
    public List<DetectorDetalhe> Detectores { get; set; } = [];
    public List<RelacaoDetalhe> Relacoes { get; set; } = [];
    public List<RegraDetalhe> Regras { get; set; } = [];
    public List<EquipamentoDetalhe> Equipamentos { get; set; } = [];
    public List<OutraTagDetalhe> OutrasTags { get; set; } = [];
    public SerieDetalhe Serie { get; set; } = new();
}

public sealed record TagDetalhe(string TagName, string? Descricao, string? Tipo, string Unidade, string? UnidadeCatalogo, string? Equipamento);

public sealed record EpisodioDetalhe(
    DateTime Inicio, DateTime Fim, bool EmAndamento, int Leituras, int IdPrimeira, int IdMaisRecente, double NotaMaxima);

public sealed record FaixaNormalDetalhe(
    string Origem, EstadoRegimeDetalhe? Estado, Medida Minimo, Medida Maximo, Medida Media, string Posicao, string Frase);

public sealed record EstadoRegimeDetalhe(string Chave, string Texto, int? Amostras);

public sealed record DetectorDetalhe(
    string Id, string Nome, string Grupo, bool Disparou, double Nota, double? Peso,
    int LeiturasQueDisparou, DateTime? PrimeiroDisparo, string Frase);

public sealed record RelacaoDetalhe(
    int? RelacaoId, string Nome, bool Decisiva, bool Confirmada, Medida? Esperado, Medida Medido, Medida? DesvioMedio,
    Medida Tolerancia, int? JanelaMinutos, int? PersistenciaMinutos,
    List<EntradaRelacaoDetalhe> Entradas, List<CondicaoRelacaoDetalhe> Condicao, string Frase);

public sealed record EntradaRelacaoDetalhe(string TagName, string? Descricao, Medida? Medido);

public sealed record CondicaoRelacaoDetalhe(string TagName, string? Equipamento, string? Rotulo, double? Leitura);

public sealed record RegraDetalhe(
    string Regra, string Nome, bool Disparou, Medida Medido, List<LimiteRegraDetalhe> Limites, string Frase);

public sealed record LimiteRegraDetalhe(string Nome, string Texto, double? Leitura);

public sealed record EquipamentoDetalhe(
    string TagName, string Equipamento, double? Leitura, string? Rotulo, bool? Anomalo, DateTime? DataHora);

public sealed record OutraTagDetalhe(
    string TagName, string? Descricao, int IdAnomalia, double Nota, bool MesmoMinuto, DateTime Inicio, string Mensagem);

public sealed class SerieDetalhe
{
    public bool Disponivel { get; set; }
    public string Unidade { get; set; } = "";
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public List<PontoSerieDetalhe> Pontos { get; set; } = [];
    public List<FaixaSerieDetalhe> Faixas { get; set; } = [];

    /// <summary>Reservado para a linha do esperado pela relação; vazio por enquanto.</summary>
    public List<PontoEsperadoDetalhe> Esperado { get; set; } = [];
}

public sealed record PontoSerieDetalhe(DateTime DataHora, double Valor, double Leitura, bool Anomalia);

public sealed record PontoEsperadoDetalhe(DateTime DataHora, double Valor);

public sealed record FaixaSerieDetalhe(
    DateTime Inicio, DateTime Fim, double Minimo, double Maximo, double Media, string Origem, EstadoRegimeDetalhe? Estado);
