using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// BACKLOG 45.4: gravações da relação entre tags (aplicar uma prévia, voltar
/// ao anterior, ativar, desativar) e consultas (lista e uma relação), no
/// padrão do D3a/D3b do perfil.
///
/// <list type="bullet">
/// <item>Todas as gravações e consultas passam pelo lock único do
/// <see cref="SimulacaoRelacaoStore"/>: conferir o carimbo e gravar acontecem
/// sem outra gravação no meio.</item>
/// <item>Toda gravação que muda uma relação existente copia a linha atual para
/// <c>TagsRelacoesVersoesIa</c> <b>antes</b> de alterá-la, na mesma transação.
/// Falhou ao salvar ⇒ nada é gravado (nem a relação nem a versão).</item>
/// <item>Aplicar grava <b>exatamente</b> o candidato da prévia, sem nova busca
/// e sem recalcular, e deixa a relação ativa (decisão 1 da 45.P). Uma relação
/// nova não tem o que guardar como versão; desativar é o rollback dela.</item>
/// <item>Voltar ao anterior alterna entre os dois últimos estados (decisão 4
/// do D3): a versão anterior é a de maior <c>Id</c> da relação.</item>
/// </list>
///
/// Sem a migration <c>T45_RelacaoTags</c> no banco: exceção (500) com o log da
/// migration, nada alterado. A detecção lê só <c>TagsRelacoesIa</c> (linhas
/// ativas), com a chave <c>AnomalyDetection:RelacaoTags</c> ligada para o
/// cliente; esta classe não muda a chave.
/// </summary>
public sealed class RelacaoTagsGravacaoService
{
    private readonly AppDbContext _context;
    private readonly SimulacaoRelacaoStore _simulacoes;
    private readonly ILogger<RelacaoTagsGravacaoService> _logger;

    public RelacaoTagsGravacaoService(
        AppDbContext context,
        SimulacaoRelacaoStore simulacoes,
        ILogger<RelacaoTagsGravacaoService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(simulacoes);
        _context = context;
        _simulacoes = simulacoes;
        _logger = logger ?? NullLogger<RelacaoTagsGravacaoService>.Instance;
    }

    // ------------------------------------------------------------------
    // Consultas
    // ------------------------------------------------------------------

    /// <summary>Relações do cliente (ativas e inativas), por tag e nome.</summary>
    public IReadOnlyList<RelacaoTagResumo> Listar(string clienteId)
    {
        ValidarCliente(clienteId);
        return _simulacoes.Sincronizar(() => ComTabela("A lista", clienteId, () =>
            _context.TagsRelacoesIa
                .AsNoTracking()
                .Where(r => r.ClienteId == clienteId)
                .OrderBy(r => r.TagName)
                .ThenBy(r => r.Nome)
                .ThenBy(r => r.Id)
                .Select(r => new RelacaoTagResumo
                {
                    Id = r.Id,
                    Nome = r.Nome,
                    TagPrevista = r.TagName,
                    Ativo = r.Ativo,
                    Entradas = r.Entradas,
                    CondicaoEstado = r.CondicaoEstado,
                    ToleranciaDesvio = r.ToleranciaDesvio,
                    R2 = r.R2,
                    PeriodoInicio = r.PeriodoInicio,
                    PeriodoFim = r.PeriodoFim,
                    DataCalibracao = r.DataAtualizacao ?? r.DataCriacao
                })
                .ToList()));
    }

    /// <summary>A relação com todas as colunas, o carimbo e o resumo da versão anterior; nula se não existe no cliente.</summary>
    public RelacaoTagConsulta? Consultar(string clienteId, int id)
    {
        ValidarCliente(clienteId);
        return _simulacoes.Sincronizar(() => ComTabela("A consulta", clienteId, () => MontarConsulta(clienteId, id)));
    }

    // ------------------------------------------------------------------
    // Aplicar
    // ------------------------------------------------------------------

