using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using IAApi.Services.AnomalyDetection.BehaviorProfiles;
using IAApi.Services.ComparacaoClp;

namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Arquivo de cadastro das regras por tag (BACKLOG 43, G0). Formato:
/// <code>
/// {
///   "cliente": "X",
///   "contadorVida":      [ { "tag": "...", "avancoEsperadoPorMinuto": 60, "valorMaximo": 59999 } ],
///   "estadoEquipamento": [ { "tag": "...", "equipamento": "nome do EquipamentoIa", "estadosAnomalos": "4=Falha",
///                          "rotulosEstados": "0=Parada;2=Operando;4=Falha (opcional, T45.5)" } ],
///   "faixaValida":       [ { "tag": "...", "minimo": 0, "maximo": 100, "minimoIndicaFalha": true } ],
///   "valorCongelado":    [ { "tag": "...", "minimoMinutos": 15 } ],
///   "somenteEvidenciaIndependente": [ { "tag": "..." } ],  (BACKLOG 43, A5: TagsIaConfig)
///   "balancoMassa":      [ { "tag": "nível", "fluxos": "entrada=+1;saida=-1", "coeficiente": 0.5,
///                            "toleranciaDeficit": 1, "equipamento": "nome (opcional)" } ],  (BACKLOG 44)
///   "relacoesTags":      [ { "tag": "prevista", "nome": "...", "entradas": "a=1.5;b^2=-0.2", "intercepto": 3,
///                            "sigma1Minuto": 2, "toleranciaDesvio": 12, "multiplicador": 6,
///                            "condicaoEstado": "estado=2 (opcional)",
///                            "tauMinutos": 45, "sentidoDescontinuidade": "queda",
///                            "multiplicadorDescontinuidade": 8 } ],   (BACKLOG 45; expoente e os 3 últimos, opcionais: BACKLOG 46)
///   "tiposTag":          [ { "tag": "...", "tipo": "digital" } ],   (importação técnica)
///   "equipamentosTag":   [ { "tag": "...", "equipamento": "nome" } ],   (importação técnica; só para as telas)
///   "regimes":           [ { "tag": "...", "componentes": [ { "tag": "estado", "mapa": "2:2;*:0" } ] } ]   (importação técnica)
/// }
/// </code>
/// Opcionais por entrada de regra: <c>ativo</c> (padrão true) e
/// <c>observacao</c> (<c>regimes</c> só tem <c>ativo</c>; <c>tiposTag</c> e <c>equipamentosTag</c>, nenhum); os
/// demais campos opcionais seguem as colunas das tabelas. Comentários e
/// vírgula final são aceitos; campo desconhecido é recusado (pega erro de
/// digitação). Os nomes de tag são os do cliente, sem nada fixo no código.
///
/// O mesmo leitor serve à importação técnica pela tela (<see cref="Analisar"/>),
/// ao subcomando <c>cadastrar-regras</c> e ao replay (<c>--regras</c>).
/// <c>tiposTag</c>, <c>equipamentosTag</c> e <c>regimes</c> só são gravadas pela importação. BACKLOG 45: a seção <c>relacoesTags</c> é só
/// para o replay; o <c>cadastrar-regras</c> a recusa (as relações são criadas
/// e versionadas pela API).
/// </summary>
public static class RegrasTagArquivo
{
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly JsonDocumentOptions OpcoesDocumento = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>
    /// Tipos de <c>tiposTag</c> que só descrevem a grandeza (os da tela de
    /// contexto). Não mudam a detecção.
    /// </summary>
    private static readonly string[] TiposDescritivos =
        ["temperatura", "pressao", "vazao", "nivel", "vibracao"];

