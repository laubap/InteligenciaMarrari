using System.Reflection;
using System.Text.Json;
using IAApi.Configuration.TreinoPerfil;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static IAApi.Tests.PerfilTagSimulacaoPorPeriodoTests;

namespace IAApi.Tests;

// BACKLOG 37, D2b-2 (PLANO_PRODUTO §3.2 e §9.2): avisos, informações, série
// por minuto e limites por cliente da simulação de treino do perfil.
// Tudo offline: SQLite em memória e o histórico falso do D2a.
public sealed class PerfilTagAvisosTests
{
    private const string Cliente = "PK2";
    private const string Tag = "TAG24";

    private static readonly DateTime Inicio =
        new(2026, 11, 12, 15, 0, 0, DateTimeKind.Unspecified);

    private static readonly DateTime Fim =
        Inicio.AddHours(24);

    private static readonly DateTime Agora =
        new(2026, 11, 17, 12, 0, 0, DateTimeKind.Unspecified);

    private static readonly TreinoPerfilLimites Padrao = new();

    // ------------------------------------------------------------------
    // Série por minuto
    // ------------------------------------------------------------------

    [Fact]
    public void Serie_UltimoValorDoMinuto_InicioDoMinuto_IgnoraNaoFinitos()
    {
        var leituras = new List<LeituraBruta>
        {
            // Fora de ordem: a série ordena por DataHora.
            L(Inicio.AddMinutes(1).AddSeconds(50), 7),
            L(Inicio.AddSeconds(10), 1),
            L(Inicio.AddSeconds(40), 2),
            L(Inicio.AddMinutes(1).AddSeconds(5), 6),
            L(Inicio.AddMinutes(2), float.NaN),
            L(Inicio.AddMinutes(3), float.PositiveInfinity),
            L(Inicio.AddMinutes(4), 0)
        };

        var serie = AvisosTreinoPerfil.MontarSeriePorMinuto(leituras);

        Assert.Equal(
            new[] { (Inicio, 2.0), (Inicio.AddMinutes(1), 7.0), (Inicio.AddMinutes(4), 0.0) },
            serie.Select(p => (p.DataHora, p.Valor)).ToArray());

        Assert.All(serie, p => Assert.Equal(DateTimeKind.Unspecified, p.DataHora.Kind));
    }

    [Fact]
    public void Serie_EmpateNoMesmoInstante_FicaOUltimoRecebido()
    {
        var serie = AvisosTreinoPerfil.MontarSeriePorMinuto(
            [L(Inicio, 1), L(Inicio, 2), L(Inicio, 3)]);

        Assert.Equal(3.0, Assert.Single(serie).Valor);
    }

    // ------------------------------------------------------------------
    // Medidas de tempo (buraco, cobertura, congelado)
    // ------------------------------------------------------------------