    /// <summary>
    /// Grava o candidato guardado pela prévia. Recusas (nada gravado):
    /// id desconhecido, vencido ou já usado (409); id de outro cliente (400,
    /// o id não é consumido); relação diferente da que a prévia viu, apagada
    /// ou nome já usado por outra relação da tag (409, o id é consumido: a
    /// prévia ficou velha).
    /// </summary>
    public GravacaoRelacaoResultado Aplicar(string clienteId, Guid simulacaoId, DateTime? agora = null)
    {
        ValidarCliente(clienteId);
        var agoraLocal = PerfilTagService.NormalizarParaHorarioLocal(agora ?? DateTime.Now);
        return _simulacoes.Sincronizar(() =>
            ComTabela("A aplicação da prévia", clienteId, () => AplicarSincronizado(clienteId, simulacaoId, agoraLocal)));
    }

    private GravacaoRelacaoResultado AplicarSincronizado(string clienteId, Guid simulacaoId, DateTime agora)
    {
        var id = simulacaoId.ToString();
        var guardada = _simulacoes.Obter(simulacaoId, agora);
        if (guardada is null)
        {
            return Recusa(
                GravacaoRelacaoStatus.SimulacaoDesconhecidaOuVencida,
                "Prévia desconhecida, vencida ou já usada. Simule de novo antes de aplicar.",
                id);
        }

        if (!string.Equals(guardada.ClienteId, clienteId, StringComparison.Ordinal))
            return Recusa(GravacaoRelacaoStatus.SimulacaoDeOutroCliente, "O simulacaoId é de outro cliente.", id);

        // Uso único: daqui em diante, qualquer recusa ou erro exige nova prévia.
        _simulacoes.Consumir(simulacaoId);

        var candidato = guardada.Candidato;
        using var transacao = _context.Database.BeginTransaction();

        TagRelacaoIa? relacao = null;
        if (guardada.RelacaoId is { } relacaoId)
        {
            relacao = _context.TagsRelacoesIa.FirstOrDefault(r => r.Id == relacaoId && r.ClienteId == clienteId);
            if (relacao is null)
            {
                return Recusa(
                    GravacaoRelacaoStatus.RelacaoMudou,
                    "A relação da prévia foi apagada. Simule de novo.",
                    id);
            }
        }

        if (!string.Equals(
                RelacaoTagsCalibracaoService.CalcularCarimbo(relacao),
                guardada.CarimboAtual,
                StringComparison.Ordinal))
        {
            return Recusa(
                GravacaoRelacaoStatus.RelacaoMudou,
                "A relação mudou desde a prévia. Simule de novo para ver a prévia atualizada.",
                id);
        }

        if (NomeEmUso(clienteId, candidato.TagPrevista, candidato.Nome, relacao?.Id))
        {
            return Recusa(
                GravacaoRelacaoStatus.RelacaoMudou,
                $"Outra relação da tag {candidato.TagPrevista} passou a usar o nome \"{candidato.Nome}\" " +
                "desde a prévia. Simule de novo com outro nome.",
                id);
        }

        if (relacao is null)
        {
            relacao = candidato.ParaLinha(clienteId, id);
            relacao.Ativo = true;
            relacao.DataCriacao = agora;
            _context.TagsRelacoesIa.Add(relacao);
        }
        else
        {
            GuardarVersao(relacao, OrigemVersaoRelacao.Calibracao, agora);

            // Do candidato: tudo o que a calibração produziu. Ficam: Id,
            // ClienteId, TagName (a mesma da prévia), equipamento,
            // observação e data de criação.
            var novo = candidato.ParaLinha(clienteId, id);
            relacao.Nome = novo.Nome;
            relacao.Entradas = novo.Entradas;
            relacao.Intercepto = novo.Intercepto;
            relacao.Sigma1Minuto = novo.Sigma1Minuto;
            relacao.ToleranciaDesvio = novo.ToleranciaDesvio;
            relacao.Multiplicador = novo.Multiplicador;
            relacao.CondicaoEstado = novo.CondicaoEstado;
            relacao.JanelaMinutos = novo.JanelaMinutos;
            relacao.PersistenciaMinutos = novo.PersistenciaMinutos;
            relacao.PeriodoInicio = novo.PeriodoInicio;
            relacao.PeriodoFim = novo.PeriodoFim;
            relacao.Pontos = novo.Pontos;
            relacao.R2 = novo.R2;
            // BACKLOG 46 (T46.4): relação dinâmica (nulos na estática).
            relacao.TauMinutos = novo.TauMinutos;
            relacao.SentidoDescontinuidade = novo.SentidoDescontinuidade;
            relacao.MultiplicadorDescontinuidade = novo.MultiplicadorDescontinuidade;
            relacao.SimulacaoId = id;
            relacao.Ativo = true;
            relacao.DataAtualizacao = agora;
        }

        Salvar(transacao, clienteId, "A aplicação da prévia");
        Console.WriteLine(
            $"Relação entre tags aplicada a partir da prévia {id}: {clienteId}/{relacao.TagName} " +
            $"\"{relacao.Nome}\" (id {relacao.Id}), período {candidato.PeriodoInicio:yyyy-MM-dd HH:mm} a " +
            $"{candidato.PeriodoFim:yyyy-MM-dd HH:mm}.");

        return new GravacaoRelacaoResultado
        {
            Status = GravacaoRelacaoStatus.Gravado,
            Mensagem = "Relação aplicada a partir da prévia e ativa.",
            Alterado = true,
            SimulacaoId = id,
            Consulta = MontarConsulta(clienteId, relacao.Id)
        };
    }

