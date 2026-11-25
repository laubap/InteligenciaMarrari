using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.EntityFrameworkCore;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 45 (etapa 45.2): leitura das relações pelo
/// <see cref="PredictionContextLoader"/> e busca das entradas e da condição
/// pelo <see cref="SeriesRegrasService"/>. SQLite em memória e histórico falso
/// em memória; nomes fictícios; nenhum banco real nem Bridge.
/// </summary>
public class RelacaoTagsLeituraTests
{
    private const string Cliente = "C1";
    private static readonly DateTime Agora = new(2026, 10, 1, 12, 30, 0);

    // ------------------------------------------------------------------
    // PredictionContextLoader
    // ------------------------------------------------------------------

    [Fact]
    public void ChaveDesligada_NenhumaConsulta_MesmoSemATabela()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);
        M.EscalarBruto(connection, "DROP TABLE \"TagsRelacoesIa\"");

        Assert.Null(Loader(db, ligada: false).CarregarRegras(Cliente, "PREV"));
        // Outra chave ligada (balanço) e a da relação desligada: a tabela não é lida.
        Assert.Null(new PredictionContextLoader(db, new ProcessoAnaliseService(db), new RegrasTagChaves(
            balancoMassa: new BalancoMassaOptions { Habilitado = true, ClientesHabilitados = [Cliente] })).CarregarRegras(Cliente, "PREV"));
    }

    [Fact]
    public void ChaveLigada_RelacoesAtivasEmOrdemDeId_ComCondicaoEEquipamento()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection, comEquipamento: true);

        var relacoes = Loader(db).CarregarRegras(Cliente, "PREV")?.Relacoes;

        Assert.NotNull(relacoes);
        Assert.Equal(new[] { "Só A", "Só B" }, relacoes.Select(r => r.Nome));
        var primeira = relacoes[0];
        Assert.Equal("POT=4.2;PRESSAO=0.98", primeira.Entradas.Formatar());
        Assert.Equal("EST.A=2;EST.B=0", primeira.Condicao!.Formatar());
        Assert.Equal((-309.0, 61.5), (primeira.Intercepto, primeira.ToleranciaDesvio));
        Assert.Equal((10, 3), (primeira.JanelaMinutos!.Value, primeira.PersistenciaMinutos!.Value));
        Assert.Equal("Bomba X", primeira.Equipamento);
        Assert.Null(primeira.Series);
        Assert.Equal(new[] { "POT", "PRESSAO", "EST.A", "EST.B" }, primeira.TagsAuxiliares);
        Assert.Null(relacoes[1].Condicao);
        Assert.Null(relacoes[1].Equipamento);
    }

    [Fact]
    public void LinhaInativa_OutraTag_OuOutroCliente_Ficam_DeFora()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);
        Assert.Null(Loader(db).CarregarRegras(Cliente, "OUTRA"));
        Assert.Null(Loader(db).CarregarRegras("C2", "PREV"));

        db.TagsRelacoesIa.OrderBy(r => r.Id).First().Ativo = false;
        db.SaveChanges();
        Assert.Equal(new[] { "Só B" }, Loader(db).CarregarRegras(Cliente, "PREV")!.Relacoes.Select(r => r.Nome));

        foreach (var r in db.TagsRelacoesIa)
            r.Ativo = false;
        db.SaveChanges();
        Assert.Null(Loader(db).CarregarRegras(Cliente, "PREV"));
    }

    [Fact]
    public void SemRelacao_ResultadoIgualAoDeAntes_VazioPadrao()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);
        db.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = Cliente, TagName = "OUTRA", Minimo = 0, Maximo = 10 });
        db.SaveChanges();
        var chaves = new RegrasTagChaves(
            faixaValida: new FaixaValidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] },
            relacaoTags: new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

        var regras = new PredictionContextLoader(db, new ProcessoAnaliseService(db), chaves).CarregarRegras(Cliente, "OUTRA");

        Assert.Equal(new RegrasTagEntrada(null, null, regras!.FaixaValida, null), regras);
        Assert.Same(Array.Empty<RegraRelacaoTags>(), regras.Relacoes);
    }

    [Theory]
    [InlineData("PRESSAO", new[] { "Só B" })]    // entrada da 1ª: só ela fica de fora
    [InlineData("EST.B", new[] { "Só B" })]      // condição da 1ª
    [InlineData("POT", new string[0])]           // entrada das duas: nenhuma
    [InlineData("NADA", new[] { "Só A", "Só B" })]
    public void EntradaOuCondicaoProibida_SoAquelaRelacaoNaoAplicada(string proibida, string[] esperadas)
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);

        var regras = Loader(db, proibidas: [proibida]).CarregarRegras(Cliente, "PREV");

        Assert.Equal(esperadas, regras?.Relacoes.Select(r => r.Nome) ?? []);
    }

    [Fact]
    public void PrevistaProibida_Nulo()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);

        Assert.Null(Loader(db, proibidas: ["PREV"]).CarregarRegras(Cliente, "PREV"));
    }

    [Theory]
    [InlineData("UPDATE \"TagsRelacoesIa\" SET \"Entradas\" = 'POT=0' WHERE \"Nome\" = 'Só A'")]
    [InlineData("UPDATE \"TagsRelacoesIa\" SET \"CondicaoEstado\" = 'EST.A=x' WHERE \"Nome\" = 'Só A'")]
    [InlineData("UPDATE \"TagsRelacoesIa\" SET \"JanelaMinutos\" = 0 WHERE \"Nome\" = 'Só A'")]
    public void LinhaInvalidaNoBanco_SoElaNaoAplicada(string sql)
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);
        M.EscalarBruto(connection, sql);

        Assert.Equal(new[] { "Só B" }, Loader(db).CarregarRegras(Cliente, "PREV")!.Relacoes.Select(r => r.Nome));
    }

    // ------------------------------------------------------------------
    // SeriesRegrasService
    // ------------------------------------------------------------------

    [Fact]
    public void Series_SemRelacaoNemBalanco_MesmoObjeto_NenhumaConsulta()
    {
        var historico = new HistoricoFalso();
        var regras = new RegrasTagEntrada(null, null, new RegraFaixaValida(0, 10, false, true, 0, null), null);

        Assert.Same(regras, new SeriesRegrasService(historico).Completar(regras, Cliente, "PREV", Agora));
        Assert.False(SeriesRegrasService.PrecisaDeSeries(regras));
        Assert.False(SeriesRegrasService.PrecisaDeSeries(null));
        Assert.Empty(historico.Consultas);
    }

    [Fact]
    public void Series_CadaTagUmaVez_NoTrechoDaMaiorJanela_NadaDepoisDaLeitura()
    {
        var historico = new HistoricoFalso();
        var regras = ComRelacoes(
            Relacao("R1", "POT=1;PRESSAO=2", "EST=2", janela: 7, persistencia: 2),
            Relacao("R2", "POT=3", "EST=0;OUTRO=1", janela: 4, persistencia: 4));

        var completas = new SeriesRegrasService(historico).Completar(regras, Cliente, "PREV", Agora)!;

        // max(7 + 2, 4 + 4) = 9 min antes; POT e EST só uma vez.
        Assert.Equal(
            new[] { "POT", "PRESSAO", "EST", "OUTRO" }.Select(t => (t, Agora.AddMinutes(-9), Agora)),
            historico.Consultas);
        var r1 = completas.Relacoes[0].Series!;
        var r2 = completas.Relacoes[1].Series!;
        Assert.Equal(new[] { "POT", "PRESSAO", "EST" }, r1.Keys);
        Assert.Equal(new[] { "POT", "EST", "OUTRO" }, r2.Keys);
        Assert.Same(r1["POT"], r2["POT"]);
        // O falso devolve também um ponto depois da leitura e um antes do início: ficam de fora.
        Assert.All(r1.Values, serie =>
        {
            Assert.Equal(10, serie.Count);
            Assert.All(serie, p => Assert.InRange(p.DataHora, Agora.AddMinutes(-9), Agora));
            Assert.Equal(serie.OrderBy(p => p.DataHora).Select(p => p.DataHora), serie.Select(p => p.DataHora));
        });
        Assert.All(completas.Relacoes, r => Assert.Null(r.FalhaSeries));
    }

    [Fact]
    public void Series_JanelaNula_UsaOPadraoDaChave()
    {
        var historico = new HistoricoFalso();
        var chaves = new RegrasTagChaves(relacaoTags: new RelacaoTagsOptions { JanelaMinutosPadrao = 4, PersistenciaMinutosPadrao = 1 });

        new SeriesRegrasService(historico, chaves).Completar(
            ComRelacoes(Relacao("R", "POT=1", null, janela: null, persistencia: null)), Cliente, "PREV", Agora);

        Assert.Equal(new[] { ("POT", Agora.AddMinutes(-5), Agora) }, historico.Consultas);
    }

    [Fact]
    public void Series_FalhaNaBusca_TodasAsRelacoesSemSeries_DetectorNaoAplicavel()
    {
        var regras = new SeriesRegrasService(new HistoricoFalso { Falhar = true })
            .Completar(ComRelacoes(Relacao("R1", "POT=1", null), Relacao("R2", "PRESSAO=1", null)), Cliente, "PREV", Agora)!;

        Assert.All(regras.Relacoes, r =>
        {
            Assert.Null(r.Series);
            Assert.Contains("indisponível", r.FalhaSeries);
        });
        var resultado = new RelacaoTagsDetector(new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [Cliente] })
            .Detectar(new DetectorInput { ClienteId = Cliente, TagName = "PREV", ValorAtual = 1, DataHoraAtual = Agora, Regras = regras });
        Assert.False(resultado.Aplicavel);
        Assert.Contains("indisponível", resultado.Explicacao);
    }

    [Fact]
    public void Series_BalancoERelacaoNaMesmaTag_OsDoisPreenchidos_BalancoComOTrechoDeAntes()
    {
        var historico = new HistoricoFalso();
        var regras = ComRelacoes(Relacao("R", "POT=1", null, janela: 3, persistencia: 1)) with
        {
            BalancoMassa = new RegraBalancoMassa(
                FluxosBalancoMapa.Parse("ENTRA=+1"), 0.5, 0, 1, null, 5, 3, null, null, null)
        };

        var completas = new SeriesRegrasService(historico).Completar(regras, Cliente, "PREV", Agora)!;

        Assert.Equal(new[] { ("ENTRA", Agora.AddMinutes(-9), Agora), ("POT", Agora.AddMinutes(-4), Agora) }, historico.Consultas);
        Assert.NotNull(completas.BalancoMassa!.Vazoes);
        Assert.NotNull(completas.Relacoes[0].Series);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static RegraRelacaoTags Relacao(string nome, string entradas, string? condicao, int? janela = 10, int? persistencia = 3) =>
        new(nome, EntradasRelacaoMapa.Parse(entradas), 0, 1,
            condicao is null ? null : CondicaoEstadoMapa.Parse(condicao), janela, persistencia, null);

    private static RegrasTagEntrada ComRelacoes(params RegraRelacaoTags[] relacoes) =>
        new(null, null, null, null) { Relacoes = relacoes };

    private static AppDbContext Banco(Microsoft.Data.Sqlite.SqliteConnection connection, bool comEquipamento = false)
    {
        var db = M.CriarContexto(connection);
        db.Database.Migrate();
        int? equipamento = null;
        if (comEquipamento)
        {
            var e = new EquipamentoIa { ClienteId = Cliente, Nome = "Bomba X" };
            db.EquipamentosIa.Add(e);
            db.SaveChanges();
            equipamento = e.Id;
        }

        db.TagsRelacoesIa.Add(new TagRelacaoIa
        {
            ClienteId = Cliente, TagName = "PREV", Nome = "Só A", Entradas = "POT=4.2;PRESSAO=0.98", Intercepto = -309,
            Sigma1Minuto = 15.6, ToleranciaDesvio = 61.5, Multiplicador = 6, CondicaoEstado = "EST.A=2;EST.B=0",
            JanelaMinutos = 10, PersistenciaMinutos = 3, EquipamentoIaId = equipamento
        });
        db.SaveChanges();
        db.TagsRelacoesIa.Add(new TagRelacaoIa
        {
            ClienteId = Cliente, TagName = "PREV", Nome = "Só B", Entradas = "POT=4.8", Intercepto = -28,
            Sigma1Minuto = 15, ToleranciaDesvio = 79.5, Multiplicador = 6
        });
        db.TagsRelacoesIa.Add(new TagRelacaoIa
        {
            ClienteId = "C2", TagName = "OUTRA", Nome = "Outro cliente", Entradas = "POT=1", Intercepto = 0,
            Sigma1Minuto = 1, ToleranciaDesvio = 1, Multiplicador = 6
        });
        db.SaveChanges();
        return db;
    }

    private static PredictionContextLoader Loader(AppDbContext db, bool ligada = true, string[]? proibidas = null) =>
        new(db, new ProcessoAnaliseService(db), new RegrasTagChaves(
            proibidas: new OperationalRegimeForbiddenTagsOptions
            {
                TagsProibidasPorCliente = new() { [Cliente] = [.. proibidas ?? []] }
            },
            relacaoTags: new RelacaoTagsOptions { Habilitado = ligada, ClientesHabilitados = [Cliente] }));

    /// <summary>Histórico em memória: 1 ponto por minuto de agora − 15 a agora + 1 min.</summary>
    private sealed class HistoricoFalso : IHistoricoService
    {
        public bool Falhar { get; init; }

        public List<(string Tag, DateTime Inicio, DateTime Fim)> Consultas { get; } = [];

        public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) =>
            throw new InvalidOperationException("As regras só consultam por período.");

        public List<LeituraBruta> BuscarHistoricoPorPeriodo(string clienteId, string tagName, DateTime inicio, DateTime fim)
        {
            Consultas.Add((tagName, inicio, fim));
            if (Falhar)
                throw new InvalidOperationException("histórico indisponível");
            // Fora de ordem e com um ponto antes do início e um depois da leitura.
            return Enumerable.Range(-15, 17).Reverse()
                .Select(i => new LeituraBruta { DataHora = Agora.AddMinutes(i), Valor = 5 })
                .ToList();
        }
    }
}