    /// <summary>O tipo decide quais detectores avaliam a tag (digital, contador, setpoint, analógico).</summary>
    public static bool TipoDecideDeteccao(string? tipo) =>
        new DeclaredTagTypeParser().Parse(tipo, "cadastro").IsRecognized;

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
        var leitura = Analisar(json, clienteEsperado, tagProibida);
        if (leitura.ErroFatal is not null)
            throw new FormatException(leitura.ErroFatal, leitura.Excecao);
        if (leitura.Plano is null)
            throw new FormatException("Cadastro inválido:" + Environment.NewLine +
                                      string.Join(Environment.NewLine, leitura.Erros.Select(e => "  - " + e)));
        return leitura.Plano;
    }

    /// <summary>
    /// Lê e valida sem lançar: todos os erros de uma vez, cada um com código,
    /// seção, índice, tag e campo.
    /// </summary>
    /// <param name="paraImportacao">
    /// Importação técnica: <c>relacoesTags</c> é só contada (conteúdo não
    /// validado), e as conferências que dependem do banco ("só regras" sem
    /// regra, arquivo sem nada) ficam com quem chama.
    /// </param>
    public static RegrasTagLeitura Analisar(
        string json,
        string clienteEsperado,
        Func<string, bool>? tagProibida = null,
        bool paraImportacao = false)
    {
        if (string.IsNullOrWhiteSpace(clienteEsperado))
            throw new ArgumentException("Informe o cliente esperado.", nameof(clienteEsperado));

        try
        {
            using (JsonDocument.Parse(json, OpcoesDocumento))
            {
            }
        }
        catch (JsonException ex)
        {
            var posicao = ex.LineNumber is { } linha
                ? $" na linha {linha + 1}, coluna {(ex.BytePositionInLine ?? 0) + 1}"
                : "";
            return RegrasTagLeitura.Fatal(
                new RegraTagErro("json_invalido", null, null, null, null, $"O arquivo não é um JSON válido{posicao}."),
                $"JSON inválido: {ex.Message}", ex);
        }

        RegrasTagArquivoDto? dto;
        List<RelacaoTagsDto?>? relacoesDto = null;
        var totalRelacoes = 0;
        try
        {
            dto = JsonSerializer.Deserialize<RegrasTagArquivoDto>(json, Opcoes);
            if (dto?.RelacoesTags is { } elemento)
            {
                if (!paraImportacao)
                    relacoesDto = elemento.Deserialize<List<RelacaoTagsDto?>>(Opcoes);
                totalRelacoes = elemento.ValueKind == JsonValueKind.Array ? elemento.GetArrayLength() : 1;
            }
        }
        catch (JsonException ex)
        {
            var (secao, indice, campo) = LerCaminho(ex.Path);
            return RegrasTagLeitura.Fatal(
                new RegraTagErro("valor_invalido", secao, indice, null, campo,
                    $"Valor com o tipo errado em '{ex.Path}' (número, texto ou lista trocados)."),
                $"JSON inválido: {ex.Message}", ex);
        }

        if (dto is null)
            return RegrasTagLeitura.Fatal(
                new RegraTagErro("json_invalido", null, null, null, null, "O arquivo está vazio."), "JSON vazio.", null);

        var erros = new List<RegraTagErro>();
        var cliente = clienteEsperado.Trim();
        if (string.IsNullOrWhiteSpace(dto.Cliente))
            erros.Add(new RegraTagErro("campo_obrigatorio", null, null, null, "cliente", "Campo 'cliente' é obrigatório."));
        else if (!string.Equals(dto.Cliente.Trim(), cliente, StringComparison.OrdinalIgnoreCase))
            erros.Add(new RegraTagErro("cliente_diferente", null, null, null, "cliente",
                $"O arquivo é do cliente '{dto.Cliente.Trim()}', não de '{cliente}'."));
        foreach (var campo in dto.Desconhecidos?.Keys ?? Enumerable.Empty<string>())
            erros.Add(new RegraTagErro("campo_desconhecido", campo, null, null, campo,
                $"JSON inválido: a seção '{campo}' não existe."));

        var contadores = Mapear(dto.ContadorVida, "contadorVida", cliente, erros, tagProibida, (e, local) =>
        {
            if (e.AvancoEsperadoPorMinuto is null)
                local.Add("campo_obrigatorio", "'avancoEsperadoPorMinuto' é obrigatório.");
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
                local.Add("campo_obrigatorio", "'equipamento' é obrigatório (nome do equipamento cadastrado).");
            if (string.IsNullOrWhiteSpace(e.EstadosAnomalos))
                local.Add("campo_obrigatorio", "'estadosAnomalos' é obrigatório (valor=rótulo;...).");
            var linha = new TagEstadoEquipamentoIa
            {
                ClienteId = cliente,
                TagName = e.Tag!.Trim(),
                Ativo = e.Ativo ?? true,
                EstadosAnomalos = e.EstadosAnomalos?.Trim() ?? "",
                RotulosEstados = Limpar(e.RotulosEstados),
                ToleranciaEstado = e.ToleranciaEstado ?? new TagEstadoEquipamentoIa().ToleranciaEstado,
                Observacao = Limpar(e.Observacao)
            };
            if (!string.IsNullOrWhiteSpace(e.EstadosAnomalos))
            {
                local.AddRange(RegrasTagValidacao.Validar(linha, exigirEquipamento: false));
                // Grava a forma canônica (mesma lista, mesma ordem).
                if (EstadosAnomalosMapa.TryParse(linha.EstadosAnomalos, out var mapa, out _))
                    linha.EstadosAnomalos = mapa!.Formatar();
                if (linha.RotulosEstados is not null &&
                    EstadosAnomalosMapa.TryParse(linha.RotulosEstados, out var rotulos, out _))
                    linha.RotulosEstados = rotulos!.Formatar();
            }

            return new RegrasTagEstadoPlanejado(linha, e.Equipamento?.Trim() ?? "");
        });

        var faixas = Mapear(dto.FaixaValida, "faixaValida", cliente, erros, tagProibida, (e, local) =>
        {
            if (e.Minimo is null || e.Maximo is null)
                local.Add("campo_obrigatorio", "'minimo' e 'maximo' são obrigatórios (escala do instrumento, na unidade da tag).");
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
                local.Add("campo_obrigatorio", "'fluxos' é obrigatório (tag=fator;..., + entrada, - saída).");
                completo = false;
            }
            if (e.Coeficiente is null)
            {
                local.Add("campo_obrigatorio", "'coeficiente' é obrigatório (unidades de nível por unidade de vazão × minuto).");
                completo = false;
            }
            if (e.ToleranciaDeficit is null)
            {
                local.Add("campo_obrigatorio", "'toleranciaDeficit' é obrigatória (unidades de nível por minuto).");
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
                        local.Add("tag_proibida", $"a vazão {fluxo.Tag} está na lista de tags proibidas do cliente {cliente} (nunca pode ser entrada da IA).");
                    // Grava a forma canônica (mesma lista, mesma ordem).
                    linha.Fluxos = mapa.Formatar();
                }
            }

            return new RegrasTagBalancoPlanejado(linha, Limpar(e.Equipamento));
        });

        // BACKLOG 45: relação entre tags. A tag da entrada é a prevista; pode
        // repetir com nomes diferentes (uma linha por condição de estado). As
        // entradas e as tags da condição passam pela lista de tags proibidas.
        var relacoes = Mapear(relacoesDto, "relacoesTags", cliente, erros, tagProibida, (e, local) =>
        {
            var completo = true;
            void Exigir(bool presente, string mensagem)
            {
                if (presente)
                    return;
                local.Add("campo_obrigatorio", mensagem);
                completo = false;
            }

            Exigir(!string.IsNullOrWhiteSpace(e.Nome), "'nome' é obrigatório (único por tag).");
            Exigir(!string.IsNullOrWhiteSpace(e.Entradas), "'entradas' é obrigatório (tag=coeficiente;...).");
            Exigir(e.Intercepto is not null, "'intercepto' é obrigatório (unidade da tag prevista).");
            Exigir(e.Sigma1Minuto is not null, "'sigma1Minuto' é obrigatório (σ do resíduo de 1 minuto na calibração).");
            Exigir(e.ToleranciaDesvio is not null, "'toleranciaDesvio' é obrigatória (unidade da tag prevista).");
            Exigir(e.Multiplicador is not null, "'multiplicador' é obrigatório (σ usados na tolerância).");
            var linha = new TagRelacaoIa
            {
                ClienteId = cliente,
                TagName = e.Tag!.Trim(),
                Nome = e.Nome?.Trim() ?? "",
                Ativo = e.Ativo ?? true,
                Entradas = e.Entradas?.Trim() ?? "",
                Intercepto = e.Intercepto ?? double.NaN,
                Sigma1Minuto = e.Sigma1Minuto ?? double.NaN,
                ToleranciaDesvio = e.ToleranciaDesvio ?? double.NaN,
                Multiplicador = e.Multiplicador ?? double.NaN,
                CondicaoEstado = Limpar(e.CondicaoEstado),
                JanelaMinutos = e.JanelaMinutos,
                PersistenciaMinutos = e.PersistenciaMinutos,
                PeriodoInicio = e.PeriodoInicio,
                PeriodoFim = e.PeriodoFim,
                Pontos = e.Pontos,
                R2 = e.R2,
                // BACKLOG 46: sentido na forma canônica (minúsculas); vazio = nulo.
                TauMinutos = e.TauMinutos,
                SentidoDescontinuidade = Limpar(e.SentidoDescontinuidade)?.ToLowerInvariant(),
                MultiplicadorDescontinuidade = e.MultiplicadorDescontinuidade,
                Observacao = Limpar(e.Observacao)
            };
            if (completo)
            {
                local.AddRange(RegrasTagValidacao.Validar(linha));
                // Forma canônica (mesmas listas, mesma ordem) e tags proibidas.
                if (EntradasRelacaoMapa.TryParse(linha.Entradas, out var entradas, out _))
                {
                    foreach (var entrada in entradas!.Entradas.Where(x => tagProibida?.Invoke(x.Tag) == true))
                        local.Add("tag_proibida", $"a entrada {entrada.Tag} está na lista de tags proibidas do cliente {cliente} (nunca pode ser entrada da IA).");
                    linha.Entradas = entradas.Formatar();
                }
                if (linha.CondicaoEstado is not null && CondicaoEstadoMapa.TryParse(linha.CondicaoEstado, out var condicao, out _))
                {
                    foreach (var c in condicao!.Condicoes.Where(x => tagProibida?.Invoke(x.Tag) == true))
                        local.Add("tag_proibida", $"a tag {c.Tag} da condição está na lista de tags proibidas do cliente {cliente} (nunca pode ser entrada da IA).");
                    linha.CondicaoEstado = condicao.Formatar();
                }
            }

            return new RegrasTagRelacaoPlanejada(linha, Limpar(e.Equipamento));
        },
        chave: e => e.Tag!.Trim() + "\n" + (e.Nome?.Trim() ?? ""),
        mensagemRepetida: "tag e nome repetidos nesta seção (o nome tem de ser único por tag).");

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
                balancos.Any(l => string.Equals(l.Linha.TagName, tag, StringComparison.OrdinalIgnoreCase) && l.Linha.Ativo) ||
                relacoes.Any(l => string.Equals(l.Linha.TagName, tag, StringComparison.OrdinalIgnoreCase) && l.Linha.Ativo);
            var ativo = e.Ativo ?? true;
            if (ativo && !temRegra && !paraImportacao)
                local.Add("somente_regras_sem_regra", "a tag não tem nenhuma regra ativa neste arquivo (contadorVida, estadoEquipamento, faixaValida, valorCongelado, balancoMassa ou relacoesTags); só com evidência independente ela ficaria sem nenhum detector.");
            return new RegrasTagSomenteEvidenciaPlanejada(tag, ativo, Limpar(e.Observacao));
        });

        // Importação técnica: tipo da tag e regime de operação.
        var tipos = Mapear(dto.TiposTag, "tiposTag", cliente, erros, tagProibida, (e, local) =>
        {
            var tipo = e.Tipo?.Trim().ToLowerInvariant() ?? "";
            if (tipo.Length == 0)
                local.Add("campo_obrigatorio", "'tipo' é obrigatório.");
            else if (!TipoDecideDeteccao(tipo) && !TiposDescritivos.Contains(tipo))
                local.Add("tipo_desconhecido", $"Tipo '{e.Tipo!.Trim()}' não existe. Use analogico, digital, contador ou setpoint.", "tipo");
            return new RegrasTagTipoPlanejado(e.Tag!.Trim(), tipo);
        });

        // Equipamento da tag: texto do contexto, só para as telas (a detecção não lê).
        var equipamentosTag = Mapear(dto.EquipamentosTag, "equipamentosTag", cliente, erros, tagProibida, (e, local) =>
        {
            var nome = e.Equipamento?.Trim() ?? "";
            if (nome.Length == 0)
                local.Add("campo_obrigatorio", "'equipamento' é obrigatório.");
            else if (nome.Length > RegrasTagValidacao.TamanhoMaximoNome)
                local.Add("valor_invalido", $"O nome do equipamento passa de {RegrasTagValidacao.TamanhoMaximoNome} caracteres.", "equipamento");
            return new RegrasTagEquipamentoPlanejado(e.Tag!.Trim(), nome);
        });

        var regimes = Mapear(dto.Regimes, "regimes", cliente, erros, tagProibida, (e, local) =>
            MapearRegime(e, cliente, tagProibida, local));

        // Comparação IA × CLP: só a tela IA × CLP lê; o replay e o cadastrar-regras não usam.
        var comparacaoClp = dto.ComparacaoClp is { } secaoClp
            ? ComparacaoClpArquivo.Ler(secaoClp, cliente, tagProibida, erros)
            : null;

        if (!paraImportacao && erros.Count == 0 &&
            contadores.Count + estados.Count + faixas.Count + congelados.Count + balancos.Count + relacoes.Count == 0)
            erros.Add(new RegraTagErro("nada_a_importar", null, null, null, null,
                "O arquivo não tem nenhuma regra (contadorVida, estadoEquipamento, faixaValida, valorCongelado, balancoMassa ou relacoesTags)."));

        return new RegrasTagLeitura
        {
            Erros = erros,
            TotalRelacoes = totalRelacoes,
            Plano = erros.Count > 0
                ? null
                : new RegrasTagPlano(cliente, contadores, estados, faixas, congelados)
                {
                    SomenteEvidenciaIndependente = somenteEvidencia,
                    BalancosMassa = balancos,
                    Relacoes = relacoes,
                    TiposTag = tipos,
                    EquipamentosTag = equipamentosTag,
                    Regimes = regimes,
                    ComparacaoClp = comparacaoClp,
                    Secoes = SecoesPresentes(dto)
                }
        };
    }

    private static HashSet<string> SecoesPresentes(RegrasTagArquivoDto dto)
    {
        var secoes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (nome, lista) in new (string, object?)[]
                 {
                     ("tiposTag", dto.TiposTag), ("equipamentosTag", dto.EquipamentosTag), ("regimes", dto.Regimes), ("contadorVida", dto.ContadorVida),
                     ("estadoEquipamento", dto.EstadoEquipamento), ("faixaValida", dto.FaixaValida),
                     ("valorCongelado", dto.ValorCongelado), ("somenteEvidenciaIndependente", dto.SomenteEvidenciaIndependente),
                     ("balancoMassa", dto.BalancoMassa), (ComparacaoClpArquivo.Secao, dto.ComparacaoClp)
                 })
        {
            if (lista is not null)
                secoes.Add(nome);
        }

        return secoes;
    }

    private static RegrasTagRegimePlanejado MapearRegime(
        RegimeDto e, string cliente, Func<string, bool>? tagProibida, ErrosDaEntrada local)
    {
        const string codigo = "regime_invalido";
        var padrao = new TagRegimeOperacionalIa();
        var tag = e.Tag!.Trim();
        var componentes = new List<RegrasTagRegimeComponente>();
        var mapaIgnorado = false;
        if (e.Componentes is not { Count: > 0 })
            local.Add("campo_obrigatorio", "'componentes' é obrigatório (pelo menos uma tag).");
        else
        {
            var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in e.Componentes)
            {
                var nome = c?.Tag?.Trim() ?? "";
                foreach (var campo in c?.Desconhecidos?.Keys ?? Enumerable.Empty<string>())
                    local.Add("campo_desconhecido", $"JSON inválido: o campo '{campo}' não existe no componente.", campo);
                if (nome.Length == 0)
                {
                    local.Add("campo_obrigatorio", "'tag' é obrigatória em cada componente.", "componentes");
                    continue;
                }
                if (nome.Contains(OperationalRegimeKey.ComponentSeparator) || nome.Contains(OperationalRegimeKey.ValueSeparator))
                    local.Add(codigo, $"a tag {nome} do componente tem '|' ou '='.", "componentes");
                if (!vistas.Add(nome))
                    local.Add(codigo, $"a tag {nome} está repetida nos componentes.", "componentes");
                if (string.Equals(nome, tag, StringComparison.OrdinalIgnoreCase))
                    local.Add(codigo, "a tag não pode ser regime dela mesma.", "componentes");
                if (tagProibida?.Invoke(nome) == true)
                    local.Add("tag_proibida", $"o componente {nome} está na lista de tags proibidas do cliente {cliente} (nunca pode ser entrada da IA).", "componentes");
                var tolerancia = c!.ToleranciaEstado ?? padrao.ToleranciaEstado;
                if (!double.IsFinite(tolerancia) || tolerancia < 0)
                    local.Add(codigo, $"a tolerância do componente {nome} deve ser 0 ou maior.", "componentes");
                var mapa = Limpar(c.Mapa);
                if (mapa is not null && !OperationalRegimeStateMap.TryParse(mapa, out _, out var erroMapa))
                    local.Add(codigo, $"mapa do componente {nome}: {erroMapa}", "componentes");
                componentes.Add(new RegrasTagRegimeComponente(nome, mapa, tolerancia));
            }

            // O runtime ignora o mapa de um regime com um componente só; não é gravado (como no cadastrar-regimes).
            if (componentes is [{ Mapa: not null } unico])
            {
                componentes[0] = unico with { Mapa = null };
                mapaIgnorado = true;
            }
        }

        int Inteiro(int? valor, int seVazio, int minimo, string campo)
        {
            if (valor is { } v && (v < minimo || v > RegrasTagValidacao.MinutosMaximos))
                local.Add(codigo, $"'{campo}' deve estar entre {minimo} e {RegrasTagValidacao.MinutosMaximos}.", campo);
            return valor ?? seVazio;
        }

        return new RegrasTagRegimePlanejado(tag, e.Ativo ?? true,
            Inteiro(e.LagMinutos, padrao.LagMinutos, 0, "lagMinutos"),
            Inteiro(e.ToleranciaAlinhamentoMinutos, padrao.ToleranciaAlinhamentoMinutos, 0, "toleranciaAlinhamentoMinutos"),
            Inteiro(e.MinimoAmostras, padrao.MinimoAmostrasPorRegime, 1, "minimoAmostras"),
            componentes, mapaIgnorado);
    }

    private static (string? Secao, int? Indice, string? Campo) LerCaminho(string? caminho)
    {
        var m = Regex.Match(caminho ?? "", @"^\$\.(\w+)(?:\[(\d+)\])?(?:.*\.(\w+))?");
        return m.Success
            ? (m.Groups[1].Value,
                m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : null,
                m.Groups[3].Success ? m.Groups[3].Value : null)
            : (null, null, null);
    }

    private static List<TLinha> Mapear<TEntrada, TLinha>(
        List<TEntrada?>? entradas,
        string secao,
        string cliente,
        List<RegraTagErro> erros,
        Func<string, bool>? tagProibida,
        Func<TEntrada, ErrosDaEntrada, TLinha> criar,
        Func<TEntrada, string>? chave = null,
        string mensagemRepetida = "tag repetida nesta seção.")
        where TEntrada : RegrasTagTagDto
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
                erros.Add(new RegraTagErro("valor_invalido", secao, i, null, null, "entrada vazia."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(entrada.Tag))
            {
                erros.Add(new RegraTagErro("campo_obrigatorio", secao, i, null, "tag", "'tag' é obrigatória."));
                continue;
            }

            var tag = entrada.Tag.Trim();
            var locais = new ErrosDaEntrada(secao, i, tag, typeof(TEntrada));
            foreach (var campo in entrada.Desconhecidos?.Keys ?? Enumerable.Empty<string>())
                locais.Add("campo_desconhecido", $"JSON inválido: o campo '{campo}' não existe nesta seção.", campo);
            if (!vistas.Add(chave?.Invoke(entrada) ?? tag))
                locais.Add("tag_repetida", mensagemRepetida, "tag");
            if (tagProibida?.Invoke(tag) == true)
                locais.Add("tag_proibida", $"a tag está na lista de tags proibidas do cliente {cliente} (nunca pode ser entrada da IA).", "tag");

            var linha = criar(entrada, locais);
            if (locais.Lista.Count > 0)
                erros.AddRange(locais.Lista);
            else
                linhas.Add(linha);
        }

        return linhas;
    }

    private static string? Limpar(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>Erros de uma entrada do arquivo, com a posição dela.</summary>
    private sealed class ErrosDaEntrada(string secao, int indice, string tag, Type tipo)
    {
        public List<RegraTagErro> Lista { get; } = [];

        public void Add(string codigo, string mensagem, string? campo = null) =>
            Lista.Add(new RegraTagErro(codigo, secao, indice, tag, campo ?? CampoDaMensagem(mensagem), mensagem));

        public void Add(string mensagem) => Add("valor_invalido", mensagem);

        public void AddRange(IEnumerable<string> mensagens)
        {
            foreach (var mensagem in mensagens)
                Add(mensagem);
        }

        // As validações começam com o nome da coluna ("Maximo deve...") ou com
        // o campo entre aspas ("'minimo' e ..."). Só vale se for campo da seção.
        private string? CampoDaMensagem(string mensagem)
        {
            var m = Regex.Match(mensagem, @"^'?(\w+)");
            if (!m.Success)
                return null;
            var nome = JsonNamingPolicy.CamelCase.ConvertName(m.Groups[1].Value);
            return tipo.GetProperties().Any(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name) == nome) ? nome : null;
        }
    }
}