    // ------------------------------------------------------------------
    // Voltar ao anterior
    // ------------------------------------------------------------------

    /// <summary>
    /// Copia a última versão da relação para <c>TagsRelacoesIa</c> e guarda a
    /// linha em uso como nova versão (origem <c>restauracao</c>), na mesma
    /// transação. Voltar de novo desfaz o voltar. Recusas: relação inexistente
    /// (404), carimbo diferente (409), sem versão (404), nome da versão em uso
    /// por outra relação da tag (409).
    /// </summary>
    public GravacaoRelacaoResultado RestaurarAnterior(string clienteId, int id, string carimboAtual, DateTime? agora = null)
    {
        ValidarCliente(clienteId);
        ValidarCarimbo(carimboAtual);
        var agoraLocal = PerfilTagService.NormalizarParaHorarioLocal(agora ?? DateTime.Now);
        return _simulacoes.Sincronizar(() => ComTabela("O voltar ao anterior", clienteId, () =>
        {
            using var transacao = _context.Database.BeginTransaction();
            var relacao = _context.TagsRelacoesIa.FirstOrDefault(r => r.Id == id && r.ClienteId == clienteId);
            var recusa = ConferirRelacao(relacao, carimboAtual);
            if (recusa is not null)
                return recusa;

            var anterior = BuscarVersaoAnterior(clienteId, id);
            if (anterior is null)
                return Recusa(GravacaoRelacaoStatus.SemVersaoAnterior, "A relação não tem versão anterior guardada.");

            if (NomeEmUso(clienteId, relacao!.TagName, anterior.Nome, relacao.Id))
            {
                return Recusa(
                    GravacaoRelacaoStatus.RelacaoMudou,
                    $"O nome da versão anterior (\"{anterior.Nome}\") está em uso por outra relação da tag.");
            }

            // A linha em uso vira versão ANTES de mudar: voltar de novo a traz.
            GuardarVersao(relacao, OrigemVersaoRelacao.Restauracao, agoraLocal);

            // Todas as colunas vêm da versão, menos o Id (a chave não muda).
            var conteudo = anterior.ParaRelacao();
            conteudo.Id = relacao.Id;
            _context.Entry(relacao).CurrentValues.SetValues(conteudo);

            Salvar(transacao, clienteId, "O voltar ao anterior");
            Console.WriteLine(
                $"Relação entre tags {clienteId}/{relacao.TagName} (id {relacao.Id}) voltou à versão {anterior.Id}.");

            return new GravacaoRelacaoResultado
            {
                Status = GravacaoRelacaoStatus.Gravado,
                Mensagem = "Relação voltou à versão anterior.",
                Alterado = true,
                Consulta = MontarConsulta(clienteId, id)
            };
        }));
    }

