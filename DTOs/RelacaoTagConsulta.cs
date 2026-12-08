// BACKLOG 45.4: tipos do GET api/relacoes-tags/{clienteId}[/{id}] e das
// gravações (aplicar, restaurar-anterior, ativar, desativar), no padrão do
// D3b do perfil (PerfilTagConsulta): a resposta de toda gravação tem o mesmo
// formato do GET da relação.

/// <summary>Uma relação gravada, o carimbo dela e o resumo da versão para a qual o "voltar" levaria.</summary>
public sealed class RelacaoTagConsulta
{
    public string ClienteId { get; init; } = "";

    /// <summary>Todas as colunas de <c>TagsRelacoesIa</c> (sem a navegação do equipamento).</summary>
    public TagRelacaoIa Relacao { get; init; } = new();

    /// <summary>Carimbo da relação (<c>RelacaoTagsCalibracaoService.CalcularCarimbo</c>): o <c>carimboAtual</c> das gravações.</summary>
    public string Carimbo { get; init; } = "";

    /// <summary>Última versão guardada da relação; nula quando não houver.</summary>
    public VersaoRelacaoResumo? VersaoAnterior { get; init; }
}

/// <summary>Resumo de uma linha de <c>TagsRelacoesVersoesIa</c>: metadados e o que a detecção usa.</summary>
public sealed class VersaoRelacaoResumo
{
    public int Id { get; init; }

    /// <summary>Operação que substituiu este conteúdo (<see cref="OrigemVersaoRelacao"/>).</summary>
    public string Origem { get; init; } = "";

    public DateTime DataVersao { get; init; }

    public string Nome { get; init; } = "";

    public bool Ativo { get; init; }

    public string Entradas { get; init; } = "";

    public double Intercepto { get; init; }

    public double ToleranciaDesvio { get; init; }

    public string? CondicaoEstado { get; init; }

    public int? JanelaMinutos { get; init; }

    public int? PersistenciaMinutos { get; init; }

    public DateTime? PeriodoInicio { get; init; }

    public DateTime? PeriodoFim { get; init; }

    public int? Pontos { get; init; }

    public double? R2 { get; init; }

    public string? SimulacaoId { get; init; }

    public static VersaoRelacaoResumo De(TagRelacaoVersaoIa versao)
    {
        ArgumentNullException.ThrowIfNull(versao);
        return new VersaoRelacaoResumo
        {
            Id = versao.Id,
            Origem = versao.Origem,
            DataVersao = versao.DataVersao,
            Nome = versao.Nome,
            Ativo = versao.Ativo,
            Entradas = versao.Entradas,
            Intercepto = versao.Intercepto,
            ToleranciaDesvio = versao.ToleranciaDesvio,
            CondicaoEstado = versao.CondicaoEstado,
            JanelaMinutos = versao.JanelaMinutos,
            PersistenciaMinutos = versao.PersistenciaMinutos,
            PeriodoInicio = versao.PeriodoInicio,
            PeriodoFim = versao.PeriodoFim,
            Pontos = versao.Pontos,
            R2 = versao.R2,
            SimulacaoId = versao.SimulacaoId
        };
    }
}

/// <summary>Uma linha da lista <c>GET api/relacoes-tags/{clienteId}</c>.</summary>
public sealed class RelacaoTagResumo
{
    public int Id { get; init; }

    public string Nome { get; init; } = "";

    public string TagPrevista { get; init; } = "";

    public bool Ativo { get; init; }

    public string Entradas { get; init; } = "";

    public string? CondicaoEstado { get; init; }

    public double ToleranciaDesvio { get; init; }

    public double? R2 { get; init; }

    public DateTime? PeriodoInicio { get; init; }

    public DateTime? PeriodoFim { get; init; }

    /// <summary>Última alteração da linha (<c>DataAtualizacao</c>; sem ela, <c>DataCriacao</c>).</summary>
    public DateTime DataCalibracao { get; init; }
}

/// <summary>O controller transforma o status em 200, 400, 404 ou 409.</summary>
public enum GravacaoRelacaoStatus
{
    /// <summary>200.</summary>
    Gravado = 0,

    /// <summary>409 <c>simulacao_desconhecida_ou_vencida</c>: id desconhecido, vencido, já usado ou perdido num reinício.</summary>
    SimulacaoDesconhecidaOuVencida = 1,

    /// <summary>400: o id é de outro cliente (não é consumido).</summary>
    SimulacaoDeOutroCliente = 2,

    /// <summary>409 <c>relacao_mudou</c>: a relação não é mais a que a prévia ou a tela viu.</summary>
    RelacaoMudou = 3,

    /// <summary>404 <c>relacao_inexistente</c>.</summary>
    RelacaoInexistente = 4,

    /// <summary>404 <c>sem_versao_anterior</c>.</summary>
    SemVersaoAnterior = 5,

    /// <summary>409 <c>relacao_ativa</c>: só relação inativa pode ser apagada (BACKLOG 48).</summary>
    RelacaoAtiva = 6
}

public sealed class GravacaoRelacaoResultado
{
    public GravacaoRelacaoStatus Status { get; init; }

    public string Mensagem { get; init; } = "";

    /// <summary>Falso quando ativar/desativar encontra a relação já no estado pedido (nada gravado, sem versão).</summary>
    public bool Alterado { get; init; }

    public string? SimulacaoId { get; init; }

    /// <summary>A relação depois da gravação. Nula na recusa.</summary>
    public RelacaoTagConsulta? Consulta { get; init; }
}

/// <summary>Corpo do <c>POST api/relacoes-tags/aplicar</c>.</summary>
public sealed class AplicarRelacaoRequest
{
    public string ClienteId { get; set; } = "";

    /// <summary>Texto, para que um id mal formado dê 400 com mensagem.</summary>
    public string? SimulacaoId { get; set; }
}

/// <summary>Corpo do restaurar-anterior, ativar e desativar.</summary>
public sealed class CarimboRelacaoRequest
{
    /// <summary>Carimbo da relação que a tela mostrou (GET ou última gravação). Obrigatório.</summary>
    public string? CarimboAtual { get; set; }
}

/// <summary>Resultado de apagar uma relação (BACKLOG 48). Preenchido só com <c>Gravado</c>.</summary>
public sealed class ApagarRelacaoResultado
{
    public GravacaoRelacaoStatus Status { get; init; }

    public string Mensagem { get; init; } = "";

    public string? ClienteId { get; init; }

    public int? Id { get; init; }

    public string? TagName { get; init; }

    public string? Nome { get; init; }

    /// <summary>Id da linha de <c>TagsRelacoesVersoesIa</c> que guardou a relação apagada.</summary>
    public int? VersaoId { get; init; }
}
