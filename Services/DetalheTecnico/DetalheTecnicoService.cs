using System.Globalization;
using System.Net.Http;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using IAApi.Services.Unidades;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IAApi.Services.DetalheTecnico;

/// <summary>
/// Detalhe técnico de uma anomalia ou episódio (Docs/CONTRATO_TELAS_DEMO.md,
/// C). Só lê: o detalhe gravado, o cadastro e, no Bridge, a série do gráfico e
/// o estado dos equipamentos. Sem Bridge, o resto da resposta vem normal.
/// </summary>
public sealed class DetalheTecnicoService
{
    private const int MinutosAntes = 60;
    private const int MinutosDepois = 10;
    private const int HorasMaximas = 24;
    private const int MaximoOutrasTags = 50;

    private readonly AppDbContext _context;
    private readonly IHistoricoService _historico;
    private readonly ICatalogoTags _catalogo;

    public DetalheTecnicoService(AppDbContext context, IHistoricoService historico, ICatalogoTags catalogo)
    {
        _context = context;
        _historico = historico;
        _catalogo = catalogo;
    }

    private sealed record Leitura(AnomaliaDetectada Anomalia, DateTime Hora, DetalheTecnicoGravado? Detalhe, bool HoraDaLeitura);

    /// <summary>Nulo se a anomalia não existe, é de outro cliente ou não é anomalia.</summary>
    public async Task<DetalheTecnicoAnomalia?> ObterAsync(
        int id, string clienteId, bool episodio, int intervaloMin, DateTime? agora = null)
    {
        var anomalia = await _context.AnomaliasDetectadas.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.EhAnomalia);
        if (anomalia is null || !Igual(anomalia.ClienteId, clienteId.Trim()))
            return null;

        var cliente = anomalia.ClienteId;
        var tag = anomalia.TagName;
        var momento = agora ?? DateTime.Now;
        var catalogo = await _catalogo.ObterAsync(cliente);
        var contextos = await _context.TagsContextoIa.AsNoTracking().Where(c => c.ClienteId == cliente).ToListAsync();
        UnidadeTag Unidade(string t) => catalogo.Unidade(t);
        string? Descricao(string t) => DetalheTecnicoTextos.Descricao(
            contextos.FirstOrDefault(c => Igual(c.TagName, t))?.Descricao is { } d && !string.IsNullOrWhiteSpace(d) ? d : catalogo.Descricao(t),
            Unidade(t));
        string Nome(string t) => Descricao(t) ?? Curto(cliente, t);
        var u = Unidade(tag);

        var anomaliasDoEpisodio = episodio ? await EpisodioAsync(anomalia, intervaloMin) : [anomalia];
        var leituras = await ComDetalheAsync(anomaliasDoEpisodio);
        var pedida = leituras.Single(l => l.Anomalia.Id == id);
        var g = pedida.Detalhe;
        var rotulos = await RotulosAsync(cliente);
        var regime = await RegimeAsync(cliente, tag);
        var tipo = contextos.FirstOrDefault(c => Igual(c.TagName, tag))?.TipoRepresentacao;

        var resposta = new DetalheTecnicoAnomalia
        {
            Id = id,
            ClienteId = cliente,
            Escopo = episodio ? "episodio" : "leitura",
            DetalheDisponivel = g is not null,
            UnidadesDisponiveis = catalogo is not null,
            Tag = new TagDetalhe(tag, Descricao(tag), string.IsNullOrWhiteSpace(tipo) ? null : tipo, u.Base, u.Catalogo,
                await EquipamentoAsync(cliente, tag, contextos, rotulos)),
            EhAnomalia = true,
            DataHoraLeitura = pedida.HoraDaLeitura ? pedida.Hora : null,
            DataDeteccao = anomalia.DataDeteccao,
            Mensagem = Mensagem(pedida, Nome, Unidade),
            Nota = g?.Nota ?? NotaDaAnomalia(anomalia),
            NotaMinima = g?.NotaMinima,
            NotaMedia = g?.NotaMedia,
            OrigemDecisao = Origem(g),
            Medido = u.Medir(anomalia.ValorRecebido)
        };
        if (episodio)
            resposta.Episodio = new EpisodioDetalhe(
                leituras[0].Hora, leituras[^1].Hora,
                (momento - leituras[^1].Anomalia.DataDeteccao).TotalMinutes <= intervaloMin,
                leituras.Count, leituras[0].Anomalia.Id, leituras[^1].Anomalia.Id,
                leituras.Max(l => l.Detalhe?.Nota ?? NotaDaAnomalia(l.Anomalia)));

