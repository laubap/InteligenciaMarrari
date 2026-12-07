using System.Globalization;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.Unidades;

namespace IAApi.Services.ImportacaoTecnica;

/// <summary>Seções do arquivo que a importação técnica grava, na ordem da tela.</summary>
public static class SecaoTecnica
{
    public const string TiposTag = "tiposTag";
    public const string EquipamentosTag = "equipamentosTag";
    public const string Regimes = "regimes";
    public const string ContadorVida = "contadorVida";
    public const string EstadoEquipamento = "estadoEquipamento";
    public const string FaixaValida = "faixaValida";
    public const string ValorCongelado = "valorCongelado";
    public const string SomenteEvidencia = "somenteEvidenciaIndependente";
    public const string BalancoMassa = "balancoMassa";

    /// <summary>
    /// Comparação IA × CLP (opcional): fica fora de <see cref="Todas"/> de propósito; ausente não gera aviso
    /// "seção ausente" e não mexe no que existe. A detecção não lê.
    /// </summary>
    public const string ComparacaoClp = IAApi.Services.ComparacaoClp.ComparacaoClpArquivo.Secao;

    public static readonly string[] Todas =
        [TiposTag, EquipamentosTag, Regimes, ContadorVida, EstadoEquipamento, FaixaValida, ValorCongelado, SomenteEvidencia, BalancoMassa];

    public static string Titulo(string secao) => secao switch
    {
        TiposTag => "Tipo da tag",
        EquipamentosTag => "Equipamento da tag",
        Regimes => "Regime de operação",
        ContadorVida => "Contador de vida",
        EstadoEquipamento => "Estado do equipamento",
        FaixaValida => "Faixa válida",
        ValorCongelado => "Valor congelado",
        SomenteEvidencia => "Avaliada só pelas regras",
        BalancoMassa => "Balanço de massa",
        ComparacaoClp => "Comparação com o CLP",
        _ => secao
    };
}

/// <summary>
/// Um campo gravado: <c>Bruto</c> é a forma exata, usada para comparar e para
/// o hash; <c>Texto</c> é o que a tela mostra (escala de engenharia).
/// </summary>
public sealed record CampoTecnico(string Campo, string Titulo, string? Bruto, string? Texto, double? Leitura);

/// <summary>
/// Uma linha de configuração de uma tag numa seção, venha do banco ou do
/// arquivo. As duas passam pelos mesmos construtores, então comparar os campos
/// diz se a linha entra, muda, sai ou é igual.
/// </summary>
public sealed record ItemTecnico(
    string Secao, string TagName, bool Ativo, IReadOnlyList<CampoTecnico> Campos, string FraseEntra, string FraseSai)
{
    public string Chave => Secao + "\n" + TagName.ToUpperInvariant();

    /// <summary>Forma exata e estável (comparação, hash e conferência depois de gravar).</summary>
    public string Canonico =>
        $"{Secao}|{TagName}|" + string.Join("|", Campos.Select(c => $"{c.Campo}={c.Bruto ?? "<nulo>"}"));
}

