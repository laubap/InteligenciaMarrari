using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.EntityFrameworkCore;

/// <summary>Um motivo para a tag não poder ser apagada.</summary>
public sealed record ItemUsoDaTag(string Tipo, int Quantidade, string Frase);

/// <summary>
/// O que existe no banco ligado a uma tag (Docs/CONTRATO_TELAS_DEMO.md, D). Vazio = pode apagar.
/// Itens inativos também contam: apagar a tag os deixaria soltos, e eles voltariam com um novo cadastro.
/// </summary>
public static class UsoDaTag
{
    public static async Task<List<ItemUsoDaTag>> ListarAsync(AppDbContext c, string cliente, string tag)
    {
        var itens = new List<ItemUsoDaTag>();
        void Item(string tipo, int n, string um, string varios)
        {
            if (n > 0) itens.Add(new(tipo, n, n == 1 ? um : $"{n} {varios}"));
        }
        void Usada(string tipo, IEnumerable<string> tags, string frase)
        {
            var nomes = tags.Distinct().Order(StringComparer.Ordinal).ToList();
            if (nomes.Count > 0) itens.Add(new(tipo, nomes.Count, $"{frase} {string.Join(", ", nomes)}"));
        }
        bool Ela(string? outra) => string.Equals(outra?.Trim(), tag, StringComparison.OrdinalIgnoreCase);

        Item("perfil", await c.PerfisIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "Perfil treinado", "perfis treinados");
        Item("perfilVersao", await c.PerfisVersoesIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "1 versão anterior do perfil", "versões anteriores do perfil");
        Item("modelo", await c.ModelosTagsIaStatus.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "1 modelo de IA", "modelos de IA");
        Item("janelaTreinamento", await c.JanelasTreinamentoTagsIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "1 janela de treinamento", "janelas de treinamento");
        Item("comportamento", await c.TagsComportamentosIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "1 comportamento aprendido", "comportamentos aprendidos");

        // Regras da própria tag e regras de outras tags que a usam.
        Item("contadorVida", await c.TagsContadoresVidaIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "Regra de contador de vida", "regras de contador de vida");
        Item("estadoEquipamento", await c.TagsEstadosEquipamentoIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "Regra de estado do equipamento", "regras de estado do equipamento");
        Item("faixaValida", await c.TagsFaixasValidasIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "Regra de faixa válida", "regras de faixa válida");
        Item("valorCongelado", await c.TagsValoresCongeladosIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "Regra de valor congelado", "regras de valor congelado");
        Item("somenteEvidenciaIndependente",
            await c.TagsIaConfig.CountAsync(x => x.ClienteId == cliente && x.TagName == tag && x.SomenteEvidenciaIndependente),
            "Avaliada só pelas regras", "opções de avaliação só pelas regras");

        var balancos = await c.TagsBalancosMassaIa.AsNoTracking().Where(x => x.ClienteId == cliente)
            .Select(x => new { x.TagName, x.Fluxos }).ToListAsync();
        Item("balancoMassa", balancos.Count(x => x.TagName == tag), "Regra de balanço de massa", "regras de balanço de massa");
        Usada("balancoMassa", balancos
                .Where(x => x.TagName != tag && FluxosBalancoMapa.TryParse(x.Fluxos, out var f, out _) && f!.Contem(tag))
                .Select(x => x.TagName),
            "Usada no balanço de massa de");

        var regimes = await c.TagsRegimesOperacionaisIa.AsNoTracking().Where(x => x.ClienteId == cliente)
            .Select(x => new { x.Id, x.TagName, x.TagRegime }).ToListAsync();
        var componentes = await (from r in c.TagsRegimesOperacionaisIa
                                 join k in c.TagsRegimesComponentesIa on r.Id equals k.ConfiguracaoId
                                 where r.ClienteId == cliente
                                 select new { r.Id, k.TagRegime }).ToListAsync();
        Item("regime", regimes.Count(x => x.TagName == tag), "Regime de operação", "regimes de operação");
        Usada("regime", regimes
                .Where(x => x.TagName != tag && (Ela(x.TagRegime) || componentes.Any(k => k.Id == x.Id && Ela(k.TagRegime))))
                .Select(x => x.TagName),
            "Usada no regime de");

        var relacoes = await c.TagsRelacoesIa.AsNoTracking().Where(x => x.ClienteId == cliente)
            .Select(x => new { x.TagName, x.Entradas, x.CondicaoEstado }).ToListAsync();
        Item("relacao", relacoes.Count(x => x.TagName == tag), "1 relação entre tags", "relações entre tags");
        Usada("relacao", relacoes
                .Where(x => x.TagName != tag &&
                    (EntradasRelacaoMapa.TryParse(x.Entradas, out var e, out _) && e!.Contem(tag) ||
                     CondicaoEstadoMapa.TryParse(x.CondicaoEstado, out var k, out _) && k!.Contem(tag)))
                .Select(x => x.TagName),
            "Usada na relação de");
        Item("relacaoVersao", await c.TagsRelacoesVersoesIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "1 versão anterior de relação", "versões anteriores de relação");

        Item("contexto", await c.TagsContextoIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "Contexto da tag (tipo, equipamento, descrição)", "contextos da tag");
        Item("dependencia", await c.TagDependenciasIa.CountAsync(x => x.ClienteId == cliente && (x.TagName == tag || x.TagDependente == tag)),
            "1 dependência com outra tag", "dependências com outras tags");
        Item("equipamento", await c.EquipamentoTagsIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "1 vínculo com equipamento", "vínculos com equipamentos");
        Item("processo", await c.ProcessoTagsIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "1 vínculo com processo", "vínculos com processos");
        Item("grupo", await c.GrupoAnaliseTagsIa.CountAsync(x => x.Grupo.ClienteId == cliente && x.TagName == tag),
            "1 grupo de análise", "grupos de análise");

        // AnomaliasDetectadas guarda uma linha por leitura analisada, anômala ou não.
        Item("anomalia", await c.AnomaliasDetectadas.CountAsync(x => x.ClienteId == cliente && x.TagName == tag && x.EhAnomalia),
            "1 anomalia registrada", "anomalias registradas");
        Item("leitura", await c.AnomaliasDetectadas.CountAsync(x => x.ClienteId == cliente && x.TagName == tag && !x.EhAnomalia),
            "1 leitura normal analisada", "leituras normais analisadas");
        Item("feedback", await c.FeedbackAnomaliasIa.CountAsync(x => x.ClienteId == cliente && x.TagName == tag),
            "1 avaliação de anomalia", "avaliações de anomalias");
        return itens;
    }
}