    // ------------------------------------------------------------------
    // Ativar e desativar
    // ------------------------------------------------------------------

    /// <summary>Ativa a relação, guardando a linha anterior como versão (origem <c>ativacao</c>).</summary>
    public GravacaoRelacaoResultado Ativar(string clienteId, int id, string carimboAtual, DateTime? agora = null) =>
        MudarAtivo(clienteId, id, carimboAtual, ativo: true, agora);

    /// <summary>Desativa a relação (rollback de uma relação nova), guardando a linha anterior como versão (origem <c>desativacao</c>).</summary>
    public GravacaoRelacaoResultado Desativar(string clienteId, int id, string carimboAtual, DateTime? agora = null) =>
        MudarAtivo(clienteId, id, carimboAtual, ativo: false, agora);

    private GravacaoRelacaoResultado MudarAtivo(string clienteId, int id, string carimboAtual, bool ativo, DateTime? agora)
    {
        ValidarCliente(clienteId);
        ValidarCarimbo(carimboAtual);
        var agoraLocal = PerfilTagService.NormalizarParaHorarioLocal(agora ?? DateTime.Now);
        var operacao = ativo ? "A ativação" : "A desativação";
        return _simulacoes.Sincronizar(() => ComTabela(operacao, clienteId, () =>
        {
            using var transacao = _context.Database.BeginTransaction();
            var relacao = _context.TagsRelacoesIa.FirstOrDefault(r => r.Id == id && r.ClienteId == clienteId);
            var recusa = ConferirRelacao(relacao, carimboAtual);
            if (recusa is not null)
                return recusa;

            if (relacao!.Ativo == ativo)
            {
                // Nada muda: sem gravação e sem versão.
                return new GravacaoRelacaoResultado
                {
                    Status = GravacaoRelacaoStatus.Gravado,
                    Mensagem = ativo ? "A relação já estava ativa." : "A relação já estava inativa.",
                    Alterado = false,
                    Consulta = MontarConsulta(clienteId, id)
                };
            }

            GuardarVersao(relacao, ativo ? OrigemVersaoRelacao.Ativacao : OrigemVersaoRelacao.Desativacao, agoraLocal);
            relacao.Ativo = ativo;
            relacao.DataAtualizacao = agoraLocal;

            Salvar(transacao, clienteId, operacao);
            Console.WriteLine(
                $"Relação entre tags {clienteId}/{relacao.TagName} (id {relacao.Id}) {(ativo ? "ativada" : "desativada")}.");

            return new GravacaoRelacaoResultado
            {
                Status = GravacaoRelacaoStatus.Gravado,
                Mensagem = ativo ? "Relação ativada." : "Relação desativada.",
                Alterado = true,
                Consulta = MontarConsulta(clienteId, id)
            };
        }));
    }

    // ------------------------------------------------------------------
    // Apagar (BACKLOG 48)
    // ------------------------------------------------------------------

