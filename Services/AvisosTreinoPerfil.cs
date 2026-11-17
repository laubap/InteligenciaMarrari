using System.Globalization;
using IAApi.Configuration.TreinoPerfil;

/// <summary>
/// BACKLOG 37, D2b-2 (<c>Docs/PLANO_PRODUTO.md</c> §3.2): avisos,
/// informações e série por minuto da simulação de treino do perfil.
///
/// Só cálculo, sem banco nem Bridge: quem chama (o
/// <c>PerfilTagService.SimularPerfilPorPeriodo</c>) passa os pontos
/// recebidos, o candidato, o perfil atual e as contagens lidas do banco.
/// Nada daqui entra na decisão de anomalia nem é gravado.
///
/// Definições (as do script <c>tools/CalibracaoAvisosTreino/avisos_cp300.py</c>,
/// que calibrou os limites; decisões de 17/11):
/// <list type="bullet">
/// <item>zeros: sobre os <b>pontos recebidos</b>, antes da limpeza IQR
/// (não é o <c>PercentualZeros</c> do perfil, contado depois);</item>
/// <item>buraco, cobertura e valor congelado: sobre a <b>série por minuto</b>
/// (minuto de relógio, último valor). Com 1 ponto por minuto dá o mesmo
/// número do script, e não depende da taxa do Bridge;</item>
/// <item>pontos removidos: (recebidos − usados) ÷ recebidos (aviso único,
/// decisão de 17/11);</item>
/// <item>mudança grande: com desvio atual zero, qualquer mudança de média
/// ou desvio dispara (decisão de 17/11); sem perfil atual, não há aviso.</item>
/// </list>
///
/// Por que uma classe nova: não há cálculo parecido fora da detecção. O
/// <c>FrozenSensorEvidenceCalculator</c> tem outra regra e é da detecção,
/// que não deve ser mexida por isto. A série por minuto repete ~10 linhas
/// do <c>PrepararSeriePorMinuto</c> (privado) do
/// <c>MultivariateCorrelationDiagnosticService</c>; plano de remoção no
/// BACKLOG 37, "D2b": unificar num utilitário comum quando o multivariado
/// for mexido por outro motivo.
/// </summary>
public static class AvisosTreinoPerfil
{
    public const string PeriodoCurto = "periodo_curto";
    public const string Buraco = "buraco";
    public const string MaioriaZeros = "maioria_zeros";
    public const string ValorCongelado = "valor_congelado";
    public const string PontosRemovidos = "pontos_removidos";
    public const string AnomaliasNoPeriodo = "anomalias_no_periodo";
    public const string MudancaGrande = "mudanca_grande";

    public const string TagComEstados = "tag_com_estados";
    public const string RegimeAtivo = "regime_ativo";

    private const double Epsilon = 1e-9;

    // Mensagens com vírgula decimal, sem depender da cultura do PC nem dos
    // dados de cultura do sistema.
    private static readonly NumberFormatInfo Numero =
        new()
        {
            NumberDecimalSeparator = ",",
            NumberGroupSeparator = "."
        };

    /// <summary>
    /// Série do período, 1 ponto por minuto de relógio: o último valor de
    /// cada minuto, na ordem de <c>DataHora</c> (empate: a ordem recebida).
    /// Ignora leituras sem data ou com valor não finito, como o
    /// <c>PrepararSeriePorMinuto</c> do multivariado.
    /// </summary>
    public static List<PontoSeriePerfil> MontarSeriePorMinuto(
        IEnumerable<LeituraBruta> leituras) =>
        leituras
            .Where(leitura =>
                leitura is not null &&
                leitura.DataHora != default &&
                float.IsFinite(
                    leitura.Valor))
            .OrderBy(leitura =>
                leitura.DataHora)
            .GroupBy(leitura =>
                IndiceDoMinuto(
                    leitura.DataHora))
            .Select(grupo =>
                new PontoSeriePerfil
                {
                    DataHora =
                        new DateTime(
                            grupo.Key * TimeSpan.TicksPerMinute,
                            DateTimeKind.Unspecified),

                    Valor =
                        grupo.Last().Valor
                })
            .ToList();

