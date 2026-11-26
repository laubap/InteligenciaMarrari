using System.Data.Common;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Consulta das regras por tag (GET api/regras-tags/{clienteId}): faixa
/// válida, estado do equipamento, contador de vida, valor congelado (BACKLOG
/// 43), balanço de massa (44), relação entre tags (45/46) e "só regras" (A5).
///
/// Só lê o banco (<c>AsNoTracking</c>); o Bridge não é chamado e a detecção
/// não usa este serviço. "Ligada" = a chave daquela regra está ligada para o
/// cliente (<see cref="RegrasTagChaves"/>). Das 5 regras por tag entram só as
/// linhas ativas (as que a detecção lê); das relações entram todas, com
/// <c>ativa</c>. Linha com texto inválido no banco fica de fora (a detecção
/// também não a aplica). Tag proibida do cliente nunca aparece; balanço ou
/// relação com alguma tag proibida fica de fora inteiro (a detecção não os
/// aplica). Banco sem a migration de uma regra ⇒ só aquela seção some, com
/// aviso no log (sem os rótulos da T45_5, o estado vem com <c>rotulos</c> vazio).
/// Comparação de tag sem caixa e sem espaços nas pontas; ordem ordinal.
/// </summary>
public sealed class RegrasTagsConsultaService
{
    private const string PapelNivel = "nivel";
    private const string PapelVazao = "vazao";
    private const string PapelPrevista = "prevista";
    private const string PapelEntrada = "entrada";

    private readonly AppDbContext _context;
    private readonly RegrasTagChaves _chaves;
    private readonly ILogger<RegrasTagsConsultaService> _logger;

    public RegrasTagsConsultaService(
        AppDbContext context,
        RegrasTagChaves chaves,
        ILogger<RegrasTagsConsultaService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(chaves);
        _context = context;
        _chaves = chaves;
        _logger = logger ?? NullLogger<RegrasTagsConsultaService>.Instance;
    }

    public List<RegrasDaTag> Listar(string clienteId)
    {
        if (string.IsNullOrWhiteSpace(clienteId))
            throw new ArgumentException("O clienteId é obrigatório.", nameof(clienteId));

        var porTag = new Dictionary<string, RegrasDaTag>(StringComparer.OrdinalIgnoreCase);
        RegrasDaTag Item(string tag)
        {
            if (!porTag.TryGetValue(tag, out var item))
                porTag[tag] = item = new RegrasDaTag { TagName = tag };
            return item;
        }

        // Nome sem espaços nas pontas; nulo se vazio ou proibido no cliente.
        string? Permitida(string? nome)
        {
            var tag = (nome ?? "").Trim();
            return tag.Length == 0 || _chaves.TagProibida(clienteId, tag) ? null : tag;
        }

        LerSomenteRegras(clienteId, Permitida, Item);
        LerFaixas(clienteId, Permitida, Item);
        LerEstados(clienteId, Permitida, Item);
        LerContadores(clienteId, Permitida, Item);
        LerCongelados(clienteId, Permitida, Item);
        LerBalancos(clienteId, Permitida, Item);
        LerRelacoes(clienteId, Permitida, Item);

        return porTag.Values
            .OrderBy(t => t.TagName, StringComparer.Ordinal)
            .ToList();
    }

    private void LerSomenteRegras(string clienteId, Func<string?, string?> permitida, Func<string, RegrasDaTag> item)
    {
        var tags = Ler("so regras", "T43_A5_SomenteEvidenciaIndependente", clienteId, () =>
            _context.TagsIaConfig.AsNoTracking()
                .Where(x => x.ClienteId == clienteId && x.SomenteEvidenciaIndependente)
                .OrderBy(x => x.Id)
                .Select(x => x.TagName)
                .ToList());
        foreach (var nome in tags)
        {
            if (permitida(nome) is { } tag)
                item(tag).SomenteRegras = true;
        }
    }

    private void LerFaixas(string clienteId, Func<string?, string?> permitida, Func<string, RegrasDaTag> item)
    {
        var ligada = _chaves.FaixaValidaPara(clienteId);
        var linhas = Ler("faixa valida", "T43_AddRegrasTag", clienteId, () =>
            _context.TagsFaixasValidasIa.AsNoTracking()
                .Where(x => x.ClienteId == clienteId && x.Ativo)
                .OrderBy(x => x.Id)
                .Select(x => new { x.TagName, x.Minimo, x.Maximo, x.MinimoIndicaFalha, x.MaximoIndicaFalha })
                .ToList());
        foreach (var l in linhas)
        {
            if (permitida(l.TagName) is not { } tag)
                continue;
            item(tag).FaixaValida ??= new FaixaValidaRegra
            {
                Minimo = l.Minimo,
                Maximo = l.Maximo,
                MinimoIndicaFalha = l.MinimoIndicaFalha,
                MaximoIndicaFalha = l.MaximoIndicaFalha,
                Ligada = ligada
            };
        }
    }

