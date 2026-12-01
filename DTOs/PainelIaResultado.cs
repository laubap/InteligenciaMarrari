// Painel "Configuração da IA" (Docs/CONTRATO_TELAS_DEMO.md, B): só leitura.

public sealed class PainelIa
{
    public string ClienteId { get; set; } = "";
    public DateTime GeradoEm { get; set; }
    public ResumoPainelIa Resumo { get; set; } = new();
    public List<ChavePainelIa> Chaves { get; set; } = [];
    public List<DetectorPainelIa> Detectores { get; set; } = [];
    public List<ParametroPainelIa> Decisao { get; set; } = [];
}

public sealed class ResumoPainelIa
{
    public int TagsMonitoradas { get; set; }
    public int TagsComPerfil { get; set; }
    public int TagsComRegime { get; set; }
    public int TagsSomenteRegras { get; set; }
    public int RelacoesAtivas { get; set; }
    public int DetectoresLigados { get; set; }
    public int DetectoresTotal { get; set; }
}

public sealed record ChavePainelIa(string Id, string Nome, bool Ligada, string Descricao);

public sealed class DetectorPainelIa
{
    public string Id { get; set; } = "";
    public string Nome { get; set; } = "";

    /// <summary><c>media</c> (entra na nota com peso) ou <c>regra</c> (confirma sozinho).</summary>
    public string Grupo { get; set; } = "";

    public bool Ligado { get; set; }

    /// <summary><c>chave_desligada</c>, <c>cliente_fora_da_lista</c>, <c>sem_modelo_treinado</c> ou nulo.</summary>
    public string? MotivoDesligado { get; set; }

    public string Descricao { get; set; } = "";
    public double? Peso { get; set; }
    public double? PesoPercentual { get; set; }

    /// <summary>Tags com a regra (ou com modelo, no Isolation Forest); nulo = vale para todas.</summary>
    public int? TagsComRegra { get; set; }

    public List<ParametroPainelIa> Parametros { get; set; } = [];
}

/// <summary><c>Tipo</c>: <c>limite</c>, <c>janela</c> ou <c>chave</c> (<c>Valor</c> booleano).</summary>
public sealed record ParametroPainelIa(
    string Id, string Nome, string Tipo, object Valor, string Unidade, string Texto, string Descricao);