    /// <summary>
    /// Medidas de tempo sobre a série por minuto do período
    /// <c>[inicio, fim)</c>. Minutos do período = minutos de relógio que
    /// tocam o período (com início e fim no minuto exato, é a duração em
    /// minutos, o "esperado" do script).
    /// </summary>
    public static MedidasTempoSerie MedirTempo(
        IReadOnlyList<PontoSeriePerfil> serie,
        DateTime inicio,
        DateTime fim)
    {
        var primeiro =
            IndiceDoMinuto(
                inicio);

        // Último minuto que tem algum instante antes de fim.
        var ultimo =
            IndiceDoMinuto(
                fim.AddTicks(-1));

        var minutosPeriodo =
            (int)Math.Max(
                0L,
                ultimo - primeiro + 1);

        var indices =
            serie
                .Select(ponto =>
                    IndiceDoMinuto(
                        ponto.DataHora))
                .Where(indice =>
                    indice >= primeiro &&
                    indice <= ultimo)
                .ToList();

        // Maior buraco: como o script, com marcos antes do primeiro minuto e
        // depois do último, então buracos nas pontas também contam.
        var anterior =
            primeiro - 1;

        long maiorBuraco = 0;

        foreach (var indice in indices.Append(ultimo + 1))
        {
            maiorBuraco =
                Math.Max(
                    maiorBuraco,
                    indice - anterior - 1);

            anterior =
                indice;
        }

        // Maior trecho constante não nulo: minutos seguidos com o mesmo
        // valor (exatamente igual, como no script), contado em minutos.
        var maiorCongelado = 0;
        var trecho = 0;

        for (var i = 0; i < serie.Count; i++)
        {
            var seguido =
                i > 0 &&
                IndiceDoMinuto(serie[i].DataHora) -
                IndiceDoMinuto(serie[i - 1].DataHora) == 1 &&
                serie[i].Valor == serie[i - 1].Valor;

            trecho =
                seguido
                    ? trecho + 1
                    : 1;

            if (serie[i].Valor != 0)
            {
                maiorCongelado =
                    Math.Max(
                        maiorCongelado,
                        trecho);
            }
        }

        return new MedidasTempoSerie(
            MinutosPeriodo: minutosPeriodo,
            MinutosComLeitura: indices.Count,
            CoberturaPercentual:
                minutosPeriodo == 0
                    ? 0
                    : indices.Count * 100.0 / minutosPeriodo,
            MaiorBuracoMinutos: (int)maiorBuraco,
            MaiorCongeladoNaoNuloMinutos: maiorCongelado);
    }

