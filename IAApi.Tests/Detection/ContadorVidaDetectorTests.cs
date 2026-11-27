using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using IAApi.Services.AnomalyDetection.Orchestration;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using M = RegimeCombinadoMigrationTests;

namespace IAApi.Tests.Detection;

/// <summary>
/// BACKLOG 43, A2: contador de vida como evidência independente. O contador
/// vem todo do cadastro (<see cref="DetectorInput.Regras"/>); aqui só
/// contadores fictícios (+30 por minuto voltando a 0 depois de 999; +10 por
/// minuto sem volta), nada de planta.
/// </summary>
public class ContadorVidaDetectorTests
{
    private const string Cliente = "CLIENTE-TESTE";
    private static readonly DateTime Inicio = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Unspecified);

    // ------------------------------------------------------------------
    // Conta do avanço
    // ------------------------------------------------------------------

    [Fact]
    public void AvancoNormal_AplicavelSemAlarme()
    {
        var resultado = Detector().Detectar(Entrada(Passos(30, 30, 30, 30), Regra(30)));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.ScoreNormalizado);
        Assert.Equal(30, resultado.Metricas["avancoMedioPorMinuto"]);
        Assert.Equal(90, resultado.Metricas["avancoNaJanela"]);
        Assert.Equal(3, resultado.Metricas["minutosAvaliados"]);
        Assert.Equal(4, resultado.Metricas["leiturasAvaliadas"]);
        Assert.Equal(0, resultado.Metricas["avancoBaixo"]);
        Assert.Equal(
            "Contador avançou 30 por minuto nos últimos 3 min; o cadastro espera 30 por minuto (mínimo 27, tolerância 10 %).",
            resultado.Explicacao);
    }

    [Fact]
    public void ContadorParado_Confirma_MensagemSoComOCadastro()
    {
        var entrada = Entrada(Passos(30, 30, 0, 0, 0), Regra(30, valorMaximo: 999));

        var resultado = Detector().Detectar(entrada);

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(100, resultado.ScoreNormalizado);
        Assert.Equal(5, resultado.Score);
        Assert.Equal(0, resultado.Peso);
        Assert.Equal(ContadorVidaDetector.NomeDetector, resultado.Detector);
        Assert.Equal(DetectorEvidenceRole.IndependentEvidence, resultado.EvidenceRole);
        Assert.Equal(1, resultado.Metricas["contadorParado"]);
        Assert.Equal(1, resultado.Metricas["avancoBaixo"]);
        Assert.Equal(999, resultado.Metricas["valorMaximo"]);
        Assert.Equal(
            $"Contador parado em {entrada.ValorAtual} nos últimos 3 min; o cadastro espera 30 por minuto " +
            "(mínimo 27, tolerância 10 %): indica falha de comunicação ou do equipamento.",
            resultado.Explicacao);
    }

    [Fact]
    public void OutroCadastro_OutraMensagem_NadaFixoNoCodigo()
    {
        var resultado = Detector().Detectar(
            Entrada(Passos(10, 10, 10, 10, 0, 0), Regra(10, toleranciaPercentual: 20, janelaMinutos: 2)));

        Assert.True(resultado.EhAnomalia);
        Assert.Contains("nos últimos 2 min; o cadastro espera 10 por minuto (mínimo 8, tolerância 20 %)",
            resultado.Explicacao);
    }

    [Fact]
    public void G1_FraseDaMensagemComNumerosPtBr_ExplicacaoTecnicaIgual()
    {
        // Atual = 100 + 29 × 30 + 30 + 30 = 1030; mínimo = 30 × (1 − 2,5 %) = 29,25.
        var resultado = Detector().Detectar(
            Entrada(Passos(30, 30, 0, 0, 0), Regra(30, toleranciaPercentual: 2.5)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(
            "Contador parado em 1030 nos últimos 3 min; o cadastro espera 30 por minuto " +
            "(mínimo 29.25, tolerância 2.5 %): indica falha de comunicação ou do equipamento.",
            resultado.Explicacao);
        Assert.Equal(
            "Contador parado em 1.030 nos últimos 3 min; o cadastro espera 30 por minuto " +
            "(mínimo 29,25, tolerância 2,5 %): indica falha de comunicação ou do equipamento.",
            resultado.ExplicacaoCliente);
    }

    [Fact]
    public void AvancoBaixo_Confirma_SemEstarParado()
    {
        // Média de 3 min = (30 + 20 + 10) / 3 = 20 < 27.
        var resultado = Detector().Detectar(Entrada(Passos(30, 30, 30, 20, 10), Regra(30)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(20, resultado.Metricas["avancoMedioPorMinuto"]);
        Assert.Equal(0, resultado.Metricas["contadorParado"]);
        Assert.StartsWith("Contador avançou 20 por minuto nos últimos 3 min; o cadastro espera 30 por minuto",
            resultado.Explicacao);
        Assert.EndsWith(": indica perda de publicações ou falha de comunicação.", resultado.Explicacao);
    }

    [Theory]
    [InlineData(27, 27, 27, false)] // média 27 e último 27: exatamente o mínimo, não alarma
    [InlineData(27, 27, 26, true)]  // média 26,67 e último 26
    [InlineData(0, 0, 27, false)]   // média 9, mas o último intervalo no mínimo: não alarma
    [InlineData(41, 40, 0, false)]  // último 0, mas a média (41 + 40 + 0) / 3 = 27, no mínimo: não alarma
    public void Fronteira_NoMinimoNaoAlarma(double p1, double p2, double p3, bool confirma)
    {
        var resultado = Detector().Detectar(Entrada(Passos(30, 30, p1, p2, p3), Regra(30)));

        Assert.Equal(confirma, resultado.EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Segunda condição: avanço do último intervalo
    // ------------------------------------------------------------------

    [Fact]
    public void ComunicacaoVolta_AlarmeDesligaNoMesmoMinuto()
    {
        // Parado por 4 min (alarme); no minuto seguinte o contador volta a +30.
        var parado = Detector().Detectar(Entrada(Passos(30, 0, 0, 0, 0), Regra(30)));
        var voltou = Detector().Detectar(Entrada(Passos(30, 0, 0, 0, 0, 30), Regra(30)));

        Assert.True(parado.EhAnomalia);
        Assert.Equal(0, parado.Metricas["avancoUltimoIntervaloPorMinuto"]);

        // A média de 3 min ainda é baixa (10), mas o último intervalo já é normal.
        Assert.True(voltou.Aplicavel);
        Assert.False(voltou.EhAnomalia);
        Assert.Equal(0, voltou.ScoreNormalizado);
        Assert.Equal(10, voltou.Metricas["avancoMedioPorMinuto"]);
        Assert.Equal(30, voltou.Metricas["avancoUltimoIntervaloPorMinuto"]);
        Assert.Equal(1, voltou.Metricas["mediaBaixa"]);
        Assert.Equal(0, voltou.Metricas["ultimoIntervaloBaixo"]);
        Assert.Equal(0, voltou.Metricas["avancoBaixo"]);
        Assert.Equal(
            "Contador avançou 10 por minuto nos últimos 3 min, mas o último intervalo já avançou 30 por minuto; " +
            "o cadastro espera 30 por minuto (mínimo 27, tolerância 10 %): avanço retomado, sem alarme.",
            voltou.Explicacao);
    }

    [Fact]
    public void ComunicacaoVoltaNoMeioDoMinuto_UltimoIntervaloAindaBaixo_Alarma()
    {
        // A publicação volta no meio do minuto: o último intervalo avança só 8.
        var resultado = Detector().Detectar(Entrada(Passos(30, 0, 0, 0, 8), Regra(30)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(8, resultado.Metricas["avancoUltimoIntervaloPorMinuto"]);
    }

    [Fact]
    public void UltimoIntervaloBaixo_MediaNormal_NaoAlarma()
    {
        // Um minuto solto mais lento, com a janela no esperado: (40 + 40 + 10) / 3 = 30.
        var resultado = Detector().Detectar(Entrada(Passos(30, 40, 40, 10), Regra(30)));

        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.Metricas["mediaBaixa"]);
        Assert.Equal(1, resultado.Metricas["ultimoIntervaloBaixo"]);
    }

    [Fact]
    public void UltimoIntervaloSobreLacuna_MedidoPeloTempo()
    {
        // Lacuna de 10 min sem leituras e +300 no fim: 30 por minuto nos dois cálculos.
        var resultado = Detector().Detectar(ComLacuna(Passos(Enumerable.Repeat(30.0, 30).ToArray()), 9, Regra(30)));

        Assert.False(resultado.EhAnomalia);
        Assert.Equal(10, resultado.Metricas["minutosUltimoIntervalo"]);
        Assert.Equal(30, resultado.Metricas["avancoUltimoIntervaloPorMinuto"]);
    }

    [Fact]
    public void VoltaA0_ComValorMaximo_ContaModulo_NaoAlarma()
    {
        // 940, 970, 0, 30 (+30 por minuto, volta a 0 depois de 999).
        var entrada = Entrada([880, 910, 940, 970, 0, 30], Regra(30, valorMaximo: 999));

        var resultado = Detector().Detectar(entrada);

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(30, resultado.Metricas["avancoMedioPorMinuto"]);
        Assert.Equal(1, resultado.Metricas["voltasA0"]);
        Assert.Equal(0, resultado.Metricas["recuos"]);
        Assert.EndsWith(" Passou de 999 e voltou a 0 na janela (avanço contado módulo 1000).", resultado.Explicacao);
    }

    [Fact]
    public void VoltaA0_ParadoDepoisDaVolta_Confirma()
    {
        var resultado = Detector().Detectar(Entrada([910, 940, 970, 0, 0, 0], Regra(30, valorMaximo: 999)));

        // 970 → 0 é +30; depois parado: (30 + 0 + 0) / 3 = 10.
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(10, resultado.Metricas["avancoMedioPorMinuto"]);
    }

    [Fact]
    public void SemValorMaximo_RecuoContaZero()
    {
        // O cadastro diz que o contador não volta: o recuo (1000 → 0) vale 0.
        var resultado = Detector().Detectar(Entrada([880, 910, 940, 970, 1000, 0], Regra(30)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(20, resultado.Metricas["avancoMedioPorMinuto"]);
        Assert.Equal(1, resultado.Metricas["recuos"]);
        Assert.Equal(0, resultado.Metricas["voltasA0"]);
        Assert.False(resultado.Metricas.ContainsKey("valorMaximo"));
    }

    [Theory]
    [InlineData(0, 30, 30)]
    [InlineData(970, 0, 30)]
    [InlineData(999, 0, 1)]
    [InlineData(500, 500, 0)]
    [InlineData(10, 5, 995)] // recuo com volta: só pode ser quase uma volta inteira
    public void Passo_ModuloValorMaximoMaisUm(double anterior, double atual, double esperado) =>
        Assert.Equal(esperado, ContadorVidaDetector.Passo(anterior, atual, 999));

    // ------------------------------------------------------------------
    // Lacunas e histórico curto
    // ------------------------------------------------------------------

    [Fact]
    public void Gap_ContadorAvancouPeloTempo_NaoAlarma()
    {
        // Sem leituras entre agora − 10 e agora − 1: o avanço é medido desde a
        // última leitura antes da janela, pelo tempo decorrido.
        var entrada = ComLacuna(Passos(Enumerable.Repeat(30.0, 30).ToArray()), 9, Regra(30, valorMaximo: 999));

        var resultado = Detector().Detectar(entrada);

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(10, resultado.Metricas["minutosAvaliados"]);
        Assert.Equal(10, resultado.Metricas["maiorPassoMinutos"]);
        Assert.Equal(30, resultado.Metricas["avancoMedioPorMinuto"]);
    }

    [Fact]
    public void Gap_ContadorParadoNaLacuna_Confirma()
    {
        var valores = Passos(Enumerable.Repeat(30.0, 20).Concat(Enumerable.Repeat(0.0, 10)).ToArray());
        var resultado = Detector().Detectar(ComLacuna(valores, 9, Regra(30, valorMaximo: 999)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(1, resultado.Metricas["contadorParado"]);
        Assert.Contains("nos últimos 10 min", resultado.Explicacao);
    }

    [Fact]
    public void Gap_MaiorQueUmaVolta_NaoAplicavel()
    {
        // +30 por minuto e volta depois de 999: uma volta a cada 33,3 min; lacuna de 40 min.
        var valores = Passos(Enumerable.Repeat(30.0, 60).ToArray());

        var comVolta = Detector().Detectar(ComLacuna(valores, 39, Regra(30, valorMaximo: 999)));
        var semVolta = Detector().Detectar(ComLacuna(valores, 39, Regra(30)));

        Assert.False(comVolta.Aplicavel);
        Assert.False(comVolta.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.NoContiguousHistory, comVolta.NonApplicabilityReasonCode);
        Assert.Equal("Lacuna de 40 min entre leituras: o contador pode ter passado de 999 mais de uma vez; avanço não medido.",
            comVolta.Explicacao);
        // Sem volta não há ambiguidade: a conta segue pelo tempo.
        Assert.True(semVolta.Aplicavel);
        Assert.False(semVolta.EhAnomalia);
    }

    [Fact]
    public void HistoricoMaisCurtoQueAJanela_NaoAplicavel()
    {
        // 3 leituras (2 min de histórico) para uma janela de 3 min.
        var resultado = Detector().Detectar(Entrada([100, 130, 160], Regra(30)));

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.InsufficientHistory, resultado.NonApplicabilityReasonCode);
        Assert.Equal("Sem leitura de 3 min atrás no histórico; avanço do contador não medido.", resultado.Explicacao);
    }

    [Fact]
    public void LeituraAtualTambemNoHistorico_MesmoResultado()
    {
        var sem = Entrada(Passos(30, 30, 30, 0, 0), Regra(30));
        var com = Entrada(Passos(30, 30, 30, 0, 0), Regra(30), historicoIncluiAtual: true);

        var a = Detector().Detectar(sem);
        var b = Detector().Detectar(com);

        Assert.Equal(a.EhAnomalia, b.EhAnomalia);
        Assert.Equal(a.Explicacao, b.Explicacao);
        Assert.Equal(a.Metricas["avancoMedioPorMinuto"], b.Metricas["avancoMedioPorMinuto"]);
    }

    [Fact]
    public void JanelaEToleranciaNulas_UsamOPadraoDaChave()
    {
        var detector = new ContadorVidaDetector(new ContadorVidaOptions
        {
            Habilitado = true,
            ClientesHabilitados = [Cliente],
            ToleranciaPercentualPadrao = 50,
            JanelaMinutosPadrao = 1
        });

        // Só o último passo conta (janela 1): 20 ≥ 15 (50 % de 30).
        var resultado = detector.Detectar(Entrada(Passos(30, 0, 0, 20), Regra(30)));

        Assert.False(resultado.EhAnomalia);
        Assert.Equal(1, resultado.Metricas["janelaMinutos"]);
        Assert.Equal(1, resultado.Metricas["minutosAvaliados"]);
        Assert.Equal(50, resultado.Metricas["toleranciaPercentual"]);
        Assert.Equal(15, resultado.Metricas["avancoMinimoPorMinuto"]);
        // A linha vence o padrão: tolerância 10 % ⇒ mínimo 27 > 20.
        var linha = detector.Detectar(Entrada(Passos(30, 0, 0, 20), Regra(30, toleranciaPercentual: 10, janelaMinutos: 3)));
        Assert.True(linha.EhAnomalia);
        Assert.Equal(3, linha.Metricas["janelaMinutos"]);
        Assert.Equal(27, linha.Metricas["avancoMinimoPorMinuto"]);
    }

    // ------------------------------------------------------------------
    // Sem cadastro, tag proibida, chave, leitura inválida
    // ------------------------------------------------------------------

    [Fact]
    public void TagSemCadastroDeContador_NaoAplicavel()
    {
        var detector = Detector();
        var semRegras = Entrada(Passos(30, 0, 0, 0), null);
        var outraRegra = Entrada(Passos(30, 0, 0, 0), null);
        outraRegra.Regras = new RegrasTagEntrada(null, null, new RegraFaixaValida(0, 100, false, true, 0, null), null);

        foreach (var entrada in new[] { semRegras, outraRegra })
        {
            Assert.False(detector.TemCadastroPara(entrada));
            var resultado = detector.Detectar(entrada);
            Assert.False(resultado.Aplicavel);
            Assert.False(resultado.EhAnomalia);
            Assert.Equal(DetectorDiagnosticReasonCodes.NoRegisteredRule, resultado.NonApplicabilityReasonCode);
        }

        Assert.True(detector.TemCadastroPara(Entrada(Passos(30, 30, 30, 30), Regra(30))));
    }

    [Fact]
    public void TagProibidaNoCliente_RegraNaoChega_NaoAplicavel()
    {
        using var connection = M.AbrirConexao();
        using var db = M.CriarContexto(connection);
        db.Database.Migrate();
        foreach (var tag in new[] { "CONTADOR-1", "ROTULO-1" })
            db.TagsContadoresVidaIa.Add(new TagContadorVidaIa { ClienteId = Cliente, TagName = tag, AvancoEsperadoPorMinuto = 30 });
        db.SaveChanges();

        var loader = new PredictionContextLoader(db, new ProcessoAnaliseService(db), new RegrasTagChaves(
            contadorVida: new ContadorVidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] },
            proibidas: new OperationalRegimeForbiddenTagsOptions
            {
                TagsProibidasPorCliente = new() { [Cliente] = ["ROTULO-1"] }
            }));

        var permitida = Entrada(Passos(30, 0, 0, 0), null);
        permitida.Regras = loader.CarregarRegras(Cliente, "CONTADOR-1");
        var proibida = Entrada(Passos(30, 0, 0, 0), null);
        proibida.Regras = loader.CarregarRegras(Cliente, "ROTULO-1");

        Assert.NotNull(permitida.Regras?.ContadorVida);
        Assert.True(Detector().Detectar(permitida).EhAnomalia);
        Assert.Null(proibida.Regras);
        var resultado = Detector().Detectar(proibida);
        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.NoRegisteredRule, resultado.NonApplicabilityReasonCode);
    }

    [Theory]
    [InlineData(false, "CLIENTE-TESTE")]
    [InlineData(true, "OUTRO-CLIENTE")]
    [InlineData(true, null)]
    public void ChaveDesligadaOuClienteFora_NaoAplicavel(bool habilitado, string? clienteHabilitado)
    {
        var options = new ContadorVidaOptions
        {
            Habilitado = habilitado,
            ClientesHabilitados = clienteHabilitado is null ? [] : [clienteHabilitado]
        };

        var resultado = new ContadorVidaDetector(options).Detectar(Entrada(Passos(30, 0, 0, 0), Regra(30)));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector, resultado.NonApplicabilityReasonCode);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void LeituraNaoFinita_NaoAplicavel(double valor)
    {
        var entrada = Entrada(Passos(30, 30, 30, 30), Regra(30));
        entrada.ValorAtual = valor;

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Ensemble real
    // ------------------------------------------------------------------

    [Fact]
    public void TagContadorComCadastro_SoOContadorRoda_OsSeisDaMediaContinuamBloqueados()
    {
        var parado = Ensemble(comContador: true).Detectar(Entrada(Passos(30, 30, 30, 0, 0, 0), Regra(30, valorMaximo: 999)));
        var normal = Ensemble(comContador: true).Detectar(Entrada(Passos(30, 30, 30, 30, 30, 30), Regra(30, valorMaximo: 999)));

        Assert.True(parado.EhAnomalia);
        Assert.Equal(100, parado.ScoreNormalizado, precision: 10);
        Assert.Equal("IndependentEvidenceOnly", parado.AggregationPolicy);
        Assert.False(normal.EhAnomalia);

        foreach (var resultado in new[] { parado, normal })
        {
            Assert.Equal(7, resultado.DetalhesDetectores.Count);
            Assert.All(resultado.DetalhesDetectores.Where(d => d.Nome != ContadorVidaDetector.NomeDetector), d =>
                Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
            Assert.Equal(DetectorDiagnosticReasonCodes.ExcludedIndependentEvidence,
                resultado.DetalhesDetectores.Single(d => d.Nome == ContadorVidaDetector.NomeDetector)
                    .AggregationExclusionReasonCode);
        }
    }

    [Fact]
    public void TagContadorSemCadastro_TudoBloqueadoComoHoje()
    {
        var hoje = Ensemble(comContador: false).Detectar(Entrada(Passos(30, 30, 30, 0, 0, 0), null));
        var agora = Ensemble(comContador: true).Detectar(Entrada(Passos(30, 30, 30, 0, 0, 0), null));

        Assert.False(agora.EhAnomalia);
        Assert.Equal(hoje.EhAnomalia, agora.EhAnomalia);
        Assert.Equal(hoje.Aplicavel, agora.Aplicavel);
        Assert.Equal(hoje.ScoreNormalizado, agora.ScoreNormalizado);
        Assert.Equal(hoje.AggregationPolicy, agora.AggregationPolicy);
        Assert.All(agora.DetalhesDetectores, d =>
            Assert.Equal(DetectorDiagnosticReasonCodes.BlockedByApplicabilityPolicy, d.ExecutionReasonCode));
    }

    [Fact]
    public void TagSemTipo_VarreduraDeAvancos_NenhumUmParaZero_MediaIdentica()
    {
        // Sem tipo cadastrado: os 6 da média decidem como antes; o contador só soma.
        var sem = Ensemble(comContador: false);
        var com = Ensemble(comContador: true);

        foreach (var ultimo in new[] { 0.0, 5, 20, 26, 27, 30, 60, 500 })
        {
            var antes = sem.Detectar(Entrada(Passos(30, 30, 30, 30, 30, ultimo), Regra(30), tipo: ""));
            var depois = com.Detectar(Entrada(Passos(30, 30, 30, 30, 30, ultimo), Regra(30), tipo: ""));

            Assert.False(antes.EhAnomalia && !depois.EhAnomalia, $"1 -> 0 com passo {ultimo}");
            Assert.Equal(antes.Metricas["somaPesosAplicaveis"], depois.Metricas["somaPesosAplicaveis"]);
            var mediaDepois = depois.Metricas.TryGetValue("scoreMediaPonderada", out var m) ? m : depois.ScoreNormalizado;
            Assert.Equal(antes.ScoreNormalizado, mediaDepois, precision: 10);

            var baixo = (60 + ultimo) / 3 < 27 && ultimo < 27;
            Assert.Equal(antes.EhAnomalia || baixo, depois.EhAnomalia);
        }
    }

    // ------------------------------------------------------------------
    // DI: só com a chave ligada, depois da faixa
    // ------------------------------------------------------------------

    [Fact]
    public void DI_ChaveDesligada_NaoRegistra()
    {
        Assert.DoesNotContain(ContadorVidaDetector.NomeDetector, DetectoresRegistrados(new()));
        Assert.DoesNotContain(ContadorVidaDetector.NomeDetector, DetectoresRegistrados(new()
        {
            ["AnomalyDetection:ContadorVida:Habilitado"] = "false",
            ["AnomalyDetection:ContadorVida:ClientesHabilitados:0"] = Cliente
        }));
    }

    [Fact]
    public void DI_ChaveLigada_RegistraDepoisDaFaixa()
    {
        var nomes = DetectoresRegistrados(new()
        {
            ["AnomalyDetection:ValorCongelado:Habilitado"] = "true",
            ["AnomalyDetection:ValorCongelado:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:EstadoEquipamento:Habilitado"] = "true",
            ["AnomalyDetection:EstadoEquipamento:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:FaixaValida:Habilitado"] = "true",
            ["AnomalyDetection:FaixaValida:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:ContadorVida:Habilitado"] = "true",
            ["AnomalyDetection:ContadorVida:ClientesHabilitados:0"] = Cliente
        });

        Assert.Equal(10, nomes.Count);
        Assert.Equal(ValorCongeladoDetector.NomeDetector, nomes[6]);
        Assert.Equal(EstadoEquipamentoDetector.NomeDetector, nomes[7]);
        Assert.Equal(FaixaValidaDetector.NomeDetector, nomes[8]);
        Assert.Equal(ContadorVidaDetector.NomeDetector, nomes[9]);
    }

    [Fact]
    public void DI_SoOContadorLigado_RegistraDepoisDosLegados()
    {
        var nomes = DetectoresRegistrados(new()
        {
            ["AnomalyDetection:ContadorVida:Habilitado"] = "true",
            ["AnomalyDetection:ContadorVida:ClientesHabilitados:0"] = Cliente
        });

        Assert.Equal(7, nomes.Count);
        Assert.Equal(ContadorVidaDetector.NomeDetector, nomes[6]);
    }

    [Fact]
    public void DI_ChaveLigadaComToleranciaInvalida_DerrubaAInicializacao()
    {
        Assert.ThrowsAny<OptionsValidationException>(() => DetectoresRegistrados(new()
        {
            ["AnomalyDetection:ContadorVida:Habilitado"] = "true",
            ["AnomalyDetection:ContadorVida:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:ContadorVida:ToleranciaPercentualPadrao"] = "100"
        }));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private static ContadorVidaDetector Detector() =>
        new(new ContadorVidaOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

    private static RegraContadorVida Regra(
        double avanco,
        double? valorMaximo = null,
        double? toleranciaPercentual = null,
        int? janelaMinutos = null) =>
        new(avanco, valorMaximo, toleranciaPercentual, janelaMinutos);

    /// <summary>
    /// Série de 30 leituras de 1 min avançando 30 por minuto (a partir de 100),
    /// seguida dos <paramref name="ultimos"/> passos; a última é a leitura atual.
    /// </summary>
    private static double[] Passos(params double[] ultimos)
    {
        var valores = new List<double> { 100 };
        for (var i = 0; i < 29; i++)
            valores.Add(valores[^1] + 30);
        foreach (var passo in ultimos)
            valores.Add(valores[^1] + passo);
        return valores.ToArray();
    }

    /// <summary>
    /// Leituras de 1 min (a última é a atual). "contador": tipo cadastrado
    /// (TagContextoIa), como a tag de heartbeat de um cliente; "": sem tipo.
    /// </summary>
    private static DetectorInput Entrada(
        double[] valores, RegraContadorVida? regra, string tipo = "contador", bool historicoIncluiAtual = false)
    {
        var agora = Inicio.AddMinutes(valores.Length - 1);
        var historico = Enumerable.Range(0, valores.Length - (historicoIncluiAtual ? 0 : 1))
            .Select(i => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i), Valor = valores[i] })
            .ToArray();

        return new DetectorInput
        {
            ClienteId = Cliente,
            TagName = "CONTADOR-TESTE",
            TipoTag = tipo,
            ValorAtual = valores[^1],
            DataHoraAtual = agora,
            MediaHistorica = valores.Average(),
            DesvioPadraoHistorico = 100,
            Regras = regra is null ? null : new RegrasTagEntrada(regra, null, null, null),
            Historico = historico
        };
    }

    /// <summary>Tira do histórico as <paramref name="minutosSemLeitura"/> leituras antes da atual.</summary>
    private static DetectorInput ComLacuna(double[] valores, int minutosSemLeitura, RegraContadorVida regra)
    {
        var entrada = Entrada(valores, regra);
        var limite = entrada.DataHoraAtual.AddMinutes(-minutosSemLeitura);
        entrada.Historico = entrada.Historico.Where(p => p.DataHora < limite).ToArray();
        return entrada;
    }

    private static EnsembleDetectionService Ensemble(bool comContador)
    {
        var options = new AnomalyDetectionOptions();
        IAnomalyDetector[] legados =
        [
            new StatisticalDetector(options),
            new MadDetector(options),
            new EwmaDetector(options),
            new RateOfChangeDetector(options),
            new PersistenceDetector(options),
            new LevelShiftDetector(options)
        ];
        return new EnsembleDetectionService(
            comContador ? [.. legados, Detector()] : legados,
            Options.Create(options),
            new TagBehaviorProfileResolver(),
            new DetectorApplicabilityPolicy());
    }

    private static List<string> DetectoresRegistrados(Dictionary<string, string?> valores)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
        var services = new ServiceCollection();
        services.AddAnomalyDetectionConfiguration(configuration);
        services.AddAnomalyDetectionCoreServices();
        services.AddLegacyAnomalyDetectionServices(configuration);
        services.AddAnomalyDetectionValidation();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetServices<IAnomalyDetector>().Select(d => d.Nome).ToList();
    }
}