    [Fact]
    public void Tempo_SerieCompleta_100PorCento_SemBuraco()
    {
        var medidas = Medir(MinutoAMinuto(Inicio, 1440, i => 50 + i % 7));

        Assert.Equal(1440, medidas.MinutosPeriodo);
        Assert.Equal(1440, medidas.MinutosComLeitura);
        Assert.Equal(100.0, medidas.CoberturaPercentual);
        Assert.Equal(0, medidas.MaiorBuracoMinutos);
        Assert.Equal(1, medidas.MaiorCongeladoNaoNuloMinutos);
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    public void Tempo_BuracoNoMeio_AvisaAPartirDe15Min(int minutosSemLeitura, bool avisa)
    {
        var leituras =
            MinutoAMinuto(Inicio, 1440, i => 50 + i % 7)
                .Where((_, i) => i < 600 || i >= 600 + minutosSemLeitura)
                .ToList();

        var medidas = Medir(leituras);

        Assert.Equal(minutosSemLeitura, medidas.MaiorBuracoMinutos);

        var avisos = CalcularAvisos(leituras);

        Assert.Equal(avisa, avisos.Avisos.Any(a => a.Codigo == AvisosTreinoPerfil.Buraco));

        if (avisa)
        {
            var aviso = avisos.Avisos.Single(a => a.Codigo == AvisosTreinoPerfil.Buraco);
            Assert.Equal(15.0, aviso.Valor);
            Assert.Equal(15.0, aviso.Limite);
        }
    }

    [Fact]
    public void Tempo_BuracoNasPontas_Conta_ComoNoScript()
    {
        // Sem os 20 primeiros e os 30 últimos minutos.
        var leituras =
            MinutoAMinuto(Inicio, 1440, i => 50 + i % 7)
                .Where((_, i) => i >= 20 && i < 1410)
                .ToList();

        var medidas = Medir(leituras);

        Assert.Equal(30, medidas.MaiorBuracoMinutos);
        Assert.Equal(1390, medidas.MinutosComLeitura);
    }

    [Fact]
    public void Tempo_CoberturaBaixaSemBuracoGrande_AvisaBuracoComValorDaCobertura()
    {
        // Falta 1 minuto a cada 10: cobertura 90 %, maior buraco 1 min.
        var leituras =
            MinutoAMinuto(Inicio, 1440, i => 50 + i % 7)
                .Where((_, i) => i % 10 != 5)
                .ToList();

        var medidas = Medir(leituras);

        Assert.Equal(1, medidas.MaiorBuracoMinutos);
        Assert.Equal(90.0, medidas.CoberturaPercentual, 9);

        var aviso = Assert.Single(
            CalcularAvisos(leituras).Avisos,
            a => a.Codigo == AvisosTreinoPerfil.Buraco);

        Assert.Equal(90.0, aviso.Valor!.Value, 9);
        Assert.Equal(95.0, aviso.Limite);
        Assert.Contains("90,0 %", aviso.Mensagem);
    }

    [Fact]
    public void Tempo_MaisDeUmPontoPorMinuto_NaoPassaDe100PorCento()
    {
        // 6 pontos por minuto (a cada 10 s): pela série por minuto, a
        // cobertura continua 100 % e o congelado continua em minutos.
        var leituras =
            Enumerable.Range(0, 1440 * 6)
                .Select(i => L(Inicio.AddSeconds(10 * i), 50 + (i / 6) % 7))
                .ToList();

        var medidas = Medir(leituras);

        Assert.Equal(100.0, medidas.CoberturaPercentual);
        Assert.Equal(1, medidas.MaiorCongeladoNaoNuloMinutos);
    }

    [Fact]
    public void Tempo_PeriodoForaDoMinutoExato_ContaOsMinutosQueTocamOPeriodo()
    {
        var inicio = Inicio.AddSeconds(30);
        var fim = inicio.AddMinutes(10);

        var medidas =
            AvisosTreinoPerfil.MedirTempo(
                AvisosTreinoPerfil.MontarSeriePorMinuto(
                    MinutoAMinuto(Inicio.AddMinutes(1), 10, _ => 1)),
                inicio,
                fim);

        // Minutos 15:00 a 15:10 (11 minutos de relógio); falta só o 15:00.
        Assert.Equal(11, medidas.MinutosPeriodo);
        Assert.Equal(10, medidas.MinutosComLeitura);
        Assert.Equal(1, medidas.MaiorBuracoMinutos);
    }

    [Theory]
    [InlineData(14, 5.0, false)]
    [InlineData(15, 5.0, true)]
    [InlineData(30, 0.0, false)] // bomba parada: zero constante não é congelado
    public void Congelado_ConstanteNaoNulo_AvisaAPartirDe15Min(
        int minutos, double valorConstante, bool avisa)
    {
        var leituras =
            MinutoAMinuto(
                Inicio,
                1440,
                i => i >= 300 && i < 300 + minutos ? valorConstante : 50 + i % 7);

        var avisos = CalcularAvisos(leituras);

        Assert.Equal(
            avisa,
            avisos.Avisos.Any(a => a.Codigo == AvisosTreinoPerfil.ValorCongelado));

        if (avisa)
        {
            Assert.Equal(minutos, Medir(leituras).MaiorCongeladoNaoNuloMinutos);
        }
    }

    [Fact]
    public void Congelado_TrechoInterrompidoPorBuraco_NaoSomaOsDoisLados()
    {
        // 10 min iguais, 1 min sem leitura, mais 10 min iguais: dois trechos
        // de 10 (o script também exige minutos seguidos).
        var leituras =
            MinutoAMinuto(Inicio, 1440, i => i >= 300 && i < 321 ? 5.0 : 50 + i % 7)
                .Where((_, i) => i != 310)
                .ToList();

        Assert.Equal(10, Medir(leituras).MaiorCongeladoNaoNuloMinutos);
        Assert.DoesNotContain(
            CalcularAvisos(leituras).Avisos,
            a => a.Codigo == AvisosTreinoPerfil.ValorCongelado);
    }

    // ------------------------------------------------------------------
    // Zeros, pontos removidos, período curto
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(99, null, null)]                                  // 9,9 %
    [InlineData(100, null, AvisosTreinoPerfil.TagComEstados)]     // 10 %
    [InlineData(500, null, AvisosTreinoPerfil.TagComEstados)]     // 50 %
    [InlineData(501, AvisosTreinoPerfil.MaioriaZeros, null)]      // 50,1 %
    public void Zeros_SobreOsPontosRecebidos(
        int zerosEm1000, string? aviso, string? informacao)
    {
        // Zeros primeiro nos minutos pares, depois nos ímpares.
        var posicoes =
            Enumerable.Range(0, 500).Select(i => 2 * i)
                .Concat(Enumerable.Range(0, 500).Select(i => 2 * i + 1))
                .Take(zerosEm1000)
                .ToHashSet();

        var leituras =
            MinutoAMinuto(Inicio, 1000, i => posicoes.Contains(i) ? 0 : 50 + i % 7);

        Assert.Equal(zerosEm1000, leituras.Count(l => l.Valor == 0));

        var (avisos, informacoes) =
            AvisosTreinoPerfil.Calcular(
                Inicio, Inicio.AddMinutes(1000), leituras,
                AvisosTreinoPerfil.MontarSeriePorMinuto(leituras),
                pontosUsados: leituras.Count,
                Candidato(50, 2), perfilAtual: null,
                0, 0, false, Padrao);

        // Só os códigos de zeros (o período de 1000 min também dá período curto).
        Assert.Equal(
            aviso is null ? Array.Empty<string>() : new[] { aviso },
            avisos
                .Select(a => a.Codigo)
                .Where(c => c == AvisosTreinoPerfil.MaioriaZeros)
                .ToArray());

        Assert.Equal(
            informacao is null ? Array.Empty<string>() : new[] { informacao },
            informacoes.Select(a => a.Codigo).ToArray());
    }

