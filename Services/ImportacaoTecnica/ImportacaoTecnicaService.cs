using System.Security.Cryptography;
using System.Text;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.ComparacaoClp;
using IAApi.Services.Unidades;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAApi.Services.ImportacaoTecnica;

public enum ImportacaoStatus
{
    Ok,
    ArquivoInvalido,
    PreviaDiferente,
    BancoSemMigration
}

public sealed record ImportacaoResposta(
    ImportacaoStatus Status, PreviaImportacao? Previa = null, ResultadoImportacao? Resultado = null);

/// <summary>
/// Importação técnica pela tela (Docs/CONTRATO_TELAS_DEMO.md, A): arquivo no
/// formato do <see cref="RegrasTagArquivo"/> com tipo da tag e regimes.
///
/// <list type="bullet">
/// <item>Simular não grava. Aplicar refaz a prévia dentro da transação e só
/// grava se o hash for o da prévia que a pessoa viu.</item>
/// <item>Seção presente no arquivo substitui a seção do cliente (o que não está
/// no arquivo sai); seção ausente não é tocada; <c>[]</c> limpa.</item>
/// <item>Antes do commit, o banco é relido e comparado com o planejado.</item>
/// <item>Relações entre tags são ignoradas com aviso (só pela tela delas).</item>
/// <item>Comparação IA × CLP (<c>comparacaoClp</c>, opcional): presente substitui, <c>{}</c> limpa, ausente não
/// mexe. Só a tela IA × CLP lê; banco sem a migration T48 só recusa o arquivo que tem a seção.</item>
/// </list>
///
/// A detecção lê as mesmas tabelas a cada leitura: nada precisa reiniciar, e
/// esta classe não muda nenhuma chave.
/// </summary>
public sealed class ImportacaoTecnicaService
{
    private static readonly SemaphoreSlim Gravacao = new(1, 1);

    private readonly AppDbContext _context;
    private readonly RegrasTagChaves _chaves;
    private readonly ICatalogoTags _catalogo;
    private readonly bool _regimeCombinado;

    public ImportacaoTecnicaService(
        AppDbContext context,
        RegrasTagChaves chaves,
        ICatalogoTags catalogo,
        IOptions<RegimeCombinadoOptions> regimeCombinado)
    {
        _context = context;
        _chaves = chaves;
        _catalogo = catalogo;
        _regimeCombinado = regimeCombinado.Value.Habilitado;
    }

    public async Task<ImportacaoResposta> SimularAsync(string clienteId, string arquivo)
    {
        try
        {
            var montagem = await MontarAsync(clienteId, arquivo);
            return new(montagem.Previa.PodeAplicar ? ImportacaoStatus.Ok : ImportacaoStatus.ArquivoInvalido, montagem.Previa);
        }
        catch (Exception ex) when (BancoSemMigration(ex))
        {
            return new(ImportacaoStatus.BancoSemMigration);
        }
        finally
        {
            _context.ChangeTracker.Clear();
        }
    }

    public async Task<ImportacaoResposta> AplicarAsync(string clienteId, string arquivo, string hash, DateTime? agora = null)
    {
        // O catálogo pode demorar (Bridge): é lido antes da trava e da transação.
        await _catalogo.ObterAsync(clienteId.Trim());
        await Gravacao.WaitAsync();
        try
        {
            await using var transacao = await _context.Database.BeginTransactionAsync();
            var montagem = await MontarAsync(clienteId, arquivo);
            if (!montagem.Previa.PodeAplicar)
                return new(ImportacaoStatus.ArquivoInvalido, montagem.Previa);
            if (!string.Equals(montagem.Previa.Hash, hash?.Trim(), StringComparison.OrdinalIgnoreCase))
                return new(ImportacaoStatus.PreviaDiferente, montagem.Previa);

            var momento = agora ?? DateTime.Now;
            var alterado = montagem.Alterado;
            if (alterado)
            {
                await GravarAsync(montagem, momento);
                await ConferirAsync(montagem);
                await transacao.CommitAsync();
            }

            return new(ImportacaoStatus.Ok, montagem.Previa, new ResultadoImportacao
            {
                ClienteId = montagem.ClienteId,
                Alterado = alterado,
                Hash = montagem.Previa.Hash!,
                AplicadoEm = momento,
                Resumo = montagem.Previa.Resumo,
                EquipamentosCriados = montagem.EquipamentosNovos,
                Avisos = montagem.Previa.Avisos,
                ArquivoAnterior = montagem.ArquivoAnterior
            });
        }
        catch (Exception ex) when (BancoSemMigration(ex))
        {
            return new(ImportacaoStatus.BancoSemMigration);
        }
        finally
        {
            // Nada pendente fica no contexto, mesmo em recusa ou falha (a transação é desfeita ao sair).
            _context.ChangeTracker.Clear();
            Gravacao.Release();
        }
    }

    // ------------------------------------------------------------------
    // Prévia
    // ------------------------------------------------------------------

    private sealed class Montagem
    {
        public string ClienteId { get; set; } = "";
        public PreviaImportacao Previa { get; } = new();
        public Estado Banco { get; set; } = null!;
        public ArquivoTecnico ArquivoAnterior { get; set; } = new();
        public IReadOnlySet<string> Secoes { get; set; } = new HashSet<string>();
        public List<string> EquipamentosNovos { get; } = [];

        /// <summary>Itens do banco e itens que devem existir depois, por chave (só das seções do arquivo).</summary>
        public Dictionary<string, ItemTecnico> Antes { get; set; } = [];
        public Dictionary<string, ItemTecnico> Depois { get; set; } = [];

        // Linhas planejadas, já com a grafia do banco.
        public List<(string Tag, string Tipo)> Tipos { get; } = [];
        public List<(string Tag, string Equipamento)> EquipamentosTag { get; } = [];
        public List<RegrasTagRegimePlanejado> Regimes { get; } = [];
        public List<TagContadorVidaIa> Contadores { get; } = [];
        public List<(TagEstadoEquipamentoIa Linha, string Equipamento)> Estados { get; } = [];
        public List<TagFaixaValidaIa> Faixas { get; } = [];
        public List<TagValorCongeladoIa> Congelados { get; } = [];
        public List<string> Somente { get; } = [];
        public List<(TagBalancoMassaIa Linha, string? Equipamento)> Balancos { get; } = [];
        public ComparacaoClpConfig? ComparacaoClp { get; set; }

