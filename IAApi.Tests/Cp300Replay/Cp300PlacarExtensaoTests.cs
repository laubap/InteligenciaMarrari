using IAApi.Cp300OfflineReplay;

namespace IAApi.Tests.Cp300OfflineReplayTool;

/// <summary>
/// BACKLOG 43 (A3): estado das bombas no mapa do placar ("estado", token
/// ALVO.estado) e extensao do evento ("estendeEnquanto"). So arquivos
/// temporarios; nao executa o replay nem acessa nada externo.
///
/// No mapa de teste, o estado da B-01 e a TAG22 e o da B-02 e a TAG25 (tags
/// do replay sintetico); o codigo 1 estende enquanto o estado do alvo = 4.
/// </summary>
public sealed partial class Cp300PlacarTests
{
    private const string MapaExtensao = """
        {
          "tagBombaPrincipal": "TAG44",
          "tagAnomaliaAtiva": "TAG73",
          "slots": [
            { "nome": "A", "codigo": "TAG61", "alvo": "TAG62", "severidade": "TAG63", "fase": "TAG64" },
            { "nome": "B", "codigo": "TAG65", "alvo": "TAG66", "severidade": "TAG67", "fase": "TAG68" }
          ],
          "bombas": {
            "1": { "nome": "B-01", "estado": "TAG22", "corrente": "TAG27" },
            "2": { "nome": "B-02", "estado": "TAG25", "corrente": "TAG28" }
          },
          "falhas": {
            "1":  { "nome": "Parada", "tags": [ "ALVO.corrente", "OUTRA.corrente", "ALVO.estado" ],
                    "estendeEnquanto": { "tag": "ALVO.estado", "valor": 4 } },
            "10": { "nome": "Desbalanceamento", "tags": [ "ALVO.corrente" ] }
          }
        }
        """;

    [Fact]
    public void Extensao_EventoVaiAteOEstadoSair_AlarmesDoEstadoAtribuidos_NaoFalsos()
    {
        var g = GabaritoParada(alvo: 1, estadoAte: 79);
        // Estado da B-01 em alarme durante toda a Falha; corrente com 6 min depois do slot.
        var alarmes = new Alarmes().Add("TAG22", Range(60, 79)).Add("TAG27", Range(70, 75));

        var com = RunExtensao(g, alarmes);
        var e = Assert.Single(com.Eventos);
        Assert.Equal(T0.AddMinutes(79), e.Fim);
        Assert.Equal(T0.AddMinutes(64), e.FimGabarito);
        Assert.True(e.Detectado);
        Assert.Equal(0, e.AtrasoMinutos);
        Assert.Equal(["TAG22"], e.TagsDeteccao);
        Assert.Equal(20, e.DuracaoDeteccao);
        Assert.Equal(26, e.MinutosTagAtribuidos);
        Assert.Equal(0, com.AlarmesFalsosFora);
        Assert.Equal(20, com.MinutosComFalha);
        Assert.Contains(e.Observacoes, o => o.Contains("estendido ate 01:19 enquanto TAG22 = 4") && o.Contains("+15 min"));
        Assert.Equal(Severidade(64), e.SeveridadeMaxima); // severidade so do slot

        var sem = RunExtensao(g, alarmes, semExtensao: true);
        var s = Assert.Single(sem.Eventos);
        Assert.Equal(T0.AddMinutes(64), s.Fim);
        Assert.Equal(T0.AddMinutes(64), s.FimGabarito);
        Assert.True(s.Detectado);
        Assert.Equal(0, s.AtrasoMinutos);
        Assert.Equal(5, s.DuracaoDeteccao);
        Assert.Equal(5, s.MinutosTagAtribuidos);
        Assert.Equal(15 + 6, sem.AlarmesFalsosFora);
        Assert.Equal(5, sem.MinutosComFalha);
        Assert.DoesNotContain(s.Observacoes, o => o.Contains("estendido"));
    }