    [Theory]
    [InlineData(1297, false)] // 143 de 1440 = 9,93 %
    [InlineData(1296, true)]  // 144 de 1440 = 10 %
    public void PontosRemovidos_AvisoUnico_APartirDe10PorCento(int usados, bool avisa)
    {
        var leituras = MinutoAMinuto(Inicio, 1440, i => 50 + i % 7);

        var avisos =
            CalcularAvisos(leituras, pontosUsados: usados).Avisos;

        var codigos = avisos.Select(a => a.Codigo).ToArray();

        Assert.Equal(avisa, codigos.Contains(AvisosTreinoPerfil.PontosRemovidos));

        // Um aviso só: não há código separado de "muitos outliers".
        Assert.DoesNotContain("muitos_outliers", codigos);

        if (avisa)
        {
            var aviso = avisos.Single(a => a.Codigo == AvisosTreinoPerfil.PontosRemovidos);

            Assert.Equal(
                "Usou 1296 de 1440 pontos (10,0 % removidos pela limpeza IQR); " +
                "pode estar removendo um estado normal, por exemplo a noite.",
                aviso.Mensagem);

            Assert.Equal(10.0, aviso.Valor!.Value, 9);
            Assert.Equal(10.0, aviso.Limite);
        }
    }

    [Theory]
    [InlineData(1439, true)]
    [InlineData(1440, false)]
    public void PeriodoCurto_AbaixoDe24h(int minutos, bool avisa)
    {
        var leituras = MinutoAMinuto(Inicio, minutos, i => 50 + i % 7);

        var (avisos, _) =
            AvisosTreinoPerfil.Calcular(
                Inicio, Inicio.AddMinutes(minutos), leituras,
                AvisosTreinoPerfil.MontarSeriePorMinuto(leituras),
                leituras.Count, Candidato(50, 2), null, 0, 0, false, Padrao);

        Assert.Equal(avisa, avisos.Any(a => a.Codigo == AvisosTreinoPerfil.PeriodoCurto));
    }