        public bool Alterado { get; set; }

        public bool Mudou(string secao, string tag)
        {
            var chave = secao + "\n" + tag.ToUpperInvariant();
            return Antes.GetValueOrDefault(chave)?.Canonico != Depois.GetValueOrDefault(chave)?.Canonico;
        }

        public bool Sai(string secao, string tag) =>
            Secoes.Contains(secao) && !Depois.ContainsKey(secao + "\n" + tag.ToUpperInvariant());
    }

    /// <summary>O que o cliente tem no banco (linhas rastreadas, usadas também para gravar).</summary>
    private sealed record Estado(
        List<TagIaConfig> Configuracoes,
        List<TagContextoIa> Contextos,
        List<EquipamentoIa> Equipamentos,
        List<TagRegimeOperacionalIa> Regimes,
        List<TagRegimeComponenteIa> Componentes,
        List<TagContadorVidaIa> Contadores,
        List<TagEstadoEquipamentoIa> Estados,
        List<TagFaixaValidaIa> Faixas,
        List<TagValorCongeladoIa> Congelados,
        List<TagBalancoMassaIa> Balancos,
        ComparacaoClpConfigIa? ComparacaoClp,
        bool ComparacaoClpSemTabela)
    {
        public string? NomeEquipamento(int? id) => Equipamentos.FirstOrDefault(e => e.Id == id)?.Nome;

        public IReadOnlyList<RegrasTagRegimeComponente> ComponentesDe(TagRegimeOperacionalIa r) =>
        [
            new(r.TagRegime, r.MapaEstados, r.ToleranciaEstado),
            .. Componentes.Where(c => c.ConfiguracaoId == r.Id).OrderBy(c => c.Ordem)
                .Select(c => new RegrasTagRegimeComponente(c.TagRegime, c.MapaEstados, c.ToleranciaEstado))
        ];
    }

    private async Task<Montagem> MontarAsync(string clienteRota, string arquivo)
    {
        var montagem = new Montagem { ClienteId = await ClienteBanco.ResolverAsync(_context, clienteRota) };
        var cliente = montagem.ClienteId;
        var previa = montagem.Previa;
        previa.ClienteId = cliente;

        var catalogo = await _catalogo.ObterAsync(cliente);
        previa.UnidadesDisponiveis = catalogo is not null;

        var leitura = RegrasTagArquivo.Analisar(arquivo, cliente, t => _chaves.TagProibida(cliente, t), paraImportacao: true);
        previa.Erros.AddRange(leitura.Erros.Select(e => new ErroImportacao(
            e.Codigo, e.Secao, e.Indice, e.Tag, e.Campo, Maiuscula(e.Mensagem.Replace("JSON inválido: ", "")))));

        var banco = montagem.Banco = await LerBancoAsync(cliente);
        var fabrica = new ItemTecnicoFabrica(cliente, t => catalogo.Unidade(t));
        montagem.ArquivoAnterior = Exportar(cliente, banco);
        if (leitura.Plano is not { } plano)
            return Recusar(montagem);

        montagem.Secoes = plano.Secoes;
        var ignoradas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var nomesArquivo = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Resolver(montagem, plano, ignoradas, nomesArquivo);
        if (plano.Secoes.Contains(SecaoTecnica.ComparacaoClp) && banco.ComparacaoClpSemTabela)
            previa.Erros.Add(new ErroImportacao("banco_sem_migration", SecaoTecnica.ComparacaoClp, null, null, null,
                "O banco ainda não tem a tabela da comparação com o CLP (migration T48_ComparacaoClp). " +
                "Importe sem a seção comparacaoClp ou aplique a migration."));

        if (plano.Secoes.Count == 0)
            previa.Erros.Add(new ErroImportacao("nada_a_importar", null, null, null, null,
                "O arquivo não tem nenhuma seção para importar."));
        else if (TotalPlanejado(montagem) == 0 && previa.Resumo.Ignorado > 0)
            previa.Erros.Add(new ErroImportacao("nada_a_importar", null, null, null, null,
                "Nenhuma tag do arquivo está cadastrada. Cadastre as tags antes de importar."));

        // Itens do banco (todas as seções, para a conferência "só regras") e os que ficam.
        var itensBanco = Itens(fabrica, montagem, banco);
        montagem.Antes = itensBanco.Where(i => plano.Secoes.Contains(i.Secao)).ToDictionary(i => i.Chave);
        montagem.Depois = Planejados(fabrica, montagem).ToDictionary(i => i.Chave);
        // Entrada que ficou de fora (tag não cadastrada) não apaga linha antiga dela.
        foreach (var item in montagem.Antes.Values.Where(i =>
                     ignoradas.Contains(i.TagName) || ignoradas.Contains(fabrica.Curto(i.TagName))))
            montagem.Depois.TryAdd(item.Chave, item);

        await ConferirSomenteRegrasAsync(montagem, itensBanco);
        if (previa.Erros.Count > 0)
            return Recusar(montagem);

        Comparar(montagem, fabrica, nomesArquivo, catalogo);
        await AvisarAsync(montagem, plano, leitura.TotalRelacoes);
        previa.Equipamentos.AddRange(montagem.EquipamentosNovos.Select(n => new EquipamentoImportacao(n, "entra")));
        previa.PodeAplicar = true;
        previa.Hash = Hash(montagem);
        return montagem;
    }

    private static Montagem Recusar(Montagem montagem)
    {
        var previa = montagem.Previa;
        previa.PodeAplicar = false;
        previa.Hash = null;
        previa.Resumo = new ResumoImportacao();
        previa.Avisos.Clear();
        previa.Equipamentos.Clear();
        previa.Tags.Clear();
        return montagem;
    }

    private static int TotalPlanejado(Montagem m) =>
        m.Tipos.Count + m.EquipamentosTag.Count + m.Regimes.Count + m.Contadores.Count + m.Estados.Count +
        m.Faixas.Count + m.Congelados.Count + m.Somente.Count + m.Balancos.Count + (m.ComparacaoClp is null ? 0 : 1);