    /// <summary>
    /// Apaga uma relação INATIVA: a linha inteira vira versão (origem
    /// <c>apagada</c>, com o mesmo <c>RelacaoIaId</c>) e sai de
    /// <c>TagsRelacoesIa</c>, na mesma transação. Some da lista, libera o
    /// nome e não pode mais ser ativada, restaurada nem recalibrada; o
    /// registro continua na tabela de versões. Relação ativa: 409
    /// <c>relacao_ativa</c> (desativar antes). A detecção não muda: ela lê só
    /// relações ativas, e o id não é reaproveitado (AUTOINCREMENT).
    /// </summary>
    public ApagarRelacaoResultado Apagar(string clienteId, int id, string carimboAtual, DateTime? agora = null)
    {
        ValidarCliente(clienteId);
        ValidarCarimbo(carimboAtual);
        var agoraLocal = PerfilTagService.NormalizarParaHorarioLocal(agora ?? DateTime.Now);
        return _simulacoes.Sincronizar(() => ComTabela("O apagar", clienteId, () =>
        {
            using var transacao = _context.Database.BeginTransaction();
            var relacao = _context.TagsRelacoesIa.FirstOrDefault(r => r.Id == id && r.ClienteId == clienteId);
            var recusa = ConferirRelacao(relacao, carimboAtual);
            if (recusa is not null)
                return new ApagarRelacaoResultado { Status = recusa.Status, Mensagem = recusa.Mensagem };

            if (relacao!.Ativo)
            {
                return new ApagarRelacaoResultado
                {
                    Status = GravacaoRelacaoStatus.RelacaoAtiva,
                    Mensagem = "A relação está ativa. Desative antes de apagar."
                };
            }

            var versao = TagRelacaoVersaoIa.CopiarDe(relacao, OrigemVersaoRelacao.Apagada, agoraLocal);
            _context.TagsRelacoesVersoesIa.Add(versao);
            _context.TagsRelacoesIa.Remove(relacao);

            Salvar(transacao, clienteId, "O apagar");
            Console.WriteLine(
                $"Relação entre tags {clienteId}/{relacao.TagName} (id {relacao.Id}, \"{relacao.Nome}\") apagada; " +
                $"guardada na versão {versao.Id}.");

            return new ApagarRelacaoResultado
            {
                Status = GravacaoRelacaoStatus.Gravado,
                Mensagem = "Relação apagada. O registro fica guardado no histórico.",
                ClienteId = relacao.ClienteId,
                Id = relacao.Id,
                TagName = relacao.TagName,
                Nome = relacao.Nome,
                VersaoId = versao.Id
            };
        }));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static GravacaoRelacaoResultado? ConferirRelacao(TagRelacaoIa? relacao, string carimboAtual)
    {
        if (relacao is null)
            return Recusa(GravacaoRelacaoStatus.RelacaoInexistente, "Relação não encontrada para o cliente.");

        if (!string.Equals(RelacaoTagsCalibracaoService.CalcularCarimbo(relacao), carimboAtual, StringComparison.Ordinal))
        {
            return Recusa(
                GravacaoRelacaoStatus.RelacaoMudou,
                "A relação mudou desde a última leitura. Atualize a tela antes de continuar.");
        }

        return null;
    }

    private bool NomeEmUso(string clienteId, string tagName, string nome, int? excetoId)
    {
        var nomes = _context.TagsRelacoesIa
            .AsNoTracking()
            .Where(r => r.ClienteId == clienteId && r.TagName == tagName && (excetoId == null || r.Id != excetoId))
            .Select(r => r.Nome)
            .ToList();
        return nomes.Any(n => string.Equals(n?.Trim(), nome.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private RelacaoTagConsulta? MontarConsulta(string clienteId, int id)
    {
        var relacao = _context.TagsRelacoesIa
            .AsNoTracking()
            .FirstOrDefault(r => r.Id == id && r.ClienteId == clienteId);
        if (relacao is null)
            return null;

        var anterior = BuscarVersaoAnterior(clienteId, id);
        return new RelacaoTagConsulta
        {
            ClienteId = clienteId,
            Relacao = relacao,
            Carimbo = RelacaoTagsCalibracaoService.CalcularCarimbo(relacao),
            VersaoAnterior = anterior is null ? null : VersaoRelacaoResumo.De(anterior)
        };
    }

    /// <summary>Última versão da relação, pela ordem de inserção.</summary>
    private TagRelacaoVersaoIa? BuscarVersaoAnterior(string clienteId, int relacaoId) =>
        _context.TagsRelacoesVersoesIa
            .AsNoTracking()
            .Where(v => v.ClienteId == clienteId && v.RelacaoIaId == relacaoId)
            .OrderByDescending(v => v.Id)
            .FirstOrDefault();

    private void GuardarVersao(TagRelacaoIa atual, string origem, DateTime dataVersao) =>
        _context.TagsRelacoesVersoesIa.Add(TagRelacaoVersaoIa.CopiarDe(atual, origem, dataVersao));

    /// <summary>
    /// Salva relação e versão e confirma a transação. Se falhar, nada é
    /// gravado (a transação é desfeita no <c>using</c> de quem chama), as
    /// alterações saem do contexto e a exceção sobe.
    /// </summary>
    private void Salvar(IDbContextTransaction transacao, string clienteId, string operacao)
    {
        try
        {
            _context.SaveChanges();
            transacao.Commit();
        }
        catch
        {
            DescartarAlteracoes();
            throw;
        }
    }

    private void DescartarAlteracoes()
    {
        foreach (var entrada in _context.ChangeTracker.Entries()
                     .Where(e => e.Entity is TagRelacaoIa or TagRelacaoVersaoIa)
                     .ToList())
        {
            switch (entrada.State)
            {
                case EntityState.Added:
                    entrada.State = EntityState.Detached;
                    break;
                case EntityState.Modified:
                    entrada.CurrentValues.SetValues(entrada.OriginalValues);
                    entrada.State = EntityState.Unchanged;
                    break;
            }
        }
    }

    /// <summary>
    /// Executa <paramref name="acao"/>; sem as tabelas da T45 no banco,
    /// registra o erro da migration e lança <see cref="InvalidOperationException"/>
    /// (500). Nada é alterado: a transação, se houver, é desfeita.
    /// </summary>
    private T ComTabela<T>(string operacao, string clienteId, Func<T> acao)
    {
        try
        {
            return acao();
        }
        catch (Exception ex) when (TabelaAusente(ex))
        {
            DescartarAlteracoes();
            _logger.LogError(
                ex,
                "A migration {Migration} não foi aplicada neste banco: as tabelas TagsRelacoesIa/TagsRelacoesVersoesIa " +
                "não existem. {Operacao} da relação do cliente {ClienteId} falhou e nada foi alterado.",
                RelacaoTagsCalibracaoService.MigrationRelacao,
                operacao,
                clienteId);
            throw new InvalidOperationException(
                $"A migration {RelacaoTagsCalibracaoService.MigrationRelacao} não foi aplicada neste banco: " +
                $"as tabelas da relação entre tags não existem. {operacao} falhou e nada foi alterado.",
                ex);
        }
    }

    private static bool TabelaAusente(Exception ex)
    {
        for (var atual = ex; atual is not null; atual = atual.InnerException)
        {
            if (atual is SqliteException sqlite &&
                sqlite.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase) &&
                sqlite.Message.Contains("TagsRelacoes", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static GravacaoRelacaoResultado Recusa(GravacaoRelacaoStatus status, string mensagem, string? simulacaoId = null) =>
        new() { Status = status, Mensagem = mensagem, SimulacaoId = simulacaoId };

    private static void ValidarCliente(string clienteId)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            throw new ArgumentException("O clienteId é obrigatório.", nameof(clienteId));
    }

    private static void ValidarCarimbo(string carimboAtual)
    {
        if (string.IsNullOrWhiteSpace(carimboAtual))
            throw new ArgumentException("O carimboAtual é obrigatório.", nameof(carimboAtual));
    }
}
