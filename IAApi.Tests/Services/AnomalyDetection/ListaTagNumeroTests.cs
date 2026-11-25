using IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// BACKLOG 45 (etapa 45.1): parser comum das listas <c>tag=número;...</c>
/// (vazões do balanço, entradas e condição da relação entre tags).
///
/// A primeira parte trava as mensagens EXATAS do <see cref="FluxosBalancoMapa"/>
/// (T44), que passou a usar o parser comum: a extração não pode mudar nenhuma
/// mensagem nem a ordem das conferências. Nomes fictícios.
/// </summary>
public class ListaTagNumeroTests
{
    private static readonly string TagLonga = new('x', 257);

    public static TheoryData<string?, string> FluxosMensagens() => new()
    {
        { null, "A lista de vazões está vazia." },
        { "   ", "A lista de vazões está vazia." },
        { "A=1;;B=-1", "Entrada vazia em 'A=1;;B=-1'." },
        { " A=1 ; ", "Entrada vazia em ' A=1 ; '." },
        { "A=1;B", "Entrada 'B' sem '=' (use tag=fator, com + para entrada e - para saída)." },
        { "=1", "Tag vazia em '=1'." },
        { TagLonga + "=1", $"Tag com mais de 256 caracteres em '{TagLonga}=1'." },
        { "A=x", "Fator 'x' inválido em 'A=x' (número com ponto decimal, + entrada, - saída)." },
        { "A = NaN ", "Fator 'NaN' inválido em 'A = NaN' (número com ponto decimal, + entrada, - saída)." },
        { "A=0", "Fator zero em 'A=0' (use + para entrada e - para saída)." },
        { "A=1;a=-1", "Tag a repetida em 'A=1;a=-1'." },
        // Ordem das conferências: a 1ª entrada inválida decide.
        { "A=0;B", "Fator zero em 'A=0' (use + para entrada e - para saída)." },
        { "A=1;A=x", "Fator 'x' inválido em 'A=x' (número com ponto decimal, + entrada, - saída)." },
    };

    [Theory]
    [MemberData(nameof(FluxosMensagens))]
    public void Fluxos_MensagensExatas_NaoMudam(string? texto, string esperado)
    {
        Assert.False(FluxosBalancoMapa.TryParse(texto, out var mapa, out var erro));
        Assert.Null(mapa);
        Assert.Equal(esperado, erro);
    }

    [Fact]
    public void Fluxos_Valido_MesmoResultadoDeAntes()
    {
        Assert.True(FluxosBalancoMapa.TryParse(" E = 1 ; S=-0.5 ", out var mapa, out var erro));
        Assert.Null(erro);
        Assert.Equal("E=+1;S=-0.5", mapa!.Formatar());
        Assert.Equal(256, FluxosBalancoMapa.TamanhoMaximoTag);
    }
}
