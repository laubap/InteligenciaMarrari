using IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 45.3: calibração de uma relação entre tags num período normal. Só
/// cálculo, sem banco nem Bridge: quem chama passa as séries por minuto (o
/// último valor de cada minuto de relógio, <see cref="AvisosTreinoPerfil.MontarSeriePorMinuto"/>)
/// já recortadas em <c>[inicio, fim)</c>. Nada daqui grava nem entra na
/// decisão de anomalia: a detecção usa só a linha gravada (45.4).
///
/// Regra (a do <c>relacao.py fixar</c> da conferência, 45.C; aceite da 45.3:
/// reproduzir o <c>regras_fixadas.json</c>):
/// <list type="bullet">
/// <item>minutos válidos: a prevista e todas as entradas com leitura e a
/// condição de estado verdadeira (|leitura − valor| ≤ tolerância da
/// condição, a mesma do detector);</item>
/// <item>previsto = b0 + Σ bi·entrada_i por mínimos quadrados nos minutos
/// válidos (equações normais com eliminação de Gauss e pivô parcial, na mesma
/// ordem de soma do script);</item>
/// <item>resíduo = real − previsto; desvio(E) = média dos resíduos dos W
/// minutos que terminam em E, só com os W minutos válidos;</item>
/// <item>σ robusto = 1,4826 × MAD; tolerância = multiplicador × σ robusto do
/// desvio; σ de 1 minuto = σ robusto do resíduo;</item>
/// <item>R² = 1 − SQ(resíduo) ÷ SQ(prevista − média).</item>
/// </list>
/// Entradas redundantes ou constantes são conferidas à parte, pela matriz de
/// correlação das entradas nos minutos válidos (o método do script não avisa).
/// </summary>
public static class CalibracaoRelacaoTags
{
    /// <summary>Fator do σ robusto (MAD da normal), o mesmo do script.</summary>
    public const double FatorMad = 1.4826;

    /// <summary>
    /// Entrada redundante: a parte da variância dela que as outras entradas
    /// não explicam (1 − R² entre entradas) fica abaixo disto. Constante numérica,
    /// não é limite de planta.
    /// </summary>
    public const double ToleranciaSingular = 1e-10;

    /// <summary>
    /// σ "numericamente zero": abaixo disto vezes a maior |prevista| do período
    /// (ajuste exato, só arredondamento). Constante numérica, não é limite de planta.
    /// </summary>
    public const double ToleranciaVariacaoNula = 1e-9;

    private const long TicksMinuto = TimeSpan.TicksPerMinute;

    public static CalibracaoRelacaoResultado Calibrar(
        CalibracaoRelacaoEntrada entrada)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        if (entrada.Entradas.Count == 0)
            throw new ArgumentException("A relação precisa de ao menos uma entrada.", nameof(entrada));
        if (entrada.JanelaMinutos < 1)
            throw new ArgumentOutOfRangeException(nameof(entrada), "Janela deve ser >= 1.");

        var expoentes = entrada.Expoentes ?? Enumerable.Repeat(1.0, entrada.Entradas.Count).ToArray();
        if (expoentes.Count != entrada.Entradas.Count)
            throw new ArgumentException("Um expoente por entrada.", nameof(entrada));

        var series = PorMinuto(entrada.Series);
        var prevista = Serie(series, entrada.TagPrevista);
        // BACKLOG 46 (T46.4): cada entrada vira o termo entrada^p (expoente 1 =
        // a própria série, sem cópia: a conta da 45.3 fica igual). Valor fora
        // do domínio do expoente fica de fora (o minuto não é válido, como no detector).
        var entradas = entrada.Entradas.Select((tag, i) => Termo(Serie(series, tag), expoentes[i])).ToArray();
        var condicao = entrada.Condicao.Select(c => (Serie: Serie(series, c.Tag), c.Valor)).ToArray();

        var primeiro = IndiceDoMinuto(entrada.Inicio);
        var ultimo = IndiceDoMinuto(entrada.Fim.AddTicks(-1));
        var minutosPeriodo = (int)Math.Max(0L, ultimo - primeiro + 1);

