using System.Globalization;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;

namespace IAApi.Cp300OfflineReplay;

// Subcomando "cadastrar-regras" (BACKLOG 43, G0 parte 1): carga das regras por
// tag (contador de vida, estado do equipamento, faixa valida, ajuste do valor
// congelado e, pela BACKLOG 44, balanco de massa) a partir de um arquivo JSON,
// para QUALQUER cliente.
//
// Mesma infraestrutura e mesmas regras do cadastrar-regimes (CadastroBanco):
//   - nunca cria banco; sem --gravar so le (conexao somente leitura);
//   - confere a migration T43 antes de qualquer leitura;
//   - grava numa transacao e confere as linhas antes do commit;
//   - so toca nas linhas do cliente informado;
//   - carga unica: recusa cliente que ja tem regra (use --remover antes).
// Nenhum nome de tag, estado ou limite fica no codigo: tudo vem do arquivo.
// As tags proibidas (ex.: gabarito de um simulador) vem da configuracao
// AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente.
// Nao chama a API nem o Bridge. A API REST de cadastro fica no BACKLOG.

public enum CadastroRegrasTagAcao
{
    /// <summary>Grava as regras do arquivo (recusa se o cliente ja tiver alguma).</summary>
    Cadastrar,

    /// <summary>So mostra as regras do cliente.</summary>
    Listar,

    /// <summary>Ativo = false em todas as regras do cliente (rollback sem apagar).</summary>
    Desativar,

    /// <summary>Apaga as regras do cliente nas tabelas de regras (4 da T43 + balanco da T44).</summary>
    Remover
}

public sealed record CadastroRegrasTagOptions
{
    /// <summary>Arquivo SQLite (ia_config.db ou copia). Tem de existir.</summary>
    public required string BancoPath { get; init; }

    /// <summary>ClienteId exatamente como em TagsIaConfig.</summary>
    public required string ClienteId { get; init; }

    public CadastroRegrasTagAcao Acao { get; init; } = CadastroRegrasTagAcao.Cadastrar;

    /// <summary>Arquivo JSON de cadastro (so para Cadastrar).</summary>
    public string? ArquivoPath { get; init; }

    /// <summary>False (padrao) = simulacao: abre o banco so para leitura e nao grava nada.</summary>
    public bool Gravar { get; init; }

    /// <summary>Tags que nunca podem ser entrada da IA no cliente. Nulo = nenhuma.</summary>
    public Func<string, bool>? TagProibida { get; init; }

    public TextWriter? Log { get; init; }
}

/// <summary>Uma regra como esta (ou ficaria) no banco, numa linha de texto estavel.</summary>
public sealed record RegraTagCadastrada(
    string Tipo,
    string ClienteId,
    string TagName,
    bool Ativo,
    string Parametros,
    string? Observacao)
{
    public const string ContadorVida = "contador-vida";
    public const string EstadoEquipamento = "estado-equipamento";
    public const string FaixaValida = "faixa-valida";
    public const string ValorCongelado = "valor-congelado";
    /// <summary>BACKLOG 43 (A5): TagsIaConfig.SomenteEvidenciaIndependente = true.</summary>
    public const string SomenteEvidencia = "somente-evidencia";
    /// <summary>BACKLOG 44: TagsBalancosMassaIa.</summary>
    public const string BalancoMassa = "balanco-massa";

    public string Descrever() =>
        $"{ClienteId} {TagName} {Tipo} | Ativo={(Ativo ? 1 : 0)} | {Parametros}" +
        (Observacao is null ? "" : $" | obs: {Observacao}");
}

public sealed record CadastroRegrasTagResultado(
    CadastroRegrasTagAcao Acao,
    bool Gravado,
    IReadOnlyList<RegraTagCadastrada> Antes,
    IReadOnlyList<RegraTagCadastrada> Planejado,
    IReadOnlyList<RegraTagCadastrada> Depois);

public static class CadastroRegrasTag
{
    /// <summary>Migration que cria as 4 tabelas das regras (BACKLOG 43).</summary>
    public const string MigracaoT43 = "_T43_AddRegrasTag";

