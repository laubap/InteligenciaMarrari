using System.Text.Json;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.AspNetCore.Mvc;
using static IAApi.Tests.RelacaoTags.SeriesSinteticas;

namespace IAApi.Tests.RelacaoTags;

// T45.5: rótulos de todos os valores do estado do equipamento
// (TagEstadoEquipamentoIa.RotulosEstados): validação, arquivo de regras e as
// rotas tags-estado e estados. Offline: SQLite em memória e histórico falso;
// nada de Bridge nem banco real; nomes fictícios (fora o teste que lê o
// arquivo versionado do PK2, que só lê o JSON).
public sealed class RotulosEstadosTests
{
    private static readonly DateTime Inicio = new(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified);
    private static readonly DateTime Agora = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Unspecified);
    private const string Cliente = RelacaoTagsAmbiente.Cliente;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // ------------------------------------------------------------------
    // Validação
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0=Parada;1=Partindo;2=Operando;3=Parando;4=Falha;5=Manutenção")]
    [InlineData("4=Falha")]
    [InlineData("0=Parada;2=Operando")]          // o valor anômalo não precisa estar nos rótulos
    public void Validar_RotulosValidosOuAusentes_SemErro(string? rotulos)
    {
        Assert.Empty(RegrasTagValidacao.Validar(Linha(rotulos), exigirEquipamento: false));
    }

    [Theory]
    [InlineData("0=Parada;0=Outra", "repetido")]
    [InlineData("0Parada", "sem '='")]
    [InlineData("0=", "Rótulo vazio")]
    [InlineData("x=Parada", "inválido")]
    [InlineData("0=Parada;;1=Partindo", "Entrada vazia")]
    public void Validar_RotulosMalFormados_UmErroComOCampo(string rotulos, string trecho)
    {
        var erro = Assert.Single(RegrasTagValidacao.Validar(Linha(rotulos), exigirEquipamento: false));
        Assert.StartsWith("RotulosEstados: ", erro);
        Assert.Contains(trecho, erro);
    }

    [Fact]
    public void Validar_MesmoValorComRotuloDiferenteDoAnomalo_Recusa()
    {
        var erro = Assert.Single(RegrasTagValidacao.Validar(Linha("0=Parada;4=Defeito"), exigirEquipamento: false));
        Assert.Equal("RotulosEstados: o valor 4 tem o rótulo 'Defeito', diferente de 'Falha' em EstadosAnomalos.", erro);
        // Caixa conta: o texto aparece igual na tela e na mensagem.
        Assert.Single(RegrasTagValidacao.Validar(Linha("4=falha"), exigirEquipamento: false));
    }

    [Fact]
    public void Validar_ToleranciaCasandoDoisRotulos_Recusa()
    {
        var linha = Linha("0=Parada;1=Partindo;4=Falha");
        linha.ToleranciaEstado = 0.5;

        var erro = Assert.Single(RegrasTagValidacao.Validar(linha, exigirEquipamento: false));
        Assert.Contains("RotulosEstados", erro);
        Assert.Contains("metade da distância", erro);
    }

    // ------------------------------------------------------------------
    // Arquivo de regras (cadastrar-regras e --regras)
    // ------------------------------------------------------------------

    [Fact]
    public void Arquivo_RotulosNaFormaCanonica_EstadosAnomalosSemMudanca()
    {
        var plano = RegrasTagArquivo.Ler(Arquivo("\"rotulosEstados\": \" 0 = Parada ; 2.0=Operando;4=Falha \","), "PLANTA");

        var linha = Assert.Single(plano.EstadosEquipamento).Linha;
        Assert.Equal("0=Parada;2=Operando;4=Falha", linha.RotulosEstados);
        Assert.Equal("4=Falha", linha.EstadosAnomalos);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"rotulosEstados\": \"\",")]
    [InlineData("\"rotulosEstados\": \"  \",")]
    [InlineData("\"rotulosEstados\": null,")]
    public void Arquivo_SemRotulos_Nulo(string campo)
    {
        var plano = RegrasTagArquivo.Ler(Arquivo(campo), "PLANTA");

        Assert.Null(Assert.Single(plano.EstadosEquipamento).Linha.RotulosEstados);
    }

    [Theory]
    [InlineData("\"rotulosEstados\": \"0=Parada;0=Outra\",", "repetido")]
    [InlineData("\"rotulosEstados\": \"0=Parada;4=Defeito\",", "diferente de 'Falha'")]
    public void Arquivo_RotulosInvalidos_Recusa(string campo, string trecho)
    {
        var ex = Assert.Throws<FormatException>(() => RegrasTagArquivo.Ler(Arquivo(campo), "PLANTA"));

        Assert.Contains("RotulosEstados", ex.Message);
        Assert.Contains(trecho, ex.Message);
    }

    [Fact]
    public void Arquivo_DoPk2Versionado_TemOsRotulosDoDicionarioDoClp_ESoFalhaComoAnomalo()
    {
        var caminho = Path.Combine(RaizDoRepositorio(), "config", "regras", "regras_PK2.json");

        var estados = RegrasTagArquivo.LerArquivo(caminho, "PK2").EstadosEquipamento
            .Select(e => e.Linha)
            .ToDictionary(l => l.TagName);

        Assert.Equal(["TAG42", "TAG43", "TAG45"], estados.Keys.Order(StringComparer.Ordinal));
        const string bombas = "0=Parada;1=Partindo;2=Operando;3=Parando;4=Falha;5=Manutenção";
        Assert.Equal(bombas, estados["TAG42"].RotulosEstados);
        Assert.Equal(bombas, estados["TAG43"].RotulosEstados);
        Assert.Equal("0=Fechada;1=Abrindo;2=Aberta;3=Fechando;4=Falha", estados["TAG45"].RotulosEstados);
        Assert.All(estados.Values, l =>
        {
            Assert.Equal("4=Falha", l.EstadosAnomalos);
            Assert.Contains("Rotulos: dicionario do CLP", l.Observacao);
        });
    }

    // ------------------------------------------------------------------
    // Rota tags-estado
    // ------------------------------------------------------------------

    [Fact]
    public async Task TagsEstado_DevolveOsRotulos_NuloSemRotulosSoRegimeOuTextoInvalido()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoAsync(amb, Estado1, "Bomba 1", "0=Parada;2=Operando;4=Falha");
        await CriarEstadoAsync(amb, Estado2, "Bomba 2", "0=Fechada;4=Falha", ativo: false);
        await CriarEstadoAsync(amb, "EST_3", "Bomba 3", null);
        await CriarEstadoAsync(amb, "EST_5", "Bomba 5", "texto inválido no banco");
        await CriarEstadoAsync(amb, "EST_9", "Bomba de outro cliente", "0=Outro", cliente: "OUTRO");
        amb.Contexto.TagsRegimesOperacionaisIa.Add(new TagRegimeOperacionalIa
        {
            ClienteId = Cliente, TagName = "MEDIDA_1", TagRegime = "EST_4", Ativo = true
        });
        await amb.Contexto.SaveChangesAsync();

        var r = amb.Servico.ListarTagsEstado(Cliente);

        Assert.Equal([Estado1, Estado2, "EST_3", "EST_4", "EST_5"], r.Tags.Select(t => t.Tag));
        Assert.Equal(
            ["0=Parada", "2=Operando", "4=Falha"],
            r.Tags[0].RotulosEstados!.Select(x => $"{x.Valor}={x.Rotulo}"));
        // Linha inativa: os rótulos continuam descritivos.
        Assert.Equal(["0=Fechada", "4=Falha"], r.Tags[1].RotulosEstados!.Select(x => $"{x.Valor}={x.Rotulo}"));
        Assert.Null(r.Tags[2].RotulosEstados);
        Assert.Null(r.Tags[3].RotulosEstados);
        Assert.Null(r.Tags[4].RotulosEstados);
        Assert.Empty(amb.Historico.Buscas);
    }

    [Fact]
    public async Task TagsEstado_Json_CampoRotulosEstados_ComValorERotulo_ENulo()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoAsync(amb, Estado1, "Bomba 1", "0=Parada;2=Operando");
        await CriarEstadoAsync(amb, Estado2, "Bomba 2", null);
        var controller = new RelacoesTagsController(amb.Servico, amb.Gravacao);

        var ok = Assert.IsType<OkObjectResult>(controller.TagsEstado(Cliente));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value, Web));
        var tags = json.RootElement.GetProperty("tags").EnumerateArray().ToList();

        var rotulos = tags[0].GetProperty("rotulosEstados").EnumerateArray().ToList();
        Assert.Equal(["valor", "rotulo"], rotulos[1].EnumerateObject().Select(p => p.Name));
        Assert.Equal((2.0, "Operando"), (rotulos[1].GetProperty("valor").GetDouble(), rotulos[1].GetProperty("rotulo").GetString()));
        Assert.Equal(JsonValueKind.Null, tags[1].GetProperty("rotulosEstados").ValueKind);
    }

    // ------------------------------------------------------------------
    // Rota estados
    // ------------------------------------------------------------------

    [Fact]
    public async Task Estados_CadaValorComORotulo_NuloForaDosRotulosOuSemCadastro()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoAsync(amb, "EST_1", "Bomba 1", "0=Parada;2=Operando;4=Falha");
        await CriarEstadoAsync(amb, "EST_2", "Bomba 2", null);
        // 0–29: 2; 30–49: 0; 50–59: 3 (valor sem rótulo).
        amb.Historico.Definir(Estado1, Inicio,
            Enumerable.Range(0, 60).Select(i => (double?)(i < 30 ? 2 : i < 50 ? 0 : 3)).ToList());
        amb.Historico.Definir(Estado2, Inicio, Enumerable.Range(0, 60).Select(_ => (double?)1).ToList());

        // Caixa e espaços diferentes do cadastro.
        var r = amb.Servico.ConsultarEstados(Cliente, [" est_1 ", Estado2], Inicio, Inicio.AddMinutes(60), Agora);

        Assert.Empty(r.Bloqueios);
        Assert.Equal(
            ["2:Operando|1:-:30", "0:Parada|1:-:20", "3:-|1:-:10"],
            r.Combinacoes.Select(c =>
                string.Join("|", c.Valores.Select(v => $"{v.Valor}:{v.Rotulo ?? "-"}")) + ":" + c.Minutos));
        Assert.Equal(50.0, r.Combinacoes[0].Percentual, 6);
    }

    [Fact]
    public async Task Estados_ToleranciaDaLinha_TextoInvalidoNoBanco_Nulo()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoAsync(amb, Estado1, "Bomba 1", "2=Operando", tolerancia: 0.01);
        await CriarEstadoAsync(amb, Estado2, "Bomba 2", "2=A;2=B");
        amb.Historico.Definir(Estado1, Inicio, Enumerable.Range(0, 10).Select(_ => (double?)2.005).ToList());
        amb.Historico.Definir(Estado2, Inicio, Enumerable.Range(0, 10).Select(_ => (double?)2).ToList());

        var r = amb.Servico.ConsultarEstados(Cliente, [Estado1, Estado2], Inicio, Inicio.AddMinutes(10), Agora);

        var valores = Assert.Single(r.Combinacoes).Valores;
        Assert.Equal("Operando", valores[0].Rotulo);
        Assert.Null(valores[1].Rotulo);
    }

    [Fact]
    public async Task Estados_Json_ValoresComTagValorERotulo()
    {
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoAsync(amb, Estado1, "Bomba 1", "2=Operando");
        amb.Historico.Definir(Estado1, Inicio, Enumerable.Range(0, 10).Select(_ => (double?)2).ToList());
        amb.Historico.Definir(Estado2, Inicio, Enumerable.Range(0, 10).Select(_ => (double?)0).ToList());
        var controller = new RelacoesTagsController(amb.Servico, amb.Gravacao);

        var ok = Assert.IsType<OkObjectResult>(controller.Estados(Cliente, [$"{Estado1},{Estado2}"], Inicio, Inicio.AddMinutes(10)));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value, Web));
        var combinacao = Assert.Single(json.RootElement.GetProperty("combinacoes").EnumerateArray().ToList());
        var valores = combinacao.GetProperty("valores").EnumerateArray().ToList();

        Assert.Equal(["valores", "minutos", "percentual"], combinacao.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["tag", "valor", "rotulo"], valores[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal("Operando", valores[0].GetProperty("rotulo").GetString());
        Assert.Equal(JsonValueKind.Null, valores[1].GetProperty("rotulo").ValueKind);
    }

    [Fact]
    public async Task Simular_EstadosObservadosEPedido_SemOCampoRotulo()
    {
        // A prévia continua com o formato anterior (só as rotas estados e tags-estado mudam).
        await using var amb = await RelacaoTagsAmbiente.CriarAsync();
        await CriarEstadoAsync(amb, Estado1, "Bomba 1", "2=Operando");
        Preencher(amb.Historico, Inicio, 1440);
        amb.Historico.Definir(Estado1, Inicio, Enumerable.Range(0, 1440).Select(_ => (double?)2).ToList());

        var r = amb.Servico.Simular(Pedido(Inicio, Inicio.AddMinutes(1440), condicao: [(Estado1, 2)]), Agora);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(r, Web));

        Assert.Empty(r.Bloqueios);
        var valor = json.RootElement.GetProperty("estadosObservados")[0].GetProperty("valores")[0];
        Assert.Equal(["tag", "valor"], valor.EnumerateObject().Select(p => p.Name));
        Assert.Null(typeof(ValorEstado).GetProperty("Rotulo"));
        Assert.Equal(typeof(List<EstadoObservado>),
            typeof(SimulacaoRelacaoResultado).GetProperty(nameof(SimulacaoRelacaoResultado.EstadosObservados))!.PropertyType);
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static TagEstadoEquipamentoIa Linha(string? rotulos) => new()
    {
        ClienteId = "C1",
        TagName = "EST",
        EstadosAnomalos = "4=Falha",
        RotulosEstados = rotulos
    };

    private static string Arquivo(string campoRotulos) => $$"""
        {
          "cliente": "PLANTA",
          "estadoEquipamento": [
            { "tag": "M1.EST", "equipamento": "Motor 1", "estadosAnomalos": "4=Falha", {{campoRotulos}}
              "observacao": "manual do equipamento" }
          ]
        }
        """;

    private static async Task CriarEstadoAsync(
        RelacaoTagsAmbiente amb,
        string tag,
        string equipamento,
        string? rotulos,
        bool ativo = true,
        string cliente = Cliente,
        double tolerancia = 0.001)
    {
        var linha = new EquipamentoIa { ClienteId = cliente, Nome = equipamento };
        amb.Contexto.EquipamentosIa.Add(linha);
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.TagsEstadosEquipamentoIa.Add(new TagEstadoEquipamentoIa
        {
            ClienteId = cliente,
            TagName = tag,
            Ativo = ativo,
            EquipamentoIaId = linha.Id,
            EstadosAnomalos = "4=Falha",
            RotulosEstados = rotulos,
            ToleranciaEstado = tolerancia
        });
        await amb.Contexto.SaveChangesAsync();
        amb.Contexto.ChangeTracker.Clear();
    }

    private static string RaizDoRepositorio()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "IAApi.csproj")) &&
                File.Exists(Path.Combine(dir.FullName, "config", "regras", "regras_PK2.json")))
                return dir.FullName;
        }

        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }
}
