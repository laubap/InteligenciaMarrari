namespace IAApi.Services.AnomalyDetection.RegrasTag;

/// <summary>
/// Validação das linhas de cadastro das regras por tag (BACKLOG 43, G0).
///
/// Só invariantes genéricos (faixas de parâmetro, coerência entre campos).
/// Nenhum nome de tag, código de estado ou limite de planta: tudo isso vem
/// do cadastro. Cada método devolve a lista de erros (vazia = válida), para
/// o cadastro mostrar todos de uma vez. Reaproveitável pela API de cadastro
/// (BACKLOG) e pelo runtime (parte 2).
/// </summary>
public static class RegrasTagValidacao
{
    public const int TamanhoMaximoTag = 256;
    public const int TamanhoMaximoObservacao = 500;
    public const int MinutosMaximos = 1440;

    public static IReadOnlyList<string> Validar(TagContadorVidaIa linha)
    {
        ArgumentNullException.ThrowIfNull(linha);
        var erros = Comuns(linha.ClienteId, linha.TagName, linha.Observacao);

        if (!Positivo(linha.AvancoEsperadoPorMinuto))
            erros.Add("AvancoEsperadoPorMinuto deve ser finito e > 0.");

        if (linha.ValorMaximo is { } maximo)
        {
            if (!Positivo(maximo))
                erros.Add("ValorMaximo deve ser finito e > 0 (ou vazio, se o contador não volta a 0).");
            else if (Positivo(linha.AvancoEsperadoPorMinuto) && maximo <= linha.AvancoEsperadoPorMinuto)
                // Com a volta menor que o avanço de 1 minuto, o avanço não é mensurável.
                erros.Add("ValorMaximo deve ser maior que AvancoEsperadoPorMinuto.");
        }

        if (linha.ToleranciaPercentual is { } tolerancia &&
            (!double.IsFinite(tolerancia) || tolerancia <= 0 || tolerancia >= 100))
            erros.Add("ToleranciaPercentual deve estar entre 0 e 100 (exclusivos), ou vazia (padrão).");

        if (linha.JanelaMinutos is { } janela && (janela < 1 || janela > MinutosMaximos))
            erros.Add($"JanelaMinutos deve estar entre 1 e {MinutosMaximos}, ou vazia (padrão).");

        return erros;
    }

    /// <param name="exigirEquipamento">
    /// False no planejamento a partir do arquivo, quando o equipamento ainda
    /// não foi resolvido pelo nome.
    /// </param>
    public static IReadOnlyList<string> Validar(TagEstadoEquipamentoIa linha, bool exigirEquipamento = true)
    {
        ArgumentNullException.ThrowIfNull(linha);
        var erros = Comuns(linha.ClienteId, linha.TagName, linha.Observacao);

        if (exigirEquipamento && linha.EquipamentoIaId <= 0)
            erros.Add("EquipamentoIaId deve indicar um equipamento cadastrado.");

        if (!double.IsFinite(linha.ToleranciaEstado) || linha.ToleranciaEstado < 0)
            erros.Add("ToleranciaEstado deve ser finita e >= 0.");

        if (!EstadosAnomalosMapa.TryParse(linha.EstadosAnomalos, out var mapa, out var erroMapa))
        {
            erros.Add("EstadosAnomalos: " + erroMapa);
        }
        else if (double.IsFinite(linha.ToleranciaEstado) &&
                 linha.ToleranciaEstado * 2 >= mapa!.MenorDistanciaEntreValores)
        {
            // Uma leitura não pode casar com dois estados ao mesmo tempo.
            erros.Add("ToleranciaEstado deve ser menor que a metade da distância entre dois valores de EstadosAnomalos.");
        }

        // T45.5: rótulos de todos os valores (opcional; vazio = sem rótulos).
        if (!string.IsNullOrWhiteSpace(linha.RotulosEstados))
        {
            if (!EstadosAnomalosMapa.TryParse(linha.RotulosEstados, out var rotulos, out var erroRotulos))
            {
                erros.Add("RotulosEstados: " + erroRotulos);
            }
            else
            {
                if (double.IsFinite(linha.ToleranciaEstado) &&
                    linha.ToleranciaEstado * 2 >= rotulos!.MenorDistanciaEntreValores)
                {
                    erros.Add("ToleranciaEstado deve ser menor que a metade da distância entre dois valores de RotulosEstados.");
                }

                // O mesmo valor não pode ter um rótulo na tela e outro na mensagem.
                if (mapa is not null)
                {
                    foreach (var anomalo in mapa.Estados)
                    {
                        var rotulo = rotulos!.Encontrar(anomalo.Valor, linha.ToleranciaEstado);
                        if (rotulo is not null && !string.Equals(rotulo.Rotulo, anomalo.Rotulo, StringComparison.Ordinal))
                        {
                            erros.Add(
                                $"RotulosEstados: o valor {anomalo.Valor.ToString("R", System.Globalization.CultureInfo.InvariantCulture)} " +
                                $"tem o rótulo '{rotulo.Rotulo}', diferente de '{anomalo.Rotulo}' em EstadosAnomalos.");
                        }
                    }
                }
            }
        }

        return erros;
    }