        bool NaCondicao(long m)
        {
            foreach (var (serie, valor) in condicao)
            {
                if (!serie.TryGetValue(m, out var x) || Math.Abs(x - valor) > entrada.ToleranciaCondicao)
                    return false;
            }

            return true;
        }

        bool TodasPresentes(long m) =>
            prevista.ContainsKey(m) && entradas.All(s => s.ContainsKey(m));

        // Minutos válidos, em ordem crescente (a ordem de soma do script).
        var validos = new List<long>();
        for (var m = primeiro; m <= ultimo; m++)
        {
            if (TodasPresentes(m) && NaCondicao(m))
                validos.Add(m);
        }

        var resultado = new CalibracaoRelacaoResultado
        {
            Pontos = validos.Count,
            MinutosPeriodo = minutosPeriodo
        };

        var k = entradas.Length + 1;
        if (validos.Count < entrada.MinutosMinimos || validos.Count < k + 1)
        {
            resultado.Falha = FalhaCalibracaoRelacao.MinutosInsuficientes;
            return resultado;
        }

        if (EntradasRedundantes(validos, entradas))
        {
            resultado.Falha = FalhaCalibracaoRelacao.EntradasRedundantes;
            return resultado;
        }

        if (entrada.TauMinutos is { } tau)
            return CalibrarDinamica(entrada, tau, resultado, prevista, entradas, validos, NaCondicao, primeiro, ultimo);

        var coef = MinimosQuadrados(validos, prevista, entradas);
        if (coef.Any(c => !double.IsFinite(c)))
        {
            resultado.Falha = FalhaCalibracaoRelacao.EntradasRedundantes;
            return resultado;
        }

        double Previsto(long m)
        {
            // Como o script: coef[0] + sum(c * x), a soma começando em 0.
            var soma = 0.0;
            for (var i = 0; i < entradas.Length; i++)
                soma += coef[i + 1] * entradas[i][m];
            return coef[0] + soma;
        }

        var residuos = new Dictionary<long, double>(validos.Count);
        foreach (var m in validos)
            residuos[m] = prevista[m] - Previsto(m);

        var w = entrada.JanelaMinutos;
        var desvios = new Dictionary<long, double>();
        foreach (var e in validos)
        {
            var soma = 0.0;
            var inteira = true;
            for (var i = 0; i < w; i++)
            {
                if (!residuos.TryGetValue(e - i, out var r))
                {
                    inteira = false;
                    break;
                }

                soma += r;
            }

            if (inteira)
                desvios[e] = soma / w;
        }

        var (sigma1, _) = SigmaRobusto(validos.Select(m => residuos[m]).ToList());

        var somaY = 0.0;
        foreach (var m in validos)
            somaY += prevista[m];
        var mediaY = somaY / validos.Count;
        var sst = 0.0;
        var sse = 0.0;
        foreach (var m in validos)
        {
            var d = prevista[m] - mediaY;
            sst += d * d;
            sse += residuos[m] * residuos[m];
        }

        resultado.Intercepto = coef[0];
        resultado.Coeficientes = Array.AsReadOnly(coef.Skip(1).ToArray());
        resultado.Sigma1Minuto = sigma1;
        resultado.R2 = sst > 0 ? 1 - sse / sst : null;
        resultado.JanelasAvaliaveis = desvios.Count;
        resultado.Aplicabilidade = minutosPeriodo == 0 ? 0 : desvios.Count * 100.0 / minutosPeriodo;

        if (desvios.Count == 0)
        {
            resultado.Falha = FalhaCalibracaoRelacao.SemJanelaAvaliavel;
            return resultado;
        }

        var (sigmaJanela, medianaJanela) = SigmaRobusto(desvios.Values.ToList());
        resultado.SigmaJanela = sigmaJanela;
        resultado.MedianaDesvio = medianaJanela;
        resultado.MaiorDesvioAbsoluto = desvios.Values.Max(Math.Abs);
        resultado.ToleranciaDesvio = entrada.Multiplicador * sigmaJanela;