    /// <summary>
    /// Avisos e informações do §3.2, na ordem da tabela. Chamar só quando a
    /// simulação não tem bloqueio (decisão de 17/11).
    /// </summary>
    public static (List<AvisoTreinoPerfil> Avisos, List<AvisoTreinoPerfil> Informacoes) Calcular(
        DateTime inicio,
        DateTime fim,
        IReadOnlyList<LeituraBruta> recebidos,
        IReadOnlyList<PontoSeriePerfil> serie,
        int pontosUsados,
        TagPerfilIa candidato,
        TagPerfilIa? perfilAtual,
        int anomaliasNoPeriodo,
        int anomaliasDescartadas,
        bool regimeAtivo,
        TreinoPerfilLimites limites)
    {
        var avisos =
            new List<AvisoTreinoPerfil>();

        var informacoes =
            new List<AvisoTreinoPerfil>();

        // 1. Período curto.
        var horas =
            (fim - inicio).TotalHours;

        if (horas < limites.DuracaoMinimaHoras)
        {
            avisos.Add(
                Novo(
                    PeriodoCurto,
                    $"O período tem {L(horas)} h, menos que {L(limites.DuracaoMinimaHoras)} h. " +
                    "Só um período de 24 h cobre o dia inteiro, inclusive a noite.",
                    horas,
                    limites.DuracaoMinimaHoras));
        }

        // 2. Buraco: maior trecho sem leitura ou cobertura baixa (um aviso só).
        var tempo =
            MedirTempo(
                serie,
                inicio,
                fim);

        var buracoGrande =
            tempo.MaiorBuracoMinutos >=
            limites.BuracoMaximoMinutos;

        var coberturaBaixa =
            tempo.CoberturaPercentual <
            limites.CoberturaMinimaPercentual;

        if (buracoGrande ||
            coberturaBaixa)
        {
            avisos.Add(
                Novo(
                    Buraco,
                    $"Maior trecho sem leitura: {tempo.MaiorBuracoMinutos} min; " +
                    $"{F(tempo.CoberturaPercentual)} % dos minutos do período têm leitura " +
                    $"(avisa com trecho de {limites.BuracoMaximoMinutos} min ou mais, " +
                    $"ou menos de {L(limites.CoberturaMinimaPercentual)} % de cobertura).",
                    // Valor e limite da condição que disparou; o trecho tem
                    // prioridade quando as duas disparam.
                    buracoGrande
                        ? tempo.MaiorBuracoMinutos
                        : tempo.CoberturaPercentual,
                    buracoGrande
                        ? limites.BuracoMaximoMinutos
                        : limites.CoberturaMinimaPercentual));
        }

        // 3. Zeros, sobre os pontos recebidos (antes da limpeza).
        var zerosPercentual =
            recebidos.Count == 0
                ? 0
                : recebidos.Count(leitura => leitura.Valor == 0) * 100.0 /
                  recebidos.Count;

        if (zerosPercentual > limites.ZerosMaximoPercentual)
        {
            avisos.Add(
                Novo(
                    MaioriaZeros,
                    $"{F(zerosPercentual)} % dos pontos recebidos são zero " +
                    $"(acima de {L(limites.ZerosMaximoPercentual)} %). " +
                    "O perfil pode descrever a tag parada, e não em operação.",
                    zerosPercentual,
                    limites.ZerosMaximoPercentual));
        }
        else if (zerosPercentual >= limites.ZerosInformativoPercentual)
        {
            informacoes.Add(
                Novo(
                    TagComEstados,
                    $"{F(zerosPercentual)} % dos pontos recebidos são zero: a tag parece ter " +
                    "estados (ligada/parada). O perfil global mistura os estados; veja o " +
                    "regime operacional.",
                    zerosPercentual,
                    limites.ZerosInformativoPercentual));
        }

        // 4. Valor congelado.
        if (tempo.MaiorCongeladoNaoNuloMinutos >=
            limites.ValorCongeladoMinutos)
        {
            avisos.Add(
                Novo(
                    ValorCongelado,
                    $"Valor constante não nulo por {tempo.MaiorCongeladoNaoNuloMinutos} min " +
                    $"seguidos (avisa a partir de {limites.ValorCongeladoMinutos} min): " +
                    "pode ser sensor congelado no período.",
                    tempo.MaiorCongeladoNaoNuloMinutos,
                    limites.ValorCongeladoMinutos));
        }

        // 5. Pontos removidos pela limpeza (aviso único, decisão de 17/11).
        var removidosPercentual =
            recebidos.Count == 0
                ? 0
                : (recebidos.Count - pontosUsados) * 100.0 /
                  recebidos.Count;

        if (removidosPercentual >= limites.OutliersMaximoPercentual)
        {
            avisos.Add(
                Novo(
                    PontosRemovidos,
                    $"Usou {pontosUsados} de {recebidos.Count} pontos " +
                    $"({F(removidosPercentual)} % removidos pela limpeza IQR); " +
                    "pode estar removendo um estado normal, por exemplo a noite.",
                    removidosPercentual,
                    limites.OutliersMaximoPercentual));
        }

        // 6. Anomalias registradas no período (todas com EhAnomalia = true).
        if (anomaliasNoPeriodo >= limites.AnomaliasNoPeriodoMinimo)
        {
            avisos.Add(
                Novo(
                    AnomaliasNoPeriodo,
                    $"{anomaliasNoPeriodo} anomalia(s) da tag registrada(s) no período " +
                    $"({anomaliasDescartadas} descartada(s) no feedback). " +
                    "O período pode conter falha; confira antes de gravar.",
                    anomaliasNoPeriodo,
                    limites.AnomaliasNoPeriodoMinimo));
        }

        // 7. Mudança grande em relação ao perfil atual.
        var mudanca =
            AvaliarMudanca(
                candidato,
                perfilAtual,
                limites);

        if (mudanca is not null)
        {
            avisos.Add(
                mudanca);
        }

        // Informação: regime ativo.
        if (regimeAtivo)
        {
            informacoes.Add(
                Novo(
                    RegimeAtivo,
                    "A tag tem configuração de regime operacional ativa: o perfil global " +
                    "vale só como fallback.",
                    null,
                    null));
        }

        return (avisos, informacoes);
    }