    // ------------------------------------------------------------------
    // Anomalias, mudança grande, regime
    // ------------------------------------------------------------------

    [Fact]
    public void Anomalias_UmaOuMais_AvisaComDescartadasNaMensagem()
    {
        var leituras = MinutoAMinuto(Inicio, 1440, i => 50 + i % 7);

        Assert.DoesNotContain(
            CalcularAvisos(leituras).Avisos,
            a => a.Codigo == AvisosTreinoPerfil.AnomaliasNoPeriodo);

        var aviso = Assert.Single(
            CalcularAvisos(leituras, anomalias: 3, descartadas: 1).Avisos,
            a => a.Codigo == AvisosTreinoPerfil.AnomaliasNoPeriodo);

        Assert.StartsWith("3 anomalia(s)", aviso.Mensagem);
        Assert.Contains("(1 descartada(s) no feedback)", aviso.Mensagem);
        Assert.Equal(3.0, aviso.Valor);
        Assert.Equal(1.0, aviso.Limite);
    }

    [Theory]
    // média atual 100, desvio atual 10
    [InlineData(120.0, 10.0, false, null, null)]   // Δ = 2 desvios (não passa de 2)
    [InlineData(120.1, 10.0, true, 2.01, 2.0)]     // Δ > 2 desvios
    [InlineData(100.0, 5.0, false, null, null)]    // razão 0,5 (dentro)
    [InlineData(100.0, 4.9, true, 0.49, 0.5)]      // razão < 0,5
    [InlineData(100.0, 20.0, false, null, null)]   // razão 2 (dentro)
    [InlineData(100.0, 20.1, true, 2.01, 2.0)]     // razão > 2
    public void MudancaGrande_ContraOPerfilAtual(
        double mediaNova, double desvioNovo, bool avisa, double? valor, double? limite)
    {
        var aviso =
            Mudanca(Candidato(mediaNova, desvioNovo), Candidato(100, 10));

        Assert.Equal(avisa, aviso is not null);

        if (avisa)
        {
            Assert.Equal(valor!.Value, aviso!.Valor!.Value, 9);
            Assert.Equal(limite, aviso.Limite);
            Assert.EndsWith(
                "É o esperado se o perfil atual estava ruim; confira a prévia.",
                aviso.Mensagem);
        }
    }

    [Fact]
    public void MudancaGrande_SemPerfilAtual_NaoAvisa()
    {
        Assert.Null(Mudanca(Candidato(1000, 500), atual: null));
    }

    [Theory]
    [InlineData(7.0, 0.0, false)]  // nada mudou
    [InlineData(7.5, 0.0, true)]   // média mudou
    [InlineData(7.0, 0.1, true)]   // desvio deixou de ser zero
    public void MudancaGrande_DesvioAtualZero_AvisaSeAlgoMudou(
        double mediaNova, double desvioNovo, bool avisa)
    {
        var aviso =
            Mudanca(Candidato(mediaNova, desvioNovo), Candidato(7, 0));

        Assert.Equal(avisa, aviso is not null);

        if (avisa)
        {
            // Sem divisão: valor e limite nulos (JSON não aceita infinito).
            Assert.Null(aviso!.Valor);
            Assert.Null(aviso.Limite);
            Assert.Contains("desvio zero", aviso.Mensagem);
        }
    }

    [Fact]
    public void RegimeAtivo_ViraInformacao()
    {
        var leituras = MinutoAMinuto(Inicio, 1440, i => 50 + i % 7);

        Assert.Empty(CalcularAvisos(leituras).Informacoes);

        var informacao = Assert.Single(
            CalcularAvisos(leituras, regimeAtivo: true).Informacoes);

        Assert.Equal(AvisosTreinoPerfil.RegimeAtivo, informacao.Codigo);
        Assert.Null(informacao.Valor);
    }

