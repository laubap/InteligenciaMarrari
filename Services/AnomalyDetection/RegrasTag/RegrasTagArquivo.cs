using System.Text.Json;
using System.Text.Json.Serialization;

namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Arquivo de cadastro das regras por tag (BACKLOG 43, G0). Formato:
/// <code>
/// {
///   "cliente": "X",
///   "contadorVida":      [ { "tag": "...", "avancoEsperadoPorMinuto": 60, "valorMaximo": 59999 } ],
///   "estadoEquipamento": [ { "tag": "...", "equipamento": "nome do EquipamentoIa", "estadosAnomalos": "4=Falha" } ],
///   "faixaValida":       [ { "tag": "...", "minimo": 0, "maximo": 100, "minimoIndicaFalha": true } ],
///   "valorCongelado":    [ { "tag": "...", "minimoMinutos": 15 } ],
///   "somenteEvidenciaIndependente": [ { "tag": "..." } ],  (BACKLOG 43, A5: TagsIaConfig)
///   "balancoMassa":      [ { "tag": "nível", "fluxos": "entrada=+1;saida=-1", "coeficiente": 0.5,
///                            "toleranciaDeficit": 1, "equipamento": "nome (opcional)" } ]   (BACKLOG 44)
/// }
/// </code>
/// Opcionais por entrada: <c>ativo</c> (padrão true) e <c>observacao</c>; os
/// demais campos opcionais seguem as colunas das tabelas. Comentários e
/// vírgula final são aceitos; campo desconhecido é recusado (pega erro de
/// digitação). Os nomes de tag são os do cliente, sem nada fixo no código.
///
/// O mesmo leitor serve ao subcomando <c>cadastrar-regras</c> e, na parte 2,
/// ao replay (<c>--regras</c>).
/// </summary>
public static class RegrasTagArquivo
{
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    /// <summary>Lê e valida o arquivo. Erros: <see cref="FormatException"/> com todos eles, um por linha.</summary>
    public static RegrasTagPlano LerArquivo(
        string caminho,
        string clienteEsperado,
        Func<string, bool>? tagProibida = null)
    {
        if (!File.Exists(caminho))
            throw new FileNotFoundException($"Arquivo de cadastro não encontrado: {caminho}", caminho);
        return Ler(File.ReadAllText(caminho), clienteEsperado, tagProibida);
    }