    /// <summary>BACKLOG 43 (A5): coluna TagsIaConfig.SomenteEvidenciaIndependente.</summary>
    public const string MigracaoA5 = "_T43_A5_SomenteEvidenciaIndependente";

    /// <summary>BACKLOG 44: tabela TagsBalancosMassaIa.</summary>
    public const string MigracaoT44 = "_T44_BalancoMassa";

    /// <summary>T45.5: coluna TagsEstadosEquipamentoIa.RotulosEstados.</summary>
    public const string MigracaoT45_5 = "_T45_5_RotulosEstados";

    public static async Task<CadastroRegrasTagResultado> RunAsync(CadastroRegrasTagOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var log = options.Log ?? TextWriter.Null;
        if (string.IsNullOrWhiteSpace(options.ClienteId))
            throw new ArgumentException("Informe --cliente.");
        var clienteId = options.ClienteId.Trim();
        var caminho = CadastroBanco.CaminhoExistente(options.BancoPath);

        var acao = options.Acao;
        var gravar = options.Gravar && acao != CadastroRegrasTagAcao.Listar;

        // O arquivo e lido e validado antes de abrir o banco: erro de cadastro
        // nao depende do banco.
        RegrasTagPlano? plano = null;
        if (acao == CadastroRegrasTagAcao.Cadastrar)
        {
            if (string.IsNullOrWhiteSpace(options.ArquivoPath))
                throw new ArgumentException("Cadastrar exige --arquivo <regras.json>.");
            plano = RegrasTagArquivo.LerArquivo(Path.GetFullPath(options.ArquivoPath), clienteId, options.TagProibida);
            // BACKLOG 45 (decisao 3): relacoes entre tags so pela API, com versao.
            // O arquivo inteiro e recusado antes de abrir o banco (nada e feito).
            if (plano.Relacoes.Count > 0)
                throw new ArgumentException(
                    $"O arquivo tem {plano.Relacoes.Count} relacao(oes) entre tags (secao relacoesTags). " +
                    "O cadastrar-regras nao grava relacoes: elas sao criadas e versionadas pela API " +
                    "(api/relacoes-tags, BACKLOG 45). Tire a secao do arquivo; o replay continua lendo a secao (--regras). Nada foi feito.");
            // tiposTag, equipamentosTag e regimes so pela importacao tecnica (api/importacao-tecnica).
            if (plano.TiposTag.Count + plano.EquipamentosTag.Count + plano.Regimes.Count > 0)
                throw new ArgumentException(
                    "O arquivo tem as secoes tiposTag, equipamentosTag ou regimes. O cadastrar-regras nao as grava: use a importacao tecnica " +
                    "da tela (api/importacao-tecnica) ou tire as secoes do arquivo. Nada foi feito.");
        }
        else if (!string.IsNullOrWhiteSpace(options.ArquivoPath))
        {
            throw new ArgumentException($"--arquivo so vale para cadastrar (acao: {acao}).");
        }

        log.WriteLine($"Banco: {caminho} | Cliente: {clienteId} | Acao: {acao} | " +
                      (gravar ? "GRAVAR" : "simulacao (somente leitura; nada sera gravado)"));

        await using var connection = new SqliteConnection(CadastroBanco.StringConexao(caminho, gravar));
        await connection.OpenAsync();
        CadastroBanco.ConferirMigracao(connection, MigracaoT43,
            "O banco nao tem a migration T43 (T43_AddRegrasTag; BACKLOG 43). Nada foi feito.");
        CadastroBanco.ConferirMigracao(connection, MigracaoA5,
            "O banco nao tem a migration T43_A5_SomenteEvidenciaIndependente (BACKLOG 43, A5). Nada foi feito.");
        CadastroBanco.ConferirMigracao(connection, MigracaoT44,
            "O banco nao tem a migration T44_BalancoMassa (BACKLOG 44). Nada foi feito.");
        CadastroBanco.ConferirMigracao(connection, MigracaoT45_5,
            "O banco nao tem a migration T45_5_RotulosEstados (BACKLOG 45, rotulos dos estados). Nada foi feito.");

        var dbOptions = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(dbOptions);

        var antes = await LerAsync(db, clienteId);
        EscreverLista(log, "Antes", antes);

        IReadOnlyList<RegraTagCadastrada> planejado;
        switch (acao)
        {
            case CadastroRegrasTagAcao.Listar:
                return new CadastroRegrasTagResultado(acao, false, antes, antes, antes);

            case CadastroRegrasTagAcao.Cadastrar:
            {
                await RecusarSeClienteJaTemRegraAsync(db, clienteId);
                var linhas = await MontarLinhasAsync(db, clienteId, plano!, options.TagProibida, log);
                planejado = Descrever(linhas, await NomesEquipamentosAsync(db, clienteId), clienteId);
                EscreverLista(log, "Planejado", planejado);
                if (!gravar)
                    return Simulacao(log, acao, antes, planejado);

                await using var transacao = await db.Database.BeginTransactionAsync();
                db.TagsContadoresVidaIa.AddRange(linhas.ContadoresVida);
                db.TagsEstadosEquipamentoIa.AddRange(linhas.EstadosEquipamento);
                db.TagsFaixasValidasIa.AddRange(linhas.FaixasValidas);
                db.TagsValoresCongeladosIa.AddRange(linhas.ValoresCongelados);
                db.TagsBalancosMassaIa.AddRange(linhas.BalancosMassa);
                await DefinirSomenteEvidenciaAsync(db, clienteId, linhas.SomenteEvidencia);
                await db.SaveChangesAsync();
                return await ConferirEConfirmarAsync(db, transacao, clienteId, log, acao, antes, planejado);
            }

            case CadastroRegrasTagAcao.Desativar:
            {
                // A opcao "so evidencia" (A5) nao tem Ativo: desativar = desligar (some da lista).
                planejado = antes.Where(r => r.Tipo != RegraTagCadastrada.SomenteEvidencia)
                    .Select(r => r with { Ativo = false }).ToList();
                EscreverLista(log, "Planejado", planejado);
                if (!gravar)
                    return Simulacao(log, acao, antes, planejado);

                await using var transacao = await db.Database.BeginTransactionAsync();
                var agora = DateTime.UtcNow;
                foreach (var l in await db.TagsContadoresVidaIa.Where(l => l.ClienteId == clienteId).ToListAsync())
                    (l.Ativo, l.DataAtualizacao) = (false, agora);
                foreach (var l in await db.TagsEstadosEquipamentoIa.Where(l => l.ClienteId == clienteId).ToListAsync())
                    (l.Ativo, l.DataAtualizacao) = (false, agora);
                foreach (var l in await db.TagsFaixasValidasIa.Where(l => l.ClienteId == clienteId).ToListAsync())
                    (l.Ativo, l.DataAtualizacao) = (false, agora);
                foreach (var l in await db.TagsValoresCongeladosIa.Where(l => l.ClienteId == clienteId).ToListAsync())
                    (l.Ativo, l.DataAtualizacao) = (false, agora);
                foreach (var l in await db.TagsBalancosMassaIa.Where(l => l.ClienteId == clienteId).ToListAsync())
                    (l.Ativo, l.DataAtualizacao) = (false, agora);
                await DefinirSomenteEvidenciaAsync(db, clienteId, []);
                await db.SaveChangesAsync();
                return await ConferirEConfirmarAsync(db, transacao, clienteId, log, acao, antes, planejado);
            }

            case CadastroRegrasTagAcao.Remover:
            {
                planejado = [];
                log.WriteLine($"Planejado: apagar {antes.Count} regra(s).");
                if (!gravar)
                    return Simulacao(log, acao, antes, planejado);

                await using var transacao = await db.Database.BeginTransactionAsync();
                db.TagsContadoresVidaIa.RemoveRange(await db.TagsContadoresVidaIa.Where(l => l.ClienteId == clienteId).ToListAsync());
                db.TagsEstadosEquipamentoIa.RemoveRange(await db.TagsEstadosEquipamentoIa.Where(l => l.ClienteId == clienteId).ToListAsync());
                db.TagsFaixasValidasIa.RemoveRange(await db.TagsFaixasValidasIa.Where(l => l.ClienteId == clienteId).ToListAsync());
                db.TagsValoresCongeladosIa.RemoveRange(await db.TagsValoresCongeladosIa.Where(l => l.ClienteId == clienteId).ToListAsync());
                db.TagsBalancosMassaIa.RemoveRange(await db.TagsBalancosMassaIa.Where(l => l.ClienteId == clienteId).ToListAsync());
                await DefinirSomenteEvidenciaAsync(db, clienteId, []);
                await db.SaveChangesAsync();
                return await ConferirEConfirmarAsync(db, transacao, clienteId, log, acao, antes, planejado);
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(options), acao, "Acao desconhecida.");
        }
    }