        var escala = validos.Max(m => Math.Abs(prevista[m]));
        var minimo = ToleranciaVariacaoNula * Math.Max(escala, 1.0);
        if (!(sigma1 > minimo) || !(sigmaJanela > minimo) || !double.IsFinite(resultado.ToleranciaDesvio) ||
            !(resultado.ToleranciaDesvio > 0))
        {
            resultado.Falha = FalhaCalibracaoRelacao.VariacaoNula;
            return resultado;
        }

        resultado.Folga = resultado.MaiorDesvioAbsoluto / resultado.ToleranciaDesvio;

        // Série do período para a tela: minutos com leitura da prevista.
        var serie = new List<PontoSerieRelacao>();
        for (var m = primeiro; m <= ultimo; m++)
        {
            if (!prevista.TryGetValue(m, out var real))
                continue;
            double? previsto = entradas.All(s => s.ContainsKey(m)) ? Previsto(m) : null;
            serie.Add(new PontoSerieRelacao
            {
                DataHora = new DateTime(m * TicksMinuto, DateTimeKind.Unspecified),
                Real = real,
                Previsto = previsto,
                Residuo = previsto is null ? null : real - previsto.Value,
                Desvio = desvios.TryGetValue(m, out var desvio) ? desvio : null,
                NaCondicao = NaCondicao(m)
            });
        }

