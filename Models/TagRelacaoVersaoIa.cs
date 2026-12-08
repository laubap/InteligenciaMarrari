// BACKLOG 45: versão de uma relação entre tags, no padrão da versão do perfil
// (BACKLOG 37, D3a: TagPerfilVersaoIa). Cada linha é a cópia COMPLETA da linha
// de TagsRelacoesIa que uma gravação ia sobrescrever, guardada na mesma
// transação da gravação.
//
// Origem e DataVersao descrevem a OPERAÇÃO que substituiu o conteúdo
// guardado. A origem do próprio conteúdo (período, simulação, pontos, R²)
// já faz parte da relação e vem na cópia.
//
// A detecção não lê esta tabela: a predição lê só TagsRelacoesIa.
public class TagRelacaoVersaoIa
{
    public int Id { get; set; }

    // Id da linha de TagsRelacoesIa copiada. Sem FK, como em PerfisVersoesIa:
    // o histórico não pode bloquear nem sumir junto com a relação.
    public int RelacaoIaId { get; set; }

    // ----- Cópia de todas as colunas de TagsRelacoesIa (menos Id) -----

    public string ClienteId { get; set; } = "";

    public string TagName { get; set; } = "";

    public string Nome { get; set; } = "";

    public bool Ativo { get; set; }

    public string Entradas { get; set; } = "";

    public double Intercepto { get; set; }

    public double Sigma1Minuto { get; set; }

    public double ToleranciaDesvio { get; set; }

    public double Multiplicador { get; set; }

    public string? CondicaoEstado { get; set; }

    public int? JanelaMinutos { get; set; }

    public int? PersistenciaMinutos { get; set; }

    public DateTime? PeriodoInicio { get; set; }

    public DateTime? PeriodoFim { get; set; }

    public int? Pontos { get; set; }

    public double? R2 { get; set; }

    public string? SimulacaoId { get; set; }

    // BACKLOG 46 (T46.1): relação dinâmica e descontinuidade.
    public double? TauMinutos { get; set; }

    public string? SentidoDescontinuidade { get; set; }

    public double? MultiplicadorDescontinuidade { get; set; }

    // Sem FK (o equipamento pode ser apagado depois; a versão é histórico).
    public int? EquipamentoIaId { get; set; }

    public string? Observacao { get; set; }

    public DateTime DataCriacao { get; set; }

    public DateTime? DataAtualizacao { get; set; }

    // ----- Metadados da operação que substituiu este conteúdo -----

    // Um dos valores de OrigemVersaoRelacao.
    public string Origem { get; set; } = "";

    // Quando a versão foi guardada (horário local do PC).
    public DateTime DataVersao { get; set; }

    /// <summary>
    /// Copia todas as colunas de <paramref name="relacao"/>. Chamar
    /// <b>antes</b> de alterar a relação. Um teste por reflexão falha se
    /// <see cref="TagRelacaoIa"/> ganhar coluna que esta cópia não leva.
    /// </summary>
    public static TagRelacaoVersaoIa CopiarDe(
        TagRelacaoIa relacao,
        string origem,
        DateTime dataVersao)
    {
        ArgumentNullException.ThrowIfNull(relacao);

        if (!OrigemVersaoRelacao.EhValida(origem))
        {
            throw new ArgumentException(
                $"Origem de versão desconhecida: '{origem}'.",
                nameof(origem));
        }

        return new TagRelacaoVersaoIa
        {
            RelacaoIaId = relacao.Id,
            ClienteId = relacao.ClienteId,
            TagName = relacao.TagName,
            Nome = relacao.Nome,
            Ativo = relacao.Ativo,
            Entradas = relacao.Entradas,
            Intercepto = relacao.Intercepto,
            Sigma1Minuto = relacao.Sigma1Minuto,
            ToleranciaDesvio = relacao.ToleranciaDesvio,
            Multiplicador = relacao.Multiplicador,
            CondicaoEstado = relacao.CondicaoEstado,
            JanelaMinutos = relacao.JanelaMinutos,
            PersistenciaMinutos = relacao.PersistenciaMinutos,
            PeriodoInicio = relacao.PeriodoInicio,
            PeriodoFim = relacao.PeriodoFim,
            Pontos = relacao.Pontos,
            R2 = relacao.R2,
            SimulacaoId = relacao.SimulacaoId,
            TauMinutos = relacao.TauMinutos,
            SentidoDescontinuidade = relacao.SentidoDescontinuidade,
            MultiplicadorDescontinuidade = relacao.MultiplicadorDescontinuidade,
            EquipamentoIaId = relacao.EquipamentoIaId,
            Observacao = relacao.Observacao,
            DataCriacao = relacao.DataCriacao,
            DataAtualizacao = relacao.DataAtualizacao,
            Origem = origem,
            DataVersao = dataVersao
        };
    }

    /// <summary>
    /// O conteúdo guardado como um <see cref="TagRelacaoIa"/> solto (com
    /// <c>Id = RelacaoIaId</c>), para comparar e, na 45.4, restaurar.
    /// </summary>
    public TagRelacaoIa ParaRelacao() =>
        new()
        {
            Id = RelacaoIaId,
            ClienteId = ClienteId,
            TagName = TagName,
            Nome = Nome,
            Ativo = Ativo,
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
            SimulacaoId = SimulacaoId,
            TauMinutos = TauMinutos,
            SentidoDescontinuidade = SentidoDescontinuidade,
            MultiplicadorDescontinuidade = MultiplicadorDescontinuidade,
            EquipamentoIaId = EquipamentoIaId,
            Observacao = Observacao,
            DataCriacao = DataCriacao,
            DataAtualizacao = DataAtualizacao
        };
}

/// <summary>
/// Valores de <see cref="TagRelacaoVersaoIa.Origem"/>. Validados no código,
/// sem CHECK no banco (como em <see cref="OrigemVersaoPerfil"/>).
/// </summary>
public static class OrigemVersaoRelacao
{
    /// <summary>Aplicar uma prévia de calibração (<c>POST api/relacoes-tags/aplicar</c>).</summary>
    public const string Calibracao = "calibracao";

    /// <summary>"Voltar ao anterior".</summary>
    public const string Restauracao = "restauracao";

    /// <summary>Ativar a relação.</summary>
    public const string Ativacao = "ativacao";

    /// <summary>Desativar a relação.</summary>
    public const string Desativacao = "desativacao";

    /// <summary>
    /// Apagar a relação inativa (BACKLOG 48, <c>DELETE api/relacoes-tags/{clienteId}/{id}</c>):
    /// a linha inteira fica guardada aqui e sai de <c>TagsRelacoesIa</c>.
    /// </summary>
    public const string Apagada = "apagada";

    public static bool EhValida(string? origem) =>
        origem is Calibracao or Restauracao or Ativacao or Desativacao or Apagada;
}
