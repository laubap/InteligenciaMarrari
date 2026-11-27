using IAApi.IntelligenceLab.Observability;
using IAApi.Services.AnomalyDetection;
using IAApi.Services.AnomalyDetection.DependencyInjection;
using IAApi.Services.AnomalyDetection.RegrasTag;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

/// <summary>
/// BACKLOG 45 (etapa 45.2): <see cref="RelacaoTagsDetector"/>. Séries
/// sintéticas de 1 min; nomes fictícios. Cenário base: prevista =
/// 10 + 2 × ENTRA.A − 0,5 × ENTRA.B + desvio(i), com ENTRA.A = 100 + i,
/// ENTRA.B = 50 + 2 × (i mod 3) e o estado EST = 2 (valores exatos em ponto
/// flutuante). Relação padrão: as mesmas entradas e intercepto, tolerância 3,
/// janela 5, persistência 3, condição EST=2.
/// </summary>
public class RelacaoTagsDetectorTests
{
    private const string Cliente = "CLIENTE-TESTE";
    private const string Prevista = "PREVISTA-TESTE";
    private static readonly DateTime Inicio = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Unspecified);

    // ------------------------------------------------------------------
    // Conta
    // ------------------------------------------------------------------

    [Fact]
    public void RelacaoFecha_AplicavelSemAlarme()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30)));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.ScoreNormalizado);
        Assert.Equal(DetectorEvidenceRole.IndependentEvidence, resultado.EvidenceRole);
        Assert.Equal(0, resultado.Metricas["desvioMedio"]);
        // Minuto 29: 10 + 2 × 129 − 0,5 × (50 + 2 × 2) = 241.
        Assert.Equal(241, resultado.Metricas["previsto"]);
        Assert.Equal(241, resultado.Metricas["valorLido"]);
        Assert.Equal(0, resultado.Metricas["janelasSeguidasForaDaTolerancia"]);
        Assert.Contains("Relação \"Relação de teste\": PREVISTA-TESTE em média 0 em relação ao previsto por ENTRA.A, ENTRA.B", resultado.Explicacao);
    }

    [Fact]
    public void DesvioPersistenteAcima_Confirma_MensagemSoComOCadastro()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), Relacao(equipamento: "Bomba Fictícia 3")));

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(100, resultado.ScoreNormalizado);
        Assert.Equal(5, resultado.Metricas["desvioMedio"]);
        Assert.Equal(3, resultado.Metricas["janelasSeguidasForaDaTolerancia"]);
        Assert.Equal(1, resultado.Metricas["relacaoConfirmada"]);
        Assert.Equal(
            "Relação \"Relação de teste\" (Bomba Fictícia 3) fora do normal: PREVISTA-TESTE ficou em média 5 acima do previsto " +
            "por ENTRA.A, ENTRA.B nos últimos 5 min, em 3 avaliação(ões) seguida(s) (tolerância ±3, janela de 5 min, " +
            "3 avaliação(ões) seguida(s)). Possível erro de medição de uma das tags ou mudança no processo.",
            resultado.Explicacao);
    }

    [Fact]
    public void G1_FraseDaMensagemComNumerosPtBr_ExplicacaoTecnicaIgual()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5.25)), Relacao(tolerancia: 2.5)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(
            "Relação \"Relação de teste\" fora do normal: PREVISTA-TESTE ficou em média 5.25 acima do previsto " +
            "por ENTRA.A, ENTRA.B nos últimos 5 min, em 3 avaliação(ões) seguida(s) (tolerância ±2.5, janela de 5 min, " +
            "3 avaliação(ões) seguida(s)). Possível erro de medição de uma das tags ou mudança no processo.",
            resultado.Explicacao);
        Assert.Equal(
            "Relação \"Relação de teste\" fora do normal: PREVISTA-TESTE ficou em média 5,25 acima do previsto " +
            "por ENTRA.A, ENTRA.B nos últimos 5 min, em 3 avaliação(ões) seguida(s) (tolerância ±2,5, janela de 5 min, " +
            "3 avaliação(ões) seguida(s)). Possível erro de medição de uma das tags ou mudança no processo.",
            resultado.ExplicacaoCliente);
    }

    [Fact]
    public void G1_ExpoenteDecimal_EmPtBrSoNaFraseDaMensagem()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30), Relacao(entradas: "ENTRA.A^0.5=2;ENTRA.B=-0.5")));

        Assert.True(resultado.EhAnomalia);
        Assert.Contains("previsto por ENTRA.A^0.5, ENTRA.B nos últimos", resultado.Explicacao);
        Assert.Contains("previsto por ENTRA.A^0,5, ENTRA.B nos últimos", resultado.ExplicacaoCliente);
    }

    [Fact]
    public void DesvioPersistenteAbaixo_Bilateral_Confirma()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, -5))));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(-5, resultado.Metricas["desvioMedio"]);
        Assert.Contains("5 abaixo do previsto", resultado.Explicacao);
    }

    [Theory]
    [InlineData(3.0, false)]
    [InlineData(3.25, true)]
    [InlineData(-3.0, false)]
    [InlineData(-3.25, true)]
    public void DesvioIgualATolerancia_NaoAlarma_LogoAcima_Alarma(double desvio, bool alarma)
    {
        Assert.Equal(alarma, Detector().Detectar(Entrada(Desvios(30, ultimos: (12, desvio)))).EhAnomalia);
    }

    [Theory]
    // Desvio 5 nos P últimos minutos, janela 5: as janelas que terminam em
    // T, T−1 e T−2 têm média 5·min(P, 5)/5, 5·min(P−1, 5)/5 e 5·min(P−2, 5)/5.
    [InlineData(5, false)] // 5, 4 e 3 (3 não passa de 3): 2 seguidas
    [InlineData(6, true)]  // 5, 5 e 4
    public void Persistencia_ConfirmaSoComTresJanelasSeguidas(int passos, bool alarma)
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (passos, 5))));

        Assert.Equal(alarma, resultado.EhAnomalia);
        Assert.Equal(alarma ? 3 : 2, resultado.Metricas["janelasSeguidasForaDaTolerancia"]);
    }

    // ------------------------------------------------------------------
    // BACKLOG 45.2b: último minuto (mesmo princípio do contador de vida, A2)
    // ------------------------------------------------------------------

    [Fact]
    public void RelacaoVoltaAoNormal_AlarmeDesligaNoMesmoMinuto()
    {
        // Desvio 5 por 12 min e, no minuto da leitura, a relação volta (0): as 3
        // janelas ainda passam de 3 (4, 5 e 5), mas o último minuto não.
        var antes = Desvios(30, ultimos: (13, 5));
        antes[^1] = 5;
        var depois = (double[])antes.Clone();
        depois[^1] = 0;

        var alarmando = Detector().Detectar(Entrada(antes[..^1]));
        var voltou = Detector().Detectar(Entrada(depois));

        Assert.True(alarmando.EhAnomalia);
        Assert.True(voltou.Aplicavel);
        Assert.False(voltou.EhAnomalia);
        Assert.Equal(4, voltou.Metricas["desvioMedio"]);
        Assert.Equal(3, voltou.Metricas["janelasSeguidasForaDaTolerancia"]);
        Assert.Equal(0, voltou.Metricas["ultimoMinutoForaDaTolerancia"]);
        Assert.Equal(0, voltou.Metricas["residuoAtual"]);
        Assert.Contains("último minuto dentro da tolerância no sentido do desvio", voltou.Explicacao);
    }

    [Theory]
    // Desvio 8 nos minutos anteriores e o do minuto da leitura variando: média da janela de 5 = (32 + último)/5.
    [InlineData(8.0, true)]     // mesmo sentido, fora
    [InlineData(3.25, true)]    // mesmo sentido, logo acima da tolerância
    [InlineData(3.0, false)]    // igual à tolerância: dentro
    [InlineData(0.0, false)]    // voltou ao normal
    [InlineData(-4.0, false)]   // fora, mas no sentido oposto ao desvio médio (5,6)
    public void UltimoMinuto_ForaDaToleranciaNoMesmoSentido(double ultimo, bool alarma)
    {
        var d = Desvios(30, ultimos: (12, 8));
        d[^1] = ultimo;

        var resultado = Detector().Detectar(Entrada(d));

        Assert.True(resultado.Aplicavel);
        Assert.Equal(3, resultado.Metricas["janelasSeguidasForaDaTolerancia"]);
        Assert.Equal(alarma, resultado.EhAnomalia);
        Assert.Equal(alarma ? 1 : 0, resultado.Metricas["ultimoMinutoForaDaTolerancia"]);
    }

    [Fact]
    public void UltimoMinuto_TambemAbaixo_Bilateral()
    {
        var d = Desvios(30, ultimos: (12, -8));
        Assert.True(Detector().Detectar(Entrada(d)).EhAnomalia);

        d[^1] = 4; // média ainda −5,6, último minuto fora mas acima
        Assert.False(Detector().Detectar(Entrada(d)).EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Condição de estado
    // ------------------------------------------------------------------

    [Fact]
    public void ForaDaCondicaoNaJanelaAtual_NaoAplicavel()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), estados: Estados(30, (27, 0))));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable, resultado.NonApplicabilityReasonCode);
        Assert.Equal(
            "EST fora da condição cadastrada (EST=2) em 2026-10-01 00:27; relação dos últimos 5 min não avaliada.",
            resultado.Explicacao);
    }

    [Fact]
    public void ForaDaCondicaoSoNaJanelaAnterior_Aplicavel_MasNaoConfirma()
    {
        // Minuto 24: fora da janela que termina em 29 (25..29), dentro da que termina em 28.
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), estados: Estados(30, (24, 0))));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(1, resultado.Metricas["janelasSeguidasForaDaTolerancia"]);
    }

    [Theory]
    [InlineData(2.0005, true)]
    [InlineData(1.999, true)]
    [InlineData(2.01, false)]
    public void ToleranciaDaCondicao_PadraoDaChave(double estado, bool aplicavel)
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30), estados: Estados(30, (29, estado))));

        Assert.Equal(aplicavel, resultado.Aplicavel);
    }

    [Fact]
    public void SemCondicao_ValeEmQualquerEstado_EATagDeEstadoNemEhLida()
    {
        var regra = Relacao(condicao: null);
        var entrada = Entrada(Desvios(30, ultimos: (12, 5)), regra, estados: Estados(30, (27, 0)), semSerieDeEstado: true);

        var resultado = Detector().Detectar(entrada);

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
    }

    // ------------------------------------------------------------------
    // Várias relações na mesma tag
    // ------------------------------------------------------------------

    [Fact]
    public void DuasRelacoes_SoADoEstadoAtualAplicavel_EUsaOsCoeficientesDela()
    {
        // Estado 0 nos últimos 10 min. "Estado 2" fica não aplicável; "Estado 0"
        // tem intercepto 0 (o dado foi gerado com 10): desvio +10, confirma.
        var regras = new[]
        {
            Relacao(nome: "Estado 2", condicao: "EST=2"),
            Relacao(nome: "Estado 0", condicao: "EST=0", intercepto: 0)
        };
        var estados = Estados(30, Enumerable.Range(20, 10).Select(i => (i, 0.0)).ToArray());

        var resultado = Detector().Detectar(Entrada(Desvios(30), regras, estados));

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(10, resultado.Metricas["desvioMedio"]);
        Assert.Equal((2, 1, 1), (resultado.Metricas["relacoesCadastradas"], resultado.Metricas["relacoesAplicaveis"], resultado.Metricas["relacoesConfirmadas"]));
        Assert.StartsWith("Relação \"Estado 0\" fora do normal", resultado.Explicacao);
    }

    [Fact]
    public void DuasRelacoesAplicaveis_UmaConfirma_DecideAnomalia_PorOU()
    {
        var regras = new[]
        {
            Relacao(nome: "Larga", tolerancia: 50),
            Relacao(nome: "Estreita", tolerancia: 3)
        };

        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), regras));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal((2, 2, 1), (resultado.Metricas["relacoesCadastradas"], resultado.Metricas["relacoesAplicaveis"], resultado.Metricas["relacoesConfirmadas"]));
        Assert.StartsWith("Relação \"Estreita\" fora do normal", resultado.Explicacao);
    }

    [Fact]
    public void DuasRelacoesNaoAplicaveis_MotivoDaPrimeira_ComOsNomes()
    {
        var regras = new[]
        {
            Relacao(nome: "A", condicao: "EST=7"),
            Relacao(nome: "B", condicao: "EST=8")
        };

        var resultado = Detector().Detectar(Entrada(Desvios(30), regras));

        Assert.False(resultado.Aplicavel);
        Assert.StartsWith("[A] EST fora da condição cadastrada (EST=7)", resultado.Explicacao);
        Assert.Contains("[B] EST fora da condição cadastrada (EST=8)", resultado.Explicacao);
    }

    // ------------------------------------------------------------------
    // Falta de dados e causalidade
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("ENTRA.B")]
    [InlineData("EST")]
    public void MinutoFaltandoNumaTagAuxiliar_NaJanelaAtual_NaoAplicavel(string tag)
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), semPonto: (tag, 27)));

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.NoContiguousHistory, resultado.NonApplicabilityReasonCode);
        Assert.Equal($"Sem leitura de {tag} em 2026-10-01 00:27; relação dos últimos 5 min não avaliada.", resultado.Explicacao);
    }

    [Fact]
    public void MinutoFaltandoNaPrevista_NaJanelaAtual_NaoAplicavel()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), semPonto: (Prevista, 26)));

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.NoContiguousHistory, resultado.NonApplicabilityReasonCode);
        Assert.Contains($"Sem leitura de {Prevista} em 2026-10-01 00:26", resultado.Explicacao);
    }

    [Fact]
    public void MinutoFaltandoSoNaJanelaAnterior_Aplicavel_MasNaoConfirma()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), semPonto: ("ENTRA.A", 24)));

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
    }

    [Fact]
    public void HistoricoMaisCurtoQueAJanela_InsufficientHistory()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(4)));

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.InsufficientHistory, resultado.NonApplicabilityReasonCode);
        Assert.Contains("com menos de 5 min", resultado.Explicacao);
    }

    [Fact]
    public void HistoricoDoTamanhoDaJanela_Aplicavel()
    {
        Assert.True(Detector().Detectar(Entrada(Desvios(5))).Aplicavel);
    }

    [Fact]
    public void EntradaSemSerieNoDicionario_NaoAplicavel()
    {
        var entrada = Entrada(Desvios(30));
        var regra = entrada.Regras!.Relacoes[0];
        var series = regra.Series!.Where(s => s.Key != "ENTRA.A").ToDictionary(s => s.Key, s => s.Value);
        entrada.Regras = entrada.Regras with { Relacoes = [regra with { Series = series }] };

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.Contains("Sem leitura de ENTRA.A", resultado.Explicacao);
    }

    [Fact]
    public void SeriesNaoLidas_NaoAplicavel_ComOMotivo()
    {
        var entrada = Entrada(Desvios(30, ultimos: (12, 5)));
        var regra = entrada.Regras!.Relacoes[0];
        entrada.Regras = entrada.Regras with { Relacoes = [regra with { Series = null, FalhaSeries = "histórico indisponível" }] };

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable, resultado.NonApplicabilityReasonCode);
        Assert.Equal("Séries das entradas da relação não lidas (histórico indisponível). Relação não avaliada.", resultado.Explicacao);
    }

    [Fact]
    public void PontosDepoisDaLeitura_Ignorados()
    {
        var entrada = Entrada(Desvios(30));
        var agora = entrada.DataHoraAtual;
        // Prevista e entradas "do futuro" que, se lidas, mudariam tudo.
        entrada.Historico = [.. entrada.Historico, new HistoricoDetectorPoint { DataHora = agora.AddMinutes(1), Valor = 9999 }];
        var regra = entrada.Regras!.Relacoes[0];
        var series = regra.Series!.ToDictionary(
            s => s.Key,
            s => (IReadOnlyList<HistoricoDetectorPoint>)[.. s.Value, new HistoricoDetectorPoint { DataHora = agora.AddSeconds(30), Valor = -9999 }]);
        entrada.Regras = entrada.Regras with { Relacoes = [regra with { Series = series }] };

        var resultado = Detector().Detectar(entrada);

        Assert.True(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(0, resultado.Metricas["desvioMedio"]);
    }

    [Fact]
    public void LeituraAtualTambemNoHistorico_MesmoResultado()
    {
        var sem = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5))));
        var com = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), historicoIncluiAtual: true));

        Assert.Equal(sem.EhAnomalia, com.EhAnomalia);
        Assert.Equal(sem.Metricas["desvioMedio"], com.Metricas["desvioMedio"]);
    }

    [Fact]
    public void SegundosDiferentesNoMesmoMinuto_AlinhadosPeloMinuto()
    {
        var resultado = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), segundosPrevista: 40, segundosAuxiliares: 7));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(5, resultado.Metricas["desvioMedio"]);
    }

    [Fact]
    public void JanelaEPersistenciaNulas_UsamOPadraoDaChave()
    {
        var detector = new RelacaoTagsDetector(new RelacaoTagsOptions
        {
            Habilitado = true, ClientesHabilitados = [Cliente], JanelaMinutosPadrao = 4, PersistenciaMinutosPadrao = 2
        });

        var resultado = detector.Detectar(Entrada(Desvios(30, ultimos: (5, 5)), Relacao(janela: null, persistencia: null)));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal((4, 2), (resultado.Metricas["janelaMinutos"], resultado.Metricas["persistenciaMinutos"]));
    }

    // ------------------------------------------------------------------
    // Cadastro, chave e leitura inválida
    // ------------------------------------------------------------------

    [Fact]
    public void TagSemCadastro_NaoAplicavel()
    {
        var entrada = Entrada(Desvios(30));
        entrada.Regras = entrada.Regras! with { Relacoes = [] };

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.NoRegisteredRule, resultado.NonApplicabilityReasonCode);
        Assert.False(Detector().TemCadastroPara(entrada));
        Assert.True(Detector().TemCadastroPara(Entrada(Desvios(30))));
    }

    [Theory]
    [InlineData(false, Cliente)]
    [InlineData(true, "OUTRO-CLIENTE")]
    [InlineData(true, null)]
    public void ChaveDesligadaOuClienteFora_NaoAplicavel(bool habilitado, string? clienteHabilitado)
    {
        var options = new RelacaoTagsOptions
        {
            Habilitado = habilitado,
            ClientesHabilitados = clienteHabilitado is null ? [] : [clienteHabilitado]
        };

        var resultado = new RelacaoTagsDetector(options).Detectar(Entrada(Desvios(30, ultimos: (12, 5))));

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
        Assert.Equal(DetectorDiagnosticReasonCodes.ClientNotEnabledForDetector, resultado.NonApplicabilityReasonCode);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void LeituraNaoFinita_NaoAplicavel(double valor)
    {
        var entrada = Entrada(Desvios(30, ultimos: (12, 5)));
        entrada.ValorAtual = valor;

        var resultado = Detector().Detectar(entrada);

        Assert.False(resultado.Aplicavel);
        Assert.False(resultado.EhAnomalia);
    }

    [Theory]
    [InlineData(0, 3, 0.001, "JanelaMinutosPadrao")]
    [InlineData(10, 0, 0.001, "PersistenciaMinutosPadrao")]
    [InlineData(10, 3, -0.1, "ToleranciaCondicao")]
    [InlineData(10, 3, 0.5, "ToleranciaCondicao")]
    public void Opcoes_ParametrosInvalidos(int janela, int persistencia, double tolerancia, string campo)
    {
        var options = new RelacaoTagsOptions { JanelaMinutosPadrao = janela, PersistenciaMinutosPadrao = persistencia, ToleranciaCondicao = tolerancia };

        Assert.Contains(options.ValidarParametros(), e => e.Contains(campo, StringComparison.Ordinal));
        Assert.Empty(new RelacaoTagsOptions().ValidarParametros());
        Assert.False(new RelacaoTagsOptions().Habilitado);
        Assert.Empty(new RelacaoTagsOptions().ClientesHabilitados);
    }

    // ------------------------------------------------------------------
    // Ensemble real e DI
    // ------------------------------------------------------------------

    [Fact]
    public void Ensemble_RelacaoConfirmada_DecideAnomaliaPorOU()
    {
        var resultado = Ensemble(comRelacao: true).Detectar(Entrada(Desvios(30, ultimos: (12, 5))));

        Assert.True(resultado.EhAnomalia);
        Assert.Equal(100, resultado.ScoreNormalizado, precision: 10);
        Assert.Equal(DetectorDiagnosticReasonCodes.ExcludedIndependentEvidence,
            resultado.DetalhesDetectores.Single(d => d.Nome == RelacaoTagsDetector.NomeDetector)
                .AggregationExclusionReasonCode);
    }

    [Fact]
    public void Ensemble_VarreduraDeDesvios_NenhumUmParaZero_MediaIdentica()
    {
        var sem = Ensemble(comRelacao: false);
        var com = Ensemble(comRelacao: true);

        foreach (var desvio in new[] { -40.0, -8, -3.25, -3, 0, 2, 3, 3.25, 9, 40 })
        {
            var antes = sem.Detectar(Entrada(Desvios(30, ultimos: (12, desvio))));
            var depois = com.Detectar(Entrada(Desvios(30, ultimos: (12, desvio))));

            Assert.False(antes.EhAnomalia && !depois.EhAnomalia, $"1 -> 0 com desvio {desvio}");
            Assert.Equal(antes.Metricas["somaPesosAplicaveis"], depois.Metricas["somaPesosAplicaveis"]);
            var mediaDepois = depois.Metricas.TryGetValue("scoreMediaPonderada", out var m) ? m : depois.ScoreNormalizado;
            Assert.Equal(antes.ScoreNormalizado, mediaDepois, precision: 10);
            Assert.Equal(antes.EhAnomalia || Math.Abs(desvio) > 3, depois.EhAnomalia);
        }
    }

    [Fact]
    public void DI_ChaveDesligada_NaoRegistra()
    {
        Assert.DoesNotContain(RelacaoTagsDetector.NomeDetector, DetectoresRegistrados(new()));
        Assert.DoesNotContain(RelacaoTagsDetector.NomeDetector, DetectoresRegistrados(new()
        {
            ["AnomalyDetection:RelacaoTags:Habilitado"] = "false",
            ["AnomalyDetection:RelacaoTags:ClientesHabilitados:0"] = Cliente
        }));
    }

    [Fact]
    public void DI_ChaveLigada_RegistraDepoisDoBalanco()
    {
        var valores = new Dictionary<string, string?>();
        foreach (var secao in new[] { "ValorCongelado", "EstadoEquipamento", "FaixaValida", "ContadorVida", "BalancoMassa", "RelacaoTags" })
        {
            valores[$"AnomalyDetection:{secao}:Habilitado"] = "true";
            valores[$"AnomalyDetection:{secao}:ClientesHabilitados:0"] = Cliente;
        }

        var nomes = DetectoresRegistrados(valores);

        Assert.Equal(12, nomes.Count);
        Assert.Equal(BalancoMassaDetector.NomeDetector, nomes[10]);
        Assert.Equal(RelacaoTagsDetector.NomeDetector, nomes[11]);
        Assert.Equal(new[] { RelacaoTagsDetector.NomeDetector }, DetectoresRegistrados(new()
        {
            ["AnomalyDetection:RelacaoTags:Habilitado"] = "true",
            ["AnomalyDetection:RelacaoTags:ClientesHabilitados:0"] = Cliente
        }).Skip(6));
    }

    [Fact]
    public void DI_ChaveLigadaComJanelaInvalida_DerrubaAInicializacao()
    {
        Assert.ThrowsAny<OptionsValidationException>(() => DetectoresRegistrados(new()
        {
            ["AnomalyDetection:RelacaoTags:Habilitado"] = "true",
            ["AnomalyDetection:RelacaoTags:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:RelacaoTags:JanelaMinutosPadrao"] = "0"
        }));
    }

    [Fact]
    public void DI_ChavesDasRegras_LeemARelacao()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AnomalyDetection:RelacaoTags:Habilitado"] = "true",
            ["AnomalyDetection:RelacaoTags:ClientesHabilitados:0"] = Cliente,
            ["AnomalyDetection:RelacaoTags:PersistenciaMinutosPadrao"] = "5"
        }).Build();
        var services = new ServiceCollection();
        services.AddAnomalyDetectionConfiguration(configuration);
        services.AddAnomalyDetectionValidation();
        using var provider = services.BuildServiceProvider();

        var chaves = provider.GetRequiredService<RegrasTagChaves>();

        Assert.True(chaves.RelacaoTagsPara(Cliente));
        Assert.True(chaves.AlgumaPara(Cliente));
        Assert.False(chaves.RelacaoTagsPara("OUTRO"));
        Assert.False(chaves.BalancoMassaPara(Cliente));
        Assert.Equal(5, chaves.RelacaoTags.PersistenciaMinutosPadrao);
        Assert.False(RegrasTagChaves.Desligadas.RelacaoTagsPara(Cliente));
    }

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    // ------------------------------------------------------------------
    // BACKLOG 46 (T46.1): expoente na entrada
    // ------------------------------------------------------------------

    [Fact]
    public void Expoente1Explicito_IgualASemExpoente()
    {
        var sem = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5))));
        var com = Detector().Detectar(Entrada(Desvios(30, ultimos: (12, 5)), Relacao(entradas: "ENTRA.A^1=2;ENTRA.B=-0.5")));

        Assert.Equal(sem.Explicacao, com.Explicacao);
        Assert.Equal(sem.Metricas, com.Metricas);
    }

    [Fact]
    public void Expoente2_PrevistoUsaOQuadrado_EMensagemMostraOExpoente()
    {
        // Minuto 29: 10 + 0,01 × 129² − 0,5 × 54 = 149,41; a prevista real fica em 241 (fora da tolerância 3).
        var resultado = Detector().Detectar(Entrada(Desvios(30), Relacao(entradas: "ENTRA.A^2=0.01;ENTRA.B=-0.5")));

        Assert.True(resultado.Aplicavel);
        Assert.True(resultado.EhAnomalia);
        Assert.Equal(10 + 0.01 * (129.0 * 129.0) - 0.5 * 54, resultado.Metricas["previsto"], 9);
        Assert.Contains("acima do previsto por ENTRA.A^2, ENTRA.B nos últimos 5 min", resultado.Explicacao);
    }

    [Fact]
    public void ExpoenteNaoInteiro_ComEntradaNegativa_NaoAvaliavelComMotivo()
    {
        var input = Entrada(Desvios(30), Relacao(entradas: "ENTRA.A^0.5=2;ENTRA.B=-0.5"));
        var regra = input.Regras!.Relacoes[0];
        var series = regra.Series!.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        series["ENTRA.A"] = series["ENTRA.A"]
            .Select((p, i) => i == 27 ? new HistoricoDetectorPoint { DataHora = p.DataHora, Valor = -1 } : p)
            .ToList();
        input.Regras = input.Regras with { Relacoes = [regra with { Series = series }] };

        var resultado = Detector().Detectar(input);

        Assert.False(resultado.Aplicavel);
        Assert.Equal(DetectorDiagnosticReasonCodes.DetectorReturnedNotApplicable, resultado.NonApplicabilityReasonCode);
        Assert.Contains("Valor de ENTRA.A^0.5 fora do domínio do expoente", resultado.Explicacao);
    }

    private static RelacaoTagsDetector Detector() =>
        new(new RelacaoTagsOptions { Habilitado = true, ClientesHabilitados = [Cliente] });

    private static RegraRelacaoTags Relacao(
        string nome = "Relação de teste",
        string entradas = "ENTRA.A=2;ENTRA.B=-0.5",
        double intercepto = 10,
        double tolerancia = 3,
        string? condicao = "EST=2",
        int? janela = 5,
        int? persistencia = 3,
        string? equipamento = null) =>
        new(nome, EntradasRelacaoMapa.Parse(entradas), intercepto, tolerancia,
            condicao is null ? null : CondicaoEstadoMapa.Parse(condicao), janela, persistencia, equipamento);

    /// <summary>Desvio da prevista em cada minuto: 0, e <c>ultimos.Valor</c> nos <c>ultimos.Minutos</c> últimos.</summary>
    private static double[] Desvios(int minutos, (int Minutos, double Valor) ultimos = default)
    {
        var d = new double[minutos];
        for (var i = Math.Max(0, minutos - ultimos.Minutos); i < minutos; i++)
            d[i] = ultimos.Valor;
        return d;
    }

    /// <summary>Estado EST = 2 em todos os minutos, menos os indicados.</summary>
    private static double[] Estados(int minutos, params (int Minuto, double Valor)[] trocas)
    {
        var e = Enumerable.Repeat(2.0, minutos).ToArray();
        foreach (var (minuto, valor) in trocas)
            e[minuto] = valor;
        return e;
    }

    private static DetectorInput Entrada(
        double[] desvios,
        RegraRelacaoTags? regra = null,
        double[]? estados = null,
        (string Tag, int Minuto)? semPonto = null,
        bool historicoIncluiAtual = false,
        int segundosPrevista = 0,
        int segundosAuxiliares = 0,
        bool semSerieDeEstado = false) =>
        Entrada(desvios, [regra ?? Relacao()], estados, semPonto, historicoIncluiAtual, segundosPrevista, segundosAuxiliares, semSerieDeEstado);

    private static DetectorInput Entrada(
        double[] desvios,
        RegraRelacaoTags[] regras,
        double[]? estados = null,
        (string Tag, int Minuto)? semPonto = null,
        bool historicoIncluiAtual = false,
        int segundosPrevista = 0,
        int segundosAuxiliares = 0,
        bool semSerieDeEstado = false)
    {
        var n = desvios.Length;
        estados ??= Estados(n);
        double A(int i) => 100 + i;
        double B(int i) => 50 + 2 * (i % 3);
        var prevista = Enumerable.Range(0, n).Select(i => 10 + 2 * A(i) - 0.5 * B(i) + desvios[i]).ToArray();

        bool Tem(string tag, int i) => semPonto is not { } s || s.Tag != tag || s.Minuto != i;

        var agora = Inicio.AddMinutes(n - 1).AddSeconds(segundosPrevista);
        var historico = Enumerable.Range(0, n - (historicoIncluiAtual ? 0 : 1))
            .Where(i => Tem(Prevista, i))
            .Select(i => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i).AddSeconds(segundosPrevista), Valor = prevista[i] })
            .ToArray();

        IReadOnlyList<HistoricoDetectorPoint> Serie(string tag, Func<int, double> valor) =>
            Enumerable.Range(0, n)
                .Where(i => Tem(tag, i))
                .Select(i => new HistoricoDetectorPoint { DataHora = Inicio.AddMinutes(i).AddSeconds(segundosAuxiliares), Valor = valor(i) })
                .ToList();

        var series = new Dictionary<string, IReadOnlyList<HistoricoDetectorPoint>>(StringComparer.OrdinalIgnoreCase)
        {
            ["ENTRA.A"] = Serie("ENTRA.A", A),
            ["ENTRA.B"] = Serie("ENTRA.B", B)
        };
        if (!semSerieDeEstado)
            series["EST"] = Serie("EST", i => estados[i]);

        return new DetectorInput
        {
            ClienteId = Cliente,
            TagName = Prevista,
            TipoTag = "",
            ValorAtual = prevista[^1],
            DataHoraAtual = agora,
            MediaHistorica = prevista.Average(),
            DesvioPadraoHistorico = 20,
            Regras = new RegrasTagEntrada(null, null, null, null)
            {
                Relacoes = regras.Select(r => r with { Series = series }).ToList()
            },
            Historico = historico
        };
    }

    private static EnsembleDetectionService Ensemble(bool comRelacao)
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
            comRelacao ? [.. legados, Detector()] : legados,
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