    /// <summary>Linhas prontas para gravar (nomes de tag e equipamento ja resolvidos no banco).</summary>
    public sealed record LinhasRegras(
        IReadOnlyList<TagContadorVidaIa> ContadoresVida,
        IReadOnlyList<TagEstadoEquipamentoIa> EstadosEquipamento,
        IReadOnlyList<TagFaixaValidaIa> FaixasValidas,
        IReadOnlyList<TagValorCongeladoIa> ValoresCongelados)
    {
        /// <summary>BACKLOG 43 (A5): tags (grafia de TagsIaConfig) com a opcao "so evidencia independente" ligada.</summary>
        public IReadOnlyList<string> SomenteEvidencia { get; init; } = [];

        /// <summary>BACKLOG 44: balancos de massa (nivel e vazoes com a grafia resolvida).</summary>
        public IReadOnlyList<TagBalancoMassaIa> BalancosMassa { get; init; } = [];
    }

    /// <summary>
    /// BACKLOG 43 (A5): liga a opcao nas tags informadas e desliga nas outras
    /// tags do cliente (carga unica; desativar/remover = lista vazia).
    /// </summary>
    internal static async Task DefinirSomenteEvidenciaAsync(AppDbContext db, string clienteId, IReadOnlyList<string> tags)
    {
        var ligar = new HashSet<string>(tags, StringComparer.Ordinal);
        foreach (var config in await db.TagsIaConfig.Where(c => c.ClienteId == clienteId).ToListAsync())
            config.SomenteEvidenciaIndependente = ligar.Contains(config.TagName);
    }