/// <summary>Um erro do arquivo. O texto é o mesmo que o <c>cadastrar-regras</c> sempre mostrou.</summary>
public sealed record RegraTagErro(
    string Codigo, string? Secao, int? Indice, string? Tag, string? Campo, string Mensagem)
{
    public override string ToString() =>
        Indice is null ? Mensagem : $"{Secao}[{Indice}]{(Tag is null ? "" : $" ({Tag})")}: {Mensagem}";
}

/// <summary>Resultado de <see cref="RegrasTagArquivo.Analisar"/>: o plano, ou os erros.</summary>
public sealed record RegrasTagLeitura
{
    public RegrasTagPlano? Plano { get; init; }

    public IReadOnlyList<RegraTagErro> Erros { get; init; } = [];

    /// <summary>Relações no arquivo (na importação, ignoradas).</summary>
    public int TotalRelacoes { get; init; }

    /// <summary>Texto da <see cref="FormatException"/> quando nem dá para ler o JSON.</summary>
    public string? ErroFatal { get; init; }

    public Exception? Excecao { get; init; }

    public static RegrasTagLeitura Fatal(RegraTagErro erro, string texto, Exception? excecao) =>
        new() { Erros = [erro], ErroFatal = texto, Excecao = excecao };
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
    /// BACKLOG 45: relações entre tags (tag = prevista). Só o replay as lê; o
    /// <c>cadastrar-regras</c> recusa o arquivo que as tem.
    /// </summary>
    public IReadOnlyList<RegrasTagRelacaoPlanejada> Relacoes { get; init; } =
        Array.Empty<RegrasTagRelacaoPlanejada>();

