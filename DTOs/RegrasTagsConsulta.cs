using System.Text.Json.Serialization;

// Consulta das regras por tag: resposta do GET api/regras-tags/{clienteId}
// (só leitura do banco). Contrato combinado com o IAFront
// (src/services/regrasTags.ts). Tipos próprios: o TagIaConfig continua com o
// [JsonIgnore] no SomenteEvidenciaIndependente, e as rotas que o devolvem
// não mudam.

/// <summary>Regras cadastradas de uma tag. Só entram tags com alguma regra ou com "só regras".</summary>
public sealed class RegrasDaTag
{
    public string TagName { get; set; } = "";

    /// <summary>
    /// <c>TagsIaConfig.SomenteEvidenciaIndependente</c>: a tag é avaliada só
    /// pelas regras (sem os detectores do perfil).
    /// </summary>
    public bool SomenteRegras { get; set; }

    public FaixaValidaRegra? FaixaValida { get; set; }

    public EstadoEquipamentoRegra? EstadoEquipamento { get; set; }

    public ContadorVidaRegra? ContadorVida { get; set; }

    public ValorCongeladoRegra? ValorCongelado { get; set; }

    public BalancoMassaRegra? BalancoMassa { get; set; }

    /// <summary>Relações entre tags em que a tag é a prevista ou uma entrada (ordem de Id).</summary>
    public List<RelacaoDaTag> Relacoes { get; set; } = [];
}

/// <summary>Linha ativa de <c>TagsFaixasValidasIa</c>.</summary>
public sealed class FaixaValidaRegra
{
    public double Minimo { get; set; }

    public double Maximo { get; set; }

    public bool MinimoIndicaFalha { get; set; }

    public bool MaximoIndicaFalha { get; set; }

    /// <summary>A chave <c>AnomalyDetection:FaixaValida</c> está ligada para o cliente.</summary>
    public bool Ligada { get; set; }
}

/// <summary>Linha ativa de <c>TagsEstadosEquipamentoIa</c>.</summary>
public sealed class EstadoEquipamentoRegra
{
    public string? Equipamento { get; set; }

    /// <summary>Valores que geram alerta (<c>EstadosAnomalos</c>), com o rótulo (nulo sem rótulo).</summary>
    public List<EstadoAnomaloRotulado> EstadosAnomalos { get; set; } = [];

    /// <summary>Rótulos de todos os valores (<c>RotulosEstados</c>), na ordem cadastrada; vazio sem rótulos.</summary>
    public List<RotuloEstado> Rotulos { get; set; } = [];

    /// <summary>A chave <c>AnomalyDetection:EstadoEquipamento</c> está ligada para o cliente.</summary>
    public bool Ligada { get; set; }
}

public sealed class EstadoAnomaloRotulado
{
    public double Valor { get; set; }

    public string? Rotulo { get; set; }
}

/// <summary>Linha ativa de <c>TagsContadoresVidaIa</c>.</summary>
public sealed class ContadorVidaRegra
{
    public double AvancoEsperadoPorMinuto { get; set; }

    /// <summary>Nulo = o contador não volta a 0.</summary>
    public double? ValorMaximo { get; set; }

    /// <summary>A chave <c>AnomalyDetection:ContadorVida</c> está ligada para o cliente.</summary>
    public bool Ligada { get; set; }
}

/// <summary>Linha ativa de <c>TagsValoresCongeladosIa</c> (ajuste da tag).</summary>
public sealed class ValorCongeladoRegra
{
    /// <summary>O da linha; nulo na linha = o padrão da chave.</summary>
    public double MinimoMinutos { get; set; }

    /// <summary>A chave <c>AnomalyDetection:ValorCongelado</c> está ligada para o cliente.</summary>
    public bool Ligada { get; set; }
}

/// <summary>Linha ativa de <c>TagsBalancosMassaIa</c> em que a tag é o nível ou uma das vazões.</summary>
public sealed class BalancoMassaRegra
{
    /// <summary><c>nivel</c> ou <c>vazao</c>.</summary>
    public string Papel { get; set; } = "";

    /// <summary><c>tag=fator;…</c> (fator + entra, − sai), forma canônica.</summary>
    public string Fluxos { get; set; } = "";

    /// <summary>A tag de nível do balanço; só no papel <c>vazao</c>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TagNivel { get; set; }

    /// <summary>A chave <c>AnomalyDetection:BalancoMassa</c> está ligada para o cliente.</summary>
    public bool Ligada { get; set; }
}

/// <summary>Uma linha de <c>TagsRelacoesIa</c> (ativa ou não).</summary>
public sealed class RelacaoDaTag
{
    public int Id { get; set; }

    public string Nome { get; set; } = "";

    /// <summary><c>prevista</c> (a IA estima esta tag) ou <c>entrada</c> (esta tag ajuda a estimar outra).</summary>
    public string Papel { get; set; } = "";

    public bool Ativa { get; set; }
}
