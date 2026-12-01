using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.BehaviorProfiles;

namespace IAApi.Tests.Detection;

/// <summary>
/// O padrão sem TagContextoIa passou de um texto fixo para vazio. O perfil
/// resolvido tem de ser o mesmo; os tipos reconhecidos continuam decidindo.
/// </summary>
public sealed class TagBehaviorProfileTipoVazioTests
{
    private const string PadraoAntigo = "perfil-comportamental";

    private static readonly DateTime Inicio = new(2026, 11, 13, 12, 0, 0, DateTimeKind.Unspecified);

    public static TheoryData<string, string> Casos()
    {
        var casos = new TheoryData<string, string>();
        foreach (var serie in new[] { "vazia", "curta", "continua", "discreta", "contador", "constante" })
        foreach (var tag in new[] { "PK2.TAG24", "BOMBA.STATUS", "VAZAO.CONTADOR", "PIC.SP" })
            casos.Add(serie, tag);
        return casos;
    }

    [Theory]
    [MemberData(nameof(Casos))]
    public void TipoVazio_MesmoPerfilDoPadraoAntigo(string serie, string tag)
    {
        var antigo = Resolver(PadraoAntigo, serie, tag);
        var novo = Resolver("", serie, tag);

        Assert.Equal(antigo.Type, novo.Type);
        Assert.Equal(antigo.Confidence, novo.Confidence);
        Assert.Equal(antigo.Reason, novo.Reason);
    }

    [Theory]
    [InlineData("digital", TagBehaviorType.Discrete)]
    [InlineData("contador", TagBehaviorType.Counter)]
    [InlineData("analogico", TagBehaviorType.Continuous)]
    [InlineData("setpoint", TagBehaviorType.Setpoint)]
    public void TipoDeclarado_ContinuaDecidindo(string tipo, TagBehaviorType esperado)
    {
        Assert.Equal(esperado, Resolver(tipo, "continua", "PK2.TAG24").Type);
        Assert.Equal(esperado, new DeclaredTagTypeParser().Parse(tipo, "teste").Kind);
    }

    private static TagBehaviorProfile Resolver(string tipoTag, string serie, string tag) =>
        new TagBehaviorProfileResolver().Resolve(new DetectorInput
        {
            ClienteId = "PK2",
            TagName = tag,
            TipoTag = tipoTag,
            ValorAtual = 1,
            DataHoraAtual = Inicio.AddMinutes(500),
            Historico = Serie(serie)
                .Select((v, i) => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i), Valor = v })
                .ToList()
        });

    private static IEnumerable<double> Serie(string nome) => nome switch
    {
        "vazia" => [],
        "curta" => [1, 2, 3, 4],
        "continua" => Enumerable.Range(0, 120).Select(i => 100 + 5 * Math.Sin(i / 7.0) + i * 0.013),
        "discreta" => Enumerable.Range(0, 120).Select(i => i / 10 % 2 == 0 ? 0.0 : 2.0),
        "contador" => Enumerable.Range(0, 120).Select(i => i * 60.0),
        "constante" => Enumerable.Repeat(450.0, 120),
        _ => throw new ArgumentOutOfRangeException(nameof(nome))
    };
}