    /// <summary>Mesma montagem para o cadastro no banco e para o replay (--regras).</summary>
    internal static async Task<LinhasRegras> MontarLinhasAsync(
        AppDbContext db, string clienteId, RegrasTagPlano plano, Func<string, bool>? tagProibida, TextWriter log)
    {
        var erros = new List<string>();
        var monitoradas = await CadastroBanco.TagsMonitoradasAsync(db, clienteId);

        // Grafia do banco para cada tag do arquivo (com ou sem "<cliente>.").
        var nomes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tag in plano.Tags.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var nome = CadastroBanco.ResolverMonitorada(monitoradas, clienteId, tag);
            if (nome is null)
                erros.Add($"{tag}: nao esta em TagsIaConfig do cliente {clienteId} (nem como {clienteId}.{tag}). " +
                          "Cadastre a tag como monitorada antes da regra.");
            else if (tagProibida?.Invoke(nome) == true)
                // Defesa extra: a lista vale tambem para o nome gravado.
                erros.Add($"{tag}: o nome gravado {nome} esta na lista de tags proibidas do cliente.");
            else
                nomes[tag] = nome;
        }

        var prefixo = clienteId + ".";
        var renomeadas = nomes.Count(p => !string.Equals(p.Key, p.Value, StringComparison.Ordinal));
        if (renomeadas > 0)
            log.WriteLine($"Nomes: {renomeadas} tag(s) gravada(s) com a grafia de TagsIaConfig (ex.: prefixo '{prefixo}').");

        // Equipamentos do cliente, pelo nome (sem diferenciar caixa).
        var equipamentos = await db.EquipamentosIa.AsNoTracking()
            .Where(e => e.ClienteId == clienteId)
            .Select(e => new { e.Id, e.Nome })
            .ToListAsync();
        int? Equipamento(string nome)
        {
            var achados = equipamentos.Where(e => string.Equals(e.Nome?.Trim(), nome, StringComparison.OrdinalIgnoreCase)).ToList();
            if (achados.Count == 1)
                return achados[0].Id;
            erros.Add(achados.Count == 0
                ? $"equipamento '{nome}' nao esta cadastrado no cliente {clienteId} (cadastre pela API de equipamentos antes)."
                : $"equipamento '{nome}' aparece {achados.Count} vezes no cliente {clienteId}; nome ambiguo.");
            return null;
        }