/// <summary>Constrói os itens. Nenhum nome de tag, limite ou equipamento fixo: tudo vem das linhas.</summary>
public sealed class ItemTecnicoFabrica(string clienteId, Func<string, UnidadeTag> unidade)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Nome da tag sem o prefixo do cliente, só nas frases.</summary>
    public string Curto(string tag) =>
        tag.StartsWith(clienteId + ".", StringComparison.OrdinalIgnoreCase) ? tag[(clienteId.Length + 1)..] : tag;

    public ItemTecnico Tipo(string tag, string tipo)
    {
        var efeito = tipo switch
        {
            _ when !RegrasTagArquivo.TipoDecideDeteccao(tipo) => "não muda os detectores.",
            _ when new AnomalyDetection.BehaviorProfiles.DeclaredTagTypeParser().Parse(tipo, "").Kind == TagBehaviorType.Continuous =>
                "os detectores estatísticos avaliam esta tag.",
            _ => "os detectores estatísticos deixam de avaliar esta tag."
        };
        return new(SecaoTecnica.TiposTag, tag, true, [Texto("tipo", "Tipo", tipo)],
            $"Tipo passa a ser {tipo}: {efeito}",
            $"O tipo {tipo} é removido; a IA volta a identificar o tipo pelo histórico.");
    }

    public ItemTecnico EquipamentoDaTag(string tag, string equipamento) =>
        new(SecaoTecnica.EquipamentosTag, tag, true, [Texto("equipamento", "Equipamento", equipamento)],
            $"Equipamento da tag passa a ser {equipamento}.",
            $"O equipamento {equipamento} é removido do contexto da tag.");

    public ItemTecnico Regime(
        string tag, bool ativo, int lag, int toleranciaAlinhamento, int minimoAmostras,
        IReadOnlyList<RegrasTagRegimeComponente> componentes)
    {
        var texto = string.Join("; ", componentes.Select(c => Curto(c.Tag)));
        var bruto = string.Join(";", componentes.Select(c => $"{c.Tag}[{c.Mapa}]~{c.ToleranciaEstado.ToString("R", Inv)}"));
        var partes = componentes.Select(c => Curto(c.Tag) + ValoresDoMapa(c.Mapa)).ToList();
        return new(SecaoTecnica.Regimes, tag, ativo,
        [
            new("componentes", "Tags do regime", bruto, texto, null),
            Texto("mapas", "Valores que separam", componentes.Any(c => c.Mapa is not null)
                ? string.Join("; ", componentes.Where(c => c.Mapa is not null).Select(c => Curto(c.Tag) + ValoresDoMapa(c.Mapa)))
                : null),
            Numero("lagMinutos", "Atraso", lag, " min"),
            Numero("toleranciaAlinhamentoMinutos", "Tolerância de tempo", toleranciaAlinhamento, " min"),
            Numero("minimoAmostras", "Mínimo de leituras por estado", minimoAmostras),
            AtivoCampo(ativo)
        ],
            $"O normal passa a ser separado por {Juntar(partes)}.{Desligada(ativo)}",
            $"O normal deixa de ser separado por {Juntar(componentes.Select(c => Curto(c.Tag)).ToList())}.");
    }

    public ItemTecnico Contador(TagContadorVidaIa l) =>
        new(SecaoTecnica.ContadorVida, l.TagName, l.Ativo,
        [
            Numero("avancoEsperadoPorMinuto", "Avanço por minuto", l.AvancoEsperadoPorMinuto),
            Numero("valorMaximo", "Volta a 0 depois de", l.ValorMaximo),
            Numero("toleranciaPercentual", "Tolerância", l.ToleranciaPercentual, " %"),
            Numero("janelaMinutos", "Janela", l.JanelaMinutos, " min"),
            AtivoCampo(l.Ativo), Observacao(l.Observacao)
        ],
            $"O contador deve avançar {N(l.AvancoEsperadoPorMinuto)} por minuto" +
            (l.ValorMaximo is { } m ? $" e volta a 0 depois de {N(m)}" : "") + $"; avisa se parar ou avançar devagar.{Desligada(l.Ativo)}",
            "O contador de vida deixa de ser acompanhado.");

    public ItemTecnico Estado(TagEstadoEquipamentoIa l, string equipamento)
    {
        var estados = EstadosTexto(l.EstadosAnomalos, "; ");
        return new(SecaoTecnica.EstadoEquipamento, l.TagName, l.Ativo,
        [
            Texto("equipamento", "Equipamento", equipamento),
            new("estadosAnomalos", "Estados que avisam", l.EstadosAnomalos, estados, null),
            new("rotulosEstados", "Nomes dos estados", l.RotulosEstados,
                l.RotulosEstados is null ? null : EstadosTexto(l.RotulosEstados, "; "), null),
            Numero("toleranciaEstado", "Tolerância do estado", l.ToleranciaEstado),
            AtivoCampo(l.Ativo), Observacao(l.Observacao)
        ],
            $"{equipamento}: avisa quando o estado for {EstadosFrase(l.EstadosAnomalos)}.{Desligada(l.Ativo)}",
            $"{equipamento}: os avisos por estado deixam de existir.");
    }

    public ItemTecnico Faixa(TagFaixaValidaIa l)
    {
        var u = unidade(l.TagName);
        var quando = (l.MinimoIndicaFalha, l.MaximoIndicaFalha) switch
        {
            (true, true) => "leitura no mínimo, no máximo ou fora indica falha do instrumento",
            (true, false) => "leitura no mínimo ou fora indica falha do instrumento",
            (false, true) => "leitura no máximo ou fora indica falha do instrumento",
            _ => "leitura fora indica falha do instrumento"
        };
        return new(SecaoTecnica.FaixaValida, l.TagName, l.Ativo,
        [
            Medido("minimo", "Mínimo", u, l.Minimo),
            Medido("maximo", "Máximo", u, l.Maximo),
            Sim("minimoIndicaFalha", "Mínimo indica falha", l.MinimoIndicaFalha),
            Sim("maximoIndicaFalha", "Máximo indica falha", l.MaximoIndicaFalha),
            Medido("tolerancia", "Tolerância", u, l.Tolerancia),
            Numero("retencaoMinutos", "Minutos de aviso depois", l.RetencaoMinutos, " min"),
            AtivoCampo(l.Ativo), Observacao(l.Observacao)
        ],
            $"Faixa válida de {u.Faixa(l.Minimo, l.Maximo)}; {quando}.{Desligada(l.Ativo)}",
            $"A faixa válida de {u.Faixa(l.Minimo, l.Maximo)} é removida.");
    }

    public ItemTecnico Congelado(TagValorCongeladoIa l)
    {
        var u = unidade(l.TagName);
        var ajustes = new List<string>();
        if (l.MinimoMinutos is { } minutos) ajustes.Add($"{N(minutos)} min parado");
        if (l.MinimoPontos is { } pontos) ajustes.Add($"{pontos} leituras iguais");
        if (l.ToleranciaIgualdade is { } igual) ajustes.Add($"diferença de até {u.Texto(igual)} conta como igual");
        if (l.MinutosRepouso is { } repouso) ajustes.Add($"repouso conhecido a partir de {N(repouso)} min");
        if (l.JanelaAnteriorPontos is { } janela) ajustes.Add($"{janela} leituras anteriores");
        if (l.TaxaMaximaPassosIguaisAntes is { } taxa) ajustes.Add($"até {N(taxa * 100)} % de leituras iguais antes");
        return new(SecaoTecnica.ValorCongelado, l.TagName, l.Ativo,
        [
            Numero("minimoMinutos", "Minutos parado", l.MinimoMinutos, " min"),
            Numero("minimoPontos", "Leituras iguais", l.MinimoPontos),
            l.ToleranciaIgualdade is { } t ? Medido("toleranciaIgualdade", "Diferença aceita", u, t) : Numero("toleranciaIgualdade", "Diferença aceita", null),
            Numero("minutosRepouso", "Repouso conhecido", l.MinutosRepouso, " min"),
            Numero("janelaAnteriorPontos", "Leituras anteriores", l.JanelaAnteriorPontos),
            Numero("taxaMaximaPassosIguaisAntes", "Fração de leituras iguais antes", l.TaxaMaximaPassosIguaisAntes),
            AtivoCampo(l.Ativo), Observacao(l.Observacao)
        ],
            l.Ativo
                ? $"Valor congelado com ajuste nesta tag: {string.Join(", ", ajustes)}."
                : "O detector de valor congelado fica desligado nesta tag.",
            "O ajuste de valor congelado é removido; volta a valer o padrão.");
    }

    public ItemTecnico Somente(string tag) =>
        new(SecaoTecnica.SomenteEvidencia, tag, true, [Texto("somenteRegras", "Só regras", "Sim")],
            "A tag passa a ser avaliada só pelas regras; os detectores estatísticos deixam de avaliá-la.",
            "A tag volta a ser avaliada também pelos detectores estatísticos.");

    public ItemTecnico Balanco(TagBalancoMassaIa l, string? equipamento)
    {
        var u = unidade(l.TagName);
        var fluxos = FluxosBalancoMapa.TryParse(l.Fluxos, out var mapa, out _) ? mapa!.Fluxos : [];
        var entra = fluxos.Where(f => f.Fator > 0).Select(f => Curto(f.Tag)).ToList();
        var sai = fluxos.Where(f => f.Fator < 0).Select(f => Curto(f.Tag)).ToList();
        var partes = new List<string>();
        if (entra.Count > 0) partes.Add($"a vazão que entra ({Juntar(entra)})");
        if (sai.Count > 0) partes.Add($"a que sai ({Juntar(sai)})");
        var texto = string.Join("; ", new[]
        {
            entra.Count > 0 ? "entra " + Juntar(entra) : null, sai.Count > 0 ? "sai " + Juntar(sai) : null
        }.OfType<string>());
        return new(SecaoTecnica.BalancoMassa, l.TagName, l.Ativo,
        [
            new("fluxos", "Vazões", l.Fluxos, texto, null),
            Numero("coeficiente", "Coeficiente", l.Coeficiente),
            Numero("vies", "Viés", l.Vies),
            PorMinuto("toleranciaDeficit", "Tolerância", u, l.ToleranciaDeficit),
            PorMinuto("saltoMaximoPorMinuto", "Salto máximo", u, l.SaltoMaximoPorMinuto),
            Numero("janelaMinutos", "Janela", l.JanelaMinutos, " min"),
            Numero("persistenciaMinutos", "Confirmações", l.PersistenciaMinutos),
            l.NivelMinimoAplicavel is { } nmin ? Medido("nivelMinimoAplicavel", "Vale a partir de", u, nmin) : Numero("nivelMinimoAplicavel", "Vale a partir de", null),
            l.NivelMaximoAplicavel is { } nmax ? Medido("nivelMaximoAplicavel", "Vale até", u, nmax) : Numero("nivelMaximoAplicavel", "Vale até", null),
            Texto("equipamento", "Equipamento", equipamento),
            AtivoCampo(l.Ativo), Observacao(l.Observacao)
        ],
            $"Nível comparado com {Juntar(partes)}; avisa se faltar mais de {u.Texto(l.ToleranciaDeficit)} por minuto.{Desligada(l.Ativo)}",
            "O balanço de massa deste nível é removido.");
    }

    /// <summary>
    /// Comparação IA × CLP: uma linha para as tags de alarme e a janela do par (chave = tag do último alarme),
    /// uma por código (chave "Código NN do CLP") e uma por limite (chave = tag). Nulo = nenhuma linha.
    /// </summary>
    public IEnumerable<ItemTecnico> ComparacaoClp(IAApi.Services.ComparacaoClp.ComparacaoClpConfig? c)
    {
        if (c is null)
            yield break;

        yield return new(SecaoTecnica.ComparacaoClp, c.TagUltimoAlarme, true,
        [
            Texto("tagAlarmesAtivos", "Tag de alarmes ativos", c.TagAlarmesAtivos),
            Numero("parMinutosAntes", "Par: IA até antes do alarme", c.ParMinutosAntes, " min"),
            Numero("parMinutosDepois", "Par: IA até depois do alarme", c.ParMinutosDepois, " min"),
            Numero("parMinutosAposFimIa", "Par: IA terminada há no máximo", c.ParMinutosAposFimIa, " min"),
            Observacao(c.Observacao)
        ],
            $"Alarmes do CLP lidos em {Curto(c.TagUltimoAlarme)} (último código) e {Curto(c.TagAlarmesAtivos)} (alarmes ativos); " +
            $"a anomalia da IA forma par com o alarme se começar de {c.ParMinutosAntes} min antes a {c.ParMinutosDepois} min depois dele " +
            $"e, na hora do alarme, ainda estiver ativa ou tiver terminado há no máximo {c.ParMinutosAposFimIa} min (se mais de uma servir, a mais recente).",
            "A comparação com os alarmes do CLP é removida.");

        foreach (var codigo in c.Codigos)
        {
            var tags = codigo.Tags.Select(Curto).ToList();
            yield return new(SecaoTecnica.ComparacaoClp, ChaveCodigo(codigo.Codigo), true,
            [
                Texto("descricao", "Descrição", codigo.Descricao),
                Sim("processo", "Alarme de processo", codigo.Processo),
                new("tags", "Tags relacionadas", string.Join(";", codigo.Tags), tags.Count == 0 ? null : string.Join("; ", tags), null),
                Observacao(codigo.Observacao)
            ],
                $"Código {codigo.Codigo:00} do CLP ({codigo.Descricao}): " + (codigo.Processo
                    ? tags.Count == 0 ? "alarme de processo sem tag relacionada (nunca forma par)." : $"alarme de processo; forma par com anomalia em {Juntar(tags)}."
                    : "não é alarme de processo; fica fora da comparação."),
                $"O código {codigo.Codigo:00} sai da tabela de alarmes do CLP.");
        }

        foreach (var limite in c.Limites)
        {
            var u = unidade(limite.Tag);
            yield return new(SecaoTecnica.ComparacaoClp, limite.Tag, true,
            [
                Medido("valorLimiteClp", "Limite do CLP", u, limite.Valor),
                Texto("sentidoLimiteClp", "O CLP alarma", limite.Sentido),
                Observacao(limite.Observacao)
            ],
                $"O CLP alarma {Curto(limite.Tag)} {limite.Sentido} de {u.Texto(limite.Valor)} (só para a tela IA × CLP).",
                "O limite do CLP desta tag é removido.");
        }
    }

    public static string ChaveCodigo(int codigo) => $"Código {codigo:00} do CLP";

    /// <summary>Frase de uma linha que muda: só os campos que mudaram.</summary>
    public string FraseMuda(ItemTecnico antes, ItemTecnico depois)
    {
        string? T(ItemTecnico item, string campo) => item.Campos.FirstOrDefault(c => c.Campo == campo)?.Texto;
        var mudados = depois.Campos.Where(c => c.Bruto != antes.Campos.FirstOrDefault(a => a.Campo == c.Campo)?.Bruto).ToList();
        if (depois.Secao == SecaoTecnica.FaixaValida && mudados.All(c => c.Campo is "minimo" or "maximo"))
        {
            var u = unidade(depois.TagName);
            double L(ItemTecnico item, string campo) => item.Campos.First(c => c.Campo == campo).Leitura!.Value;
            return $"Faixa válida passa de {u.Faixa(L(antes, "minimo"), L(antes, "maximo"))} " +
                   $"para {u.Faixa(L(depois, "minimo"), L(depois, "maximo"))}.";
        }
        if (depois.Secao == SecaoTecnica.TiposTag)
            return $"Tipo passa de {T(antes, "tipo")} para {depois.FraseEntra["Tipo passa a ser ".Length..]}";
        // Componentes e mapas mudam juntos quando só o mapa muda.
        var visiveis = mudados.Where(c => c.Texto != T(antes, c.Campo)).ToList();
        if (visiveis.Count == 0)
            visiveis = mudados;
        return $"{SecaoTecnica.Titulo(depois.Secao)} muda: " +
               string.Join("; ", visiveis.Select(c =>
                   $"{c.Titulo.ToLowerInvariant()} de {T(antes, c.Campo) ?? "vazio"} para {c.Texto ?? "vazio"}")) + ".";
    }

    private static CampoTecnico Texto(string campo, string titulo, string? valor) => new(campo, titulo, valor, valor, null);

    private static CampoTecnico Numero(string campo, string titulo, double? valor, string sufixo = "") =>
        new(campo, titulo, valor?.ToString("R", Inv), valor is { } v ? Preciso(v) + sufixo : null, valor);

    private static CampoTecnico Medido(string campo, string titulo, UnidadeTag u, double valor) =>
        new(campo, titulo, valor.ToString("R", Inv), u.Texto(valor), valor);

    private static CampoTecnico PorMinuto(string campo, string titulo, UnidadeTag u, double? valor) =>
        new(campo, titulo, valor?.ToString("R", Inv), valor is { } v ? u.Texto(v) + " por minuto" : null, valor);

    private static CampoTecnico Sim(string campo, string titulo, bool valor) =>
        new(campo, titulo, valor ? "1" : "0", valor ? "Sim" : "Não", null);

    private static CampoTecnico AtivoCampo(bool ativo) => Sim("ativo", "Ativa", ativo);

    private static CampoTecnico Observacao(string? texto) =>
        Texto("observacao", "Observação", string.IsNullOrWhiteSpace(texto) ? null : texto.Trim());

    private static string N(double valor) => UnidadeTag.Numero(valor);

    // Coeficientes pequenos: três casas escondem a diferença.
    private static string Preciso(double valor) =>
        Math.Abs(valor) is > 0 and < 1 ? valor.ToString("0.######", CultureInfo.GetCultureInfo("pt-BR")) : N(valor);

    private static string Desligada(bool ativo) => ativo ? "" : " Cadastrada, mas desligada.";

    private static string Juntar(IReadOnlyList<string> itens) => itens.Count switch
    {
        0 => "",
        1 => itens[0],
        _ => string.Join(", ", itens.Take(itens.Count - 1)) + " e " + itens[^1]
    };

    private static string EstadosTexto(string texto, string separador) =>
        EstadosAnomalosMapa.TryParse(texto, out var mapa, out _)
            ? string.Join(separador, mapa!.Estados.Select(e => $"{N(e.Valor)} = {e.Rotulo}"))
            : texto;

    private static string EstadosFrase(string texto) =>
        EstadosAnomalosMapa.TryParse(texto, out var mapa, out _)
            ? string.Join(" ou ", mapa!.Estados.Select(e => $"{e.Rotulo} ({N(e.Valor)})"))
            : texto;

    private static string ValoresDoMapa(string? mapa)
    {
        if (mapa is null || !OperationalRegimeStateMap.TryParse(mapa, out var lido, out _))
            return "";
        var valores = lido!.Entries.Select(e => N(e.Key)).ToList();
        if (lido.WildcardValue is not null)
            valores.Add("outro");
        return valores.Count == 0 ? "" : $" ({string.Join(" ou ", valores)})";
    }
}