    private void LerEstados(string clienteId, Func<string?, string?> permitida, Func<string, RegrasDaTag> item)
    {
        var ligada = _chaves.EstadoEquipamentoPara(clienteId);
        var consulta = _context.TagsEstadosEquipamentoIa.AsNoTracking()
            .Where(x => x.ClienteId == clienteId && x.Ativo)
            .OrderBy(x => x.Id);
        var linhas = Ler("estado do equipamento", "T43_AddRegrasTag", clienteId, () =>
        {
            try
            {
                return consulta
                    .Select(x => new LinhaEstado(
                        x.TagName, x.EstadosAnomalos, x.RotulosEstados,
                        x.EquipamentoIa != null ? x.EquipamentoIa.Nome : null))
                    .ToList();
            }
            catch (DbException ex)
            {
                // Banco com a T43 e sem a T45_5: o estado vem sem os rótulos.
                AvisarSemMigration("rotulos do estado do equipamento", "T45_5_RotulosEstados", clienteId, ex);
                return consulta
                    .Select(x => new LinhaEstado(
                        x.TagName, x.EstadosAnomalos, null,
                        x.EquipamentoIa != null ? x.EquipamentoIa.Nome : null))
                    .ToList();
            }
        });
        foreach (var l in linhas)
        {
            if (permitida(l.TagName) is not { } tag ||
                !EstadosAnomalosMapa.TryParse(l.EstadosAnomalos, out var anomalos, out _))
            {
                continue;
            }

            item(tag).EstadoEquipamento ??= new EstadoEquipamentoRegra
            {
                Equipamento = l.Equipamento,
                EstadosAnomalos = anomalos!.Estados
                    .Select(e => new EstadoAnomaloRotulado
                    {
                        Valor = e.Valor,
                        Rotulo = string.IsNullOrWhiteSpace(e.Rotulo) ? null : e.Rotulo
                    })
                    .ToList(),
                Rotulos = !string.IsNullOrWhiteSpace(l.RotulosEstados) &&
                          EstadosAnomalosMapa.TryParse(l.RotulosEstados, out var rotulos, out _)
                    ? rotulos!.Estados.Select(r => new RotuloEstado { Valor = r.Valor, Rotulo = r.Rotulo }).ToList()
                    : [],
                Ligada = ligada
            };
        }
    }

    private void LerContadores(string clienteId, Func<string?, string?> permitida, Func<string, RegrasDaTag> item)
    {
        var ligada = _chaves.ContadorVidaPara(clienteId);
        var linhas = Ler("contador de vida", "T43_AddRegrasTag", clienteId, () =>
            _context.TagsContadoresVidaIa.AsNoTracking()
                .Where(x => x.ClienteId == clienteId && x.Ativo)
                .OrderBy(x => x.Id)
                .Select(x => new { x.TagName, x.AvancoEsperadoPorMinuto, x.ValorMaximo })
                .ToList());
        foreach (var l in linhas)
        {
            if (permitida(l.TagName) is not { } tag)
                continue;
            item(tag).ContadorVida ??= new ContadorVidaRegra
            {
                AvancoEsperadoPorMinuto = l.AvancoEsperadoPorMinuto,
                ValorMaximo = l.ValorMaximo,
                Ligada = ligada
            };
        }
    }

    private void LerCongelados(string clienteId, Func<string?, string?> permitida, Func<string, RegrasDaTag> item)
    {
        var ligada = _chaves.ValorCongeladoPara(clienteId);
        var padrao = _chaves.ValorCongelado.MinimoMinutos;
        var linhas = Ler("valor congelado", "T43_AddRegrasTag", clienteId, () =>
            _context.TagsValoresCongeladosIa.AsNoTracking()
                .Where(x => x.ClienteId == clienteId && x.Ativo)
                .OrderBy(x => x.Id)
                .Select(x => new { x.TagName, x.MinimoMinutos })
                .ToList());
        foreach (var l in linhas)
        {
            if (permitida(l.TagName) is not { } tag)
                continue;
            item(tag).ValorCongelado ??= new ValorCongeladoRegra
            {
                MinimoMinutos = l.MinimoMinutos ?? padrao,
                Ligada = ligada
            };
        }
    }