        resultado.Serie = serie;
        return resultado;
    }

    /// <summary>
    /// BACKLOG 46 (T46.4): calibração com τ fixo (o do pedido; sem calibrar o τ).
    /// <list type="bullet">
    /// <item>ajuste (o do <c>aprender.py</c> da conferência): malha aberta; o
    /// previsto começa no real no 1º minuto válido e recomeça no real depois de
    /// um minuto não válido (esse minuto não entra). Com τ fixo, o previsto é
    /// linear nos parâmetros: P(m) = y0·(1−1/τ)^k + b0·c0(m) + Σ bi·ci(m), com
    /// c0 e ci os filtros de 1ª ordem de 1 e de entrada_i^p; b0 e bi por mínimos
    /// quadrados de y − y0·(1−1/τ)^k sobre (c0, ci);</item>
    /// <item><c>Sigma1Minuto</c> = σ robusto do passo de 1 min
    /// e(m) = [y(m) − y(m−1)] − [Eq(m) − y(m−1)] / τ (o do <c>medir_queda.py</c>);
    /// limite da descontinuidade = multiplicador × σ;</item>
    /// <item>série, desvios, tolerância e folga: o previsto simulado como no
    /// detector (aquecimento pelo próprio período, recomeço no real em minuto
    /// não válido e em descontinuidade no sentido pedido). O bloqueio de
    /// minutos depois da descontinuidade não é refletido na série.</item>
    /// </list>
    /// </summary>
    private static CalibracaoRelacaoResultado CalibrarDinamica(
        CalibracaoRelacaoEntrada entrada,
        double tau,
        CalibracaoRelacaoResultado resultado,
        Dictionary<long, double> prevista,
        Dictionary<long, double>[] termos,
        List<long> validosLista,
        Func<long, bool> naCondicao,
        long primeiro,
        long ultimo)
    {
        resultado.TauMinutos = tau;
        var validos = new HashSet<long>(validosLista);
        var k = termos.Length + 1;
        var alfa = 1.0 / tau;

        // 1. Ajuste em malha aberta.
        var a = new double[k][];
        for (var i = 0; i < k; i++)
            a[i] = new double[k];
        var b = new double[k];
        var c = new double[k];
        double? deslocamento = null;
        var pontos = 0;
        for (var m = primeiro; m <= ultimo; m++)
        {
            if (!validos.Contains(m))
            {
                deslocamento = null;
                continue;
            }

            var y = prevista[m];
            if (deslocamento is null)
            {
                deslocamento = y;
                Array.Clear(c);
                continue;
            }

            deslocamento *= 1 - alfa;
            c[0] = c[0] * (1 - alfa) + alfa;
            for (var i = 0; i < termos.Length; i++)
                c[i + 1] = c[i + 1] * (1 - alfa) + alfa * termos[i][m];
            var z = y - deslocamento.Value;
            for (var i = 0; i < k; i++)
            {
                b[i] += c[i] * z;
                for (var j = 0; j < k; j++)
                    a[i][j] += c[i] * c[j];
            }

            pontos++;
        }

        resultado.Pontos = pontos;
        if (pontos < entrada.MinutosMinimos || pontos < k + 1)
        {
            resultado.Falha = FalhaCalibracaoRelacao.MinutosInsuficientes;
            return resultado;
        }

        var coef = ResolverNormais(a, b);
        if (coef.Any(x => !double.IsFinite(x)))
        {
            resultado.Falha = FalhaCalibracaoRelacao.EntradasRedundantes;
            return resultado;
        }

        double Equilibrio(long m)
        {
            var soma = 0.0;
            for (var i = 0; i < termos.Length; i++)
                soma += coef[i + 1] * termos[i][m];
            return coef[0] + soma;
        }

        // 2. Passo de 1 min e o seu σ robusto.
        var passos = new Dictionary<long, double>();
        for (var m = primeiro + 1; m <= ultimo; m++)
        {
            if (validos.Contains(m) && prevista.TryGetValue(m - 1, out var anterior))
                passos[m] = (prevista[m] - anterior) - (Equilibrio(m) - anterior) / tau;
        }

        var sigma1 = passos.Count == 0 ? 0 : SigmaRobusto(passos.Values.ToList()).Sigma;
        double? limite = entrada.SentidoDescontinuidade is null ? null : entrada.MultiplicadorDescontinuidade * sigma1;
        resultado.LimiteDescontinuidade = limite;

        // 3. Previsto simulado como no detector.
        var previstos = new Dictionary<long, double>();
        var residuos = new Dictionary<long, double>();
        var descontinuidades = new List<long>();
        double? previsto = null;
        for (var m = primeiro; m <= ultimo; m++)
        {
            if (!validos.Contains(m))
            {
                previsto = null;
                continue;
            }

            var y = prevista[m];
            if (passos.TryGetValue(m, out var passo) && EhDescontinuidade(entrada.SentidoDescontinuidade, limite, passo))
            {
                descontinuidades.Add(m);
                previsto = y;
                previstos[m] = y;
                continue;
            }

            if (previsto is null)
            {
                previsto = y;
                previstos[m] = y;
                continue;
            }

            previsto += (Equilibrio(m) - previsto.Value) / tau;
            previstos[m] = previsto.Value;
            residuos[m] = y - previsto.Value;
        }

        var ordem = residuos.Keys.OrderBy(m => m).ToList();
        var desvios = Desvios(ordem, residuos, entrada.JanelaMinutos);

        var sst = 0.0;
        var sse = 0.0;
        if (ordem.Count > 0)
        {
            var mediaY = ordem.Sum(m => prevista[m]) / ordem.Count;
            foreach (var m in ordem)
            {
                var d = prevista[m] - mediaY;
                sst += d * d;
                sse += residuos[m] * residuos[m];
            }
        }

        resultado.Intercepto = coef[0];
        resultado.Coeficientes = Array.AsReadOnly(coef.Skip(1).ToArray());
        resultado.Sigma1Minuto = sigma1;
        resultado.R2 = sst > 0 ? 1 - sse / sst : null;
        resultado.JanelasAvaliaveis = desvios.Count;
        resultado.Aplicabilidade = resultado.MinutosPeriodo == 0 ? 0 : desvios.Count * 100.0 / resultado.MinutosPeriodo;
        resultado.Descontinuidades = descontinuidades
            .Select(m => new DescontinuidadeRelacao
            {
                DataHora = new DateTime(m * TicksMinuto, DateTimeKind.Unspecified),
                Passo = passos[m]
            })
            .ToList();

        if (desvios.Count == 0)
        {
            resultado.Falha = FalhaCalibracaoRelacao.SemJanelaAvaliavel;
            return resultado;
        }

        var (sigmaJanela, medianaJanela) = SigmaRobusto(desvios.Values.ToList());
        resultado.SigmaJanela = sigmaJanela;
        resultado.MedianaDesvio = medianaJanela;
        resultado.MaiorDesvioAbsoluto = desvios.Values.Max(Math.Abs);
        resultado.ToleranciaDesvio = entrada.Multiplicador * sigmaJanela;

        var escala = validosLista.Max(m => Math.Abs(prevista[m]));
        var minimo = ToleranciaVariacaoNula * Math.Max(escala, 1.0);
        if (!(sigma1 > minimo) || !(sigmaJanela > minimo) || !double.IsFinite(resultado.ToleranciaDesvio) ||
            !(resultado.ToleranciaDesvio > 0))
        {
            resultado.Falha = FalhaCalibracaoRelacao.VariacaoNula;
            return resultado;
        }

        resultado.Folga = resultado.MaiorDesvioAbsoluto / resultado.ToleranciaDesvio;

        var descontinuas = new HashSet<long>(descontinuidades);
        var serie = new List<PontoSerieRelacao>();
        for (var m = primeiro; m <= ultimo; m++)
        {
            if (!prevista.TryGetValue(m, out var real))
                continue;
            serie.Add(new PontoSerieRelacao
            {
                DataHora = new DateTime(m * TicksMinuto, DateTimeKind.Unspecified),
                Real = real,
                Previsto = previstos.TryGetValue(m, out var p) ? p : null,
                Residuo = residuos.TryGetValue(m, out var r) ? r : null,
                Desvio = desvios.TryGetValue(m, out var desvio) ? desvio : null,
                NaCondicao = naCondicao(m),
                Passo = passos.TryGetValue(m, out var e) ? e : null,
                Descontinuidade = descontinuas.Contains(m) ? true : null
            });
        }

        resultado.Serie = serie;
        return resultado;
    }

    /// <summary>Média dos resíduos dos W minutos que terminam em cada minuto (só com os W presentes).</summary>
    private static Dictionary<long, double> Desvios(
        IEnumerable<long> ordem,
        Dictionary<long, double> residuos,
        int w)
    {
        var desvios = new Dictionary<long, double>();
        foreach (var e in ordem)
        {
            var soma = 0.0;
            var inteira = true;
            for (var i = 0; i < w; i++)
            {
                if (!residuos.TryGetValue(e - i, out var r))
                {
                    inteira = false;
                    break;
                }

                soma += r;
            }

            if (inteira)
                desvios[e] = soma / w;
        }

        return desvios;
    }

    /// <summary>A regra do detector (T46.2): passo além do limite no sentido cadastrado.</summary>
    private static bool EhDescontinuidade(string? sentido, double? limite, double passo) =>
        limite is { } l && sentido switch
        {
            SentidoDescontinuidadeRelacao.Queda => passo < -l,
            SentidoDescontinuidadeRelacao.Subida => passo > l,
            SentidoDescontinuidadeRelacao.Ambos => Math.Abs(passo) > l,
            _ => false
        };

    /// <summary>Série do termo entrada^p (expoente 1 = a própria série); valores fora do domínio ficam de fora.</summary>
    private static Dictionary<long, double> Termo(Dictionary<long, double> serie, double expoente)
    {
        if (expoente == 1)
            return serie;
        var termo = new EntradaRelacao("", 1, expoente);
        var resultado = new Dictionary<long, double>(serie.Count);
        foreach (var (m, x) in serie)
        {
            var v = termo.Aplicar(x);
            if (double.IsFinite(v))
                resultado[m] = v;
        }

        return resultado;
    }

    /// <summary>
    /// Combinações de valores das <paramref name="tags"/> nos minutos de
    /// <c>[inicio, fim)</c> em que todas têm leitura, com minutos e percentual
    /// dos minutos do período. Ordem: mais minutos primeiro; empate pelos valores.
    /// </summary>
    public static EstadosObservadosCalculo EstadosObservados(
        IReadOnlyDictionary<string, IReadOnlyList<PontoSeriePerfil>> seriesPorTag,
        IReadOnlyList<string> tags,
        DateTime inicio,
        DateTime fim)
    {
        ArgumentNullException.ThrowIfNull(seriesPorTag);
        ArgumentNullException.ThrowIfNull(tags);

        var series = PorMinuto(seriesPorTag);
        var porTag = tags.Select(tag => Serie(series, tag)).ToArray();
        var primeiro = IndiceDoMinuto(inicio);
        var ultimo = IndiceDoMinuto(fim.AddTicks(-1));
        var minutosPeriodo = (int)Math.Max(0L, ultimo - primeiro + 1);

        var contagem = new Dictionary<string, (double[] Valores, int Minutos)>(StringComparer.Ordinal);
        var semLeitura = 0;
        for (var m = primeiro; m <= ultimo && tags.Count > 0; m++)
        {
            var valores = new double[porTag.Length];
            var completo = true;
            for (var i = 0; i < porTag.Length; i++)
            {
                if (!porTag[i].TryGetValue(m, out valores[i]))
                {
                    completo = false;
                    break;
                }
            }

            if (!completo)
            {
                semLeitura++;
                continue;
            }

            var chave = string.Join(";", valores.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
            contagem[chave] = contagem.TryGetValue(chave, out var atual)
                ? (atual.Valores, atual.Minutos + 1)
                : (valores, 1);
        }

        var combinacoes = contagem.Values
            .OrderByDescending(c => c.Minutos)
            .ThenBy(c => string.Join(";", c.Valores.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture))),
                StringComparer.Ordinal)
            .Select(c => new EstadoObservado
            {
                Valores = tags.Select((tag, i) => new ValorEstado { Tag = tag, Valor = c.Valores[i] }).ToList(),
                Minutos = c.Minutos,
                Percentual = minutosPeriodo == 0 ? 0 : c.Minutos * 100.0 / minutosPeriodo
            })
            .ToList();

        return new EstadosObservadosCalculo(minutosPeriodo, tags.Count == 0 ? minutosPeriodo : semLeitura, combinacoes);
    }

    /// <summary>Mediana como a do script (média dos dois do meio com quantidade par).</summary>
    public static double Mediana(IReadOnlyList<double> valores)
    {
        if (valores.Count == 0)
            throw new ArgumentException("Lista vazia.", nameof(valores));
        var v = valores.OrderBy(x => x).ToArray();
        var n = v.Length;
        return n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2;
    }

    /// <summary>σ robusto (1,4826 × MAD) e a mediana.</summary>
    public static (double Sigma, double Mediana) SigmaRobusto(IReadOnlyList<double> valores)
    {
        var m = Mediana(valores);
        return (FatorMad * Mediana(valores.Select(x => Math.Abs(x - m)).ToList()), m);
    }

    /// <summary>
    /// Mínimos quadrados com intercepto pelas equações normais e eliminação de
    /// Gauss-Jordan com pivô parcial, como o <c>ols</c> do script (mesma ordem
    /// das contas, para reproduzir os números).
    /// </summary>
    private static double[] MinimosQuadrados(
        IReadOnlyList<long> validos,
        Dictionary<long, double> prevista,
        Dictionary<long, double>[] entradas)
    {
        var k = entradas.Length + 1;
        var a = new double[k][];
        for (var i = 0; i < k; i++)
            a[i] = new double[k];
        var b = new double[k];
        var v = new double[k];

        foreach (var m in validos)
        {
            v[0] = 1.0;
            for (var i = 0; i < entradas.Length; i++)
                v[i + 1] = entradas[i][m];
            var y = prevista[m];
            for (var i = 0; i < k; i++)
            {
                b[i] += v[i] * y;
                for (var j = 0; j < k; j++)
                    a[i][j] += v[i] * v[j];
            }
        }

        return ResolverNormais(a, b);
    }

    /// <summary>Equações normais por Gauss-Jordan com pivô parcial (a mesma ordem de contas da 45.3).</summary>
    private static double[] ResolverNormais(double[][] a, double[] b)
    {
        var k = b.Length;
        for (var c = 0; c < k; c++)
        {
            // max(range(c, k), key=abs): o primeiro com o maior valor absoluto.
            var p = c;
            for (var r = c + 1; r < k; r++)
            {
                if (Math.Abs(a[r][c]) > Math.Abs(a[p][c]))
                    p = r;
            }

            (a[c], a[p]) = (a[p], a[c]);
            (b[c], b[p]) = (b[p], b[c]);

            for (var r = 0; r < k; r++)
            {
                if (r != c && a[c][c] != 0)
                {
                    var f = a[r][c] / a[c][c];
                    for (var j = c; j < k; j++)
                        a[r][j] -= f * a[c][j];
                    b[r] -= f * b[c];
                }
            }
        }

        var coef = new double[k];
        for (var i = 0; i < k; i++)
            coef[i] = b[i] / a[i][i];
        return coef;
    }

    /// <summary>
    /// Verdadeiro se alguma entrada é constante ou combinação linear das
    /// outras nos minutos válidos: Cholesky da matriz de correlação, com
    /// pivô (1 − R² da entrada sobre as anteriores) abaixo de
    /// <see cref="ToleranciaSingular"/>.
    /// </summary>
    private static bool EntradasRedundantes(
        IReadOnlyList<long> validos,
        Dictionary<long, double>[] entradas)
    {
        var p = entradas.Length;
        var n = validos.Count;
        var medias = new double[p];
        for (var i = 0; i < p; i++)
        {
            var soma = 0.0;
            foreach (var m in validos)
                soma += entradas[i][m];
            medias[i] = soma / n;
        }

        var cov = new double[p, p];
        foreach (var m in validos)
        {
            for (var i = 0; i < p; i++)
            {
                var di = entradas[i][m] - medias[i];
                for (var j = 0; j <= i; j++)
                    cov[i, j] += di * (entradas[j][m] - medias[j]);
            }
        }

        for (var i = 0; i < p; i++)
        {
            if (!(cov[i, i] > 0))
                return true;
        }

        // Correlação (simétrica, triângulo de baixo) e Cholesky.
        var l = new double[p, p];
        for (var i = 0; i < p; i++)
        {
            for (var j = 0; j <= i; j++)
            {
                var r = cov[i, j] / Math.Sqrt(cov[i, i] * cov[j, j]);
                var soma = r;
                for (var t = 0; t < j; t++)
                    soma -= l[i, t] * l[j, t];
                if (i == j)
                {
                    if (!(soma > ToleranciaSingular))
                        return true;
                    l[i, i] = Math.Sqrt(soma);
                }
                else
                {
                    l[i, j] = soma / l[j, j];
                }
            }
        }

        return false;
    }

    private static Dictionary<string, Dictionary<long, double>> PorMinuto(
        IReadOnlyDictionary<string, IReadOnlyList<PontoSeriePerfil>> series)
    {
        var resultado = new Dictionary<string, Dictionary<long, double>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (tag, pontos) in series)
        {
            var porMinuto = new Dictionary<long, double>();
            foreach (var ponto in pontos ?? [])
            {
                if (ponto is not null && double.IsFinite(ponto.Valor))
                    porMinuto[IndiceDoMinuto(ponto.DataHora)] = ponto.Valor;
            }

            resultado[tag] = porMinuto;
        }

        return resultado;
    }

    private static Dictionary<long, double> Serie(
        Dictionary<string, Dictionary<long, double>> series,
        string tag) =>
        series.TryGetValue(tag, out var serie) ? serie : new Dictionary<long, double>();

    private static long IndiceDoMinuto(DateTime dataHora) =>
        dataHora.Ticks / TicksMinuto;
}