    [Fact]
    public void TodosOsAvisos_NaOrdemDaTabelaDoPlano()
    {
        // 6 h, metade zeros, um trecho congelado, um buraco, 30 % removidos,
        // anomalias e mudança grande.
        var leituras =
            MinutoAMinuto(
                Inicio,
                360,
                i => i < 190 ? 0 : i < 220 ? 5 : 50 + i % 7)
                .Where((_, i) => i < 300 || i >= 320)
                .ToList();

        var (avisos, informacoes) =
            AvisosTreinoPerfil.Calcular(
                Inicio, Inicio.AddMinutes(360), leituras,
                AvisosTreinoPerfil.MontarSeriePorMinuto(leituras),
                pontosUsados: (int)(leituras.Count * 0.7),
                Candidato(30, 30), Candidato(50, 2),
                anomaliasNoPeriodo: 1, anomaliasDescartadas: 0,
                regimeAtivo: true, Padrao);

        Assert.Equal(
            new[]
            {
                AvisosTreinoPerfil.PeriodoCurto,
                AvisosTreinoPerfil.Buraco,
                AvisosTreinoPerfil.MaioriaZeros,
                AvisosTreinoPerfil.ValorCongelado,
                AvisosTreinoPerfil.PontosRemovidos,
                AvisosTreinoPerfil.AnomaliasNoPeriodo,
                AvisosTreinoPerfil.MudancaGrande
            },
            avisos.Select(a => a.Codigo).ToArray());

        Assert.Equal(
            new[] { AvisosTreinoPerfil.RegimeAtivo },
            informacoes.Select(a => a.Codigo).ToArray());

        // Tudo serializável no JSON padrão (sem infinito nem NaN).
        JsonSerializer.Serialize(avisos);
    }

    // ------------------------------------------------------------------
    // Pela simulação (serviço e controller)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Simular_SemBloqueio_DevolveSerieDe1440Minutos_E_SemAvisosNumaSerieLimpa()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: true);

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        Assert.Empty(resultado.Bloqueios);
        Assert.Equal(1440, resultado.Serie.Count);
        Assert.Equal(Inicio, resultado.Serie[0].DataHora);
        Assert.Equal(Fim.AddMinutes(-1), resultado.Serie[^1].DataHora);
        Assert.Empty(resultado.Avisos);
        Assert.Empty(resultado.Informacoes);

        // Os avisos não gravam nem rastreiam nada.
        Assert.Empty(ambiente.Contexto.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Simular_ComBloqueio_SoBloqueios_SemSerieNemAvisos()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        // 719 pontos, com zeros (que dariam aviso) e uma anomalia no período.
        ambiente.Historico.AdicionarLeituras(MinutoAMinuto(Inicio, 719, _ => 0));
        ambiente.Contexto.AnomaliasDetectadas.Add(Anomalia(Inicio.AddMinutes(10)));
        await ambiente.Contexto.SaveChangesAsync();

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        Assert.Single(resultado.Bloqueios);
        Assert.Empty(resultado.Serie);
        Assert.Empty(resultado.Avisos);
        Assert.Empty(resultado.Informacoes);
    }

    [Fact]
    public async Task Simular_ContaAnomaliasDaTagNoPeriodo_ComEhAnomalia_InicioFimExclusivo()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        ambiente.Contexto.AnomaliasDetectadas.AddRange(
            // Contam: no período, EhAnomalia = true (uma descartada, uma confirmada).
            Anomalia(Inicio),
            Anomalia(Inicio.AddHours(5), status: StatusAnomalia.Descartada),
            Anomalia(Fim.AddTicks(-1), status: StatusAnomalia.Confirmada),
            // Não contam.
            Anomalia(Inicio.AddHours(1), ehAnomalia: false),
            Anomalia(Inicio.AddTicks(-1)),
            Anomalia(Fim),
            Anomalia(Inicio.AddHours(2), tag: "TAG25"),
            Anomalia(Inicio.AddHours(2), cliente: "PK7"));

        await ambiente.Contexto.SaveChangesAsync();
        ambiente.Contexto.ChangeTracker.Clear();

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        var aviso = Assert.Single(
            resultado.Avisos,
            a => a.Codigo == AvisosTreinoPerfil.AnomaliasNoPeriodo);