    private void LerBalancos(string clienteId, Func<string?, string?> permitida, Func<string, RegrasDaTag> item)
    {
        var ligada = _chaves.BalancoMassaPara(clienteId);
        var linhas = Ler("balanco de massa", "T44_BalancoMassa", clienteId, () =>
            _context.TagsBalancosMassaIa.AsNoTracking()
                .Where(x => x.ClienteId == clienteId && x.Ativo)
                .OrderBy(x => x.Id)
                .Select(x => new { x.TagName, x.Fluxos })
                .ToList());

        var validos = new List<(string Nivel, FluxosBalancoMapa Fluxos)>();
        foreach (var l in linhas)
        {
            // Nível ou alguma vazão proibida: a detecção não aplica o balanço.
            if (permitida(l.TagName) is not { } nivel ||
                !FluxosBalancoMapa.TryParse(l.Fluxos, out var fluxos, out _) ||
                fluxos!.Fluxos.Any(f => permitida(f.Tag) is null))
            {
                continue;
            }

            validos.Add((nivel, fluxos));
        }

        // O papel de nível vence o de vazão quando a tag tem os dois.
        foreach (var (nivel, fluxos) in validos)
        {
            var regras = item(nivel);
            if (regras.BalancoMassa is not { Papel: PapelNivel })
                regras.BalancoMassa = new BalancoMassaRegra { Papel = PapelNivel, Fluxos = fluxos.Formatar(), Ligada = ligada };
        }

        foreach (var (nivel, fluxos) in validos)
        {
            foreach (var fluxo in fluxos.Fluxos)
            {
                item(fluxo.Tag.Trim()).BalancoMassa ??= new BalancoMassaRegra
                {
                    Papel = PapelVazao,
                    Fluxos = fluxos.Formatar(),
                    TagNivel = nivel,
                    Ligada = ligada
                };
            }
        }
    }

    private void LerRelacoes(string clienteId, Func<string?, string?> permitida, Func<string, RegrasDaTag> item)
    {
        var linhas = Ler("relacao entre tags", "T45_RelacaoTags", clienteId, () =>
            _context.TagsRelacoesIa.AsNoTracking()
                .Where(x => x.ClienteId == clienteId)
                .OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.Nome, x.TagName, x.Ativo, x.Entradas, x.CondicaoEstado })
                .ToList());
        foreach (var l in linhas)
        {
            CondicaoEstadoMapa? condicao = null;
            if (permitida(l.TagName) is not { } prevista ||
                !EntradasRelacaoMapa.TryParse(l.Entradas, out var entradas, out _) ||
                (l.CondicaoEstado is not null && !CondicaoEstadoMapa.TryParse(l.CondicaoEstado, out condicao, out _)))
            {
                continue;
            }

            var tagsEntrada = entradas!.Entradas
                .Select(e => e.Tag.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var tagsCondicao = condicao?.Condicoes.Select(c => c.Tag) ?? [];
            // Entrada ou tag da condição proibida: a detecção não aplica a relação.
            if (tagsEntrada.Concat(tagsCondicao).Any(t => permitida(t) is null))
                continue;

            item(prevista).Relacoes.Add(new RelacaoDaTag { Id = l.Id, Nome = l.Nome, Papel = PapelPrevista, Ativa = l.Ativo });
            foreach (var entrada in tagsEntrada.Where(t => !string.Equals(t, prevista, StringComparison.OrdinalIgnoreCase)))
                item(entrada).Relacoes.Add(new RelacaoDaTag { Id = l.Id, Nome = l.Nome, Papel = PapelEntrada, Ativa = l.Ativo });
        }
    }

    /// <summary>
    /// Executa a consulta de uma seção; falha no banco (tabela ou coluna de
    /// uma migration não aplicada) ⇒ seção vazia, com aviso. Outras exceções sobem.
    /// </summary>
    private List<T> Ler<T>(string secao, string migration, string clienteId, Func<List<T>> consulta)
    {
        try
        {
            return consulta();
        }
        catch (DbException ex)
        {
            AvisarSemMigration(secao, migration, clienteId, ex);
            return [];
        }
    }

    private void AvisarSemMigration(string secao, string migration, string clienteId, DbException ex) =>
        _logger.LogWarning(
            "REGRAS-TAGS: {Secao} nao lida (banco sem a migration {Migration}?) Cliente={ClienteId} Erro={Erro}",
            secao, migration, clienteId, ex.Message);

    private sealed record LinhaEstado(string TagName, string EstadosAnomalos, string? RotulosEstados, string? Equipamento);
}