        var agora = DateTime.UtcNow;
        T Renomear<T>(T linha, Func<T, string> tag, Action<T, string> definir, Action<T> data)
        {
            if (nomes.TryGetValue(tag(linha), out var nome))
                definir(linha, nome);
            data(linha);
            return linha;
        }

        var contadores = plano.ContadoresVida
            .Select(l => Renomear(l, x => x.TagName, (x, n) => x.TagName = n, x => x.DataCriacao = agora)).ToList();
        var faixas = plano.FaixasValidas
            .Select(l => Renomear(l, x => x.TagName, (x, n) => x.TagName = n, x => x.DataCriacao = agora)).ToList();
        var congelados = plano.ValoresCongelados
            .Select(l => Renomear(l, x => x.TagName, (x, n) => x.TagName = n, x => x.DataCriacao = agora)).ToList();
        var estados = new List<TagEstadoEquipamentoIa>();
        foreach (var (linha, equipamento) in plano.EstadosEquipamento)
        {
            Renomear(linha, x => x.TagName, (x, n) => x.TagName = n, x => x.DataCriacao = agora);
            if (Equipamento(equipamento) is { } id)
            {
                linha.EquipamentoIaId = id;
                erros.AddRange(RegrasTagValidacao.Validar(linha).Select(e => $"{linha.TagName}: {e}"));
                estados.Add(linha);
            }
        }