        Assert.Equal(3.0, aviso.Valor);
        Assert.Contains("(1 descartada(s) no feedback)", aviso.Mensagem);
        Assert.Empty(ambiente.Contexto.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Simular_RegimeDaTag_SoInformaQuandoAtivo(bool ativo, bool informa)
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        ambiente.Contexto.TagsRegimesOperacionaisIa.Add(
            new TagRegimeOperacionalIa
            {
                ClienteId = Cliente,
                TagName = Tag,
                TagRegime = "TAG42",
                Ativo = ativo
            });

        await ambiente.Contexto.SaveChangesAsync();

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        Assert.Equal(
            informa,
            resultado.Informacoes.Any(i => i.Codigo == AvisosTreinoPerfil.RegimeAtivo));
    }

    [Fact]
    public async Task Simular_MudancaGrande_ContraOPerfilDoBanco()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        // Perfil existente: média 42,5 e desvio 3,25; a série falsa tem
        // média ~51, então Δmédia > 2 desvios.
        ambiente.Contexto.PerfisIa.Add(PerfilExistente());
        await ambiente.Contexto.SaveChangesAsync();

        var resultado =
            ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        var aviso = Assert.Single(
            resultado.Avisos,
            a => a.Codigo == AvisosTreinoPerfil.MudancaGrande);

