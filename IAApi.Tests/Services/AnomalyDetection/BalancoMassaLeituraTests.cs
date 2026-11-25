using IAApi.Services;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.EntityFrameworkCore;
using M = RegimeCombinadoMigrationTests;

/// <summary>
/// BACKLOG 44 (etapa 44.2): leitura do balanço pelo
/// <see cref="PredictionContextLoader"/> e busca das vazões pelo
/// <see cref="BalancoMassaVazoesService"/>. SQLite em memória e histórico
/// falso em memória; nomes fictícios; nenhum banco real nem Bridge.
/// </summary>
public class BalancoMassaLeituraTests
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
        M.EscalarBruto(connection, "DROP TABLE \"TagsBalancosMassaIa\"");

        Assert.Null(Loader(db, ligada: false).CarregarRegras(Cliente, "NIVEL"));
    }

    [Fact]
    public void ChaveLigada_RegraChegaComOsFluxosEOEquipamento()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection, comEquipamento: true);

        var regras = Loader(db).CarregarRegras(Cliente, "NIVEL");

        var balanco = regras?.BalancoMassa;
        Assert.NotNull(balanco);
        Assert.Equal("ENTRA=+1;SAI=-1", balanco.Fluxos.Formatar());
        Assert.Equal((0.5, -0.1, 2.0, 20.0), (balanco.Coeficiente, balanco.Vies, balanco.ToleranciaDeficit, balanco.SaltoMaximoPorMinuto!.Value));
        Assert.Equal((7, 2), (balanco.JanelaMinutos!.Value, balanco.PersistenciaMinutos!.Value));
        Assert.Equal(90, balanco.NivelMaximoAplicavel);
        Assert.Equal("Tanque X", balanco.Equipamento);
        Assert.Null(balanco.Vazoes);
        Assert.Null(regras!.ContadorVida);
    }

    [Fact]
    public void LinhaInativa_OutraTag_OuOutroCliente_SemRegra()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);
        Assert.Null(Loader(db).CarregarRegras(Cliente, "OUTRA"));
        Assert.Null(Loader(db).CarregarRegras("C2", "NIVEL"));

        db.TagsBalancosMassaIa.Single().Ativo = false;
        db.SaveChanges();
        Assert.Null(Loader(db).CarregarRegras(Cliente, "NIVEL"));
    }

    [Fact]
    public void NivelOuVazaoProibidos_RegraNaoAplicada()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);

        Assert.Null(Loader(db, proibidas: ["SAI"]).CarregarRegras(Cliente, "NIVEL"));
        Assert.Null(Loader(db, proibidas: ["NIVEL"]).CarregarRegras(Cliente, "NIVEL"));
        Assert.NotNull(Loader(db, proibidas: ["OUTRA"]).CarregarRegras(Cliente, "NIVEL")?.BalancoMassa);
    }

    [Fact]
    public void FluxosInvalidosNoBanco_RegraNaoAplicada()
    {
        using var connection = M.AbrirConexao();
        using var db = Banco(connection);
        M.EscalarBruto(connection, "UPDATE \"TagsBalancosMassaIa\" SET \"Fluxos\" = 'ENTRA=0'");

        Assert.Null(Loader(db).CarregarRegras(Cliente, "NIVEL"));
    }

    // ------------------------------------------------------------------
    // BalancoMassaVazoesService
    // ------------------------------------------------------------------

    [Fact]
    public void Vazoes_SemBalanco_MesmoObjeto_NenhumaConsulta()
    {
        var historico = new HistoricoFalso();
        var servico = new BalancoMassaVazoesService(historico);
        var regras = new RegrasTagEntrada(null, null, new RegraFaixaValida(0, 10, false, true, 0, null), null);

        Assert.Same(regras, servico.Completar(regras, Cliente, "NIVEL", Agora));
        Assert.Null(servico.Completar(null, Cliente, "NIVEL", Agora));
        Assert.Empty(historico.Consultas);
    }

    [Fact]
    public void Vazoes_UmaConsultaPorVazao_SoNoTrechoUsado_NadaDepoisDaLeitura()
    {
        var historico = new HistoricoFalso();
        var servico = new BalancoMassaVazoesService(historico);

        var regras = servico.Completar(ComBalanco(janela: 7, persistencia: 2), Cliente, "NIVEL", Agora);

        // agora - (7 + 2 + 1) min ... agora
        Assert.Equal(
            new[] { ("ENTRA", Agora.AddMinutes(-10), Agora), ("SAI", Agora.AddMinutes(-10), Agora) },
            historico.Consultas);
        var vazoes = regras!.BalancoMassa!.Vazoes!;
        Assert.Equal(2, vazoes.Count);
        // O falso devolve também um ponto depois da leitura e um antes do início: ficam de fora.
        Assert.All(vazoes.Values, serie =>
        {
            Assert.Equal(11, serie.Count);
            Assert.All(serie, p => Assert.InRange(p.DataHora, Agora.AddMinutes(-10), Agora));
            Assert.Equal(serie.OrderBy(p => p.DataHora).Select(p => p.DataHora), serie.Select(p => p.DataHora));
        });
        Assert.Null(regras.BalancoMassa.FalhaVazoes);
    }

    [Fact]
    public void Vazoes_JanelaNula_UsaOPadraoDaChave()
    {
        var historico = new HistoricoFalso();
        var chaves = new RegrasTagChaves(balancoMassa: new BalancoMassaOptions { JanelaMinutosPadrao = 4, PersistenciaMinutosPadrao = 1 });

        new BalancoMassaVazoesService(historico, chaves).Completar(ComBalanco(janela: null, persistencia: null), Cliente, "NIVEL", Agora);

        Assert.All(historico.Consultas, c => Assert.Equal(Agora.AddMinutes(-6), c.Inicio));
    }

    [Fact]
    public void Vazoes_FalhaNaBusca_RegraSemVazoes_DetectorNaoAplicavel()
    {
        var servico = new BalancoMassaVazoesService(new HistoricoFalso { Falhar = true });

        var regras = servico.Completar(ComBalanco(), Cliente, "NIVEL", Agora);

        Assert.Null(regras!.BalancoMassa!.Vazoes);
        Assert.Contains("indisponível", regras.BalancoMassa.FalhaVazoes);
        var resultado = new BalancoMassaDetector(new BalancoMassaOptions { Habilitado = true, ClientesHabilitados = [Cliente] })
            .Detectar(new DetectorInput { ClienteId = Cliente, TagName = "NIVEL", ValorAtual = 1, DataHoraAtual = Agora, Regras = regras });
        Assert.False(resultado.Aplicavel);
        Assert.Contains("indisponível", resultado.Explicacao);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static RegrasTagEntrada ComBalanco(int? janela = 5, int? persistencia = 3) =>
        new(null, null, null, null)
        {
            BalancoMassa = new RegraBalancoMassa(
                FluxosBalancoMapa.Parse("ENTRA=+1;SAI=-1"), 0.5, 0, 1, null, janela, persistencia, null, null, null)
        };

    private static AppDbContext Banco(Microsoft.Data.Sqlite.SqliteConnection connection, bool comEquipamento = false)
    {
        var db = M.CriarContexto(connection);
        db.Database.Migrate();
        int? equipamento = null;
        if (comEquipamento)
        {
            var e = new EquipamentoIa { ClienteId = Cliente, Nome = "Tanque X" };
            db.EquipamentosIa.Add(e);
            db.SaveChanges();
            equipamento = e.Id;
        }

        db.TagsBalancosMassaIa.Add(new TagBalancoMassaIa
        {
            ClienteId = Cliente, TagName = "NIVEL", Fluxos = "ENTRA=+1;SAI=-1", Coeficiente = 0.5, Vies = -0.1,
            ToleranciaDeficit = 2, SaltoMaximoPorMinuto = 20, JanelaMinutos = 7, PersistenciaMinutos = 2,
            NivelMaximoAplicavel = 90, EquipamentoIaId = equipamento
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
            balancoMassa: new BalancoMassaOptions { Habilitado = ligada, ClientesHabilitados = [Cliente] }));

    /// <summary>Histórico em memória: 1 ponto por minuto de agora − 15 a agora + 1 min.</summary>
    private sealed class HistoricoFalso : IHistoricoService
    {
        public bool Falhar { get; init; }

        public List<(string Tag, DateTime Inicio, DateTime Fim)> Consultas { get; } = [];

        public List<LeituraBruta> BuscarHistorico(string clienteId, string tagName, string tipoTag) =>
            throw new InvalidOperationException("O balanço só consulta por período.");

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