        // BACKLOG 44: vazoes do balanco. Nao precisam estar em TagsIaConfig (so
        // sao lidas no historico); a grafia segue a convencao do cadastrar-regimes:
        // a de TagsIaConfig, se a vazao estiver la; senao, o prefixo "<cliente>."
        // quando o nivel ganhou o prefixo e a vazao nao tem '.'; senao, como veio.
        var balancos = new List<TagBalancoMassaIa>();
        foreach (var (linha, equipamento) in plano.BalancosMassa)
        {
            var nivelArquivo = linha.TagName;
            Renomear(linha, x => x.TagName, (x, n) => x.TagName = n, x => x.DataCriacao = agora);
            if (!nomes.ContainsKey(nivelArquivo))
                continue; // erro ja registrado (nivel fora de TagsIaConfig ou proibido)

            var nivelGanhouPrefixo = linha.TagName.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase) &&
                                     !nivelArquivo.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase);
            string NomeVazao(string vazao) =>
                CadastroBanco.ResolverMonitorada(monitoradas, clienteId, vazao) ??
                (nivelGanhouPrefixo && !vazao.Contains('.') ? prefixo + vazao : vazao);

            if (FluxosBalancoMapa.TryParse(linha.Fluxos, out var mapa, out _))
            {
                var resolvido = mapa!.Renomear(NomeVazao);
                // Defesa extra: a lista vale tambem para o nome gravado.
                foreach (var fluxo in resolvido.Fluxos.Where(f => tagProibida?.Invoke(f.Tag) == true))
                    erros.Add($"{linha.TagName}: a vazao {fluxo.Tag} esta na lista de tags proibidas do cliente.");
                linha.Fluxos = resolvido.Formatar();
            }

            if (equipamento is not null)
            {
                if (Equipamento(equipamento) is not { } id)
                    continue;
                linha.EquipamentoIaId = id;
            }

            erros.AddRange(RegrasTagValidacao.Validar(linha).Select(e => $"{linha.TagName}: {e}"));
            balancos.Add(linha);
        }

        // Dois nomes do arquivo podem virar o mesmo nome gravado.
        foreach (var (secao, tags) in new (string, IEnumerable<string>)[]
                 {
                     ("contadorVida", contadores.Select(l => l.TagName)),
                     ("estadoEquipamento", estados.Select(l => l.TagName)),
                     ("faixaValida", faixas.Select(l => l.TagName)),
                     ("valorCongelado", congelados.Select(l => l.TagName)),
                     ("balancoMassa", balancos.Select(l => l.TagName))
                 })
        {
            foreach (var repetida in tags.GroupBy(t => t, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                erros.Add($"{secao}: {repetida.Key} aparece {repetida.Count()} vezes depois de resolver os nomes.");
        }

        if (erros.Count > 0)
            throw new InvalidOperationException("Nada foi gravado:" + Environment.NewLine +
                                                string.Join(Environment.NewLine, erros.Select(e => "  - " + e)));

        var somenteEvidencia = plano.SomenteEvidenciaIndependente
            .Where(l => l.Ativo)
            .Select(l => nomes.GetValueOrDefault(l.TagName, l.TagName))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return new LinhasRegras(contadores, estados, faixas, congelados)
        {
            SomenteEvidencia = somenteEvidencia,
            BalancosMassa = balancos
        };
    }

    private static async Task RecusarSeClienteJaTemRegraAsync(AppDbContext db, string clienteId)
    {
        // Sem diferenciar caixa: "x" e "X" seriam a mesma planta para quem le.
        var clientes = new List<string>();
        clientes.AddRange(await db.TagsContadoresVidaIa.AsNoTracking().Select(l => l.ClienteId).ToListAsync());
        clientes.AddRange(await db.TagsEstadosEquipamentoIa.AsNoTracking().Select(l => l.ClienteId).ToListAsync());
        clientes.AddRange(await db.TagsFaixasValidasIa.AsNoTracking().Select(l => l.ClienteId).ToListAsync());
        clientes.AddRange(await db.TagsValoresCongeladosIa.AsNoTracking().Select(l => l.ClienteId).ToListAsync());
        clientes.AddRange(await db.TagsBalancosMassaIa.AsNoTracking().Select(l => l.ClienteId).ToListAsync());
        clientes.AddRange(await db.TagsIaConfig.AsNoTracking().Where(c => c.SomenteEvidenciaIndependente).Select(c => c.ClienteId).ToListAsync());
        var existentes = clientes.Count(c => string.Equals(c?.Trim(), clienteId, StringComparison.OrdinalIgnoreCase));
        if (existentes > 0)
            throw new InvalidOperationException(
                $"O cliente {clienteId} ja tem {existentes} regra(s) cadastrada(s). Carga unica: " +
                "use --remover (ou --desativar) antes. Nada foi gravado.");
    }

    private static CadastroRegrasTagResultado Simulacao(
        TextWriter log, CadastroRegrasTagAcao acao,
        IReadOnlyList<RegraTagCadastrada> antes, IReadOnlyList<RegraTagCadastrada> planejado)
    {
        log.WriteLine("SIMULACAO: nada foi gravado. Para gravar, repita com --gravar.");
        return new CadastroRegrasTagResultado(acao, false, antes, planejado, antes);
    }

    /// <summary>Le de volta dentro da transacao; so confirma se for igual ao planejado.</summary>
    private static async Task<CadastroRegrasTagResultado> ConferirEConfirmarAsync(
        AppDbContext db, IDbContextTransaction transacao, string clienteId, TextWriter log,
        CadastroRegrasTagAcao acao, IReadOnlyList<RegraTagCadastrada> antes, IReadOnlyList<RegraTagCadastrada> planejado)
    {
        db.ChangeTracker.Clear();
        var depois = await LerAsync(db, clienteId);
        var esperado = planejado.Select(r => r.Descrever()).ToList();
        var obtido = depois.Select(r => r.Descrever()).ToList();
        if (!esperado.SequenceEqual(obtido, StringComparer.Ordinal))
        {
            await transacao.RollbackAsync();
            EscreverLista(log, "Lido (diferente do planejado)", depois);
            throw new InvalidOperationException("Conferencia falhou: o banco lido de volta difere do planejado. Transacao desfeita; nada gravado.");
        }

        await transacao.CommitAsync();
        EscreverLista(log, "Gravado e conferido", depois);
        log.WriteLine($"GRAVADO: {acao} no cliente {clienteId} ({depois.Count} regra(s) agora).");
        return new CadastroRegrasTagResultado(acao, true, antes, planejado, depois);
    }

    private static async Task<List<RegraTagCadastrada>> LerAsync(AppDbContext db, string clienteId)
    {
        var linhas = new LinhasRegras(
            await db.TagsContadoresVidaIa.AsNoTracking().Where(l => l.ClienteId == clienteId).ToListAsync(),
            await db.TagsEstadosEquipamentoIa.AsNoTracking().Where(l => l.ClienteId == clienteId).ToListAsync(),
            await db.TagsFaixasValidasIa.AsNoTracking().Where(l => l.ClienteId == clienteId).ToListAsync(),
            await db.TagsValoresCongeladosIa.AsNoTracking().Where(l => l.ClienteId == clienteId).ToListAsync())
        {
            SomenteEvidencia = await db.TagsIaConfig.AsNoTracking()
                .Where(c => c.ClienteId == clienteId && c.SomenteEvidenciaIndependente)
                .Select(c => c.TagName).ToListAsync(),
            BalancosMassa = await db.TagsBalancosMassaIa.AsNoTracking().Where(l => l.ClienteId == clienteId).ToListAsync()
        };
        return Descrever(linhas, await NomesEquipamentosAsync(db, clienteId), clienteId);
    }

    private static async Task<Dictionary<int, string>> NomesEquipamentosAsync(AppDbContext db, string clienteId) =>
        await db.EquipamentosIa.AsNoTracking()
            .Where(e => e.ClienteId == clienteId)
            .ToDictionaryAsync(e => e.Id, e => e.Nome);

    private static List<RegraTagCadastrada> Descrever(LinhasRegras linhas, IReadOnlyDictionary<int, string> equipamentos, string clienteId)
    {
        var regras = new List<RegraTagCadastrada>();
        regras.AddRange(linhas.ContadoresVida.Select(l => new RegraTagCadastrada(
            RegraTagCadastrada.ContadorVida, l.ClienteId, l.TagName, l.Ativo,
            $"Avanco={N(l.AvancoEsperadoPorMinuto)}/min ValorMaximo={N(l.ValorMaximo, "(nao volta)")} " +
            $"Tolerancia%={N(l.ToleranciaPercentual)} Janela={I(l.JanelaMinutos)}",
            l.Observacao)));
        regras.AddRange(linhas.EstadosEquipamento.Select(l => new RegraTagCadastrada(
            RegraTagCadastrada.EstadoEquipamento, l.ClienteId, l.TagName, l.Ativo,
            $"Equipamento={equipamentos.GetValueOrDefault(l.EquipamentoIaId) ?? "#" + I(l.EquipamentoIaId)} " +
            $"Estados={l.EstadosAnomalos} TolEstado={N(l.ToleranciaEstado)}" +
            (l.RotulosEstados is null ? "" : $" Rotulos={l.RotulosEstados}"),
            l.Observacao)));
        regras.AddRange(linhas.FaixasValidas.Select(l => new RegraTagCadastrada(
            RegraTagCadastrada.FaixaValida, l.ClienteId, l.TagName, l.Ativo,
            $"Faixa=[{N(l.Minimo)}, {N(l.Maximo)}] MinimoIndicaFalha={(l.MinimoIndicaFalha ? 1 : 0)} " +
            $"MaximoIndicaFalha={(l.MaximoIndicaFalha ? 1 : 0)} Tolerancia={N(l.Tolerancia)} Retencao={I(l.RetencaoMinutos)}",
            l.Observacao)));
        regras.AddRange(linhas.ValoresCongelados.Select(l => new RegraTagCadastrada(
            RegraTagCadastrada.ValorCongelado, l.ClienteId, l.TagName, l.Ativo,
            $"MinimoPontos={I(l.MinimoPontos)} MinimoMinutos={N(l.MinimoMinutos)} ToleranciaIgualdade={N(l.ToleranciaIgualdade)} " +
            $"MinutosRepouso={N(l.MinutosRepouso)} JanelaAnteriorPontos={I(l.JanelaAnteriorPontos)} " +
            $"TaxaMaximaPassosIguaisAntes={N(l.TaxaMaximaPassosIguaisAntes)}",
            l.Observacao)));
        regras.AddRange(linhas.BalancosMassa.Select(l => new RegraTagCadastrada(
            RegraTagCadastrada.BalancoMassa, l.ClienteId, l.TagName, l.Ativo,
            $"Fluxos={l.Fluxos} Coeficiente={N(l.Coeficiente)} Vies={N(l.Vies)} ToleranciaDeficit={N(l.ToleranciaDeficit)} " +
            $"SaltoMaximo={N(l.SaltoMaximoPorMinuto, "(sem regra)")} Janela={I(l.JanelaMinutos)} " +
            $"Persistencia={I(l.PersistenciaMinutos)} Nivel=[{N(l.NivelMinimoAplicavel, "-")}, {N(l.NivelMaximoAplicavel, "-")}] " +
            $"Equipamento={(l.EquipamentoIaId is { } eq ? equipamentos.GetValueOrDefault(eq) ?? "#" + I(eq) : "-")}",
            l.Observacao)));
        regras.AddRange(linhas.SomenteEvidencia.Select(tag => new RegraTagCadastrada(
            RegraTagCadastrada.SomenteEvidencia, clienteId, tag, true,
            "Detectores=so evidencia independente (sem os 6 da media)", null)));
        return regras
            .OrderBy(r => r.Tipo, StringComparer.Ordinal)
            .ThenBy(r => r.TagName, StringComparer.Ordinal)
            .ToList();
    }

    private static string N(double valor) => valor.ToString("R", CultureInfo.InvariantCulture);

    private static string N(double? valor, string vazio = "(padrao)") => valor is { } v ? N(v) : vazio;

    private static string I(int? valor) => valor?.ToString(CultureInfo.InvariantCulture) ?? "(padrao)";

    private static void EscreverLista(TextWriter log, string titulo, IReadOnlyList<RegraTagCadastrada> regras)
    {
        log.WriteLine($"{titulo}: {regras.Count} regra(s)");
        foreach (var regra in regras)
            log.WriteLine("  " + regra.Descrever());
    }
}