    /// <summary>Importação técnica: tipo da tag (<c>TagContextoIa.TipoRepresentacao</c>).</summary>
    public IReadOnlyList<RegrasTagTipoPlanejado> TiposTag { get; init; } =
        Array.Empty<RegrasTagTipoPlanejado>();

    /// <summary>Importação técnica: equipamento da tag (<c>TagContextoIa.Equipamento</c>).</summary>
    public IReadOnlyList<RegrasTagEquipamentoPlanejado> EquipamentosTag { get; init; } =
        Array.Empty<RegrasTagEquipamentoPlanejado>();

    /// <summary>Importação técnica: regime de operação.</summary>
    public IReadOnlyList<RegrasTagRegimePlanejado> Regimes { get; init; } =
        Array.Empty<RegrasTagRegimePlanejado>();

    /// <summary>
    /// Importação técnica: comparação IA × CLP. Nulo = seção ausente ou vazia (<c>{}</c>, que limpa); veja
    /// <see cref="Secoes"/> para saber se estava no arquivo.
    /// </summary>
    public ComparacaoClpConfig? ComparacaoClp { get; init; }

    /// <summary>Seções escritas no arquivo, mesmo vazias (sem <c>relacoesTags</c>).</summary>
    public IReadOnlySet<string> Secoes { get; init; } = new HashSet<string>();