    public static IReadOnlyList<string> Validar(TagFaixaValidaIa linha)
    {
        ArgumentNullException.ThrowIfNull(linha);
        var erros = Comuns(linha.ClienteId, linha.TagName, linha.Observacao);

        var limitesFinitos = double.IsFinite(linha.Minimo) && double.IsFinite(linha.Maximo);
        if (!limitesFinitos)
            erros.Add("Minimo e Maximo devem ser finitos.");
        else if (linha.Maximo <= linha.Minimo)
            erros.Add("Maximo deve ser maior que Minimo.");

        if (!double.IsFinite(linha.Tolerancia) || linha.Tolerancia < 0)
            erros.Add("Tolerancia deve ser finita e >= 0.");
        else if (limitesFinitos && linha.Maximo > linha.Minimo &&
                 linha.Tolerancia * 2 >= linha.Maximo - linha.Minimo)
            erros.Add("Tolerancia deve ser menor que a metade da faixa (Maximo - Minimo).");

        if (linha.RetencaoMinutos is { } retencao && (retencao < 0 || retencao > MinutosMaximos))
            erros.Add($"RetencaoMinutos deve estar entre 0 e {MinutosMaximos}, ou vazia (padrão).");

        return erros;
    }

    public static IReadOnlyList<string> Validar(TagValorCongeladoIa linha)
    {
        ArgumentNullException.ThrowIfNull(linha);
        var erros = Comuns(linha.ClienteId, linha.TagName, linha.Observacao);

        // Mesmos limites de ValorCongeladoOptions.ValidarParametros (33.P2).
        if (linha.MinimoPontos is < 3)
            erros.Add("MinimoPontos deve ser >= 3.");
        if (linha.MinimoMinutos is { } minutos && !Positivo(minutos))
            erros.Add("MinimoMinutos deve ser finito e > 0.");
        if (linha.ToleranciaIgualdade is { } igualdade && (!double.IsFinite(igualdade) || igualdade < 0))
            erros.Add("ToleranciaIgualdade deve ser finita e >= 0.");
        if (linha.MinutosRepouso is { } repouso && !Positivo(repouso))
            erros.Add("MinutosRepouso deve ser finito e > 0.");
        if (linha.JanelaAnteriorPontos is < 3)
            erros.Add("JanelaAnteriorPontos deve ser >= 3.");
        if (linha.TaxaMaximaPassosIguaisAntes is { } taxa && (!double.IsFinite(taxa) || taxa < 0 || taxa > 1))
            erros.Add("TaxaMaximaPassosIguaisAntes deve estar em [0, 1].");

        // Linha ativa sem nenhum ajuste não muda nada: provavelmente engano.
        if (linha.Ativo && !TemAjuste(linha))
            erros.Add("Linha ativa sem nenhum parâmetro: retire a linha (vale o padrão) ou use Ativo = false para desligar a tag.");

        return erros;
    }