        if (g is not null)
        {
            resposta.FaixaNormal = FaixaNormal(g, u, regime, rotulos, Unidade, cliente);
            resposta.Detectores = Detectores(leituras, pedida, u);
            resposta.Relacoes = await RelacoesAsync(cliente, tag, g, u, rotulos, Unidade, Descricao, Nome);
            resposta.Regras = Regras(g, u);
        }

        resposta.OutrasTags = await OutrasTagsAsync(cliente, tag, pedida, leituras, Nome, Unidade, Descricao);
        LerDoBridge(resposta, leituras, pedida, u, rotulos, regime, Unidade, momento);
        return resposta;
    }

    // ------------------------------------------------------------------
    // Episódio e detalhes gravados
    // ------------------------------------------------------------------

    /// <summary>Leituras anômalas seguidas da tag, com no máximo <paramref name="intervaloMin"/> min entre elas.</summary>
    private async Task<List<AnomaliaDetectada>> EpisodioAsync(AnomaliaDetectada anomalia, int intervaloMin)
    {
        var de = anomalia.DataDeteccao.AddHours(-HorasMaximas);
        var ate = anomalia.DataDeteccao.AddHours(HorasMaximas);
        var (cliente, tag) = (anomalia.ClienteId, anomalia.TagName);
        var vizinhas = await _context.AnomaliasDetectadas.AsNoTracking()
            .Where(a => a.ClienteId == cliente && a.TagName == tag && a.EhAnomalia && a.DataDeteccao >= de && a.DataDeteccao <= ate)
            .OrderBy(a => a.DataDeteccao).ThenBy(a => a.Id)
            .ToListAsync();
        var centro = vizinhas.FindIndex(a => a.Id == anomalia.Id);
        var inicio = centro;
        while (inicio > 0 && (vizinhas[inicio].DataDeteccao - vizinhas[inicio - 1].DataDeteccao).TotalMinutes <= intervaloMin)
            inicio--;
        var fim = centro;
        while (fim < vizinhas.Count - 1 && (vizinhas[fim + 1].DataDeteccao - vizinhas[fim].DataDeteccao).TotalMinutes <= intervaloMin)
            fim++;
        return vizinhas.GetRange(inicio, fim - inicio + 1);
    }

    private async Task<List<Leitura>> ComDetalheAsync(List<AnomaliaDetectada> anomalias)
    {
        var ids = anomalias.Select(a => a.Id).ToList();
        Dictionary<int, AnomaliaDetalheTecnicoIa> detalhes;
        try
        {
            detalhes = await _context.AnomaliasDetalhesTecnicosIa.AsNoTracking()
                .Where(d => ids.Contains(d.AnomaliaDetectadaId))
                .ToDictionaryAsync(d => d.AnomaliaDetectadaId);
        }
        catch (Exception ex) when (SemTabela(ex))
        {
            // Banco sem a migration: tudo como anomalia antiga.
            detalhes = [];
        }

        return anomalias.Select(a =>
        {
            var linha = detalhes.GetValueOrDefault(a.Id);
            return new Leitura(a, linha?.DataHoraLeitura ?? a.DataDeteccao, DetalheTecnicoGravado.Ler(linha?.DetalheJson), linha is not null);
        }).ToList();
    }

    // ------------------------------------------------------------------
    // Blocos da leitura
    // ------------------------------------------------------------------

    private static string Mensagem(Leitura l, Func<string, string> nome, Func<string, UnidadeTag> unidade) =>
        l.Detalhe is { } g
            ? DetalheTecnicoTextos.Mensagem(nome(l.Anomalia.TagName), g, unidade(l.Anomalia.TagName), nome)
            : DetalheTecnicoTextos.SemRisco(l.Anomalia.Mensagem);

    private static string? Origem(DetalheTecnicoGravado? g)
    {
        if (g is null)
            return null;
        var regra = g.Detectores.Any(d => d.Regra && d.Disparou);
        var media = g.NotaMedia >= g.NotaMinima;
        return (regra, media) switch
        {
            (true, true) => "regra_e_media",
            (true, false) => "regra",
            (false, true) => "media",
            _ => null
        };
    }

    private static List<DetectorDetalhe> Detectores(List<Leitura> leituras, Leitura pedida, UnidadeTag u)
    {
        return leituras
            .Where(l => l.Detalhe is not null)
            .SelectMany(l => l.Detalhe!.Detectores.Select(d => (Leitura: l, Detector: d)))
            .GroupBy(x => x.Detector.Nome)
            .Select(grupo =>
            {
                var disparos = grupo.Where(x => x.Detector.Disparou).ToList();
                var maior = grupo.MaxBy(x => x.Detector.Nota);
                // A frase é da leitura pedida; se nela o detector não disparou (ou não se
                // aplicou) mas disparou no episódio, a do disparo mais forte.
                var naPedida = grupo.FirstOrDefault(x => x.Leitura == pedida);
                var frase = naPedida.Detector is not null && (naPedida.Detector.Disparou || disparos.Count == 0)
                    ? naPedida
                    : disparos.Count > 0 ? disparos.MaxBy(x => x.Detector.Nota) : maior;
                return new DetectorDetalhe(
                    DetectoresIa.Id(grupo.Key), grupo.Key, maior.Detector.Regra ? "regra" : "media",
                    disparos.Count > 0, maior.Detector.Nota, maior.Detector.Peso, disparos.Count,
                    disparos.Count > 0 ? disparos.Min(x => x.Leitura.Hora) : null,
                    DetalheTecnicoTextos.Frase(frase.Detector, frase.Leitura.Detalhe!.Valor, u, frase.Leitura.Detalhe.Estado));
            })
            .OrderByDescending(d => d.Disparou)
            .ThenByDescending(d => d.Nota)
            .ThenBy(d => d.Id, StringComparer.Ordinal)
            .ToList();
    }

    private static List<RegraDetalhe> Regras(DetalheTecnicoGravado g, UnidadeTag u)
    {
        var regras = new List<RegraDetalhe>();
        foreach (var d in g.Detectores.Where(d => d.Regra && d.Nome != RelacaoTagsDetector.NomeDetector))
        {
            double? M(string nome) => d.Metricas.TryGetValue(nome, out var v) ? v : null;
            var limites = new List<LimiteRegraDetalhe>();
            void Limite(string nome, double? leitura, Func<double, string> texto)
            {
                if (leitura is { } v)
                    limites.Add(new LimiteRegraDetalhe(nome, texto(v), v));
            }

            switch (DetectoresIa.Id(d.Nome))
            {
                case "faixaValida":
                    Limite("Mínimo do instrumento", M("minimoCadastrado"), u.Texto);
                    Limite("Máximo do instrumento", M("maximoCadastrado"), u.Texto);
                    break;
                case "contadorVida":
                    Limite("Avanço esperado", M("avancoEsperadoPorMinuto"), v => $"{UnidadeTag.Numero(v)} por minuto");
                    Limite("Avanço mínimo", M("avancoMinimoPorMinuto"), v => $"{UnidadeTag.Numero(v)} por minuto");
                    break;
                case "estadoEquipamento" when g.Estado is { } estado && EstadosAnomalosMapa.TryParse(estado.Estados, out var mapa, out _):
                    foreach (var e in mapa!.Estados)
                        Limite("Estado que avisa", e.Valor, v => $"{UnidadeTag.Numero(v)} = {e.Rotulo}");
                    break;
                case "valorCongelado":
                    Limite("Tempo parado", M("minimoMinutos"), v => $"{UnidadeTag.Numero(v)} min");
                    break;
                case "balancoMassa":
                    Limite("Tolerância", M("toleranciaDeficit"), v => $"{u.Texto(v)} por minuto");
                    Limite("Salto máximo", M("saltoMaximoPorMinuto"), v => $"{u.Texto(v)} por minuto");
                    break;
            }

            regras.Add(new RegraDetalhe(DetectoresIa.Id(d.Nome), d.Nome, d.Disparou, u.Medir(g.Valor), limites,
                DetalheTecnicoTextos.Frase(d, g.Valor, u, g.Estado)));
        }

        return regras.OrderByDescending(r => r.Disparou).ToList();
    }

    private async Task<List<RelacaoDetalhe>> RelacoesAsync(
        string cliente, string tag, DetalheTecnicoGravado g, UnidadeTag u, Dictionary<string, TagEstadoEquipamentoIa> rotulos,
        Func<string, UnidadeTag> unidade, Func<string, string?> descricao, Func<string, string> nome)
    {
        // Só a que decidiu tem esperado e desvio gravados.
        if (g.Relacoes.FirstOrDefault(r => r.Decisiva) is not { } r ||
            g.Detectores.FirstOrDefault(d => d.Nome == RelacaoTagsDetector.NomeDetector) is not { } d)
            return [];
        double? M(string n) => d.Metricas.TryGetValue(n, out var v) ? v : null;
        var id = await _context.TagsRelacoesIa.AsNoTracking()
            .Where(x => x.ClienteId == cliente && x.TagName == tag && x.Nome == r.Nome)
            .Select(x => (int?)x.Id).FirstOrDefaultAsync();
        var entradas = r.Entradas.Select(e => new EntradaRelacaoDetalhe(
            e.Tag, descricao(e.Tag), e.Valor is { } v ? unidade(e.Tag).Medir(v) : null)).ToList();
        var lidas = entradas.Where(e => e.Medido is not null).Select(e => $"{nome(e.TagName)} em {e.Medido!.Texto}").ToList();
        var esperado = M("previsto");
        var frase = esperado is { } p
            ? (lidas.Count > 0 ? $"Com {DetalheTecnicoTextos.Juntar(lidas)}, o" : "O") +
              $" esperado é {u.Texto(p)} (± {u.Texto(r.Tolerancia)}); foi medido {u.Texto(g.Valor)}."
            : DetalheTecnicoTextos.Frase(d, g.Valor, u, null);
        return
        [
            new RelacaoDetalhe(id, r.Nome, true, d.Disparou,
                esperado is { } e1 ? u.Medir(e1) : null, u.Medir(g.Valor),
                M("desvioMedio") is { } desvio ? u.Medir(desvio) : null, u.Medir(r.Tolerancia),
                (int?)M("janelaMinutos"), (int?)M("persistenciaMinutos"), entradas,
                r.Condicao.Select(c => new CondicaoRelacaoDetalhe(
                    c.Tag, rotulos.GetValueOrDefault(c.Tag)?.EquipamentoIa?.Nome, Rotulo(rotulos, c.Tag, c.Valor), c.Valor)).ToList(),
                frase)
        ];
    }

    private static FaixaNormalDetalhe? FaixaNormal(
        DetalheTecnicoGravado g, UnidadeTag u, RegimeCadastrado? regime, Dictionary<string, TagEstadoEquipamentoIa> rotulos,
        Func<string, UnidadeTag> unidade, string cliente)
    {
        if (g.Faixa is not { } f)
            return null;
        var estado = EstadoDoRegime(f, regime, rotulos, unidade, cliente);
        var posicao = g.Valor < f.Minimo ? "abaixo" : g.Valor > f.Maximo ? "acima" : "dentro";
        var da = estado is null ? "da faixa normal da tag" : $"da faixa normal com {estado.Texto}";
        return new FaixaNormalDetalhe(f.Origem, estado, u.Medir(f.Minimo), u.Medir(f.Maximo), u.Medir(f.Media), posicao,
            $"{u.Texto(g.Valor)} está {(posicao == "dentro" ? "dentro" : posicao)} {da} ({u.Faixa(f.Minimo, f.Maximo)}).");
    }

    // ------------------------------------------------------------------
    // Regime e rótulos
    // ------------------------------------------------------------------

    private sealed record RegimeCadastrado(IReadOnlyList<(string Tag, string? Mapa)> Componentes);

    private async Task<RegimeCadastrado?> RegimeAsync(string cliente, string tag)
    {
        var linha = await _context.TagsRegimesOperacionaisIa.AsNoTracking()
            .FirstOrDefaultAsync(r => r.ClienteId == cliente && r.TagName == tag);
        if (linha is null)
            return null;
        var extras = await _context.TagsRegimesComponentesIa.AsNoTracking()
            .Where(c => c.ConfiguracaoId == linha.Id).OrderBy(c => c.Ordem).ToListAsync();
        return new([(linha.TagRegime, linha.MapaEstados), .. extras.Select(c => (c.TagRegime, c.MapaEstados))]);
    }

    /// <summary>"Bomba 1 = Operando; Bomba 2 diferente de Operando". O cadastro atual dá os nomes; o valor é o gravado.</summary>
    private static EstadoRegimeDetalhe? EstadoDoRegime(
        FaixaGravada f, RegimeCadastrado? regime, Dictionary<string, TagEstadoEquipamentoIa> rotulos,
        Func<string, UnidadeTag> unidade, string cliente)
    {
        if (f.Origem != "regime")
            return null;
        // Com um componente só, a detecção não grava a chave: ela é a tag do cadastro.
        var chave = f.RegimeChave ??
                    (f.RegimeValor is { } v && regime is { Componentes: [var unico, ..] }
                        ? $"{unico.Tag}={v.ToString("R", CultureInfo.InvariantCulture)}"
                        : null);
        if (chave is null)
            return null;

        var partes = new List<string>();
        foreach (var parte in chave.Split(OperationalRegimeKey.ComponentSeparator))
        {
            var i = parte.LastIndexOf(OperationalRegimeKey.ValueSeparator);
            if (i <= 0 || !double.TryParse(parte[(i + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var valor))
            {
                partes.Add(parte);
                continue;
            }
            var tag = parte[..i];
            var nome = rotulos.GetValueOrDefault(tag)?.EquipamentoIa?.Nome ?? Curto(cliente, tag);
            string Valor(double x) => Rotulo(rotulos, tag, x) ?? unidade(tag).Texto(x);
            var mapaTexto = regime?.Componentes.FirstOrDefault(c => Igual(c.Tag, tag)).Mapa;
            if (f.RegimeChave is not null && mapaTexto is not null && OperationalRegimeStateMap.TryParse(mapaTexto, out var mapa, out _))
            {
                // O valor da chave já é o mapeado: volta para os valores que levam a ele.
                var origens = mapa!.Entries.Where(e => e.Value == valor).Select(e => Valor(e.Key)).ToList();
                partes.Add(origens.Count > 0
                    ? $"{nome} = {string.Join(" ou ", origens)}"
                    : mapa.WildcardValue == valor
                        ? $"{nome} diferente de {string.Join(" e ", mapa.Entries.Select(e => Valor(e.Key)))}"
                        : $"{nome} = {Valor(valor)}");
            }
            else
                partes.Add($"{nome} = {Valor(valor)}");
        }

        return new EstadoRegimeDetalhe(chave, string.Join("; ", partes), f.Amostras);
    }

    private async Task<Dictionary<string, TagEstadoEquipamentoIa>> RotulosAsync(string cliente) =>
        (await _context.TagsEstadosEquipamentoIa.AsNoTracking().Include(e => e.EquipamentoIa)
            .Where(e => e.ClienteId == cliente && e.Ativo).OrderBy(e => e.TagName).ToListAsync())
        .ToDictionary(e => e.TagName, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Equipamento da tag: o do contexto (escrito na tela); senão, o vínculo em
    /// Equipamentos; senão, o da regra de estado da própria tag. Nulo sem nenhum.
    /// </summary>
    private async Task<string?> EquipamentoAsync(
        string cliente, string tag, List<TagContextoIa> contextos, Dictionary<string, TagEstadoEquipamentoIa> rotulos)
    {
        if (contextos.FirstOrDefault(c => Igual(c.TagName, tag))?.Equipamento is { } doContexto && !string.IsNullOrWhiteSpace(doContexto))
            return doContexto.Trim();
        var vinculado = await _context.EquipamentoTagsIa.AsNoTracking()
            .Where(v => v.ClienteId == cliente && v.TagName == tag && v.EquipamentoIa!.ClienteId == cliente)
            .OrderBy(v => v.Id)
            .Select(v => v.EquipamentoIa!.Nome)
            .FirstOrDefaultAsync();
        return vinculado ?? rotulos.GetValueOrDefault(tag)?.EquipamentoIa?.Nome;
    }

    private static string? Rotulo(Dictionary<string, TagEstadoEquipamentoIa> rotulos, string tag, double? valor)
    {
        if (valor is not { } v || !rotulos.TryGetValue(tag, out var linha))
            return null;
        foreach (var texto in new[] { linha.RotulosEstados, linha.EstadosAnomalos })
            if (EstadosAnomalosMapa.TryParse(texto, out var mapa, out _) && mapa!.Encontrar(v, linha.ToleranciaEstado) is { } estado)
                return estado.Rotulo;
        return null;
    }

    // ------------------------------------------------------------------
    // Outras tags
    // ------------------------------------------------------------------

    private async Task<List<OutraTagDetalhe>> OutrasTagsAsync(
        string cliente, string tag, Leitura pedida, List<Leitura> leituras,
        Func<string, string> nome, Func<string, UnidadeTag> unidade, Func<string, string?> descricao)
    {
        var de = Minuto(leituras[0].Hora);
        var ate = Minuto(leituras[^1].Hora);
        // A detecção vem depois da leitura; folga para o atraso do ciclo.
        var (buscaDe, buscaAte) = (de.AddMinutes(-1), ate.AddMinutes(15));
        var proximas = await _context.AnomaliasDetectadas.AsNoTracking()
            .Where(a => a.ClienteId == cliente && a.EhAnomalia && a.TagName != tag && a.DataDeteccao >= buscaDe && a.DataDeteccao <= buscaAte)
            .OrderBy(a => a.DataDeteccao).ThenBy(a => a.Id)
            .ToListAsync();
        var minutoPedido = Minuto(pedida.Hora);
        return (await ComDetalheAsync(proximas))
            .Where(l => Minuto(l.Hora) >= de && Minuto(l.Hora) <= ate)
            .GroupBy(l => l.Anomalia.TagName)
            .Select(grupo =>
            {
                var noMinuto = grupo.FirstOrDefault(l => Minuto(l.Hora) == minutoPedido);
                var mostrada = noMinuto ?? grupo.MinBy(l => Math.Abs((l.Hora - pedida.Hora).Ticks))!;
                return new OutraTagDetalhe(grupo.Key, descricao(grupo.Key), mostrada.Anomalia.Id,
                    mostrada.Detalhe?.Nota ?? NotaDaAnomalia(mostrada.Anomalia), noMinuto is not null,
                    grupo.Min(l => l.Hora), Mensagem(mostrada, nome, unidade));
            })
            .OrderByDescending(o => o.MesmoMinuto).ThenByDescending(o => o.Nota).ThenBy(o => o.TagName, StringComparer.Ordinal)
            .Take(MaximoOutrasTags)
            .ToList();
    }

    // ------------------------------------------------------------------
    // Bridge: série do gráfico e estado dos equipamentos
    // ------------------------------------------------------------------

    private void LerDoBridge(
        DetalheTecnicoAnomalia resposta, List<Leitura> leituras, Leitura pedida, UnidadeTag u,
        Dictionary<string, TagEstadoEquipamentoIa> rotulos, RegimeCadastrado? regime, Func<string, UnidadeTag> unidade, DateTime momento)
    {
        var cliente = resposta.ClienteId;
        var fim = Local(leituras[^1].Hora.AddMinutes(MinutosDepois));
        if (fim > momento)
            fim = Local(momento);
        var inicio = Local(leituras[0].Hora.AddMinutes(-MinutosAntes));
        if ((fim - inicio).TotalHours > HorasMaximas)
            inicio = fim.AddHours(-HorasMaximas);
        var serie = resposta.Serie = new SerieDetalhe { Unidade = u.Base, Inicio = inicio, Fim = fim };

        var bridgeFora = false;
        List<LeituraBruta> Buscar(string tag, DateTime de, DateTime ate)
        {
            // Depois da primeira falha de transporte não adianta esperar de novo.
            if (bridgeFora || ate <= de)
                return [];
            try
            {
                return _historico.BuscarHistoricoPorPeriodo(cliente, tag, de, ate)
                    .Where(p => float.IsFinite(p.Valor)).OrderBy(p => p.DataHora).ToList();
            }
            catch (Exception ex)
            {
                // Trecho vazio também é exceção no Bridge; só o transporte encerra as buscas.
                bridgeFora = ex is OperationCanceledException or HttpRequestException ||
                             ex.InnerException is OperationCanceledException or HttpRequestException;
                return [];
            }
        }

        var pontos = Buscar(resposta.Tag.TagName, inicio, fim);
        if (pontos.Count > 0)
        {
            var anomalos = leituras.Select(l => Minuto(l.Hora)).ToHashSet();
            serie.Disponivel = true;
            serie.Pontos = pontos.Select(p =>
            {
                var leitura = Curta(p.Valor);
                return new PontoSerieDetalhe(p.DataHora, u.Converter(leitura), leitura, anomalos.Contains(Minuto(p.DataHora)));
            }).ToList();
            serie.Faixas = Faixas(pontos, leituras, pedida, inicio, fim, u, f => EstadoDoRegime(f, regime, rotulos, unidade, cliente));
        }

        var minuto = Local(Minuto(pedida.Hora));
        foreach (var (tag, linha) in rotulos)
        {
            var lida = Buscar(tag, minuto.AddMinutes(-2), minuto.AddMinutes(1)).LastOrDefault(p => p.DataHora < minuto.AddMinutes(1));
            double? valor = lida is null ? null : Curta(lida.Valor);
            bool? anomalo = valor is { } v && EstadosAnomalosMapa.TryParse(linha.EstadosAnomalos, out var mapa, out _)
                ? mapa!.Encontrar(v, linha.ToleranciaEstado) is not null
                : null;
            resposta.Equipamentos.Add(new EquipamentoDetalhe(
                tag, linha.EquipamentoIa?.Nome ?? "", valor, Rotulo(rotulos, tag, valor), anomalo, lida?.DataHora));
        }
    }

    /// <summary>Em cada minuto anômalo, a faixa gravada dele; nos outros, a da leitura pedida.</summary>
    private static List<FaixaSerieDetalhe> Faixas(
        List<LeituraBruta> pontos, List<Leitura> leituras, Leitura pedida, DateTime inicio, DateTime fim, UnidadeTag u,
        Func<FaixaGravada, EstadoRegimeDetalhe?> estado)
    {
        if (pedida.Detalhe?.Faixa is not { } padrao)
            return [];
        var porMinuto = leituras.Where(l => l.Detalhe?.Faixa is not null)
            .GroupBy(l => Minuto(l.Hora)).ToDictionary(x => x.Key, x => x.Last().Detalhe!.Faixa!);
        var faixas = new List<FaixaSerieDetalhe>();
        FaixaGravada? atual = null;
        foreach (var ponto in pontos)
        {
            var f = porMinuto.GetValueOrDefault(Minuto(ponto.DataHora), padrao);
            if (f == atual)
                continue;
            var desde = faixas.Count == 0 ? inicio : ponto.DataHora;
            if (faixas.Count > 0)
                faixas[^1] = faixas[^1] with { Fim = desde };
            faixas.Add(new FaixaSerieDetalhe(desde, fim, u.Converter(f.Minimo), u.Converter(f.Maximo), u.Converter(f.Media), f.Origem, estado(f)));
            atual = f;
        }

        return faixas;
    }

    // ------------------------------------------------------------------

    /// <summary>O <c>Score</c> gravado é de 0 a 5; a nota das telas, de 0 a 100.</summary>
    private static double NotaDaAnomalia(AnomaliaDetectada a) => Math.Round(Math.Clamp(a.Score * 20, 0, 100), 1);

    // O histórico vem em float: 0,1f como double viraria 0,10000000149.
    private static double Curta(float valor) =>
        double.Parse(valor.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    // Sem fuso, como o BuscarHistoricoPorPeriodo espera (ver TagHistoricoController).
    private static DateTime Local(DateTime hora) => DateTime.SpecifyKind(hora, DateTimeKind.Unspecified);

    private static DateTime Minuto(DateTime hora) => RelacaoTagsDetector.MinutoDe(hora);

    private static string Curto(string cliente, string tag) =>
        tag.StartsWith(cliente + ".", StringComparison.OrdinalIgnoreCase) ? tag[(cliente.Length + 1)..] : tag;

    private static bool SemTabela(Exception ex)
    {
        for (var atual = ex; atual is not null; atual = atual.InnerException)
            if (atual is SqliteException s && s.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static bool Igual(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