    /// <summary>
    /// Tags que recebem regra (têm de estar em <c>TagsIaConfig</c>). As vazões
    /// dos balanços não entram: só são lidas no histórico. As relações (45)
    /// ficam de fora até o replay gravá-las (45.2).
    /// </summary>
    public IEnumerable<string> Tags =>
        ContadoresVida.Select(l => l.TagName)
            .Concat(EstadosEquipamento.Select(e => e.Linha.TagName))
            .Concat(FaixasValidas.Select(l => l.TagName))
            .Concat(ValoresCongelados.Select(l => l.TagName))
            .Concat(SomenteEvidenciaIndependente.Select(l => l.TagName))
            .Concat(BalancosMassa.Select(b => b.Linha.TagName));
}

/// <summary>BACKLOG 45: linha de relação com o nome do equipamento (opcional), a resolver no banco.</summary>
public sealed record RegrasTagRelacaoPlanejada(TagRelacaoIa Linha, string? Equipamento);

/// <summary>BACKLOG 44: linha de balanço com o nome do equipamento (opcional), a resolver no banco.</summary>
public sealed record RegrasTagBalancoPlanejado(TagBalancoMassaIa Linha, string? Equipamento);

/// <summary>BACKLOG 43 (A5): opção "só evidência independente" de uma tag (vai para <c>TagsIaConfig</c>).</summary>
public sealed record RegrasTagSomenteEvidenciaPlanejada(string TagName, bool Ativo, string? Observacao);