    /// <summary>BACKLOG 44: balanço de massa (tag = nível; vazões em <c>Fluxos</c>).</summary>
    public static IReadOnlyList<string> Validar(TagBalancoMassaIa linha)
    {
        ArgumentNullException.ThrowIfNull(linha);
        var erros = Comuns(linha.ClienteId, linha.TagName, linha.Observacao);

        if (!FluxosBalancoMapa.TryParse(linha.Fluxos, out var fluxos, out var erroFluxos))
            erros.Add("Fluxos: " + erroFluxos);
        else if (!string.IsNullOrWhiteSpace(linha.TagName) && fluxos!.Contem(linha.TagName))
            erros.Add("Fluxos: a tag do nível não pode ser uma das vazões do próprio balanço.");

        if (!Positivo(linha.Coeficiente))
            erros.Add("Coeficiente deve ser finito e > 0.");
        if (!double.IsFinite(linha.Vies))
            erros.Add("Vies deve ser finito.");
        if (!Positivo(linha.ToleranciaDeficit))
            erros.Add("ToleranciaDeficit deve ser finita e > 0.");

        if (linha.SaltoMaximoPorMinuto is { } salto)
        {
            if (!Positivo(salto))
                erros.Add("SaltoMaximoPorMinuto deve ser finito e > 0 (ou vazio, sem a regra).");
            else if (Positivo(linha.ToleranciaDeficit) && salto <= linha.ToleranciaDeficit)
                // Com o salto menor que a tolerância, todo déficit seria tratado como descontinuidade.
                erros.Add("SaltoMaximoPorMinuto deve ser maior que ToleranciaDeficit.");
        }

        if (linha.JanelaMinutos is { } janela && (janela < 1 || janela > MinutosMaximos))
            erros.Add($"JanelaMinutos deve estar entre 1 e {MinutosMaximos}, ou vazia (padrão).");
        if (linha.PersistenciaMinutos is { } persistencia && (persistencia < 1 || persistencia > MinutosMaximos))
            erros.Add($"PersistenciaMinutos deve estar entre 1 e {MinutosMaximos}, ou vazia (padrão).");

        var minimo = linha.NivelMinimoAplicavel;
        var maximo = linha.NivelMaximoAplicavel;
        if (minimo is { } nmin && !double.IsFinite(nmin))
            erros.Add("NivelMinimoAplicavel deve ser finito (ou vazio).");
        if (maximo is { } nmax && !double.IsFinite(nmax))
            erros.Add("NivelMaximoAplicavel deve ser finito (ou vazio).");
        if (minimo is { } a && maximo is { } b && double.IsFinite(a) && double.IsFinite(b) && b <= a)
            erros.Add("NivelMaximoAplicavel deve ser maior que NivelMinimoAplicavel.");

        if (linha.EquipamentoIaId is <= 0)
            erros.Add("EquipamentoIaId deve indicar um equipamento cadastrado (ou ficar vazio).");

        return erros;
    }

    public const int TamanhoMaximoNome = 100;

    /// <summary>BACKLOG 46: limites de <see cref="TagRelacaoIa.TauMinutos"/> (a grade da conferência).</summary>
    public const double TauMinimoMinutos = 1;

    public const double TauMaximoMinutos = 2000;

    /// <summary>
    /// BACKLOG 45: relação entre tags (tag = prevista; entradas em
    /// <c>Entradas</c>; condição opcional em <c>CondicaoEstado</c>).
    /// </summary>
    public static IReadOnlyList<string> Validar(TagRelacaoIa linha)
    {
        ArgumentNullException.ThrowIfNull(linha);
        var erros = Comuns(linha.ClienteId, linha.TagName, linha.Observacao);

        if (string.IsNullOrWhiteSpace(linha.Nome))
            erros.Add("Nome é obrigatório.");
        else if (linha.Nome.Length > TamanhoMaximoNome)
            erros.Add($"Nome com mais de {TamanhoMaximoNome} caracteres.");

        EntradasRelacaoMapa? entradas = null;
        if (!EntradasRelacaoMapa.TryParse(linha.Entradas, out entradas, out var erroEntradas))
            erros.Add("Entradas: " + erroEntradas);
        else if (!string.IsNullOrWhiteSpace(linha.TagName) && entradas!.Contem(linha.TagName))
            erros.Add("Entradas: a tag prevista não pode ser uma das próprias entradas.");

        if (linha.CondicaoEstado is not null)
        {
            if (!CondicaoEstadoMapa.TryParse(linha.CondicaoEstado, out var condicao, out var erroCondicao))
            {
                erros.Add("CondicaoEstado: " + erroCondicao + " (deixe vazia para valer em qualquer estado).");
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(linha.TagName) && condicao!.Contem(linha.TagName))
                    erros.Add("CondicaoEstado: a tag prevista não pode fazer parte da condição.");
                // Na condição a tag fica constante: como entrada, não traria informação.
                foreach (var c in condicao!.Condicoes.Where(c => entradas?.Contem(c.Tag) == true))
                    erros.Add($"CondicaoEstado: a tag {c.Tag} está na condição e nas entradas (na condição ela é constante).");
            }
        }

