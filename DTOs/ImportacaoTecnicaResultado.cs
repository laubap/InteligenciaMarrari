// Importação técnica (Docs/CONTRATO_TELAS_DEMO.md, A): prévia e resultado.

public sealed class PreviaImportacao
{
    public string ClienteId { get; set; } = "";
    public bool PodeAplicar { get; set; }
    public string? Hash { get; set; }
    public bool UnidadesDisponiveis { get; set; }
    public ResumoImportacao Resumo { get; set; } = new();
    public List<ErroImportacao> Erros { get; set; } = [];
    public List<AvisoImportacao> Avisos { get; set; } = [];
    public List<EquipamentoImportacao> Equipamentos { get; set; } = [];
    public List<TagImportacao> Tags { get; set; } = [];
}

/// <summary><c>Tags</c> conta as tags listadas; os outros contam itens (tag + seção).</summary>
public sealed class ResumoImportacao
{
    public int Tags { get; set; }
    public int Entra { get; set; }
    public int Muda { get; set; }
    public int Sai { get; set; }
    public int Igual { get; set; }
    public int Ignorado { get; set; }
}

public sealed record ErroImportacao(
    string Codigo, string? Secao, int? Indice, string? Tag, string? Campo, string Mensagem);

public sealed record AvisoImportacao(string Codigo, string? Secao, string? Tag, string Mensagem);

public sealed record EquipamentoImportacao(string Nome, string Situacao);

public sealed class TagImportacao
{
    public string TagName { get; set; } = "";
    public string? TagArquivo { get; set; }
    public string? Descricao { get; set; }
    public string Situacao { get; set; } = "";
    public List<ItemImportacao> Itens { get; set; } = [];
}

public sealed class ItemImportacao
{
    public string Secao { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Situacao { get; set; } = "";
    public string Frase { get; set; } = "";
    public List<CampoImportacao> Campos { get; set; } = [];
}

public sealed record CampoImportacao(
    string Campo, string Titulo, string? Antes, string? Depois, double? LeituraAntes, double? LeituraDepois, bool Mudou);

public sealed class ResultadoImportacao
{
    public string ClienteId { get; set; } = "";
    public bool Alterado { get; set; }
    public string Hash { get; set; } = "";
    public DateTime AplicadoEm { get; set; }
    public ResumoImportacao Resumo { get; set; } = new();
    public List<string> EquipamentosCriados { get; set; } = [];
    public List<AvisoImportacao> Avisos { get; set; } = [];

    /// <summary>O que havia antes, no formato do arquivo: importá-lo desfaz a importação.</summary>
    public ArquivoTecnico ArquivoAnterior { get; set; } = new();
}

/// <summary>Configuração técnica do cliente no formato do arquivo (sem relações).</summary>
public sealed class ArquivoTecnico
{
    public string Cliente { get; set; } = "";
    public List<Dictionary<string, object>> TiposTag { get; set; } = [];
    public List<Dictionary<string, object>> EquipamentosTag { get; set; } = [];
    public List<Dictionary<string, object>> Regimes { get; set; } = [];
    public List<Dictionary<string, object>> ContadorVida { get; set; } = [];
    public List<Dictionary<string, object>> EstadoEquipamento { get; set; } = [];
    public List<Dictionary<string, object>> FaixaValida { get; set; } = [];
    public List<Dictionary<string, object>> ValorCongelado { get; set; } = [];
    public List<Dictionary<string, object>> SomenteEvidenciaIndependente { get; set; } = [];
    public List<Dictionary<string, object>> BalancoMassa { get; set; } = [];

    /// <summary>Comparação IA × CLP (<c>{}</c> = nenhuma; nulo = banco sem a migration T48, seção fora do arquivo).</summary>
    public Dictionary<string, object>? ComparacaoClp { get; set; }
}