    /// <summary>Grafia do banco para cada tag e equipamento; entradas de tag não cadastrada ficam de fora.</summary>
    private void Resolver(
        Montagem m, RegrasTagPlano plano, HashSet<string> ignoradas, Dictionary<string, string> nomesArquivo)
    {
        var cliente = m.ClienteId;
        var prefixo = cliente + ".";
        var previa = m.Previa;
        var monitoradas = m.Banco.Configuracoes.Select(c => c.TagName).ToList();
        string? Monitorada(string tag) =>
            monitoradas.FirstOrDefault(t => Igual(t, tag)) ?? monitoradas.FirstOrDefault(t => Igual(t, prefixo + tag));
        // Tags só lidas no histórico (vazões, componentes): grafia do cadastro, se houver;
        // senão o prefixo do cliente quando a tag principal o usa.
        string Auxiliar(string tag, string principal) =>
            Monitorada(tag) ??
            (principal.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase) && !tag.Contains('.') ? prefixo + tag : tag);
        void Erro(string codigo, string secao, string tag, string mensagem) =>
            previa.Erros.Add(new ErroImportacao(codigo, secao, null, tag, null, mensagem));

        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? Nome(string secao, string tag)
        {
            if (Monitorada(tag) is not { } nome)
            {
                ignoradas.Add(tag);
                previa.Resumo.Ignorado++;
                previa.Avisos.Add(new AvisoImportacao("tag_nao_cadastrada", secao, tag,
                    $"{tag} não está cadastrada. A entrada dela em {SecaoTecnica.Titulo(secao)} fica de fora; cadastre a tag e importe de novo."));
                return null;
            }
            if (_chaves.TagProibida(cliente, nome))
                Erro("tag_proibida", secao, nome, $"{nome} está na lista de tags proibidas do cliente.");
            if (!vistas.Add(secao + "\n" + nome))
                Erro("tag_repetida", secao, nome, $"{nome} aparece mais de uma vez nesta seção.");
            nomesArquivo.TryAdd(nome, tag);
            return nome;
        }
        bool AuxiliarProibida(string secao, string nome, string auxiliar)
        {
            if (!_chaves.TagProibida(cliente, auxiliar))
                return false;
            Erro("tag_proibida", secao, nome, $"{auxiliar}, usada por {nome}, está na lista de tags proibidas do cliente.");
            return true;
        }
        string? Equipamento(string secao, string tag, string nome)
        {
            var achados = m.Banco.Equipamentos.Where(e => Igual(e.Nome?.Trim(), nome)).ToList();
            if (achados.Count > 1)
            {
                Erro("equipamento_ambiguo", secao, tag, $"Há {achados.Count} equipamentos com o nome {nome}.");
                return null;
            }
            if (achados.Count == 1)
                return achados[0].Nome;
            if (m.EquipamentosNovos.FirstOrDefault(n => Igual(n, nome)) is { } novo)
                return novo;
            m.EquipamentosNovos.Add(nome);
            previa.Avisos.Add(new AvisoImportacao("equipamento_sera_criado", secao, tag,
                $"O equipamento {nome} ainda não existe e será criado."));
            return nome;
        }

        foreach (var t in plano.TiposTag)
            if (Nome(SecaoTecnica.TiposTag, t.TagName) is { } nome)
                m.Tipos.Add((nome, t.Tipo));

        foreach (var e in plano.EquipamentosTag)
            if (Nome(SecaoTecnica.EquipamentosTag, e.TagName) is { } nome)
                m.EquipamentosTag.Add((nome, e.Equipamento));

        foreach (var r in plano.Regimes)
        {
            if (Nome(SecaoTecnica.Regimes, r.TagName) is not { } nome)
                continue;
            var componentes = r.Componentes.Select(c => c with { Tag = Auxiliar(c.Tag, nome) }).ToList();
            foreach (var c in componentes)
                AuxiliarProibida(SecaoTecnica.Regimes, nome, c.Tag);
            if (componentes.Any(c => Igual(c.Tag, nome)) ||
                componentes.Select(c => c.Tag).Distinct(StringComparer.OrdinalIgnoreCase).Count() != componentes.Count)
                Erro("regime_invalido", SecaoTecnica.Regimes, nome,
                    $"O regime de {nome} repete uma tag ou usa a própria tag depois de resolver os nomes.");
            if (r.MapaIgnorado)
                previa.Avisos.Add(new AvisoImportacao("mapa_ignorado", SecaoTecnica.Regimes, nome,
                    $"O regime de {nome} tem uma tag só; o mapa dela não é usado e não é gravado."));
            m.Regimes.Add(r with { TagName = nome, Componentes = componentes });
        }

        foreach (var l in plano.ContadoresVida)
            if (Nome(SecaoTecnica.ContadorVida, l.TagName) is { } nome)
            {
                (l.ClienteId, l.TagName) = (cliente, nome);
                m.Contadores.Add(l);
            }
        foreach (var (l, equipamento) in plano.EstadosEquipamento)
            if (Nome(SecaoTecnica.EstadoEquipamento, l.TagName) is { } nome)
            {
                (l.ClienteId, l.TagName) = (cliente, nome);
                if (Equipamento(SecaoTecnica.EstadoEquipamento, nome, equipamento) is { } e)
                    m.Estados.Add((l, e));
            }
        foreach (var l in plano.FaixasValidas)
            if (Nome(SecaoTecnica.FaixaValida, l.TagName) is { } nome)
            {
                (l.ClienteId, l.TagName) = (cliente, nome);
                m.Faixas.Add(l);
            }
        foreach (var l in plano.ValoresCongelados)
            if (Nome(SecaoTecnica.ValorCongelado, l.TagName) is { } nome)
            {
                (l.ClienteId, l.TagName) = (cliente, nome);
                m.Congelados.Add(l);
            }
        foreach (var s in plano.SomenteEvidenciaIndependente)
            if (Nome(SecaoTecnica.SomenteEvidencia, s.TagName) is { } nome && s.Ativo)
                m.Somente.Add(nome);
        foreach (var (l, equipamento) in plano.BalancosMassa)
            if (Nome(SecaoTecnica.BalancoMassa, l.TagName) is { } nome)
            {
                (l.ClienteId, l.TagName) = (cliente, nome);
                var mapa = FluxosBalancoMapa.Parse(l.Fluxos).Renomear(t => Auxiliar(t, nome));
                foreach (var f in mapa.Fluxos)
                    AuxiliarProibida(SecaoTecnica.BalancoMassa, nome, f.Tag);
                l.Fluxos = mapa.Formatar();
                foreach (var erro in RegrasTagValidacao.Validar(l))
                    Erro("valor_invalido", SecaoTecnica.BalancoMassa, nome, erro);
                var e = equipamento is null ? null : Equipamento(SecaoTecnica.BalancoMassa, nome, equipamento);
                if (equipamento is null || e is not null)
                    m.Balancos.Add((l, e));
            }