    private static AvisoTreinoPerfil? AvaliarMudanca(
        TagPerfilIa candidato,
        TagPerfilIa? perfilAtual,
        TreinoPerfilLimites limites)
    {
        if (perfilAtual is null)
        {
            return null;
        }

        const string conclusao =
            " É o esperado se o perfil atual estava ruim; confira a prévia.";

        var deltaMedia =
            Math.Abs(
                candidato.Media -
                perfilAtual.Media);

        if (perfilAtual.DesvioPadrao <= Epsilon)
        {
            // Decisão de 17/11: limite matemático da regra.
            if (deltaMedia <= Epsilon &&
                candidato.DesvioPadrao <= Epsilon)
            {
                return null;
            }

            return Novo(
                MudancaGrande,
                "Mudança grande em relação ao perfil atual, que tem desvio zero: " +
                $"média {G(perfilAtual.Media)} → {G(candidato.Media)}, " +
                $"desvio 0 → {G(candidato.DesvioPadrao)}." +
                conclusao,
                null,
                null);
        }

        var deltaEmDesvios =
            deltaMedia /
            perfilAtual.DesvioPadrao;

        var razao =
            candidato.DesvioPadrao /
            perfilAtual.DesvioPadrao;

        var mediaMudou =
            deltaEmDesvios >
            limites.MudancaMediaDesvios;

        var razaoForaDaFaixa =
            razao < limites.RazaoDesvioMinima ||
            razao > limites.RazaoDesvioMaxima;

        if (!mediaMudou &&
            !razaoForaDaFaixa)
        {
            return null;
        }

        double? valor;
        double? limite;

        if (mediaMudou)
        {
            valor = deltaEmDesvios;
            limite = limites.MudancaMediaDesvios;
        }
        else
        {
            valor = razao;
            limite =
                razao < limites.RazaoDesvioMinima
                    ? limites.RazaoDesvioMinima
                    : limites.RazaoDesvioMaxima;
        }

        return Novo(
            MudancaGrande,
            "Mudança grande em relação ao perfil atual: a média mudou " +
            $"{F(deltaEmDesvios, "0.00")} desvio(s) do atual (avisa acima de " +
            $"{L(limites.MudancaMediaDesvios)}) e a razão entre o desvio novo e o atual é " +
            $"{F(razao, "0.00")} (avisa fora de [{L(limites.RazaoDesvioMinima)}; " +
            $"{L(limites.RazaoDesvioMaxima)}])." +
            conclusao,
            Finito(valor),
            limite);
    }

    private static AvisoTreinoPerfil Novo(
        string codigo,
        string mensagem,
        double? valor,
        double? limite) =>
        new()
        {
            Codigo = codigo,
            Mensagem = mensagem,
            Valor = Finito(valor),
            Limite = Finito(limite)
        };

    // O JSON padrão não aceita Infinity nem NaN.
    private static double? Finito(
        double? valor) =>
        valor.HasValue &&
        double.IsFinite(valor.Value)
            ? valor
            : null;

    private static string F(
        double valor,
        string formato = "0.0") =>
        valor.ToString(
            formato,
            Numero);

    // Limites e durações: sem casas desnecessárias (24, 0,5).
    private static string L(
        double valor) =>
        valor.ToString(
            "0.##",
            Numero);

    private static string G(
        double valor) =>
        valor.ToString(
            "G6",
            Numero);

    private static long IndiceDoMinuto(
        DateTime dataHora) =>
        dataHora.Ticks /
        TimeSpan.TicksPerMinute;
}

/// <summary>D2b-2: medidas de tempo da série por minuto de um período.</summary>
public sealed record MedidasTempoSerie(
    int MinutosPeriodo,
    int MinutosComLeitura,
    double CoberturaPercentual,
    int MaiorBuracoMinutos,
    int MaiorCongeladoNaoNuloMinutos);