    [Fact]
    public void Extensao_CondicaoFalsaNoFimDoSlot_NaoEstende()
    {
        var g = GabaritoParada(alvo: 1, estadoAte: 62);

        var e = Assert.Single(RunExtensao(g, new Alarmes()).Eventos);

        Assert.Equal(T0.AddMinutes(64), e.Fim);
        Assert.Equal(T0.AddMinutes(64), e.FimGabarito);
        Assert.DoesNotContain(e.Observacoes, o => o.Contains("estend"));
    }

    [Fact]
    public void Extensao_ParaNoBuracoAcimaDaTolerancia()
    {
        var g = GabaritoParada(alvo: 1, estadoAte: 79);
        g.Remove(["TAG22"], 70, 72); // 3 min sem leitura do estado

        var e = Assert.Single(RunExtensao(g, new Alarmes()).Eventos);

        Assert.Equal(T0.AddMinutes(69), e.Fim);
    }

    [Fact]
    public void Extensao_AlvoZero_UsaOEstadoDaPrincipal()
    {
        var g = GabaritoParada(alvo: 0, estadoAte: 64, principal: 2);
        for (var m = 60; m <= 74; m++)
            g.Set("TAG25", m, 4); // B-02 (principal) em Falha ate 01:14

        var e = Assert.Single(RunExtensao(g, new Alarmes()).Eventos);

        Assert.Equal("principal = B-02", e.AlvoDescricao);
        Assert.Contains("TAG25", e.TagsAfetadas);
        Assert.Equal(T0.AddMinutes(74), e.Fim);
    }

    [Fact]
    public void Extensao_SoNaFalhaComASecao()
    {
        var g = new Gabarito();
        g.Falha("A", codigo: 10, alvo: 1, inicio: 60, fim: 64);
        for (var m = 0; m < Minutos; m++)
            g.Set("TAG22", m, 4);

        var e = Assert.Single(RunExtensao(g, new Alarmes()).Eventos);

        Assert.Equal(T0.AddMinutes(64), e.Fim);
    }

    [Theory]
    [InlineData("{ \"tag\": \"ALVO.inexistente\", \"valor\": 4 }", "campo de bomba desconhecido")]
    [InlineData("{ \"tag\": \"xyz\", \"valor\": 4 }", "tag invalida")]
    [InlineData("{ \"tag\": \"TAG22\", \"valor\": 4, \"tolerancia\": -1 }", "tolerancia")]
    public void Mapa_EstendeEnquantoInvalido_Recusado(string extensao, string mensagem)
    {
        var path = Path.Combine(_root, "mapa_ext_invalido.json");
        File.WriteAllText(path,
            "{ \"slots\": [ { \"nome\": \"A\", \"codigo\": \"TAG61\", \"alvo\": \"TAG62\", \"severidade\": \"TAG63\", \"fase\": \"TAG64\" } ], " +
            "\"bombas\": { \"1\": { \"estado\": \"TAG22\" } }, " +
            "\"falhas\": { \"1\": { \"nome\": \"x\", \"tags\": [ \"ALVO.estado\" ], \"estendeEnquanto\": " + extensao + " } } }");

        var ex = Assert.Throws<InvalidDataException>(() => Cp300MapaFalhas.Load(path));
        Assert.Contains(mensagem, ex.Message);
    }