/// <summary>Importação técnica: tipo de uma tag, em minúsculas.</summary>
public sealed record RegrasTagTipoPlanejado(string TagName, string Tipo);

/// <summary>Importação técnica: equipamento de uma tag.</summary>
public sealed record RegrasTagEquipamentoPlanejado(string TagName, string Equipamento);

/// <summary>Importação técnica: regime de uma tag; o primeiro componente é a <c>TagRegime</c> da configuração.</summary>
public sealed record RegrasTagRegimePlanejado(
    string TagName, bool Ativo, int LagMinutos, int ToleranciaAlinhamentoMinutos, int MinimoAmostras,
    IReadOnlyList<RegrasTagRegimeComponente> Componentes, bool MapaIgnorado);

public sealed record RegrasTagRegimeComponente(string Tag, string? Mapa, double ToleranciaEstado);

/// <summary>Linha de estado com o nome do equipamento, a resolver no banco.</summary>
public sealed record RegrasTagEstadoPlanejado(TagEstadoEquipamentoIa Linha, string Equipamento);

internal class RegrasTagTagDto
{
    public string? Tag { get; set; }

    /// <summary>Campos que não existem na seção: viram erro (pega erro de digitação).</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Desconhecidos { get; set; }
}

internal class RegrasTagEntradaDto : RegrasTagTagDto
{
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
    public JsonElement? RelacoesTags { get; set; }
    public List<TipoTagDto?>? TiposTag { get; set; }
    public List<EquipamentoTagDto?>? EquipamentosTag { get; set; }
    public List<RegimeDto?>? Regimes { get; set; }

