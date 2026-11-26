using System.Security.Cryptography;
using IAApi.Cp300OfflineReplay;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

/// <summary>
/// BACKLOG 43, G0 parte 1: subcomando cadastrar-regras. Cada teste cria um
/// SQLite TEMPORARIO com a cadeia de migrations; nenhum banco real e aberto,
/// nada fala com a API ou o Bridge. Cliente, tags e equipamentos sao
/// ficticios: o subcomando nao conhece nenhum cliente.
/// </summary>
public sealed class CadastroRegrasTagTests : IDisposable
{
    private const string Cliente = "PLANTA-A";
    private const string Migracao37 = "20261117185507_T37_AddTagPerfilVersao";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "IAApi-CadastroRegras-Tests", Guid.NewGuid().ToString("N"));

    public CadastroRegrasTagTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private const string Regras = """
        {
          "cliente": "PLANTA-A",
          "contadorVida":      [ { "tag": "VIDA", "avancoEsperadoPorMinuto": 30, "valorMaximo": 999 } ],
          "estadoEquipamento": [ { "tag": "M1.EST", "equipamento": "Motor 1", "estadosAnomalos": "3=Defeito;9=Bloqueado" } ],
          "faixaValida":       [ { "tag": "NIVEL", "minimo": 0, "maximo": 500, "minimoIndicaFalha": true, "observacao": "a confirmar" } ],
          "valorCongelado":    [ { "tag": "NIVEL", "minimoMinutos": 20 } ]
        }
        """;

    private static readonly string[] Esperado =
    [
        "PLANTA-A VIDA contador-vida | Ativo=1 | Avanco=30/min ValorMaximo=999 Tolerancia%=(padrao) Janela=(padrao)",
        "PLANTA-A M1.EST estado-equipamento | Ativo=1 | Equipamento=Motor 1 Estados=3=Defeito;9=Bloqueado TolEstado=0.001",
        "PLANTA-A NIVEL faixa-valida | Ativo=1 | Faixa=[0, 500] MinimoIndicaFalha=1 MaximoIndicaFalha=1 Tolerancia=0 Retencao=(padrao) | obs: a confirmar",
        "PLANTA-A NIVEL valor-congelado | Ativo=1 | MinimoPontos=(padrao) MinimoMinutos=20 ToleranciaIgualdade=(padrao) " +
        "MinutosRepouso=(padrao) JanelaAnteriorPontos=(padrao) TaxaMaximaPassosIguaisAntes=(padrao)"
    ];

    // Ordem do texto: tipo, depois tag.
    private static IEnumerable<string> EsperadoOrdenado => Esperado.OrderBy(Tipo, StringComparer.Ordinal).ThenBy(Tag, StringComparer.Ordinal);

    private static string Tipo(string linha) => linha.Split(' ')[2];

    private static string Tag(string linha) => linha.Split(' ')[1];

    // ------------------------------------------------------------------
    // Cadastrar
    // ------------------------------------------------------------------

    [Fact]
    public async Task Simulacao_NaoGravaNada_EMostraOPlano()
    {
        var banco = CriarBanco();
        var hashAntes = Hash(banco);
        var log = new StringWriter();

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), log: log));

        Assert.False(resultado.Gravado);
        Assert.Empty(resultado.Antes);
        Assert.Equal(EsperadoOrdenado, resultado.Planejado.Select(r => r.Descrever()));
        Assert.Empty(resultado.Depois);
        Assert.Equal(hashAntes, Hash(banco));
        Assert.Equal(0, ContarRegras(banco));
        Assert.Contains("SIMULACAO: nada foi gravado", log.ToString());
    }

    [Fact]
    public async Task Gravar_4Tabelas_LidasDeVoltaIguaisAoPlano()
    {
        var banco = CriarBanco();
        var log = new StringWriter();

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true, log: log));

        Assert.True(resultado.Gravado);
        Assert.Equal(EsperadoOrdenado, resultado.Depois.Select(r => r.Descrever()));
        Assert.Contains("GRAVADO: Cadastrar no cliente PLANTA-A (4 regra(s) agora)", log.ToString());

        await using var db = Contexto(banco);
        var contador = await db.TagsContadoresVidaIa.AsNoTracking().SingleAsync();
        Assert.Equal((Cliente, "VIDA", 30.0, 999.0), (contador.ClienteId, contador.TagName, contador.AvancoEsperadoPorMinuto, contador.ValorMaximo!.Value));
        Assert.True(contador.Ativo);
        Assert.Null(contador.DataAtualizacao);
        var estado = await db.TagsEstadosEquipamentoIa.AsNoTracking().Include(e => e.EquipamentoIa).SingleAsync();
        Assert.Equal("Motor 1", estado.EquipamentoIa!.Nome);
        Assert.Equal("3=Defeito;9=Bloqueado", estado.EstadosAnomalos);
        Assert.Equal("a confirmar", (await db.TagsFaixasValidasIa.AsNoTracking().SingleAsync()).Observacao);
        Assert.Equal(20, (await db.TagsValoresCongeladosIa.AsNoTracking().SingleAsync()).MinimoMinutos);
        // Outro cliente intocado.
        Assert.Equal(0, ContarRegras(banco, "OUTRA"));
    }

    [Fact]
    public async Task Gravar_TagsComPrefixoDoClienteNoBanco_GravaComAGrafiaDoBanco()
    {
        var banco = CriarBanco(tags: ["PLANTA-A.VIDA", "PLANTA-A.M1.EST", "PLANTA-A.NIVEL"]);
        var log = new StringWriter();

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true, log: log));

        Assert.Equal(
            new[] { "PLANTA-A.M1.EST", "PLANTA-A.NIVEL", "PLANTA-A.NIVEL", "PLANTA-A.VIDA" },
            resultado.Depois.Select(r => r.TagName).Order(StringComparer.Ordinal));
        Assert.Contains("gravada(s) com a grafia de TagsIaConfig", log.ToString());
    }

    [Fact]
    public async Task Cadastrar_TagNaoMonitorada_EquipamentoAusente_RecusaTudoEMostraTodosOsErros()
    {
        var banco = CriarBanco(tags: ["VIDA"], equipamentos: []);
        var hashAntes = Hash(banco);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true)));

        Assert.Contains("M1.EST: nao esta em TagsIaConfig do cliente PLANTA-A", ex.Message);
        Assert.Contains("NIVEL: nao esta em TagsIaConfig", ex.Message);
        Assert.Contains("equipamento 'Motor 1' nao esta cadastrado no cliente PLANTA-A", ex.Message);
        Assert.Equal(hashAntes, Hash(banco));
    }

    [Fact]
    public async Task Cadastrar_EquipamentoDeOutroCliente_NaoServe()
    {
        var banco = CriarBanco(equipamentos: [("OUTRA", "Motor 1")]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true)));

        Assert.Contains("equipamento 'Motor 1' nao esta cadastrado no cliente PLANTA-A", ex.Message);
        Assert.Equal(0, ContarRegras(banco));
    }

    [Fact]
    public async Task Cadastrar_EquipamentoComNomeAmbiguo_Recusa()
    {
        // O indice unico do equipamento diferencia caixa; o cadastro nao.
        var banco = CriarBanco(equipamentos: [(Cliente, "Motor 1"), (Cliente, "MOTOR 1")]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true)));

        Assert.Contains("aparece 2 vezes", ex.Message);
    }

    [Fact]
    public async Task Cadastrar_TagProibidaPeloNomeGravado_Recusa()
    {
        var banco = CriarBanco(tags: ["PLANTA-A.VIDA", "PLANTA-A.M1.EST", "PLANTA-A.NIVEL"]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true,
                proibida: tag => tag == "PLANTA-A.NIVEL")));

        Assert.Contains("o nome gravado PLANTA-A.NIVEL esta na lista de tags proibidas", ex.Message);
        Assert.Equal(0, ContarRegras(banco));
    }

    [Fact]
    public async Task Cadastrar_TagProibidaNoArquivo_RecusaAntesDeAbrirOBanco()
    {
        var ex = await Assert.ThrowsAsync<FormatException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(CriarBanco(), Arquivo(Regras), proibida: tag => tag == "VIDA")));

        Assert.Contains("lista de tags proibidas do cliente PLANTA-A", ex.Message);
    }

    [Fact]
    public async Task Cadastrar_ArquivoDeOutroCliente_Recusa()
    {
        var ex = await Assert.ThrowsAsync<FormatException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(CriarBanco(), Arquivo(Regras), cliente: "OUTRA")));

        Assert.Contains("O arquivo é do cliente 'PLANTA-A', não de 'OUTRA'", ex.Message);
    }

    [Fact]
    public async Task Cadastrar_ClienteJaComRegra_CargaUnica_Recusa()
    {
        var banco = CriarBanco();
        await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true, cliente: "planta-a")));

        Assert.Contains("ja tem 4 regra(s) cadastrada(s)", ex.Message);
        Assert.Equal(4, ContarRegras(banco));
    }

    [Fact]
    public async Task Cadastrar_DoisNomesDoArquivoViramOMesmoNomeGravado_Recusa()
    {
        var banco = CriarBanco(tags: ["PLANTA-A.NIVEL"]);
        var json = """
            { "cliente": "PLANTA-A",
              "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 1 }, { "tag": "PLANTA-A.NIVEL", "minimo": 0, "maximo": 2 } ] }
            """;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(json), gravar: true)));

        Assert.Contains("faixaValida: PLANTA-A.NIVEL aparece 2 vezes", ex.Message);
    }

    [Fact]
    public async Task Cadastrar_SemArquivo_Recusa_EArquivoEmOutraAcao_Recusa()
    {
        var banco = CriarBanco();
        await Assert.ThrowsAsync<ArgumentException>(() => CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null)));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), acao: CadastroRegrasTagAcao.Listar)));
    }

    // ------------------------------------------------------------------
    // Listar, desativar, remover
    // ------------------------------------------------------------------

    [Fact]
    public async Task Listar_MostraSoOCliente_ENaoGrava()
    {
        var banco = CriarBanco();
        await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true));
        var hash = Hash(banco);

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Listar, gravar: true));

        Assert.False(resultado.Gravado);
        Assert.Equal(EsperadoOrdenado, resultado.Antes.Select(r => r.Descrever()));
        Assert.Equal(hash, Hash(banco));
        Assert.Empty((await CadastroRegrasTag.RunAsync(
            Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Listar, cliente: "OUTRA"))).Antes);
    }

    [Fact]
    public async Task Desativar_AtivoFalseNas4Tabelas_SoDoCliente()
    {
        var banco = CriarBanco();
        await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true));

        var simulacao = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Desativar));
        Assert.False(simulacao.Gravado);
        Assert.Equal(4, ContarRegras(banco, somenteAtivas: true));

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Desativar, gravar: true));

        Assert.True(resultado.Gravado);
        Assert.All(resultado.Depois, r => Assert.False(r.Ativo));
        Assert.Equal(4, ContarRegras(banco));
        Assert.Equal(0, ContarRegras(banco, somenteAtivas: true));
        await using var db = Contexto(banco);
        Assert.NotNull((await db.TagsFaixasValidasIa.AsNoTracking().SingleAsync()).DataAtualizacao);
    }

    [Fact]
    public async Task Remover_ApagaAs4Tabelas_DoCliente_EOEquipamentoFica()
    {
        var banco = CriarBanco();
        await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true));
        await using (var db = Contexto(banco))
        {
            db.TagsIaConfig.Add(new TagIaConfig { ClienteId = "OUTRA", TagName = "X", IaAtiva = true });
            db.TagsFaixasValidasIa.Add(new TagFaixaValidaIa { ClienteId = "OUTRA", TagName = "X", Minimo = 0, Maximo = 1 });
            await db.SaveChangesAsync();
        }

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Remover, gravar: true));

        Assert.True(resultado.Gravado);
        Assert.Empty(resultado.Depois);
        Assert.Equal(0, ContarRegras(banco, Cliente));
        Assert.Equal(1, ContarRegras(banco, "OUTRA"));
        await using var leitura = Contexto(banco);
        Assert.Equal(1, await leitura.EquipamentosIa.CountAsync(e => e.ClienteId == Cliente));

        // Depois de remover, a carga unica aceita de novo.
        Assert.True((await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true))).Gravado);
    }

    // ------------------------------------------------------------------
    // Banco
    // ------------------------------------------------------------------

    [Fact]
    public async Task BancoInexistente_NuncaCria()
    {
        var caminho = Path.Combine(_root, "nao-existe.db");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(caminho, arquivo: null, acao: CadastroRegrasTagAcao.Listar)));

        Assert.Contains("nunca cria banco", ex.Message);
        Assert.False(File.Exists(caminho));
    }

    [Fact]
    public async Task BancoSemAMigrationT43_Recusa_SemGravar()
    {
        var banco = CriarBanco(ateMigracao: Migracao37);
        var hash = Hash(banco);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true)));

        Assert.Contains("nao tem a migration T43", ex.Message);
        Assert.Equal(hash, Hash(banco));
    }

    // ------------------------------------------------------------------
    // BACKLOG 43 (A5): opcao "so evidencia independente" (TagsIaConfig)
    // ------------------------------------------------------------------

    private const string RegrasComSoEvidencia = """
        {
          "cliente": "PLANTA-A",
          "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 500 } ],
          "somenteEvidenciaIndependente": [ { "tag": "NIVEL", "observacao": "so regras" } ]
        }
        """;

    private const string LinhaSoEvidencia =
        "PLANTA-A NIVEL somente-evidencia | Ativo=1 | Detectores=so evidencia independente (sem os 6 da media)";

    [Fact]
    public async Task SoEvidencia_Gravar_LigaATagNoTagsIaConfig_SoDoCliente()
    {
        var banco = CriarBanco();

        var simulacao = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComSoEvidencia)));
        Assert.Contains(LinhaSoEvidencia, simulacao.Planejado.Select(r => r.Descrever()));
        Assert.Equal(0, ContarSoEvidencia(banco));

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComSoEvidencia), gravar: true));

        Assert.True(resultado.Gravado);
        Assert.Contains(LinhaSoEvidencia, resultado.Depois.Select(r => r.Descrever()));
        await using var db = Contexto(banco);
        var configs = await db.TagsIaConfig.AsNoTracking().ToListAsync();
        Assert.True(configs.Single(c => c.ClienteId == Cliente && c.TagName == "NIVEL").SomenteEvidenciaIndependente);
        Assert.Equal(1, ContarSoEvidencia(banco));

        var listar = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Listar));
        Assert.Contains(LinhaSoEvidencia, listar.Antes.Select(r => r.Descrever()));
    }

    [Theory]
    [InlineData(CadastroRegrasTagAcao.Desativar)]
    [InlineData(CadastroRegrasTagAcao.Remover)]
    public async Task SoEvidencia_DesativarOuRemover_DesligaAOpcao(CadastroRegrasTagAcao acao)
    {
        var banco = CriarBanco();
        await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComSoEvidencia), gravar: true));

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: acao, gravar: true));

        Assert.True(resultado.Gravado);
        Assert.DoesNotContain(resultado.Depois, r => r.Tipo == RegraTagCadastrada.SomenteEvidencia);
        Assert.Equal(0, ContarSoEvidencia(banco));
    }

    [Fact]
    public async Task SoEvidencia_TagSemNenhumaRegraNoArquivo_Recusa()
    {
        var banco = CriarBanco();
        const string json = """
            { "cliente": "PLANTA-A",
              "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 500 } ],
              "somenteEvidenciaIndependente": [ { "tag": "VIDA" } ] }
            """;

        var ex = await Assert.ThrowsAsync<FormatException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(json), gravar: true)));

        Assert.Contains("somenteEvidenciaIndependente[0] (VIDA)", ex.Message);
        Assert.Contains("ficaria sem nenhum detector", ex.Message);
        Assert.Equal(0, ContarRegras(banco));
    }

    [Fact]
    public async Task SoEvidencia_TagRepetida_ETagProibida_Recusa()
    {
        var banco = CriarBanco();
        const string json = """
            { "cliente": "PLANTA-A",
              "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 500 } ],
              "somenteEvidenciaIndependente": [ { "tag": "NIVEL" }, { "tag": "NIVEL" } ] }
            """;

        var ex = await Assert.ThrowsAsync<FormatException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(json), gravar: true)));
        Assert.Contains("tag repetida", ex.Message);

        var ex2 = await Assert.ThrowsAsync<FormatException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComSoEvidencia), gravar: true, proibida: t => t == "NIVEL")));
        Assert.Contains("somenteEvidenciaIndependente[0] (NIVEL): a tag está na lista de tags proibidas", ex2.Message);
    }

    [Fact]
    public async Task SoEvidencia_AtivoFalse_NaoLiga()
    {
        var banco = CriarBanco();
        const string json = """
            { "cliente": "PLANTA-A",
              "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 500 } ],
              "somenteEvidenciaIndependente": [ { "tag": "NIVEL", "ativo": false } ] }
            """;

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(json), gravar: true));

        Assert.True(resultado.Gravado);
        Assert.Equal(0, ContarSoEvidencia(banco));
    }

    [Fact]
    public async Task BancoComT43SemAMigrationA5_Recusa_SemGravar()
    {
        var banco = CriarBanco(ateMigracao: "20261124152804_T43_AddRegrasTag");
        var hash = Hash(banco);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true)));

        Assert.Contains("nao tem a migration T43_A5_SomenteEvidenciaIndependente", ex.Message);
        Assert.Equal(hash, Hash(banco));
    }

    private static int ContarSoEvidencia(string banco)
    {
        using var db = Contexto(banco);
        return db.TagsIaConfig.AsNoTracking().Count(c => c.SomenteEvidenciaIndependente);
    }

    // ------------------------------------------------------------------
    // BACKLOG 44 (etapa 44.1): balanco de massa (TagsBalancosMassaIa)
    // ------------------------------------------------------------------

    // ENTRA nao esta em TagsIaConfig (vazao so lida no historico); VIDA esta.
    private const string RegrasComBalanco = """
        {
          "cliente": "PLANTA-A",
          "faixaValida": [ { "tag": "NIVEL", "minimo": 0, "maximo": 500 } ],
          "balancoMassa": [ { "tag": "NIVEL", "fluxos": "ENTRA=1;VIDA=-0.5", "coeficiente": 0.04, "toleranciaDeficit": 2.5,
                              "saltoMaximoPorMinuto": 30, "equipamento": "Motor 1", "observacao": "fisica, a confirmar" } ]
        }
        """;

    private const string LinhaBalanco =
        "PLANTA-A NIVEL balanco-massa | Ativo=1 | Fluxos=ENTRA=+1;VIDA=-0.5 Coeficiente=0.04 Vies=0 ToleranciaDeficit=2.5 " +
        "SaltoMaximo=30 Janela=(padrao) Persistencia=(padrao) Nivel=[-, -] Equipamento=Motor 1 | obs: fisica, a confirmar";

    [Fact]
    public async Task Balanco_SimulacaoGravarEListar_LidoDeVoltaIgualAoPlano()
    {
        var banco = CriarBanco();
        var hash = Hash(banco);

        var simulacao = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComBalanco)));
        Assert.False(simulacao.Gravado);
        Assert.Contains(LinhaBalanco, simulacao.Planejado.Select(r => r.Descrever()));
        Assert.Equal(hash, Hash(banco));

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComBalanco), gravar: true));

        Assert.True(resultado.Gravado);
        Assert.Equal(2, resultado.Depois.Count);
        Assert.Contains(LinhaBalanco, resultado.Depois.Select(r => r.Descrever()));
        await using (var db = Contexto(banco))
        {
            var linha = await db.TagsBalancosMassaIa.AsNoTracking().Include(b => b.EquipamentoIa).SingleAsync();
            Assert.Equal((Cliente, "NIVEL", "ENTRA=+1;VIDA=-0.5"), (linha.ClienteId, linha.TagName, linha.Fluxos));
            Assert.Equal((0.04, 0.0, 2.5, 30.0), (linha.Coeficiente, linha.Vies, linha.ToleranciaDeficit, linha.SaltoMaximoPorMinuto!.Value));
            Assert.Equal("Motor 1", linha.EquipamentoIa!.Nome);
            Assert.True(linha.Ativo);
        }

        var listar = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Listar));
        Assert.Contains(LinhaBalanco, listar.Antes.Select(r => r.Descrever()));
    }

    [Fact]
    public async Task Balanco_SemEquipamento_GravaNulo()
    {
        var banco = CriarBanco(equipamentos: []);
        const string json = """
            { "cliente": "PLANTA-A",
              "balancoMassa": [ { "tag": "NIVEL", "fluxos": "ENTRA=1", "coeficiente": 1, "toleranciaDeficit": 1 } ] }
            """;

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(json), gravar: true));

        Assert.Contains("Equipamento=-", Assert.Single(resultado.Depois).Parametros);
        await using var db = Contexto(banco);
        Assert.Null((await db.TagsBalancosMassaIa.AsNoTracking().SingleAsync()).EquipamentoIaId);
    }

    [Fact]
    public async Task Balanco_TagsComPrefixoNoBanco_NivelEVazoesComAGrafiaDoBanco()
    {
        var banco = CriarBanco(tags: ["PLANTA-A.VIDA", "PLANTA-A.M1.EST", "PLANTA-A.NIVEL"]);
        const string json = """
            { "cliente": "PLANTA-A",
              "balancoMassa": [ { "tag": "NIVEL", "fluxos": "ENTRA=1;VIDA=-0.5;OUTRO.SAI=-1", "coeficiente": 1, "toleranciaDeficit": 1 } ] }
            """;

        await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(json), gravar: true));

        await using var db = Contexto(banco);
        var linha = await db.TagsBalancosMassaIa.AsNoTracking().SingleAsync();
        Assert.Equal("PLANTA-A.NIVEL", linha.TagName);
        // Monitorada: grafia de TagsIaConfig; sem '.': ganha o prefixo; com '.': como veio.
        Assert.Equal("PLANTA-A.ENTRA=+1;PLANTA-A.VIDA=-0.5;OUTRO.SAI=-1", linha.Fluxos);
    }

    [Fact]
    public async Task Balanco_NivelNaoMonitorado_OuEquipamentoAusente_Recusa()
    {
        var semNivel = CriarBanco(tags: ["VIDA"]);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(semNivel, Arquivo(RegrasComBalanco), gravar: true)));
        Assert.Contains("NIVEL: nao esta em TagsIaConfig do cliente PLANTA-A", ex.Message);

        var semEquipamento = CriarBanco(equipamentos: []);
        var hash = Hash(semEquipamento);
        var ex2 = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(semEquipamento, Arquivo(RegrasComBalanco), gravar: true)));
        Assert.Contains("equipamento 'Motor 1' nao esta cadastrado no cliente PLANTA-A", ex2.Message);
        Assert.Equal(hash, Hash(semEquipamento));
        Assert.Equal(0, ContarRegras(semEquipamento));
    }

    [Fact]
    public async Task Balanco_VazaoProibida_NoArquivoOuPeloNomeGravado_Recusa()
    {
        var banco = CriarBanco();
        var ex = await Assert.ThrowsAsync<FormatException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComBalanco), gravar: true, proibida: t => t == "ENTRA")));
        Assert.Contains("a vazão ENTRA está na lista de tags proibidas", ex.Message);

        var comPrefixo = CriarBanco(tags: ["PLANTA-A.VIDA", "PLANTA-A.NIVEL"]);
        var ex2 = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(comPrefixo, Arquivo(RegrasComBalanco), gravar: true, proibida: t => t == "PLANTA-A.ENTRA")));
        Assert.Contains("a vazao PLANTA-A.ENTRA esta na lista de tags proibidas do cliente", ex2.Message);
        Assert.Equal(0, ContarRegras(comPrefixo));
    }

    [Fact]
    public async Task Balanco_Desativar_ERemover_SoDoCliente_ECargaUnica()
    {
        var banco = CriarBanco();
        await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComBalanco), gravar: true));

        // Carga unica vale tambem para um cliente com balanco.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComBalanco), gravar: true)));
        Assert.Contains("ja tem 2 regra(s) cadastrada(s)", ex.Message);

        var desativar = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Desativar, gravar: true));
        Assert.All(desativar.Depois, r => Assert.False(r.Ativo));
        await using (var db = Contexto(banco))
        {
            var linha = await db.TagsBalancosMassaIa.AsNoTracking().SingleAsync();
            Assert.False(linha.Ativo);
            Assert.NotNull(linha.DataAtualizacao);
            db.TagsIaConfig.Add(new TagIaConfig { ClienteId = "OUTRA", TagName = "N", IaAtiva = true });
            db.TagsBalancosMassaIa.Add(new TagBalancoMassaIa
                { ClienteId = "OUTRA", TagName = "N", Fluxos = "E=+1", Coeficiente = 1, ToleranciaDeficit = 1 });
            await db.SaveChangesAsync();
        }

        var remover = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Remover, gravar: true));

        Assert.Empty(remover.Depois);
        Assert.Equal(0, ContarRegras(banco, Cliente));
        Assert.Equal(1, ContarRegras(banco, "OUTRA"));
    }

    // ------------------------------------------------------------------
    // BACKLOG 45 (decisao 3): relacoes entre tags so pela API
    // ------------------------------------------------------------------

    private const string RegrasComRelacao = """
        {
          "cliente": "PLANTA-A",
          "faixaValida":  [ { "tag": "NIVEL", "minimo": 0, "maximo": 500 } ],
          "relacoesTags": [ { "tag": "NIVEL", "nome": "R1", "entradas": "VIDA=0.5", "intercepto": 1,
                              "sigma1Minuto": 1, "toleranciaDesvio": 6, "multiplicador": 6 } ]
        }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Relacao_ArquivoComRelacoes_RecusadoInteiro_NadaGravado(bool gravar)
    {
        var banco = CriarBanco();
        var hash = Hash(banco);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComRelacao), gravar: gravar)));

        Assert.Contains("O arquivo tem 1 relacao(oes) entre tags (secao relacoesTags)", ex.Message);
        Assert.Contains("api/relacoes-tags", ex.Message);
        Assert.Equal(hash, Hash(banco));
        Assert.Equal(0, ContarRegras(banco));
    }

    [Fact]
    public async Task Relacao_LinhasDaApi_NaoSaoTocadas_NemContamNaCargaUnica()
    {
        var banco = CriarBanco();
        await using (var db = Contexto(banco))
        {
            db.TagsRelacoesIa.Add(new TagRelacaoIa
            {
                ClienteId = Cliente, TagName = "NIVEL", Nome = "R1", Entradas = "VIDA=0.5",
                Intercepto = 1, Sigma1Minuto = 1, ToleranciaDesvio = 6, Multiplicador = 6
            });
            await db.SaveChangesAsync();
        }

        // Carga unica: a relacao (da API) nao conta como regra do cadastrar-regras.
        var cadastro = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true));
        Assert.True(cadastro.Gravado);
        Assert.DoesNotContain(cadastro.Depois, r => r.Descrever().Contains("R1", StringComparison.Ordinal));

        await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Desativar, gravar: true));
        await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Remover, gravar: true));

        Assert.Equal(0, ContarRegras(banco, Cliente));
        await using var depois = Contexto(banco);
        var relacao = await depois.TagsRelacoesIa.AsNoTracking().SingleAsync();
        Assert.True(relacao.Ativo);
        Assert.Null(relacao.DataAtualizacao);
    }

    [Fact]
    public async Task BancoComA5SemAMigrationT44_Recusa_SemGravar()
    {
        var banco = CriarBanco(ateMigracao: "20261124193324_T43_A5_SomenteEvidenciaIndependente");
        var hash = Hash(banco);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true)));

        Assert.Contains("nao tem a migration T44_BalancoMassa", ex.Message);
        Assert.Equal(hash, Hash(banco));
    }

    // ------------------------------------------------------------------
    // T45.5: rotulos dos estados (TagsEstadosEquipamentoIa.RotulosEstados)
    // ------------------------------------------------------------------

    private const string RegrasComRotulos = """
        {
          "cliente": "PLANTA-A",
          "estadoEquipamento": [ { "tag": "M1.EST", "equipamento": "Motor 1", "estadosAnomalos": "3=Defeito",
                                   "rotulosEstados": "0=Parado; 1=Girando ;3=Defeito", "observacao": "manual do motor" } ]
        }
        """;

    [Fact]
    public async Task Rotulos_SimulacaoGravarEListar_LidosDeVoltaNaFormaCanonica()
    {
        var banco = CriarBanco();
        const string linha =
            "PLANTA-A M1.EST estado-equipamento | Ativo=1 | Equipamento=Motor 1 Estados=3=Defeito TolEstado=0.001 " +
            "Rotulos=0=Parado;1=Girando;3=Defeito | obs: manual do motor";

        var simulacao = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComRotulos)));
        Assert.Equal([linha], simulacao.Planejado.Select(r => r.Descrever()));
        Assert.Equal(0, ContarRegras(banco));

        var gravado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(RegrasComRotulos), gravar: true));
        Assert.Equal([linha], gravado.Depois.Select(r => r.Descrever()));

        await using var db = Contexto(banco);
        var estado = await db.TagsEstadosEquipamentoIa.AsNoTracking().SingleAsync();
        Assert.Equal(("3=Defeito", "0=Parado;1=Girando;3=Defeito"), (estado.EstadosAnomalos, estado.RotulosEstados));

        var listar = await CadastroRegrasTag.RunAsync(Opcoes(banco, arquivo: null, acao: CadastroRegrasTagAcao.Listar));
        Assert.Equal([linha], listar.Antes.Select(r => r.Descrever()));
    }

    [Fact]
    public async Task Rotulos_SemOCampo_GravaNulo_EADescricaoNaoMuda()
    {
        var banco = CriarBanco();

        var resultado = await CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true));

        // Mesma descricao de antes da T45.5 (Esperado, acima).
        Assert.Equal(EsperadoOrdenado, resultado.Depois.Select(r => r.Descrever()));
        await using var db = Contexto(banco);
        Assert.Null((await db.TagsEstadosEquipamentoIa.AsNoTracking().SingleAsync()).RotulosEstados);
    }

    [Fact]
    public async Task BancoComT45SemAMigrationT45_5_Recusa_SemGravar()
    {
        var banco = CriarBanco(ateMigracao: "20261125163107_T45_RelacaoTags");
        var hash = Hash(banco);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CadastroRegrasTag.RunAsync(Opcoes(banco, Arquivo(Regras), gravar: true)));

        Assert.Contains("nao tem a migration T45_5_RotulosEstados", ex.Message);
        Assert.Equal(hash, Hash(banco));
    }

    // ------------------------------------------------------------------
    // Tags proibidas lidas da configuracao (mesma secao da API)
    // ------------------------------------------------------------------

    [Fact]
    public void TagsProibidas_LidasEmCamadas_PorCliente()
    {
        var a = Path.Combine(_root, "a.json");
        var b = Path.Combine(_root, "b.json");
        File.WriteAllText(a, """{ "AnomalyDetection": { "RegimeOperacional": { "TagsProibidasPorCliente": { "OUTRA": [ "Z" ] } } } }""");
        File.WriteAllText(b, """{ "AnomalyDetection": { "RegimeOperacional": { "TagsProibidasPorCliente": { "planta-a": [ "GAB.1", "GAB.2" ] } } } }""");
        var log = new StringWriter();

        var opcoes = TagsProibidas.Carregar([a, b], Cliente, log);

        Assert.True(opcoes.IsForbidden(Cliente, "GAB.2"));
        Assert.False(opcoes.IsForbidden(Cliente, "Z"));
        Assert.Contains("Tags proibidas do cliente PLANTA-A: 2 (fontes: a.json, b.json)", log.ToString());
        Assert.DoesNotContain("AVISO", log.ToString());
    }

    [Fact]
    public void TagsProibidas_SemListaDoCliente_Avisa_EArquivoAusente_Recusa()
    {
        var a = Path.Combine(_root, "a.json");
        File.WriteAllText(a, "{}");
        var log = new StringWriter();

        var opcoes = TagsProibidas.Carregar([a], Cliente, log);

        Assert.False(opcoes.IsForbidden(Cliente, "QUALQUER"));
        Assert.Contains("AVISO: nenhuma tag proibida configurada para o cliente PLANTA-A", log.ToString());
        Assert.Throws<FileNotFoundException>(() => TagsProibidas.Carregar([Path.Combine(_root, "x.json")], Cliente, log));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private CadastroRegrasTagOptions Opcoes(
        string banco, string? arquivo, bool gravar = false, CadastroRegrasTagAcao acao = CadastroRegrasTagAcao.Cadastrar,
        string cliente = Cliente, Func<string, bool>? proibida = null, TextWriter? log = null) =>
        new()
        {
            BancoPath = banco,
            ClienteId = cliente,
            Acao = acao,
            ArquivoPath = arquivo,
            Gravar = gravar,
            TagProibida = proibida,
            Log = log
        };

    private string Arquivo(string json)
    {
        var caminho = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(caminho, json);
        return caminho;
    }

    /// <summary>SQLite em arquivo temporario com a cadeia de migrations, tags monitoradas e equipamentos.</summary>
    private string CriarBanco(
        string? ateMigracao = null, string[]? tags = null, (string Cliente, string Nome)[]? equipamentos = null)
    {
        var caminho = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".db");
        using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                   .UseSqlite($"Data Source={caminho};Pooling=False").Options))
        {
            if (ateMigracao is null)
                db.Database.Migrate();
            else
                db.GetService<IMigrator>().Migrate(ateMigracao);
            // SQL direto: funciona em qualquer migration (A5 acrescentou uma coluna ao TagsIaConfig).
            foreach (var tag in tags ?? ["VIDA", "M1.EST", "NIVEL"])
                db.Database.ExecuteSqlRaw(
                    "INSERT INTO \"TagsIaConfig\" (\"ClienteId\", \"TagName\", \"IaAtiva\", \"DataConfiguracao\") VALUES ({0}, {1}, 1, {2})",
                    Cliente, tag, "2026-11-24 00:00:00");
            db.Database.ExecuteSqlRaw(
                    "INSERT INTO \"TagsIaConfig\" (\"ClienteId\", \"TagName\", \"IaAtiva\", \"DataConfiguracao\") VALUES ({0}, {1}, 1, {2})",
                    "OUTRA", "VIDA", "2026-11-24 00:00:00");
            foreach (var (cliente, nome) in equipamentos ?? [(Cliente, "Motor 1")])
                db.EquipamentosIa.Add(new EquipamentoIa { ClienteId = cliente, Nome = nome });
            db.SaveChanges();
        }

        return caminho;
    }

    private static AppDbContext Contexto(string banco) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={banco};Pooling=False").Options);

    private static int ContarRegras(string banco, string? cliente = null, bool somenteAtivas = false)
    {
        using var db = Contexto(banco);
        bool Filtro(string c, bool ativo) => (cliente == null || c == cliente) && (!somenteAtivas || ativo);
        return db.TagsContadoresVidaIa.AsNoTracking().AsEnumerable().Count(l => Filtro(l.ClienteId, l.Ativo)) +
               db.TagsEstadosEquipamentoIa.AsNoTracking().AsEnumerable().Count(l => Filtro(l.ClienteId, l.Ativo)) +
               db.TagsFaixasValidasIa.AsNoTracking().AsEnumerable().Count(l => Filtro(l.ClienteId, l.Ativo)) +
               db.TagsValoresCongeladosIa.AsNoTracking().AsEnumerable().Count(l => Filtro(l.ClienteId, l.Ativo)) +
               // BACKLOG 44: tabela do balanco (vazia nos testes da T43 sem balanco).
               (TabelaBalancoExiste(db)
                   ? db.TagsBalancosMassaIa.AsNoTracking().AsEnumerable().Count(l => Filtro(l.ClienteId, l.Ativo))
                   : 0);
    }

    private static bool TabelaBalancoExiste(AppDbContext db) =>
        db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = 'TagsBalancosMassaIa'")
            .AsEnumerable().Single() > 0;

    private static string Hash(string arquivo)
    {
        SqliteConnection.ClearAllPools();
        // Mesmo criterio do teste do cadastrar-regimes: .db e conteudo do -wal (vazio = ausente).
        var wal = arquivo + "-wal";
        var conteudoWal = File.Exists(wal) && new FileInfo(wal).Length > 0
            ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(wal)))
            : "sem-wal";
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(arquivo))) + "|" + conteudoWal;
    }
}