    [Fact]
    public void Mapa_DoRepositorio_EstadoDasBombas_ExtensaoDa01_ETag45Na11()
    {
        var mapa = Cp300MapaFalhas.Load(FindMapa());
        var obs = new List<string>();
        string[] replay = [.. TagsReplay, "TAG24", "TAG31", "TAG32", "TAG42", "TAG43", "TAG45"];

        Assert.Contains("TAG42", mapa.ResolverTags(mapa.Falhas["1"], 1, 1, replay, obs));
        Assert.DoesNotContain("TAG43", mapa.ResolverTags(mapa.Falhas["1"], 1, 1, replay, obs));
        Assert.Contains("TAG43", mapa.ResolverTags(mapa.Falhas["1"], 2, 2, replay, obs));
        var ext = mapa.Falhas["1"].EstendeEnquanto;
        Assert.NotNull(ext);
        Assert.Equal("ALVO.estado", ext!.Tag);
        Assert.Equal(4, ext.Valor);
        Assert.Equal("TAG42", mapa.ResolverTagCondicao(ext.Tag, 1));
        Assert.Equal("TAG43", mapa.ResolverTagCondicao(ext.Tag, 2));
        Assert.Null(mapa.ResolverTagCondicao(ext.Tag, null));

        Assert.Contains("TAG45", mapa.ResolverTags(mapa.Falhas["11"], null, 0, replay, obs));
        // So a 01 estende.
        Assert.All(mapa.Falhas.Where(f => f.Key != "1"), f => Assert.Null(f.Value.EstendeEnquanto));
        Assert.Empty(obs);
    }

    [Fact]
    public void PlacarComparar_SemExtensao_RepassaAoPlacar()
    {
        var g = GabaritoParada(alvo: 1, estadoAte: 79);
        var alarmes = new Alarmes().Add("TAG22", Range(60, 79));
        var id = Guid.NewGuid().ToString("N");
        var mapa = Path.Combine(_root, $"mapa_ext_{id}.json");
        File.WriteAllText(mapa, MapaExtensao);
        var gabarito = Path.Combine(_root, $"gabarito_{id}.csv");
        var replay = Path.Combine(_root, $"replay_{id}.csv");
        g.Write(gabarito);
        alarmes.Write(replay);

        Cp300PlacarComparacaoResultado Comparar(bool semExtensao) => Cp300PlacarComparacao.Calcular(new Cp300PlacarComparacaoOptions
        {
            CsvGabarito = gabarito,
            Base = "a",
            Rodadas = [new Cp300Rodada("j", "a", replay), new Cp300Rodada("j", "b", replay)],
            MapaPath = mapa,
            NoiteTag = null,
            NoiteJanela = null,
            SemExtensao = semExtensao
        });

        Assert.Contains("estendeEnquanto", Cp300PlacarComparacaoRelatorio.Markdown(Comparar(semExtensao: true)));
        Assert.DoesNotContain("estendeEnquanto", Cp300PlacarComparacaoRelatorio.Markdown(Comparar(semExtensao: false)));
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Codigo 1 no slot A de 01:00 a 01:04; estado da B-01 (TAG22) = 4 de 01:00 ate estadoAte, 2 antes e 0 depois.</summary>
    private static Gabarito GabaritoParada(int alvo, int estadoAte, int principal = 1)
    {
        var g = new Gabarito(principal);
        for (var m = 0; m < Minutos; m++)
        {
            g.Set("TAG22", m, m < 60 ? 2 : m <= estadoAte ? 4 : 0);
            g.Set("TAG25", m, 0);
        }

        g.Falha("A", codigo: 1, alvo: alvo, inicio: 60, fim: 64);
        return g;
    }

    private Cp300PlacarResultado RunExtensao(Gabarito g, Alarmes alarmes, bool semExtensao = false)
    {
        var id = Guid.NewGuid().ToString("N");
        var mapa = Path.Combine(_root, $"mapa_ext_{id}.json");
        File.WriteAllText(mapa, MapaExtensao);
        var gabarito = Path.Combine(_root, $"gabarito_{id}.csv");
        var replay = Path.Combine(_root, $"replay_{id}.csv");
        g.Write(gabarito);
        alarmes.Write(replay);
        return Cp300Placar.Calcular(new Cp300PlacarOptions
        {
            CsvReplay = replay,
            CsvGabarito = gabarito,
            MapaPath = mapa,
            SemExtensao = semExtensao
        });
    }
}