    /// <summary>Comparação IA × CLP (importação técnica; validada por <see cref="ComparacaoClpArquivo"/>).</summary>
    public JsonElement? ComparacaoClp { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Desconhecidos { get; set; }
}

internal sealed class TipoTagDto : RegrasTagTagDto
{
    public string? Tipo { get; set; }
}

internal sealed class EquipamentoTagDto : RegrasTagTagDto
{
    public string? Equipamento { get; set; }
}

internal sealed class RegimeDto : RegrasTagTagDto
{
    public bool? Ativo { get; set; }
    public int? LagMinutos { get; set; }
    public int? ToleranciaAlinhamentoMinutos { get; set; }
    public int? MinimoAmostras { get; set; }
    public List<RegimeComponenteDto?>? Componentes { get; set; }
}

internal sealed class RegimeComponenteDto : RegrasTagTagDto
{
    public string? Mapa { get; set; }
    public double? ToleranciaEstado { get; set; }
}

internal sealed class RelacaoTagsDto : RegrasTagEntradaDto
{
    public string? Nome { get; set; }
    public string? Entradas { get; set; }
    public double? Intercepto { get; set; }
    public double? Sigma1Minuto { get; set; }
    public double? ToleranciaDesvio { get; set; }
    public double? Multiplicador { get; set; }
    public string? CondicaoEstado { get; set; }
    public int? JanelaMinutos { get; set; }
    public int? PersistenciaMinutos { get; set; }
    public DateTime? PeriodoInicio { get; set; }
    public DateTime? PeriodoFim { get; set; }
    public int? Pontos { get; set; }
    public double? R2 { get; set; }
    public string? Equipamento { get; set; }

    // BACKLOG 46 (T46.1), opcionais.
    public double? TauMinutos { get; set; }
    public string? SentidoDescontinuidade { get; set; }
    public double? MultiplicadorDescontinuidade { get; set; }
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
    public string? RotulosEstados { get; set; }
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