        if (!double.IsFinite(linha.Intercepto))
            erros.Add("Intercepto deve ser finito.");
        if (!Positivo(linha.Sigma1Minuto))
            erros.Add("Sigma1Minuto deve ser finito e > 0.");
        if (!Positivo(linha.ToleranciaDesvio))
            erros.Add("ToleranciaDesvio deve ser finita e > 0.");
        if (!Positivo(linha.Multiplicador))
            erros.Add("Multiplicador deve ser finito e > 0.");

        // BACKLOG 46 (T46.1): relação dinâmica e descontinuidade (todas opcionais).
        if (linha.TauMinutos is { } tau && !(double.IsFinite(tau) && tau >= TauMinimoMinutos && tau <= TauMaximoMinutos))
            erros.Add($"TauMinutos deve estar entre {TauMinimoMinutos} e {TauMaximoMinutos} (ou vazio: relação estática).");
        if (linha.SentidoDescontinuidade is not null)
        {
            if (!SentidoDescontinuidadeRelacao.EhValido(linha.SentidoDescontinuidade))
                erros.Add("SentidoDescontinuidade deve ser 'queda', 'subida' ou 'ambos' (ou vazio: regra desligada).");
            if (linha.TauMinutos is null)
                erros.Add("SentidoDescontinuidade exige TauMinutos (a descontinuidade só vale na relação dinâmica).");
        }
        if (linha.MultiplicadorDescontinuidade is { } multiplicadorDescontinuidade)
        {
            if (!Positivo(multiplicadorDescontinuidade))
                erros.Add("MultiplicadorDescontinuidade deve ser finito e > 0 (ou vazio: padrão da chave).");
            if (linha.SentidoDescontinuidade is null)
                erros.Add("MultiplicadorDescontinuidade exige SentidoDescontinuidade.");
        }

        if (linha.JanelaMinutos is { } janela && (janela < 1 || janela > MinutosMaximos))
            erros.Add($"JanelaMinutos deve estar entre 1 e {MinutosMaximos}, ou vazia (padrão).");
        if (linha.PersistenciaMinutos is { } persistencia && (persistencia < 1 || persistencia > MinutosMaximos))
            erros.Add($"PersistenciaMinutos deve estar entre 1 e {MinutosMaximos}, ou vazia (padrão).");

        if (linha.PeriodoInicio.HasValue != linha.PeriodoFim.HasValue)
            erros.Add("PeriodoInicio e PeriodoFim vêm juntos (ou os dois vazios).");
        else if (linha.PeriodoInicio is { } inicio && linha.PeriodoFim is { } fim && fim <= inicio)
            erros.Add("PeriodoFim deve ser depois de PeriodoInicio.");

        if (linha.Pontos is < 1)
            erros.Add("Pontos deve ser >= 1 (ou vazio).");
        if (linha.R2 is { } r2 && (!double.IsFinite(r2) || r2 > 1))
            erros.Add("R2 deve ser finito e <= 1 (ou vazio).");

        if (linha.EquipamentoIaId is <= 0)
            erros.Add("EquipamentoIaId deve indicar um equipamento cadastrado (ou ficar vazio).");

        return erros;
    }

    public static bool TemAjuste(TagValorCongeladoIa linha) =>
        linha.MinimoPontos is not null || linha.MinimoMinutos is not null || linha.ToleranciaIgualdade is not null ||
        linha.MinutosRepouso is not null || linha.JanelaAnteriorPontos is not null ||
        linha.TaxaMaximaPassosIguaisAntes is not null;

    private static List<string> Comuns(string? clienteId, string? tagName, string? observacao)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(clienteId))
            erros.Add("ClienteId é obrigatório.");
        if (string.IsNullOrWhiteSpace(tagName))
            erros.Add("TagName é obrigatório.");
        else if (tagName.Length > TamanhoMaximoTag)
            erros.Add($"TagName com mais de {TamanhoMaximoTag} caracteres.");
        if (observacao is { Length: > TamanhoMaximoObservacao })
            erros.Add($"Observacao com mais de {TamanhoMaximoObservacao} caracteres.");
        return erros;
    }

    private static bool Positivo(double valor) =>
        double.IsFinite(valor) && valor > 0;
}