/// <summary>BACKLOG 45.3: dados de uma calibração (séries por minuto já recortadas em [inicio, fim)).</summary>
public sealed record CalibracaoRelacaoEntrada(
    string TagPrevista,
    IReadOnlyList<string> Entradas,
    IReadOnlyList<CondicaoEstado> Condicao,
    IReadOnlyDictionary<string, IReadOnlyList<PontoSeriePerfil>> Series,
    DateTime Inicio,
    DateTime Fim,
    int JanelaMinutos,
    double Multiplicador,
    double ToleranciaCondicao,
    int MinutosMinimos)
{
    /// <summary>BACKLOG 46 (T46.4): expoente de cada entrada, na ordem; nulo = todos 1.</summary>
    public IReadOnlyList<double>? Expoentes { get; init; }

    /// <summary>BACKLOG 46 (T46.4): τ fixo do pedido; nulo = relação estática (a conta da 45.3).</summary>
    public double? TauMinutos { get; init; }

    /// <summary>Sentido da descontinuidade (só com τ); nulo = regra desligada.</summary>
    public string? SentidoDescontinuidade { get; init; }

    /// <summary>Multiplicador do σ do passo para o limite da descontinuidade.</summary>
    public double MultiplicadorDescontinuidade { get; init; } = 8;
}