/// <summary>
/// Lista de tags que nunca podem ser entrada da IA, por cliente, lida da
/// mesma secao que a API usa (<see cref="OperationalRegimeForbiddenTagsOptions"/>,
/// RC-7). So essa secao e lida; nada mais do arquivo e usado ou mostrado.
/// </summary>
public static class TagsProibidas
{
    /// <param name="arquivos">
    /// Arquivos de configuracao, em camadas, na ordem. Vazio = <c>appsettings.json</c>
    /// e, se existir, <c>appsettings.Development.json</c> do diretorio atual
    /// (a mesma combinacao da API no ambiente de teste).
    /// </param>
    public static OperationalRegimeForbiddenTagsOptions Carregar(
        IReadOnlyList<string> arquivos, string clienteId, TextWriter log)
    {
        var lista = arquivos.Count > 0
            ? arquivos.ToList()
            : new[] { "appsettings.json", "appsettings.Development.json" }.Where(File.Exists).ToList();

        var builder = new ConfigurationBuilder();
        foreach (var arquivo in lista)
        {
            var caminho = Path.GetFullPath(arquivo);
            if (!File.Exists(caminho))
                throw new FileNotFoundException($"appsettings nao encontrado: {caminho}", caminho);
            builder.AddJsonFile(caminho, optional: false, reloadOnChange: false);
        }

        var options = new OperationalRegimeForbiddenTagsOptions();
        builder.Build().GetSection(OperationalRegimeForbiddenTagsOptions.SectionName).Bind(options);

        var quantidade = options.TagsProibidasPorCliente
            .Where(p => string.Equals(p.Key?.Trim(), clienteId.Trim(), StringComparison.OrdinalIgnoreCase))
            .Sum(p => p.Value?.Count ?? 0);
        log.WriteLine($"Tags proibidas do cliente {clienteId}: {quantidade} " +
                      $"(fontes: {(lista.Count == 0 ? "nenhuma" : string.Join(", ", lista.Select(Path.GetFileName)))}).");
        if (quantidade == 0)
            log.WriteLine($"AVISO: nenhuma tag proibida configurada para o cliente {clienteId} " +
                          $"({OperationalRegimeForbiddenTagsOptions.SectionName}:TagsProibidasPorCliente).");
        return options;
    }
}