        Assert.Equal(
            Math.Abs(resultado.Candidato!.Media - 42.5) / 3.25,
            aviso.Valor!.Value,
            9);
    }

    [Fact]
    public async Task Simular_AvisosNaoMudamOCandidatoNemOCarimbo_GravarContinuaIgualAoSimulado()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var simulacao =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Inicio, Fim, DateTime.Now);

        Assert.Equal(PerfilTagService.CarimboSemPerfil, simulacao.CarimboPerfilAtual);

        var gravacao =
            ambiente.Servico.GravarPerfilSimulado(
                Cliente, Tag, Guid.Parse(simulacao.SimulacaoId!));

        Assert.Equal(GravacaoPerfilSimuladoStatus.Gravado, gravacao.Status);
        Assert.Equal(simulacao.Candidato!.Media, gravacao.Perfil!.Media);
        Assert.Equal(simulacao.Candidato.DesvioPadrao, gravacao.Perfil.DesvioPadrao);
        Assert.Equal(
            simulacao.Candidato.VariacaoMinimaRelevante,
            gravacao.Perfil.VariacaoMinimaRelevante);
    }

    [Fact]
    public async Task Controller_200_TrazAvisosInformacoesESerie()
    {
        await using var ambiente = await Ambiente.CriarAsync();

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);
        ambiente.Contexto.AnomaliasDetectadas.Add(Anomalia(Inicio.AddHours(3)));
        await ambiente.Contexto.SaveChangesAsync();

        var controller =
            new PerfilTagController(ambiente.Servico, ambiente.Contexto);

        var resposta =
            Assert.IsType<OkObjectResult>(
                controller.TreinarPerfil(
                    new TreinarPerfilRequest
                    {
                        ClienteId = Cliente,
                        TagName = Tag,
                        Inicio = Inicio,
                        Fim = Fim
                    }));

        var json =
            JsonSerializer.SerializeToElement(
                resposta.Value,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

        var aviso = json.GetProperty("avisos")[0];
        Assert.Equal(AvisosTreinoPerfil.AnomaliasNoPeriodo, aviso.GetProperty("codigo").GetString());
        Assert.Equal(1.0, aviso.GetProperty("valor").GetDouble());
        Assert.Equal(1.0, aviso.GetProperty("limite").GetDouble());
        Assert.Equal(0, json.GetProperty("informacoes").GetArrayLength());
        Assert.Equal(1440, json.GetProperty("serie").GetArrayLength());
        Assert.True(json.GetProperty("serie")[0].TryGetProperty("dataHora", out _));
    }

    // ------------------------------------------------------------------
    // Limites por cliente
    // ------------------------------------------------------------------

    [Fact]
    public void LimitesPorCliente_CadaCampoSobrescreveSoEle()
    {
        var camposGlobais =
            typeof(TreinoPerfilLimites)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .OrderBy(p => p.Name)
                .ToArray();

        var camposCliente =
            typeof(TreinoPerfilLimitesCliente)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .OrderBy(p => p.Name)
                .ToArray();

        // Todo campo do global existe, anulável, no do cliente, e vice-versa.
        Assert.Equal(
            camposGlobais.Select(p => (p.Name, p.PropertyType)),
            camposCliente.Select(p => (p.Name, Nullable.GetUnderlyingType(p.PropertyType)!)));

        Assert.Equal(13, camposGlobais.Length);

        foreach (var campo in camposCliente)
        {
            var doCliente = new TreinoPerfilLimitesCliente();
            var tipo = Nullable.GetUnderlyingType(campo.PropertyType)!;

            campo.SetValue(doCliente, Convert.ChangeType(123, tipo));

            var opcoes = new TreinoPerfilOptions();
            opcoes.LimitesPorCliente["PK2"] = doCliente;

            var efetivos = opcoes.LimitesDoCliente("PK2");

            foreach (var global in camposGlobais)
            {
                var esperado =
                    global.Name == campo.Name
                        ? Convert.ChangeType(123, tipo)
                        : global.GetValue(Padrao);

                Assert.Equal(esperado, global.GetValue(efetivos));
            }

            // O padrão global não muda.
            foreach (var global in camposGlobais)
            {
                Assert.Equal(global.GetValue(Padrao), global.GetValue(opcoes.Limites));
            }
        }
    }

    [Fact]
    public void LimitesPorCliente_ChaveSemCaixaNemEspacos_OutroClienteFicaNoGlobal()
    {
        var opcoes = new TreinoPerfilOptions();
        opcoes.Limites.ZerosMaximoPercentual = 40;
        opcoes.LimitesPorCliente[" pk2 "] =
            new TreinoPerfilLimitesCliente { PontosMinimos = 100 };

        var pk2 = opcoes.LimitesDoCliente("PK2");
        var pk7 = opcoes.LimitesDoCliente("PK7");

        Assert.Equal(100, pk2.PontosMinimos);
        Assert.Equal(40, pk2.ZerosMaximoPercentual); // do global configurado
        Assert.Equal(720, pk7.PontosMinimos);
        Assert.Equal(40, pk7.ZerosMaximoPercentual);
    }

    [Fact]
    public void LimitesPorCliente_LidoDaConfiguracao_CampoACampo()
    {
        var configuracao =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["TreinoPerfil:Limites:BuracoMaximoMinutos"] = "20",
                        ["TreinoPerfil:LimitesPorCliente:PK2:PontosMinimos"] = "1000",
                        ["TreinoPerfil:LimitesPorCliente:PK2:RazaoDesvioMinima"] = "0.25"
                    })
                .Build();

        var services = new ServiceCollection();
        services.Configure<TreinoPerfilOptions>(
            configuracao.GetSection(TreinoPerfilOptions.SectionName));

        using var provider = services.BuildServiceProvider();

        var opcoes =
            provider.GetRequiredService<IOptions<TreinoPerfilOptions>>().Value;

        var pk2 = opcoes.LimitesDoCliente("PK2");

        Assert.Equal(1000, pk2.PontosMinimos);
        Assert.Equal(0.25, pk2.RazaoDesvioMinima);
        Assert.Equal(20, pk2.BuracoMaximoMinutos);  // global da configuração
        Assert.Equal(7, pk2.DuracaoMaximaDias);     // padrão da classe
        Assert.Equal(15, opcoes.SimulacaoValidadeMinutos);

        var outro = opcoes.LimitesDoCliente("PK7");
        Assert.Equal(720, outro.PontosMinimos);
        Assert.Equal(20, outro.BuracoMaximoMinutos);
    }

    [Fact]
    public async Task LimitesPorCliente_BloqueiosDoD2aPassamAValerPorCliente()
    {
        var opcoes = new TreinoPerfilOptions();
        opcoes.LimitesPorCliente["PK2"] =
            new TreinoPerfilLimitesCliente { PontosMinimos = 2000, DuracaoMaximaDias = 2 };

        await using var ambiente =
            await Ambiente.CriarAsync(opcoesCompletas: opcoes);

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        // PK2: 1440 pontos < 2000 → bloqueio.
        var pk2 =
            ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        Assert.Equal(new[] { "O período tem 1440 pontos; o mínimo é 2000." }, pk2.Bloqueios);

        // PK2: 3 dias > 2 → bloqueio antes de buscar.
        var chamadasAntes = ambiente.Historico.Chamadas;

        var pk2Longo =
            ambiente.Servico.SimularPerfilPorPeriodo(
                Cliente, Tag, Fim.AddDays(-3), Fim, Agora);

        Assert.Equal(new[] { "O período não pode passar de 2 dias." }, pk2Longo.Bloqueios);
        Assert.Equal(chamadasAntes, ambiente.Historico.Chamadas);

        // Outro cliente: padrão global (720 pontos), sem bloqueio.
        var pk7 =
            ambiente.Servico.SimularPerfilPorPeriodo("PK7", Tag, Inicio, Fim, Agora);

        Assert.Empty(pk7.Bloqueios);
    }

    [Fact]
    public async Task LimitesPorCliente_AvisosUsamOLimiteDoCliente()
    {
        var opcoes = new TreinoPerfilOptions();
        opcoes.LimitesPorCliente["PK2"] =
            new TreinoPerfilLimitesCliente { DuracaoMinimaHoras = 48 };

        await using var ambiente =
            await Ambiente.CriarAsync(opcoesCompletas: opcoes);

        ambiente.Historico.AdicionarSerie(Inicio, Fim, incluirFim: false);

        var pk2 =
            ambiente.Servico.SimularPerfilPorPeriodo(Cliente, Tag, Inicio, Fim, Agora);

        var aviso = Assert.Single(pk2.Avisos);
        Assert.Equal(AvisosTreinoPerfil.PeriodoCurto, aviso.Codigo);
        Assert.Equal(48.0, aviso.Limite);

        var pk7 =
            ambiente.Servico.SimularPerfilPorPeriodo("PK7", Tag, Inicio, Fim, Agora);

        Assert.Empty(pk7.Avisos);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static LeituraBruta L(DateTime dataHora, double valor) =>
        new() { DataHora = dataHora, Valor = (float)valor };

    private static List<LeituraBruta> MinutoAMinuto(
        DateTime inicio, int minutos, Func<int, double> valor) =>
        Enumerable.Range(0, minutos)
            .Select(i => L(inicio.AddMinutes(i), valor(i)))
            .ToList();

    private static MedidasTempoSerie Medir(IEnumerable<LeituraBruta> leituras) =>
        AvisosTreinoPerfil.MedirTempo(
            AvisosTreinoPerfil.MontarSeriePorMinuto(leituras), Inicio, Fim);

    private static (List<AvisoTreinoPerfil> Avisos, List<AvisoTreinoPerfil> Informacoes)
        CalcularAvisos(
            List<LeituraBruta> leituras,
            int? pontosUsados = null,
            int anomalias = 0,
            int descartadas = 0,
            bool regimeAtivo = false) =>
        AvisosTreinoPerfil.Calcular(
            Inicio, Fim, leituras,
            AvisosTreinoPerfil.MontarSeriePorMinuto(leituras),
            pontosUsados ?? leituras.Count,
            Candidato(50, 2), perfilAtual: null,
            anomalias, descartadas, regimeAtivo, Padrao);

    private static AvisoTreinoPerfil? Mudanca(TagPerfilIa candidato, TagPerfilIa? atual)
    {
        var leituras = MinutoAMinuto(Inicio, 1440, i => 50 + i % 7);

        return AvisosTreinoPerfil.Calcular(
                Inicio, Fim, leituras,
                AvisosTreinoPerfil.MontarSeriePorMinuto(leituras),
                leituras.Count, candidato, atual, 0, 0, false, Padrao)
            .Avisos
            .SingleOrDefault(a => a.Codigo == AvisosTreinoPerfil.MudancaGrande);
    }

    private static TagPerfilIa Candidato(double media, double desvio) =>
        new() { ClienteId = Cliente, TagName = Tag, Media = media, DesvioPadrao = desvio };

    private static AnomaliaDetectada Anomalia(
        DateTime dataDeteccao,
        bool ehAnomalia = true,
        StatusAnomalia status = StatusAnomalia.Pendente,
        string tag = Tag,
        string cliente = Cliente) =>
        new()
        {
            ClienteId = cliente,
            TagName = tag,
            EhAnomalia = ehAnomalia,
            Status = status,
            DataDeteccao = dataDeteccao
        };
}