/// <summary>Por que a calibração não produziu um candidato.</summary>
public enum FalhaCalibracaoRelacao
{
    Nenhuma = 0,
    MinutosInsuficientes,
    EntradasRedundantes,
    SemJanelaAvaliavel,
    VariacaoNula
}

/// <summary>BACKLOG 45.3: resultado da calibração (com <see cref="Falha"/>, só os campos calculados até ela).</summary>
public sealed class CalibracaoRelacaoResultado
{
    public FalhaCalibracaoRelacao Falha { get; set; }

    /// <summary>Minutos válidos (todas as tags e a condição) usados no ajuste.</summary>
    public int Pontos { get; set; }

    /// <summary>Minutos de relógio do período [inicio, fim).</summary>
    public int MinutosPeriodo { get; set; }

    public double Intercepto { get; set; }

    /// <summary>Coeficientes na ordem das entradas pedidas.</summary>
    public IReadOnlyList<double> Coeficientes { get; set; } = [];

    public double Sigma1Minuto { get; set; }

    public double SigmaJanela { get; set; }

    public double MedianaDesvio { get; set; }

    public double ToleranciaDesvio { get; set; }

    /// <summary>Nulo quando a prevista é constante no período (R² indefinido).</summary>
    public double? R2 { get; set; }

    /// <summary>Janelas de W minutos inteiramente válidas (o nW do script).</summary>
    public int JanelasAvaliaveis { get; set; }

    /// <summary>Percentual dos minutos do período com janela avaliável.</summary>
    public double Aplicabilidade { get; set; }

    public double MaiorDesvioAbsoluto { get; set; }

    /// <summary>Maior |desvio| ÷ tolerância no próprio período.</summary>
    public double Folga { get; set; }

    public IReadOnlyList<PontoSerieRelacao> Serie { get; set; } = [];

    /// <summary>BACKLOG 46 (T46.4): τ usado (nulo na estática).</summary>
    public double? TauMinutos { get; set; }

    /// <summary>Limite do passo para a descontinuidade (nulo sem sentido).</summary>
    public double? LimiteDescontinuidade { get; set; }

    /// <summary>Descontinuidades no período (nulo na estática).</summary>
    public List<DescontinuidadeRelacao>? Descontinuidades { get; set; }
}

/// <summary>Estados observados num período (rota <c>estados</c> e prévia).</summary>
public sealed record EstadosObservadosCalculo(
    int MinutosPeriodo,
    int MinutosSemLeitura,
    IReadOnlyList<EstadoObservado> Combinacoes);
