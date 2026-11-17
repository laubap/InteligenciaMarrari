// BACKLOG 37, D3b (27.3b; Docs/PLANO_PRODUTO.md §3.4 e §9.2): tipos do
// GET /api/tags/perfis/{clienteId}/{tagName} e do
// POST /api/tags/perfis/{clienteId}/{tagName}/restaurar-anterior.
//
// Tipos próprios porque o GravacaoPerfilSimuladoResultado descreve outra
// operação (gravar uma simulação, com período e simulacaoId).

// Perfil atual de uma tag, o carimbo dele e o resumo da versão para a qual o
// "voltar" levaria. Mesmo formato na resposta do GET e do voltar (decisão da
// responsável, 17/11).
public sealed class PerfilTagConsulta
{
    public string ClienteId { get; init; } = "";

    public string TagName { get; init; } = "";

    // Todas as colunas de PerfisIa.
    public TagPerfilIa Perfil { get; init; } = new();

    // Carimbo do perfil atual (PerfilTagService.CalcularCarimbo). É o valor a
    // enviar como carimboAtual no voltar.
    public string Carimbo { get; init; } = "";

    // Última versão guardada da tag; nula quando não houver.
    public VersaoPerfilResumo? VersaoAnterior { get; init; }
}

// Resumo de uma linha de PerfisVersoesIa (decisão de 17/11): metadados da
// versão, data do treino, pontos usados e os 4 campos que a detecção lê
// (PredictionDetectionPreparationService: Media, DesvioPadrao,
// VariacaoMinimaRelevante e ConfiancaDeadband).
public sealed class VersaoPerfilResumo
{
    public int Id { get; init; }

    // Operação que substituiu este conteúdo (OrigemVersaoPerfil).
    public string Origem { get; init; } = "";

    public DateTime DataVersao { get; init; }

    public DateTime? PeriodoInicio { get; init; }

    public DateTime? PeriodoFim { get; init; }

    public string? SimulacaoId { get; init; }

    public DateTime DataTreinamento { get; init; }

    public int TotalRegistrosUsados { get; init; }

    public double Media { get; init; }

    public double DesvioPadrao { get; init; }

    public double VariacaoMinimaRelevante { get; init; }

    public double ConfiancaDeadband { get; init; }

    public static VersaoPerfilResumo De(
        TagPerfilVersaoIa versao)
    {
        ArgumentNullException.ThrowIfNull(
            versao);

        return new VersaoPerfilResumo
        {
            Id = versao.Id,
            Origem = versao.Origem,
            DataVersao = versao.DataVersao,
            PeriodoInicio = versao.PeriodoInicio,
            PeriodoFim = versao.PeriodoFim,
            SimulacaoId = versao.SimulacaoId,
            DataTreinamento = versao.DataTreinamento,
            TotalRegistrosUsados = versao.TotalRegistrosUsados,
            Media = versao.Media,
            DesvioPadrao = versao.DesvioPadrao,
            VariacaoMinimaRelevante = versao.VariacaoMinimaRelevante,
            ConfiancaDeadband = versao.ConfiancaDeadband
        };
    }
}

// O controller transforma o Status em 200, 404 ou 409.
public enum RestauracaoPerfilStatus
{
    Restaurado = 0,

    // 404 sem_perfil_atual (decisão 5 do D3).
    SemPerfilAtual = 1,

    // 409 perfil_atual_mudou: o carimboAtual não bate com o perfil gravado.
    PerfilAtualMudou = 2,

    // 404 sem_versao_anterior.
    SemVersaoAnterior = 3
}

public sealed class RestauracaoPerfilResultado
{
    public RestauracaoPerfilStatus Status { get; init; }

    public string Mensagem { get; init; } = "";

    // Perfil depois do voltar. Nulo na recusa.
    public PerfilTagConsulta? Consulta { get; init; }
}

public class RestaurarPerfilAnteriorRequest
{
    // Carimbo do perfil que a tela mostrou (GET ou última gravação).
    // Obrigatório (decisão 6 do D3). Texto anulável para que a falta dê 400
    // com mensagem.
    public string? CarimboAtual { get; set; }
}