        // Comparação IA × CLP: as tags (de alarme, dos códigos e dos limites) não precisam ser monitoradas;
        // ficam com a grafia do cadastro ou com o prefixo do cliente, como as auxiliares.
        if (plano.ComparacaoClp is { } clp)
        {
            var principal = monitoradas.FirstOrDefault() ?? "";
            var resolvida = ComparacaoClpArquivo.Renomear(clp, t => Auxiliar(t, principal));
            foreach (var t in ComparacaoClpArquivo.Tags(resolvida).Distinct(StringComparer.OrdinalIgnoreCase))
                if (_chaves.TagProibida(cliente, t))
                    Erro("tag_proibida", SecaoTecnica.ComparacaoClp, t, $"{t} está na lista de tags proibidas do cliente.");
            m.ComparacaoClp = resolvida;
        }
    }

    private static IEnumerable<ItemTecnico> Planejados(ItemTecnicoFabrica f, Montagem m)
    {
        // Repetidas já são erro: aqui só não podem derrubar o dicionário.
        return m.Tipos.Select(t => f.Tipo(t.Tag, t.Tipo))
            .Concat(m.EquipamentosTag.Select(e => f.EquipamentoDaTag(e.Tag, e.Equipamento)))
            .Concat(m.Regimes.Select(r => f.Regime(r.TagName, r.Ativo, r.LagMinutos, r.ToleranciaAlinhamentoMinutos, r.MinimoAmostras, r.Componentes)))
            .Concat(m.Contadores.Select(f.Contador))
            .Concat(m.Estados.Select(e => f.Estado(e.Linha, e.Equipamento)))
            .Concat(m.Faixas.Select(f.Faixa))
            .Concat(m.Congelados.Select(f.Congelado))
            .Concat(m.Somente.Select(f.Somente))
            .Concat(m.Balancos.Select(b => f.Balanco(b.Linha, b.Equipamento)))
            .Concat(f.ComparacaoClp(m.ComparacaoClp))
            .DistinctBy(i => i.Chave);
    }

    private static List<ItemTecnico> Itens(ItemTecnicoFabrica f, Montagem m, Estado b) =>
        b.Contextos
            // Tipos que só descrevem a grandeza (temperatura, pressão...) são da tela de
            // contexto: só contam se o arquivo tem a tag, e a importação não os apaga.
            .Where(c => !string.IsNullOrWhiteSpace(c.TipoRepresentacao) &&
                        (RegrasTagArquivo.TipoDecideDeteccao(c.TipoRepresentacao) || m.Tipos.Any(t => Igual(t.Tag, c.TagName))))
            .Select(c => f.Tipo(c.TagName, c.TipoRepresentacao!.Trim().ToLowerInvariant()))
            .Concat(b.Contextos.Where(c => !string.IsNullOrWhiteSpace(c.Equipamento))
                .Select(c => f.EquipamentoDaTag(c.TagName, c.Equipamento!.Trim())))
            .Concat(b.Regimes.Select(r => f.Regime(r.TagName, r.Ativo, r.LagMinutos, r.ToleranciaAlinhamentoMinutos,
                r.MinimoAmostrasPorRegime, b.ComponentesDe(r))))
            .Concat(b.Contadores.Select(f.Contador))
            .Concat(b.Estados.Select(e => f.Estado(e, b.NomeEquipamento(e.EquipamentoIaId) ?? "")))
            .Concat(b.Faixas.Select(f.Faixa))
            .Concat(b.Congelados.Select(f.Congelado))
            .Concat(b.Configuracoes.Where(c => c.SomenteEvidenciaIndependente).Select(c => f.Somente(c.TagName)))
            .Concat(b.Balancos.Select(x => f.Balanco(x, b.NomeEquipamento(x.EquipamentoIaId))))
            .Concat(f.ComparacaoClp(ComparacaoClpArquivo.Desserializar(b.ComparacaoClp?.Conteudo)))
            .DistinctBy(i => i.Chave)
            .ToList();

    /// <summary>
    /// Tag "só regras" precisa de alguma regra ativa no estado final: do arquivo,
    /// das seções que o arquivo não tocou ou das relações já criadas na tela.
    /// </summary>
    private async Task ConferirSomenteRegrasAsync(Montagem m, List<ItemTecnico> itensBanco)
    {
        var final = itensBanco.Where(i => !m.Secoes.Contains(i.Secao)).Concat(m.Depois.Values).ToList();
        var cliente = m.ClienteId;
        var comRelacao = await _context.TagsRelacoesIa.AsNoTracking()
            .Where(r => r.ClienteId == cliente && r.Ativo)
            .Select(r => r.TagName)
            .ToListAsync();
        var comRegra = final
            .Where(i => i.Ativo && i.Secao is not (SecaoTecnica.TiposTag or SecaoTecnica.EquipamentosTag or SecaoTecnica.Regimes or SecaoTecnica.SomenteEvidencia
                                                   or SecaoTecnica.ComparacaoClp))
            .Select(i => i.TagName)
            .Concat(comRelacao)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in final.Where(i => i.Secao == SecaoTecnica.SomenteEvidencia && !comRegra.Contains(i.TagName)))
            m.Previa.Erros.Add(new ErroImportacao("somente_regras_sem_regra", SecaoTecnica.SomenteEvidencia, null, item.TagName, null,
                $"{item.TagName} é avaliada só pelas regras e ficaria sem nenhuma regra ativa."));
    }

    private static void Comparar(
        Montagem m, ItemTecnicoFabrica fabrica, Dictionary<string, string> nomesArquivo,
        IReadOnlyDictionary<string, BridgeTagDto>? catalogo)
    {
        var resumo = m.Previa.Resumo;
        var porTag = new SortedDictionary<string, TagImportacao>(StringComparer.OrdinalIgnoreCase);
        foreach (var chave in m.Antes.Keys.Union(m.Depois.Keys)
                     .OrderBy(k => Array.IndexOf(SecaoTecnica.Todas, k[..k.IndexOf('\n')])))
        {
            var antes = m.Antes.GetValueOrDefault(chave);
            var depois = m.Depois.GetValueOrDefault(chave);
            if (antes?.Canonico == depois?.Canonico)
            {
                resumo.Igual++;
                continue;
            }

            var item = depois ?? antes!;
            string situacao, frase;
            if (antes is null)
                (situacao, frase, resumo.Entra) = ("entra", depois!.FraseEntra, resumo.Entra + 1);
            else if (depois is null)
                (situacao, frase, resumo.Sai) = ("sai", antes.FraseSai, resumo.Sai + 1);
            else
                (situacao, frase, resumo.Muda) = ("muda", fabrica.FraseMuda(antes, depois), resumo.Muda + 1);

            if (!porTag.TryGetValue(item.TagName, out var tag))
            {
                var contexto = m.Banco.Contextos.FirstOrDefault(c => Igual(c.TagName, item.TagName));
                porTag[item.TagName] = tag = new TagImportacao
                {
                    TagName = item.TagName,
                    TagArquivo = nomesArquivo.GetValueOrDefault(item.TagName),
                    Descricao = string.IsNullOrWhiteSpace(contexto?.Descricao)
                        ? catalogo.Descricao(item.TagName)
                        : contexto.Descricao.Trim(),
                    Situacao = situacao
                };
            }
            else if (tag.Situacao != situacao)
                tag.Situacao = "muda";

            tag.Itens.Add(new ItemImportacao
            {
                Secao = item.Secao,
                Titulo = SecaoTecnica.Titulo(item.Secao),
                Situacao = situacao,
                Frase = frase,
                Campos = Campos(antes, depois)
            });
        }

        m.Previa.Tags.AddRange(porTag.Values);
        resumo.Tags = porTag.Count;
        m.Alterado = resumo.Entra + resumo.Muda + resumo.Sai > 0;
    }

    private static List<CampoImportacao> Campos(ItemTecnico? antes, ItemTecnico? depois)
    {
        var campos = new List<CampoImportacao>();
        foreach (var modelo in (depois ?? antes!).Campos)
        {
            var a = antes?.Campos.FirstOrDefault(c => c.Campo == modelo.Campo);
            var d = depois?.Campos.FirstOrDefault(c => c.Campo == modelo.Campo);
            if (a?.Bruto is null && d?.Bruto is null)
                continue;
            // "Ativa" só interessa quando alguma das pontas está desligada.
            if (modelo.Campo == "ativo" && a?.Bruto is null or "1" && d?.Bruto is null or "1")
                continue;
            campos.Add(new CampoImportacao(modelo.Campo, modelo.Titulo, a?.Texto, d?.Texto, a?.Leitura, d?.Leitura, a?.Bruto != d?.Bruto));
        }

        return campos;
    }

    private async Task AvisarAsync(Montagem m, RegrasTagPlano plano, int relacoes)
    {
        var cliente = m.ClienteId;
        var avisos = m.Previa.Avisos;
        if (relacoes > 0)
            avisos.Insert(0, new AvisoImportacao("relacoes_ignoradas", "relacoesTags", null,
                $"O arquivo tem {relacoes} {(relacoes == 1 ? "relação" : "relações")} entre tags. Elas não são importadas: crie as relações na tela Relações entre tags."));

        foreach (var (secao, nome, ligado, total) in new (string, string, bool, int)[]
                 {
                     (SecaoTecnica.ContadorVida, "contador de vida", _chaves.ContadorVidaPara(cliente), m.Contadores.Count(l => l.Ativo)),
                     (SecaoTecnica.EstadoEquipamento, "estado do equipamento", _chaves.EstadoEquipamentoPara(cliente), m.Estados.Count(l => l.Linha.Ativo)),
                     (SecaoTecnica.FaixaValida, "faixa válida", _chaves.FaixaValidaPara(cliente), m.Faixas.Count(l => l.Ativo)),
                     (SecaoTecnica.ValorCongelado, "valor congelado", _chaves.ValorCongeladoPara(cliente), m.Congelados.Count(l => l.Ativo)),
                     (SecaoTecnica.BalancoMassa, "balanço de massa", _chaves.BalancoMassaPara(cliente), m.Balancos.Count(l => l.Linha.Ativo))
                 })
        {
            if (total > 0 && !ligado)
                avisos.Add(new AvisoImportacao("detector_desligado", secao, null,
                    $"O detector de {nome} está desligado para o {cliente}. A regra é gravada, mas só vale depois de ligar."));
        }

        if (!_regimeCombinado && m.Regimes.Any(r => r.Componentes.Count > 1))
            avisos.Add(new AvisoImportacao("regime_combinado_desligado", SecaoTecnica.Regimes, null,
                "O regime combinado está desligado: dos regimes com mais de uma tag, só a primeira será usada."));

        var tiposMudam = m.Tipos.Where(t => m.Mudou(SecaoTecnica.TiposTag, t.Tag) && RegrasTagArquivo.TipoDecideDeteccao(t.Tipo))
            .Select(t => t.Tag)
            .Concat(m.Antes.Values.Where(i => i.Secao == SecaoTecnica.TiposTag && !m.Depois.ContainsKey(i.Chave)).Select(i => i.TagName))
            .ToList();
        if (tiposMudam.Count > 0)
            avisos.Add(new AvisoImportacao("tipo_muda_deteccao", SecaoTecnica.TiposTag, null,
                $"O tipo muda quais detectores avaliam: {string.Join(", ", tiposMudam)}."));

        var comPerfil = (await _context.PerfisIa.AsNoTracking().Where(p => p.ClienteId == cliente).Select(p => p.TagName).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A comparação com o CLP não é avaliada pela IA: não pede treino.
        foreach (var tag in m.Depois.Values.Where(i => i.Secao != SecaoTecnica.ComparacaoClp)
                     .Select(i => i.TagName).Distinct(StringComparer.OrdinalIgnoreCase)
                     .Where(t => !comPerfil.Contains(t)).Order(StringComparer.Ordinal))
            avisos.Add(new AvisoImportacao("tag_sem_perfil", null, tag,
                $"{tag} ainda não foi treinada; a IA só começa a avaliá-la depois do treino."));

        foreach (var secao in SecaoTecnica.Todas.Where(s => !plano.Secoes.Contains(s)))
            avisos.Add(new AvisoImportacao("secao_ausente", secao, null,
                $"O arquivo não tem a seção {SecaoTecnica.Titulo(secao)}; o que existe fica como está."));
        if (!m.Previa.UnidadesDisponiveis)
            avisos.Add(new AvisoImportacao("unidade_indisponivel", null, null,
                "O Bridge não respondeu; os valores aparecem na escala da leitura, sem unidade."));
    }

    /// <summary>Conteúdo do arquivo + estado do banco nas linhas envolvidas (sem unidades, espaços nem comentários).</summary>
    private static string Hash(Montagem m)
    {
        var texto = new StringBuilder().Append(m.ClienteId).Append('\n');
        foreach (var secao in m.Secoes.Order(StringComparer.Ordinal))
            texto.Append("secao ").Append(secao).Append('\n');
        foreach (var (rotulo, itens) in new[] { ("antes ", m.Antes), ("depois ", m.Depois) })
            foreach (var item in itens.Values.OrderBy(i => i.Chave, StringComparer.Ordinal))
                texto.Append(rotulo).Append(item.Canonico).Append('\n');
        foreach (var nome in m.EquipamentosNovos.Order(StringComparer.Ordinal))
            texto.Append("equipamento ").Append(nome).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString()))).ToLowerInvariant();
    }

    // ------------------------------------------------------------------
    // Gravação
    // ------------------------------------------------------------------

    private async Task GravarAsync(Montagem m, DateTime momento)
    {
        var cliente = m.ClienteId;
        var utc = DateTime.UtcNow;
        var banco = m.Banco;

        foreach (var nome in m.EquipamentosNovos)
        {
            var novo = new EquipamentoIa
            {
                ClienteId = cliente, Nome = nome, Observacoes = "Criado pela importação técnica.",
                DataCriacao = momento, DataAtualizacao = momento
            };
            _context.EquipamentosIa.Add(novo);
            banco.Equipamentos.Add(novo);
        }
        await _context.SaveChangesAsync();
        int? Equipamento(string? nome) => nome is null ? null : banco.Equipamentos.Single(e => Igual(e.Nome, nome)).Id;

        // Tipo e equipamento da tag: só essas colunas; o resto do contexto é da tela.
        TagContextoIa Contexto(string tag)
        {
            var contexto = banco.Contextos.FirstOrDefault(c => Igual(c.TagName, tag));
            if (contexto is null)
            {
                contexto = new TagContextoIa { ClienteId = cliente, TagName = tag, DataCriacao = momento };
                _context.TagsContextoIa.Add(contexto);
                banco.Contextos.Add(contexto);
            }
            (contexto.TagName, contexto.DataAtualizacao) = (tag, momento);
            return contexto;
        }
        foreach (var (tag, tipo) in m.Tipos.Where(t => m.Mudou(SecaoTecnica.TiposTag, t.Tag)))
            Contexto(tag).TipoRepresentacao = tipo;
        foreach (var (tag, equipamento) in m.EquipamentosTag.Where(e => m.Mudou(SecaoTecnica.EquipamentosTag, e.Tag)))
            Contexto(tag).Equipamento = equipamento;
        foreach (var contexto in banco.Contextos.Where(c =>
                     !string.IsNullOrWhiteSpace(c.Equipamento) && m.Sai(SecaoTecnica.EquipamentosTag, c.TagName)))
            (contexto.Equipamento, contexto.DataAtualizacao) = (null, momento);
        foreach (var contexto in banco.Contextos.Where(c =>
                     RegrasTagArquivo.TipoDecideDeteccao(c.TipoRepresentacao) && m.Sai(SecaoTecnica.TiposTag, c.TagName)))
            (contexto.TipoRepresentacao, contexto.DataAtualizacao) = (null, momento);

        // Regimes.
        foreach (var linha in banco.Regimes.Where(r => m.Sai(SecaoTecnica.Regimes, r.TagName)))
        {
            _context.TagsRegimesComponentesIa.RemoveRange(banco.Componentes.Where(c => c.ConfiguracaoId == linha.Id));
            _context.TagsRegimesOperacionaisIa.Remove(linha);
        }
        foreach (var r in m.Regimes.Where(r => m.Mudou(SecaoTecnica.Regimes, r.TagName)))
        {
            var linha = banco.Regimes.FirstOrDefault(x => Igual(x.TagName, r.TagName));
            if (linha is null)
            {
                linha = new TagRegimeOperacionalIa { ClienteId = cliente, TagName = r.TagName, DataCriacao = utc };
                _context.TagsRegimesOperacionaisIa.Add(linha);
            }
            else
            {
                linha.DataAtualizacao = utc;
                _context.TagsRegimesComponentesIa.RemoveRange(banco.Componentes.Where(c => c.ConfiguracaoId == linha.Id));
            }
            var primeiro = r.Componentes[0];
            linha.TagName = r.TagName;
            (linha.TagRegime, linha.MapaEstados, linha.ToleranciaEstado) = (primeiro.Tag, primeiro.Mapa, primeiro.ToleranciaEstado);
            (linha.Ativo, linha.LagMinutos, linha.ToleranciaAlinhamentoMinutos, linha.MinimoAmostrasPorRegime) =
                (r.Ativo, r.LagMinutos, r.ToleranciaAlinhamentoMinutos, r.MinimoAmostras);
            await _context.SaveChangesAsync();
            _context.TagsRegimesComponentesIa.AddRange(r.Componentes.Skip(1).Select((c, i) => new TagRegimeComponenteIa
            {
                ConfiguracaoId = linha.Id, Ordem = i + 2, TagRegime = c.Tag, MapaEstados = c.Mapa, ToleranciaEstado = c.ToleranciaEstado
            }));
        }

        Substituir(m, SecaoTecnica.ContadorVida, _context.TagsContadoresVidaIa, banco.Contadores, m.Contadores, l => l.TagName, (d, o) =>
        {
            (d.Ativo, d.AvancoEsperadoPorMinuto, d.ValorMaximo, d.ToleranciaPercentual, d.JanelaMinutos, d.Observacao) =
                (o.Ativo, o.AvancoEsperadoPorMinuto, o.ValorMaximo, o.ToleranciaPercentual, o.JanelaMinutos, o.Observacao);
            (d.TagName, d.DataAtualizacao) = (o.TagName, utc);
        });
        foreach (var (linha, nome) in m.Estados)
            linha.EquipamentoIaId = Equipamento(nome)!.Value;
        Substituir(m, SecaoTecnica.EstadoEquipamento, _context.TagsEstadosEquipamentoIa, banco.Estados,
            m.Estados.Select(e => e.Linha).ToList(), l => l.TagName, (d, o) =>
            {
                (d.Ativo, d.EquipamentoIaId, d.EstadosAnomalos, d.RotulosEstados, d.ToleranciaEstado, d.Observacao) =
                    (o.Ativo, o.EquipamentoIaId, o.EstadosAnomalos, o.RotulosEstados, o.ToleranciaEstado, o.Observacao);
                (d.TagName, d.DataAtualizacao) = (o.TagName, utc);
            });
        Substituir(m, SecaoTecnica.FaixaValida, _context.TagsFaixasValidasIa, banco.Faixas, m.Faixas, l => l.TagName, (d, o) =>
        {
            (d.Ativo, d.Minimo, d.Maximo, d.MinimoIndicaFalha, d.MaximoIndicaFalha, d.Tolerancia, d.RetencaoMinutos, d.Observacao) =
                (o.Ativo, o.Minimo, o.Maximo, o.MinimoIndicaFalha, o.MaximoIndicaFalha, o.Tolerancia, o.RetencaoMinutos, o.Observacao);
            (d.TagName, d.DataAtualizacao) = (o.TagName, utc);
        });
        Substituir(m, SecaoTecnica.ValorCongelado, _context.TagsValoresCongeladosIa, banco.Congelados, m.Congelados, l => l.TagName, (d, o) =>
        {
            (d.Ativo, d.MinimoPontos, d.MinimoMinutos, d.ToleranciaIgualdade, d.MinutosRepouso, d.JanelaAnteriorPontos,
                    d.TaxaMaximaPassosIguaisAntes, d.Observacao) =
                (o.Ativo, o.MinimoPontos, o.MinimoMinutos, o.ToleranciaIgualdade, o.MinutosRepouso, o.JanelaAnteriorPontos,
                    o.TaxaMaximaPassosIguaisAntes, o.Observacao);
            (d.TagName, d.DataAtualizacao) = (o.TagName, utc);
        });
        foreach (var (linha, nome) in m.Balancos)
            linha.EquipamentoIaId = Equipamento(nome);
        Substituir(m, SecaoTecnica.BalancoMassa, _context.TagsBalancosMassaIa, banco.Balancos,
            m.Balancos.Select(b => b.Linha).ToList(), l => l.TagName, (d, o) =>
            {
                (d.Ativo, d.Fluxos, d.Coeficiente, d.Vies, d.ToleranciaDeficit, d.SaltoMaximoPorMinuto, d.JanelaMinutos,
                        d.PersistenciaMinutos, d.NivelMinimoAplicavel, d.NivelMaximoAplicavel, d.EquipamentoIaId, d.Observacao) =
                    (o.Ativo, o.Fluxos, o.Coeficiente, o.Vies, o.ToleranciaDeficit, o.SaltoMaximoPorMinuto, o.JanelaMinutos,
                        o.PersistenciaMinutos, o.NivelMinimoAplicavel, o.NivelMaximoAplicavel, o.EquipamentoIaId, o.Observacao);
                (d.TagName, d.DataAtualizacao) = (o.TagName, utc);
            });

        if (m.Secoes.Contains(SecaoTecnica.SomenteEvidencia))
            foreach (var c in banco.Configuracoes)
                c.SomenteEvidenciaIndependente = m.Depois.ContainsKey(SecaoTecnica.SomenteEvidencia + "\n" + c.TagName.ToUpperInvariant());

        // Comparação IA × CLP: a linha do cliente inteira, só se algum item da seção mudou.
        if (m.Secoes.Contains(SecaoTecnica.ComparacaoClp) && SecaoMudou(m, SecaoTecnica.ComparacaoClp))
        {
            var linha = banco.ComparacaoClp;
            if (m.ComparacaoClp is null)
            {
                if (linha is not null)
                    _context.ComparacoesClpIa.Remove(linha);
            }
            else
            {
                if (linha is null)
                {
                    linha = new ComparacaoClpConfigIa { ClienteId = cliente };
                    _context.ComparacoesClpIa.Add(linha);
                }
                (linha.Conteudo, linha.DataAtualizacao) = (ComparacaoClpArquivo.Serializar(m.ComparacaoClp), momento);
            }
        }

        await _context.SaveChangesAsync();
    }

    private static bool SecaoMudou(Montagem m, string secao) =>
        !m.Antes.Values.Where(i => i.Secao == secao).Select(i => i.Canonico).Order(StringComparer.Ordinal)
            .SequenceEqual(m.Depois.Values.Where(i => i.Secao == secao).Select(i => i.Canonico).Order(StringComparer.Ordinal),
                StringComparer.Ordinal);

    private static void Substituir<T>(
        Montagem m, string secao, DbSet<T> tabela, List<T> existentes, List<T> planejadas, Func<T, string> tag, Action<T, T> copiar)
        where T : class
    {
        tabela.RemoveRange(existentes.Where(l => m.Sai(secao, tag(l))));
        foreach (var nova in planejadas.Where(l => m.Mudou(secao, tag(l))))
        {
            if (existentes.FirstOrDefault(l => Igual(tag(l), tag(nova))) is { } linha)
                copiar(linha, nova);
            else
                tabela.Add(nova);
        }
    }

    /// <summary>Relê o banco dentro da transação: tem de ser exatamente o planejado.</summary>
    private async Task ConferirAsync(Montagem m)
    {
        _context.ChangeTracker.Clear();
        var banco = await LerBancoAsync(m.ClienteId);
        var fabrica = new ItemTecnicoFabrica(m.ClienteId, _ => UnidadeTag.Nenhuma);
        var lido = Itens(fabrica, m, banco).Where(i => m.Secoes.Contains(i.Secao)).Select(i => i.Canonico).Order(StringComparer.Ordinal);
        var esperado = m.Depois.Values.Select(i => i.Canonico).Order(StringComparer.Ordinal);
        if (!lido.SequenceEqual(esperado, StringComparer.Ordinal))
            throw new InvalidOperationException(
                "Importação técnica: o banco relido difere do planejado. Transação desfeita; nada gravado.");
    }

    // ------------------------------------------------------------------
    // Banco
    // ------------------------------------------------------------------

    private async Task<Estado> LerBancoAsync(string cliente)
    {
        var regimes = await _context.TagsRegimesOperacionaisIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync();
        var ids = regimes.Select(r => r.Id).ToList();
        // Banco sem a migration T48: a importação segue sem a comparação (só o arquivo com a seção é recusado).
        ComparacaoClpConfigIa? comparacao = null;
        var semTabela = false;
        try
        {
            comparacao = await _context.ComparacoesClpIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).FirstOrDefaultAsync();
        }
        catch (Exception ex) when (BancoSemMigration(ex))
        {
            semTabela = true;
        }
        return new Estado(
            await _context.TagsIaConfig.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync(),
            await _context.TagsContextoIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync(),
            await _context.EquipamentosIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync(),
            regimes,
            await _context.TagsRegimesComponentesIa.Where(x => ids.Contains(x.ConfiguracaoId)).ToListAsync(),
            await _context.TagsContadoresVidaIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync(),
            await _context.TagsEstadosEquipamentoIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync(),
            await _context.TagsFaixasValidasIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync(),
            await _context.TagsValoresCongeladosIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync(),
            await _context.TagsBalancosMassaIa.Where(x => x.ClienteId == cliente).OrderBy(x => x.Id).ToListAsync(),
            comparacao,
            semTabela);
    }

    private static ArquivoTecnico Exportar(string cliente, Estado b)
    {
        static Dictionary<string, object> Entrada(string tag, bool ativo, params (string Campo, object? Valor)[] campos)
        {
            var entrada = new Dictionary<string, object> { ["tag"] = tag };
            foreach (var (campo, valor) in campos)
                if (valor is not null)
                    entrada[campo] = valor;
            if (!ativo)
                entrada["ativo"] = false;
            return entrada;
        }

        return new ArquivoTecnico
        {
            Cliente = cliente,
            TiposTag = b.Contextos.Where(c => RegrasTagArquivo.TipoDecideDeteccao(c.TipoRepresentacao))
                .Select(c => Entrada(c.TagName, true, ("tipo", c.TipoRepresentacao!.Trim().ToLowerInvariant()))).ToList(),
            EquipamentosTag = b.Contextos.Where(c => !string.IsNullOrWhiteSpace(c.Equipamento))
                .Select(c => Entrada(c.TagName, true, ("equipamento", c.Equipamento!.Trim()))).ToList(),
            Regimes = b.Regimes.Select(r => Entrada(r.TagName, r.Ativo,
                ("componentes", b.ComponentesDe(r).Select(c =>
                    Entrada(c.Tag, true, ("mapa", c.Mapa), ("toleranciaEstado", c.ToleranciaEstado))).ToList()),
                ("lagMinutos", r.LagMinutos), ("toleranciaAlinhamentoMinutos", r.ToleranciaAlinhamentoMinutos),
                ("minimoAmostras", r.MinimoAmostrasPorRegime))).ToList(),
            ContadorVida = b.Contadores.Select(l => Entrada(l.TagName, l.Ativo,
                ("avancoEsperadoPorMinuto", l.AvancoEsperadoPorMinuto), ("valorMaximo", l.ValorMaximo),
                ("toleranciaPercentual", l.ToleranciaPercentual), ("janelaMinutos", l.JanelaMinutos), ("observacao", l.Observacao))).ToList(),
            EstadoEquipamento = b.Estados.Select(l => Entrada(l.TagName, l.Ativo,
                ("equipamento", b.NomeEquipamento(l.EquipamentoIaId)), ("estadosAnomalos", l.EstadosAnomalos),
                ("rotulosEstados", l.RotulosEstados), ("toleranciaEstado", l.ToleranciaEstado), ("observacao", l.Observacao))).ToList(),
            FaixaValida = b.Faixas.Select(l => Entrada(l.TagName, l.Ativo,
                ("minimo", l.Minimo), ("maximo", l.Maximo), ("minimoIndicaFalha", l.MinimoIndicaFalha),
                ("maximoIndicaFalha", l.MaximoIndicaFalha), ("tolerancia", l.Tolerancia), ("retencaoMinutos", l.RetencaoMinutos),
                ("observacao", l.Observacao))).ToList(),
            ValorCongelado = b.Congelados.Select(l => Entrada(l.TagName, l.Ativo,
                ("minimoPontos", l.MinimoPontos), ("minimoMinutos", l.MinimoMinutos), ("toleranciaIgualdade", l.ToleranciaIgualdade),
                ("minutosRepouso", l.MinutosRepouso), ("janelaAnteriorPontos", l.JanelaAnteriorPontos),
                ("taxaMaximaPassosIguaisAntes", l.TaxaMaximaPassosIguaisAntes), ("observacao", l.Observacao))).ToList(),
            SomenteEvidenciaIndependente = b.Configuracoes.Where(c => c.SomenteEvidenciaIndependente)
                .Select(c => Entrada(c.TagName, true)).ToList(),
            BalancoMassa = b.Balancos.Select(l => Entrada(l.TagName, l.Ativo,
                ("fluxos", l.Fluxos), ("coeficiente", l.Coeficiente), ("vies", l.Vies), ("toleranciaDeficit", l.ToleranciaDeficit),
                ("saltoMaximoPorMinuto", l.SaltoMaximoPorMinuto), ("janelaMinutos", l.JanelaMinutos),
                ("persistenciaMinutos", l.PersistenciaMinutos), ("nivelMinimoAplicavel", l.NivelMinimoAplicavel),
                ("nivelMaximoAplicavel", l.NivelMaximoAplicavel), ("equipamento", b.NomeEquipamento(l.EquipamentoIaId)),
                ("observacao", l.Observacao))).ToList(),
            // {} quando não há: importar o arquivo anterior limpa a comparação criada depois. Sem a tabela, fica fora.
            ComparacaoClp = b.ComparacaoClpSemTabela
                ? null
                : ComparacaoClpArquivo.ParaArquivo(ComparacaoClpArquivo.Desserializar(b.ComparacaoClp?.Conteudo))
        };
    }

    private static bool BancoSemMigration(Exception ex)
    {
        for (var atual = ex; atual is not null; atual = atual.InnerException)
            if (atual is SqliteException s &&
                (s.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase) ||
                 s.Message.Contains("no such column", StringComparison.OrdinalIgnoreCase)))
                return true;
        return false;
    }

    private static bool Igual(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string Maiuscula(string texto) =>
        texto.Length == 0 ? texto : char.ToUpperInvariant(texto[0]) + texto[1..];
}
