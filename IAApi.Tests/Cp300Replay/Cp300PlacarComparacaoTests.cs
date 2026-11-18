using IAApi.Cp300OfflineReplay;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 27.2: subcomando placar-comparar (regra da decisao 9 por tag,
/// falsos por estado) e as duas informacoes novas do placar (deteccao por tag
/// e minutos dos falsos). Mesma fixture dos testes do placar: gabarito e
/// replays sinteticos, 180 min, mapa minimo. Offline: so arquivos temporarios.
///
/// Falha 10 (Desbalanceamento) no slot A, alvo 1: afeta so TAG29 (B-01 vibracao).
/// </summary>
public sealed partial class Cp300PlacarTests
{
    [Fact]
    public void Placar_DeteccaoPorTag_EMinutosDosFalsosFora()
    {
        var g = new Gabarito();
        // Obstrucao com alvo B-01: afeta TAG27 (corrente), TAG28 e TAG30 (a outra bomba).
        g.Falha("A", codigo: 2, alvo: 1, inicio: 60, fim: 89);
        var alarmes = new Alarmes()
            .Add("TAG27", Range(62, 80))
            .Add("TAG28", Range(65, 80))
            .Add("TAG30", 70, 71)          // sequencia curta: nao detecta
            .Add("TAG22", 10, 130, 131);   // falsos fora

        var r = Run(g, alarmes);

        var e = Assert.Single(r.Eventos);
        Assert.Equal(["TAG27"], e.TagsDeteccao);
        Assert.Equal(2, e.DeteccaoPorTag.Count);
        Assert.Equal(T0.AddMinutes(62), e.DeteccaoPorTag["TAG27"]);
        Assert.Equal(T0.AddMinutes(65), e.DeteccaoPorTag["TAG28"]);
        Assert.Equal([T0.AddMinutes(10), T0.AddMinutes(130), T0.AddMinutes(131)],
            r.PorTag.Single(t => t.Tag == "TAG22").MinutosFalsosFora);
        Assert.Empty(r.PorTag.Single(t => t.Tag == "TAG27").MinutosFalsosFora);
    }

    [Fact]
    public void Comparar_DeteccaoPerdida_RecusaATag_SemFalsos_AceitaAsOutras()
    {
        var g = Desbalanceamento();
        var resultado = Comparar(g, ("janela", "banco", new Alarmes().Add("TAG29", Range(64, 89))),
            ("janela", "cand", new Alarmes().Add("TAG29", 64, 65)));   // 2 min < D: nao detecta

        var tag29 = Regra(resultado, "cand", "TAG29");
        Assert.False(tag29.Aceita);
        Assert.Equal(["janela A 10 01/01 01:00"], tag29.Perdidas);
        Assert.Contains("perdeu 1 deteccao", tag29.Motivos.Single());
        Assert.Null(tag29.MaiorAtrasoExtra);
        var tag22 = Regra(resultado, "cand", "TAG22");
        Assert.True(tag22.Aceita);
        Assert.Equal(0, tag22.FalsosBase);
        Assert.Equal(0, tag22.FalsosCandidato);
    }

    [Fact]
    public void Comparar_AtrasoDeDoisMinutosAceita_TresRecusa_EGanhoSoInforma()
    {
        var g = Desbalanceamento();
        var resultado = Comparar(g,
            ("janela", "banco", new Alarmes().Add("TAG29", Range(64, 89))),
            ("janela", "mais2", new Alarmes().Add("TAG29", Range(66, 89))),
            ("janela", "mais3", new Alarmes().Add("TAG29", Range(67, 89))));

        Assert.Equal(["banco", "mais2", "mais3"], resultado.Perfis);
        var mais2 = Regra(resultado, "mais2", "TAG29");
        Assert.True(mais2.Aceita);
        Assert.Equal(2, mais2.MaiorAtrasoExtra);
        var mais3 = Regra(resultado, "mais3", "TAG29");
        Assert.False(mais3.Aceita);
        Assert.Equal(["janela A 10 01/01 01:00 (+3 min)"], mais3.AtrasosAcima);

        // Ganho: o candidato detecta onde a base nao detectava; aceita e so informa.
        var ganho = Comparar(g, ("janela", "banco", new Alarmes()),
            ("janela", "cand", new Alarmes().Add("TAG29", Range(64, 89))));
        var tag29 = Regra(ganho, "cand", "TAG29");
        Assert.True(tag29.Aceita);
        Assert.Single(tag29.Ganhas);
    }

    [Fact]
    public void Comparar_FalsosAteDezPorCentoAcima_Aceita_AcimaRecusa_ComBaseZeroNenhumAMais()
    {
        var g = Desbalanceamento();
        var resultado = Comparar(g,
            ("janela", "banco", new Alarmes().Add("TAG28", Range(100, 119))),                    // 20 falsos
            ("janela", "dez", new Alarmes().Add("TAG28", Range(100, 121))),                      // 22 = +10 %
            ("janela", "onze", new Alarmes().Add("TAG28", Range(100, 122)).Add("TAG22", 150)));  // 23 e base 0 -> 1

        var dez = Regra(resultado, "dez", "TAG28");
        Assert.True(dez.Aceita);
        Assert.Equal(10, dez.VariacaoPercentual!.Value, 6);
        var onze = Regra(resultado, "onze", "TAG28");
        Assert.False(onze.Aceita);
        Assert.False(onze.FalsosOk);
        Assert.Contains("falsos fora 23 contra 20 da base", onze.Motivos.Single());
        var baseZero = Regra(resultado, "onze", "TAG22");
        Assert.False(baseZero.Aceita);
        Assert.Null(baseZero.VariacaoPercentual);
    }

    [Fact]
    public void Comparar_SomaAsJanelas_ERegraDaNoiteSoNaJanelaDaNoite()
    {
        var g = Desbalanceamento();
        // TAG25 faz o papel da TAG24 (a fixture nao tem TAG24).
        var resultado = CompararCom(g, noite: ("TAG25", "madrugada"), rodadas:
        [
            ("madrugada", "banco", new Alarmes().Add("TAG25", Range(100, 104))),   // 5
            ("dia", "banco", new Alarmes().Add("TAG25", Range(100, 119))),         // 20
            ("madrugada", "pior", new Alarmes().Add("TAG25", Range(100, 105))),    // 6: noite piora
            ("dia", "pior", new Alarmes()),                                        // total 6 < 25
            ("madrugada", "igual", new Alarmes().Add("TAG25", Range(100, 104))),
            ("dia", "igual", new Alarmes().Add("TAG25", Range(100, 119)))
        ]);

        Assert.Equal(["madrugada", "dia"], resultado.Janelas);
        var pior = Regra(resultado, "pior", "TAG25");
        Assert.Equal(25, pior.FalsosBase);
        Assert.Equal(6, pior.FalsosCandidato);
        Assert.True(pior.FalsosOk);
        Assert.False(pior.NoiteOk);
        Assert.False(pior.Aceita);
        Assert.Contains("TAG25 na janela madrugada piorou: 6 falsos contra 5", pior.Motivos.Single());
        Assert.True(Regra(resultado, "igual", "TAG25").Aceita);
        Assert.Null(Regra(resultado, "pior", "TAG22").NoiteOk);   // a regra da noite e so da TAG25
    }

    [Fact]
    public void Comparar_FalsosPorValorDaTagDeEstado_ComSemEstado()
    {
        var g = Desbalanceamento();
        for (var m = 0; m < Minutos; m++)
            g.Set("TAG43", m, m < 90 ? 2 : 0);
        g.Remove(["TAG43"], 150, 179);   // sem leitura: sem_estado depois de 2 min
        var resultado = CompararCom(g, estado: ("TAG43", ["TAG28", "TAG30"]), rodadas:
        [
            ("janela", "banco", new Alarmes().Add("TAG28", 10, 11, 100, 101, 102, 151, 160)),
            ("janela", "cand", new Alarmes())
        ]);

        var banco = resultado.Estados.Where(x => x.Perfil == "banco" && x.Tag == "TAG28")
            .ToDictionary(x => x.Estado, x => x.FalsosFora);
        // 151 fica a 2 min da ultima leitura (149): ainda vale o estado 0.
        Assert.Equal(new Dictionary<string, int> { ["0"] = 4, ["2"] = 2, ["sem_estado"] = 1 }, banco);
        Assert.DoesNotContain(resultado.Estados, x => x.Perfil == "cand");
        var md = Cp300PlacarComparacaoRelatorio.Markdown(resultado);
        Assert.Contains("| banco | TAG28 | 0=4 2=2 sem_estado=1 |", md);
        Assert.Contains("| cand | TAG30 | nenhum |", md);
    }

    public static TheoryData<string, string> CasosDeRecusaDaComparacao() => new()
    {
        { "base-ausente", "nao aparece nas rodadas" },
        { "so-a-base", "ao menos um conjunto alem da base" },
        { "falta-rodada", "Falta a rodada b:cand" },
        { "rodada-repetida", "Rodada repetida: a:cand" },
        { "nome-com-dois-pontos", "Nome de janela ou de perfil invalido" },
        { "replay-inexistente", "Replay nao encontrado" },
        { "estado-sem-tags", "--estado exige" },
        { "nenhuma-rodada", "Informe as rodadas" }
    };

    [Theory]
    [MemberData(nameof(CasosDeRecusaDaComparacao))]
    public void Comparar_Recusas(string caso, string mensagem)
    {
        var g = Desbalanceamento();
        var gabarito = Path.Combine(_root, $"gabarito_{caso}.csv");
        g.Write(gabarito);
        var replay = EscreverReplay(new Alarmes());
        Cp300Rodada R(string j, string p, string? csv = null) => new(j, p, csv ?? replay);
        IReadOnlyList<Cp300Rodada> rodadas = caso switch
        {
            "base-ausente" => [R("a", "x"), R("a", "y")],
            "so-a-base" => [R("a", "banco")],
            "falta-rodada" => [R("a", "banco"), R("a", "cand"), R("b", "banco")],
            "rodada-repetida" => [R("a", "banco"), R("a", "cand"), R("a", "cand")],
            "nome-com-dois-pontos" => [R("a:b", "banco"), R("a:b", "cand")],
            "replay-inexistente" => [R("a", "banco"), R("a", "cand", Path.Combine(_root, "nao-existe.csv"))],
            "nenhuma-rodada" => [],
            _ => [R("a", "banco"), R("a", "cand")]
        };

        var ex = Assert.Throws<ArgumentException>(() => Cp300PlacarComparacao.Calcular(new Cp300PlacarComparacaoOptions
        {
            CsvGabarito = gabarito, Base = "banco", Rodadas = rodadas, MapaPath = EscreverMapa(),
            TagEstado = caso == "estado-sem-tags" ? "TAG43" : null
        }));
        Assert.Contains(mensagem, ex.Message);
    }

    [Fact]
    public void Comparar_RodadasNaoComparaveis_Recusa()
    {
        var g = Desbalanceamento();
        var alarmes = new Alarmes();
        alarmes.Erros.Add(("TAG22", 5));   // um minuto a menos avaliado no candidato

        var ex = Assert.Throws<InvalidDataException>(() =>
            Comparar(g, ("janela", "banco", new Alarmes()), ("janela", "cand", alarmes)));

        Assert.Contains("Janela janela: a rodada 'cand' nao e comparavel com a base (minutos avaliados diferentes", ex.Message);
    }

    [Theory]
    [InlineData(@"preset1:banco=C:\Pasta Com Espaco\r.csv", "preset1", "banco", @"C:\Pasta Com Espaco\r.csv")]
    [InlineData(@"madrugada:cand1215=dados\27_2\m.csv", "madrugada", "cand1215", @"dados\27_2\m.csv")]
    public void ParseRodada_CaminhoPodeTerDoisPontos(string texto, string janela, string perfil, string csv)
    {
        Assert.Equal(new Cp300Rodada(janela, perfil, csv), Cp300PlacarComparacao.ParseRodada(texto));
    }

    [Theory]
    [InlineData("sem-igual")]
    [InlineData("semdoispontos=x.csv")]
    public void ParseRodada_FormatoInvalido_Recusa(string texto)
    {
        Assert.Throws<ArgumentException>(() => Cp300PlacarComparacao.ParseRodada(texto));
    }

    [Fact]
    public void Comparar_GravaMarkdownECsvs()
    {
        var g = Desbalanceamento();
        for (var m = 0; m < Minutos; m++)
            g.Set("TAG43", m, 2);
        var resultado = CompararCom(g, estado: ("TAG43", ["TAG28"]), rodadas:
        [
            ("janela", "banco", new Alarmes().Add("TAG29", Range(64, 89)).Add("TAG28", 5)),
            ("janela", "cand", new Alarmes().Add("TAG29", 64, 65))
        ]);

        var arquivos = Cp300PlacarComparacaoRelatorio.Gravar(resultado, Path.Combine(_root, "saida", "comparacao"));

        Assert.Equal(["comparacao.md", "comparacao_regra.csv", "comparacao_por_tag.csv", "comparacao_eventos.csv", "comparacao_estado.csv"],
            arquivos.Select(a => Path.GetFileName(a)).ToArray());
        var md = File.ReadAllText(arquivos[0]);
        Assert.Contains("## Regra por tag: `cand` contra `banco`", md);
        Assert.Contains("**Aceitas:** TAG22, TAG25, TAG27, TAG28, TAG30 | **recusadas:** TAG29", md);
        Assert.Contains("- **TAG29:** perdeu 1 deteccao(oes): janela A 10 01/01 01:00", md);
        Assert.Contains("| janela | A 10 01/01 01:00–01:29 | Desbalanceamento | 01:04 (+4) TAG29 | não |", md);
        var regra = File.ReadAllLines(arquivos[1]);
        Assert.Equal(1 + TagsReplay.Length, regra.Length);
        Assert.StartsWith("candidato,tag,falsos_base,falsos_candidato", regra[0].TrimStart('\uFEFF'));
        Assert.Contains("cand,TAG28,1,0,-100,1,,,,,,,,1,", regra);
        var eventos = File.ReadAllLines(arquivos[3]);
        Assert.Contains(eventos, l => l.StartsWith("janela,A,10,Desbalanceamento,2026-01-01T01:00,2026-01-01T01:29,banco,1,2026-01-01T01:04,4,TAG29,TAG29=01:04"));
        Assert.Equal(["janela,perfil,tag,estado,falsos_fora", "janela,banco,TAG28,2,1"],
            File.ReadAllLines(arquivos[4]).Select(l => l.TrimStart('\uFEFF')).ToArray());
    }

    // --- Auxiliares -----------------------------------------------------

    private static Gabarito Desbalanceamento()
    {
        var g = new Gabarito();
        g.Falha("A", codigo: 10, alvo: 1, inicio: 60, fim: 89);
        return g;
    }

    private static Cp300RegraTag Regra(Cp300PlacarComparacaoResultado r, string candidato, string tag) =>
        r.Regras.Single(x => x.Candidato == candidato && x.Tag == tag);

    private string EscreverMapa()
    {
        var mapa = Path.Combine(_root, "mapa.json");
        File.WriteAllText(mapa, MapaTeste);
        return mapa;
    }

    private string EscreverReplay(Alarmes alarmes)
    {
        var path = Path.Combine(_root, $"replay_{Guid.NewGuid():N}.csv");
        alarmes.Write(path);
        return path;
    }

    private Cp300PlacarComparacaoResultado Comparar(Gabarito g, params (string Janela, string Perfil, Alarmes Alarmes)[] rodadas) =>
        CompararCom(g, rodadas: rodadas);

    private Cp300PlacarComparacaoResultado CompararCom(
        Gabarito g, (string Janela, string Perfil, Alarmes Alarmes)[] rodadas,
        (string Tag, string Janela)? noite = null, (string Tag, string[] Tags)? estado = null)
    {
        var gabarito = Path.Combine(_root, $"gabarito_{Guid.NewGuid():N}.csv");
        g.Write(gabarito);
        return Cp300PlacarComparacao.Calcular(new Cp300PlacarComparacaoOptions
        {
            CsvGabarito = gabarito,
            Base = "banco",
            Rodadas = rodadas.Select(r => new Cp300Rodada(r.Janela, r.Perfil, EscreverReplay(r.Alarmes))).ToList(),
            MapaPath = EscreverMapa(),
            NoiteTag = noite?.Tag ?? "TAG24",
            NoiteJanela = noite?.Janela ?? "madrugada",
            TagEstado = estado?.Tag,
            TagsPorEstado = estado?.Tags ?? []
        });
    }
}