    /// <param name="tagProibida">
    /// Tags que nunca podem ser entrada da IA no cliente (por exemplo, o
    /// gabarito de um simulador), vindas da configuração. Nulo = nenhuma.
    /// </param>
    public static RegrasTagPlano Ler(
        string json,
        string clienteEsperado,
        Func<string, bool>? tagProibida = null)
    {
        if (string.IsNullOrWhiteSpace(clienteEsperado))
            throw new ArgumentException("Informe o cliente esperado.", nameof(clienteEsperado));

        RegrasTagArquivoDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<RegrasTagArquivoDto>(json, Opcoes);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"JSON inválido: {ex.Message}", ex);
        }

        if (dto is null)
            throw new FormatException("JSON vazio.");

        var erros = new List<string>();
        var cliente = clienteEsperado.Trim();
        if (string.IsNullOrWhiteSpace(dto.Cliente))
            erros.Add("Campo 'cliente' é obrigatório.");
        else if (!string.Equals(dto.Cliente.Trim(), cliente, StringComparison.OrdinalIgnoreCase))
            erros.Add($"O arquivo é do cliente '{dto.Cliente.Trim()}', não de '{cliente}'.");

        var contadores = Mapear(dto.ContadorVida, "contadorVida", cliente, erros, tagProibida, (e, local) =>
        {
            if (e.AvancoEsperadoPorMinuto is null)
                local.Add("'avancoEsperadoPorMinuto' é obrigatório.");
            var linha = new TagContadorVidaIa
            {
                ClienteId = cliente,
                TagName = e.Tag!.Trim(),
                Ativo = e.Ativo ?? true,
                AvancoEsperadoPorMinuto = e.AvancoEsperadoPorMinuto ?? double.NaN,
                ValorMaximo = e.ValorMaximo,
                ToleranciaPercentual = e.ToleranciaPercentual,
                JanelaMinutos = e.JanelaMinutos,
                Observacao = Limpar(e.Observacao)
            };
            if (e.AvancoEsperadoPorMinuto is not null)
                local.AddRange(RegrasTagValidacao.Validar(linha));
            return linha;
        });

        var estados = Mapear(dto.EstadoEquipamento, "estadoEquipamento", cliente, erros, tagProibida, (e, local) =>
        {
            if (string.IsNullOrWhiteSpace(e.Equipamento))
                local.Add("'equipamento' é obrigatório (nome do equipamento cadastrado).");
            if (string.IsNullOrWhiteSpace(e.EstadosAnomalos))
                local.Add("'estadosAnomalos' é obrigatório (valor=rótulo;...).");
            var linha = new TagEstadoEquipamentoIa
            {
                ClienteId = cliente,
                TagName = e.Tag!.Trim(),
                Ativo = e.Ativo ?? true,
                EstadosAnomalos = e.EstadosAnomalos?.Trim() ?? "",
                ToleranciaEstado = e.ToleranciaEstado ?? new TagEstadoEquipamentoIa().ToleranciaEstado,
                Observacao = Limpar(e.Observacao)
            };
            if (!string.IsNullOrWhiteSpace(e.EstadosAnomalos))
            {
                local.AddRange(RegrasTagValidacao.Validar(linha, exigirEquipamento: false));
                // Grava a forma canônica (mesma lista, mesma ordem).
                if (EstadosAnomalosMapa.TryParse(linha.EstadosAnomalos, out var mapa, out _))
                    linha.EstadosAnomalos = mapa!.Formatar();
            }

            return new RegrasTagEstadoPlanejado(linha, e.Equipamento?.Trim() ?? "");
        });

        var faixas = Mapear(dto.FaixaValida, "faixaValida", cliente, erros, tagProibida, (e, local) =>
        {
            if (e.Minimo is null || e.Maximo is null)
                local.Add("'minimo' e 'maximo' são obrigatórios (escala do instrumento, na unidade da tag).");
            var padrao = new TagFaixaValidaIa();
            var linha = new TagFaixaValidaIa
            {
                ClienteId = cliente,
                TagName = e.Tag!.Trim(),
                Ativo = e.Ativo ?? true,
                Minimo = e.Minimo ?? double.NaN,
                Maximo = e.Maximo ?? double.NaN,
                MinimoIndicaFalha = e.MinimoIndicaFalha ?? padrao.MinimoIndicaFalha,
                MaximoIndicaFalha = e.MaximoIndicaFalha ?? padrao.MaximoIndicaFalha,
                Tolerancia = e.Tolerancia ?? padrao.Tolerancia,
                RetencaoMinutos = e.RetencaoMinutos,
                Observacao = Limpar(e.Observacao)
            };
            if (e.Minimo is not null && e.Maximo is not null)
                local.AddRange(RegrasTagValidacao.Validar(linha));
            return linha;
        });

        var congelados = Mapear(dto.ValorCongelado, "valorCongelado", cliente, erros, tagProibida, (e, local) =>
        {
            var linha = new TagValorCongeladoIa
            {
                ClienteId = cliente,
                TagName = e.Tag!.Trim(),
                Ativo = e.Ativo ?? true,
                MinimoPontos = e.MinimoPontos,
                MinimoMinutos = e.MinimoMinutos,
                ToleranciaIgualdade = e.ToleranciaIgualdade,
                MinutosRepouso = e.MinutosRepouso,
                JanelaAnteriorPontos = e.JanelaAnteriorPontos,
                TaxaMaximaPassosIguaisAntes = e.TaxaMaximaPassosIguaisAntes,
                Observacao = Limpar(e.Observacao)
            };
            local.AddRange(RegrasTagValidacao.Validar(linha));
            return linha;
        });

        // BACKLOG 44: balanço de massa. A tag da entrada é o nível; as vazões
        // passam pela mesma lista de tags proibidas.
        var balancos = Mapear(dto.BalancoMassa, "balancoMassa", cliente, erros, tagProibida, (e, local) =>
        {
            var completo = true;
            if (string.IsNullOrWhiteSpace(e.Fluxos))
            {
                local.Add("'fluxos' é obrigatório (tag=fator;..., + entrada, - saída).");
                completo = false;
            }
            if (e.Coeficiente is null)
            {
                local.Add("'coeficiente' é obrigatório (unidades de nível por unidade de vazão × minuto).");
                completo = false;
            }
            if (e.ToleranciaDeficit is null)
            {
                local.Add("'toleranciaDeficit' é obrigatória (unidades de nível por minuto).");
                completo = false;
            }
            var linha = new TagBalancoMassaIa
            {
                ClienteId = cliente,
                TagName = e.Tag!.Trim(),
                Ativo = e.Ativo ?? true,
                Fluxos = e.Fluxos?.Trim() ?? "",
                Coeficiente = e.Coeficiente ?? double.NaN,
                Vies = e.Vies ?? 0,
                ToleranciaDeficit = e.ToleranciaDeficit ?? double.NaN,
                SaltoMaximoPorMinuto = e.SaltoMaximoPorMinuto,
                JanelaMinutos = e.JanelaMinutos,
                PersistenciaMinutos = e.PersistenciaMinutos,
                NivelMinimoAplicavel = e.NivelMinimoAplicavel,
                NivelMaximoAplicavel = e.NivelMaximoAplicavel,
                Observacao = Limpar(e.Observacao)
            };
            if (completo)
            {
                local.AddRange(RegrasTagValidacao.Validar(linha));
                if (FluxosBalancoMapa.TryParse(linha.Fluxos, out var mapa, out _))
                {
                    foreach (var fluxo in mapa!.Fluxos.Where(f => tagProibida?.Invoke(f.Tag) == true))
                        local.Add($"a vazão {fluxo.Tag} está na lista de tags proibidas do cliente {cliente} (nunca pode ser entrada da IA).");
                    // Grava a forma canônica (mesma lista, mesma ordem).
                    linha.Fluxos = mapa.Formatar();
                }
            }

            return new RegrasTagBalancoPlanejado(linha, Limpar(e.Equipamento));
        });

        // BACKLOG 43 (A5): a tag avaliada só por evidência independente precisa
        // de alguma regra no mesmo arquivo (senão ficaria sem nenhum detector).
        var somenteEvidencia = Mapear(dto.SomenteEvidenciaIndependente, "somenteEvidenciaIndependente", cliente, erros, tagProibida, (e, local) =>
        {
            var tag = e.Tag!.Trim();
            var temRegra =
                contadores.Any(l => string.Equals(l.TagName, tag, StringComparison.OrdinalIgnoreCase) && l.Ativo) ||
                estados.Any(l => string.Equals(l.Linha.TagName, tag, StringComparison.OrdinalIgnoreCase) && l.Linha.Ativo) ||
                faixas.Any(l => string.Equals(l.TagName, tag, StringComparison.OrdinalIgnoreCase) && l.Ativo) ||
                congelados.Any(l => string.Equals(l.TagName, tag, StringComparison.OrdinalIgnoreCase) && l.Ativo) ||
                balancos.Any(l => string.Equals(l.Linha.TagName, tag, StringComparison.OrdinalIgnoreCase) && l.Linha.Ativo);
            var ativo = e.Ativo ?? true;
            if (ativo && !temRegra)
                local.Add("a tag não tem nenhuma regra ativa neste arquivo (contadorVida, estadoEquipamento, faixaValida, valorCongelado ou balancoMassa); só com evidência independente ela ficaria sem nenhum detector.");
            return new RegrasTagSomenteEvidenciaPlanejada(tag, ativo, Limpar(e.Observacao));
        });

        if (erros.Count == 0 && contadores.Count + estados.Count + faixas.Count + congelados.Count + balancos.Count == 0)
            erros.Add("O arquivo não tem nenhuma regra (contadorVida, estadoEquipamento, faixaValida, valorCongelado ou balancoMassa).");

        if (erros.Count > 0)
            throw new FormatException("Cadastro inválido:" + Environment.NewLine + string.Join(Environment.NewLine, erros.Select(e => "  - " + e)));

        return new RegrasTagPlano(cliente, contadores, estados, faixas, congelados)
        {
            SomenteEvidenciaIndependente = somenteEvidencia,
            BalancosMassa = balancos
        };
    }

    private static List<TLinha> Mapear<TEntrada, TLinha>(
        List<TEntrada?>? entradas,
        string secao,
        string cliente,
        List<string> erros,
        Func<string, bool>? tagProibida,
        Func<TEntrada, List<string>, TLinha> criar)
        where TEntrada : RegrasTagEntradaDto
    {
        var linhas = new List<TLinha>();
        if (entradas is null)
            return linhas;

        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < entradas.Count; i++)
        {
            var entrada = entradas[i];
            if (entrada is null)
            {
                erros.Add($"{secao}[{i}]: entrada vazia.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(entrada.Tag))
            {
                erros.Add($"{secao}[{i}]: 'tag' é obrigatória.");
                continue;
            }

            var tag = entrada.Tag.Trim();
            var prefixo = $"{secao}[{i}] ({tag})";
            var locais = new List<string>();
            if (!vistas.Add(tag))
                locais.Add("tag repetida nesta seção.");
            if (tagProibida?.Invoke(tag) == true)
                locais.Add($"a tag está na lista de tags proibidas do cliente {cliente} (nunca pode ser entrada da IA).");

            var linha = criar(entrada, locais);
            if (locais.Count > 0)
                erros.AddRange(locais.Select(e => $"{prefixo}: {e}"));
            else
                linhas.Add(linha);
        }

        return linhas;
    }

    private static string? Limpar(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

/// <summary>Linhas planejadas a partir do arquivo, já validadas (sem consultar o banco).</summary>
public sealed record RegrasTagPlano(
    string ClienteId,
    IReadOnlyList<TagContadorVidaIa> ContadoresVida,
    IReadOnlyList<RegrasTagEstadoPlanejado> EstadosEquipamento,
    IReadOnlyList<TagFaixaValidaIa> FaixasValidas,
    IReadOnlyList<TagValorCongeladoIa> ValoresCongelados)
{
    /// <summary>BACKLOG 43 (A5): tags com <c>TagsIaConfig.SomenteEvidenciaIndependente</c> a gravar.</summary>
    public IReadOnlyList<RegrasTagSomenteEvidenciaPlanejada> SomenteEvidenciaIndependente { get; init; } =
        Array.Empty<RegrasTagSomenteEvidenciaPlanejada>();

    /// <summary>BACKLOG 44: balanços de massa (tag = nível).</summary>
    public IReadOnlyList<RegrasTagBalancoPlanejado> BalancosMassa { get; init; } =
        Array.Empty<RegrasTagBalancoPlanejado>();

    /// <summary>
    /// Tags que recebem regra (têm de estar em <c>TagsIaConfig</c>). As vazões
    /// dos balanços não entram: só são lidas no histórico.
    /// </summary>
    public IEnumerable<string> Tags =>
        ContadoresVida.Select(l => l.TagName)
            .Concat(EstadosEquipamento.Select(e => e.Linha.TagName))
            .Concat(FaixasValidas.Select(l => l.TagName))
            .Concat(ValoresCongelados.Select(l => l.TagName))
            .Concat(SomenteEvidenciaIndependente.Select(l => l.TagName))
            .Concat(BalancosMassa.Select(b => b.Linha.TagName));
}

/// <summary>BACKLOG 44: linha de balanço com o nome do equipamento (opcional), a resolver no banco.</summary>
public sealed record RegrasTagBalancoPlanejado(TagBalancoMassaIa Linha, string? Equipamento);

/// <summary>BACKLOG 43 (A5): opção "só evidência independente" de uma tag (vai para <c>TagsIaConfig</c>).</summary>
public sealed record RegrasTagSomenteEvidenciaPlanejada(string TagName, bool Ativo, string? Observacao);

/// <summary>Linha de estado com o nome do equipamento, a resolver no banco.</summary>
public sealed record RegrasTagEstadoPlanejado(TagEstadoEquipamentoIa Linha, string Equipamento);

internal class RegrasTagEntradaDto
{
    public string? Tag { get; set; }
    public bool? Ativo { get; set; }
    public string? Observacao { get; set; }
}

internal sealed class RegrasTagArquivoDto
{
    public string? Cliente { get; set; }
    public List<ContadorVidaDto?>? ContadorVida { get; set; }
    public List<EstadoEquipamentoDto?>? EstadoEquipamento { get; set; }
    public List<FaixaValidaDto?>? FaixaValida { get; set; }
    public List<ValorCongeladoDto?>? ValorCongelado { get; set; }
    public List<RegrasTagEntradaDto?>? SomenteEvidenciaIndependente { get; set; }
    public List<BalancoMassaDto?>? BalancoMassa { get; set; }
}

internal sealed class BalancoMassaDto : RegrasTagEntradaDto
{
    public string? Fluxos { get; set; }
    public double? Coeficiente { get; set; }
    public double? Vies { get; set; }
    public double? ToleranciaDeficit { get; set; }
    public double? SaltoMaximoPorMinuto { get; set; }
    public int? JanelaMinutos { get; set; }
    public int? PersistenciaMinutos { get; set; }
    public double? NivelMinimoAplicavel { get; set; }
    public double? NivelMaximoAplicavel { get; set; }
    public string? Equipamento { get; set; }
}

internal sealed class ContadorVidaDto : RegrasTagEntradaDto
{
    public double? AvancoEsperadoPorMinuto { get; set; }
    public double? ValorMaximo { get; set; }
    public double? ToleranciaPercentual { get; set; }
    public int? JanelaMinutos { get; set; }
}

internal sealed class EstadoEquipamentoDto : RegrasTagEntradaDto
{
    public string? Equipamento { get; set; }
    public string? EstadosAnomalos { get; set; }
    public double? ToleranciaEstado { get; set; }
}

internal sealed class FaixaValidaDto : RegrasTagEntradaDto
{
    public double? Minimo { get; set; }
    public double? Maximo { get; set; }
    public bool? MinimoIndicaFalha { get; set; }
    public bool? MaximoIndicaFalha { get; set; }
    public double? Tolerancia { get; set; }
    public int? RetencaoMinutos { get; set; }
}

internal sealed class ValorCongeladoDto : RegrasTagEntradaDto
{
    public int? MinimoPontos { get; set; }
    public double? MinimoMinutos { get; set; }
    public double? ToleranciaIgualdade { get; set; }
    public double? MinutosRepouso { get; set; }
    public int? JanelaAnteriorPontos { get; set; }
    public double? TaxaMaximaPassosIguaisAntes { get; set; }
}
