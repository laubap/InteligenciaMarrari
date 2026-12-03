using System.Globalization;
using IAApi.Cp300OfflineReplay;

// Replay offline CP300: nao inicia a API, nao consulta o Bridge, nao abre o
// banco operacional (ia_config.db) e nao altera configuracao. As UNICAS excecoes
// sao os subcomandos "cadastrar-regimes" (RC-12) e "cadastrar-regras" (BACKLOG 43),
// que abrem o banco informado em --db: so leitura sem --gravar; com --gravar, so
// as linhas de regime (ou de regra) do cliente.
// Subcomando "placar": so le CSVs (replay + gabarito) e o mapa JSON.
if (args.Length > 0 && string.Equals(args[0], "placar", StringComparison.OrdinalIgnoreCase))
    return Cp300PlacarCli.Run(args[1..]);
// Subcomando "cadastrar-regimes" (RC-12): carga unica dos regimes no banco
// (Docs/ROTEIRO_RC12.md). Sem --gravar, simula.
if (args.Length > 0 && string.Equals(args[0], "cadastrar-regimes", StringComparison.OrdinalIgnoreCase))
    return await Cp300CadastroRegimesCli.RunAsync(args[1..]);
// Subcomando "cadastrar-regras" (BACKLOG 43): carga unica das regras por tag
// de qualquer cliente, a partir de um JSON. Sem --gravar, simula.
if (args.Length > 0 && string.Equals(args[0], "cadastrar-regras", StringComparison.OrdinalIgnoreCase))
    return await CadastroRegrasTagCli.RunAsync(args[1..]);
// Subcomando "simular-perfis" (BACKLOG 27.1): so le o CSV (e o JSON de perfis
// atuais, se vier) e grava o JSON dos candidatos e o relatorio.
if (args.Length > 0 && string.Equals(args[0], "simular-perfis", StringComparison.OrdinalIgnoreCase))
    return await Cp300SimularPerfisCli.RunAsync(args[1..]);
// Subcomando "placar-comparar" (BACKLOG 27.2): so le CSVs de replay, o
// gabarito e o mapa, e grava os relatorios.
if (args.Length > 0 && string.Equals(args[0], "placar-comparar", StringComparison.OrdinalIgnoreCase))
    return Cp300PlacarComparacaoCli.Run(args[1..]);
return await Cp300ReplayCli.RunAsync(args);

internal static class Cp300PlacarComparacaoCli
{
    private const string Usage =
        "Uso: dotnet run --project tools/Cp300OfflineReplay -- placar-comparar " +
        "--gabarito <dados.csv> --saida <prefixo> --base <perfil> --rodada <janela>:<perfil>=<replay.csv> [--rodada ...]... " +
        "[--mapa placar_falhas_cp300.json] [--cliente PK2] [--janela-antes 20] [--duracao-minima 3] [--tolerancia-buraco 2] " +
        "[--estado TAG43=TAG28,TAG30,TAG32] [--atraso-maximo 2] [--falsos-maximo-percentual 10] [--noite TAG24@madrugada | --noite nenhuma] [--sem-extensao]";

    public static int Run(string[] args)
    {
        try
        {
            var parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var rodadas = new List<Cp300Rodada>();
            string[] valued = ["gabarito", "saida", "base", "mapa", "cliente", "janela-antes", "duracao-minima", "tolerancia-buraco",
                "estado", "atraso-maximo", "falsos-maximo-percentual", "noite"];
            for (var i = 0; i < args.Length; i++)
            {
                var name = args[i].StartsWith("--", StringComparison.Ordinal) ? args[i][2..] : null;
                // BACKLOG 43 (A3): unica opcao sem valor.
                if (string.Equals(name, "sem-extensao", StringComparison.OrdinalIgnoreCase))
                {
                    parsed[name!] = "";
                    continue;
                }

                if (name is null || i + 1 >= args.Length)
                    throw new ArgumentException(name is null ? $"Argumento inesperado: {args[i]}" : $"Falta valor para {args[i]}");
                var valor = args[++i];
                if (string.Equals(name, "rodada", StringComparison.OrdinalIgnoreCase))
                    rodadas.Add(Cp300PlacarComparacao.ParseRodada(valor));
                else if (valued.Contains(name, StringComparer.OrdinalIgnoreCase))
                    parsed[name] = valor;
                else
                    throw new ArgumentException($"Opcao desconhecida: --{name}");
            }

            if (!parsed.ContainsKey("gabarito") || !parsed.ContainsKey("saida") || !parsed.ContainsKey("base"))
                throw new ArgumentException("Informe --gabarito, --saida e --base.");

            int Inteiro(string nome, int padrao) => parsed.TryGetValue(nome, out var t)
                ? int.Parse(t, NumberStyles.Integer, CultureInfo.InvariantCulture) : padrao;

            string? tagEstado = null;
            IReadOnlyList<string> tagsPorEstado = [];
            if (parsed.TryGetValue("estado", out var estado))
            {
                var partes = estado.Split('=', 2, StringSplitOptions.TrimEntries);
                if (partes.Length != 2 || partes[0].Length == 0 || partes[1].Length == 0)
                    throw new ArgumentException("--estado deve ser TAGestado=TAGa,TAGb,... (ex.: TAG43=TAG28,TAG30,TAG32).");
                tagEstado = partes[0];
                tagsPorEstado = partes[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }

            string? noiteTag = "TAG24", noiteJanela = "madrugada";
            if (parsed.TryGetValue("noite", out var noite))
            {
                if (string.Equals(noite, "nenhuma", StringComparison.OrdinalIgnoreCase))
                    noiteTag = noiteJanela = null;
                else
                {
                    var partes = noite.Split('@', 2, StringSplitOptions.TrimEntries);
                    if (partes.Length != 2 || partes[0].Length == 0 || partes[1].Length == 0)
                        throw new ArgumentException("--noite deve ser TAG@janela (ex.: TAG24@madrugada) ou 'nenhuma'.");
                    (noiteTag, noiteJanela) = (partes[0], partes[1]);
                }
            }

            var options = new Cp300PlacarComparacaoOptions
            {
                CsvGabarito = parsed["gabarito"],
                Base = parsed["base"],
                Rodadas = rodadas,
                MapaPath = parsed.GetValueOrDefault("mapa"),
                ClienteId = parsed.GetValueOrDefault("cliente"),
                JanelaAntesMinutos = Inteiro("janela-antes", 20),
                DuracaoMinimaMinutos = Inteiro("duracao-minima", 3),
                ToleranciaBuracoMinutos = Inteiro("tolerancia-buraco", 2),
                TagEstado = tagEstado,
                TagsPorEstado = tagsPorEstado,
                AtrasoMaximoMinutos = Inteiro("atraso-maximo", 2),
                FalsosMaximoPercentual = parsed.TryGetValue("falsos-maximo-percentual", out var pct)
                    ? double.Parse(pct, NumberStyles.Float, CultureInfo.InvariantCulture) : 10,
                NoiteTag = noiteTag,
                NoiteJanela = noiteJanela,
                SemExtensao = parsed.ContainsKey("sem-extensao")
            };

            var resultado = Cp300PlacarComparacao.Calcular(options);
            foreach (var aviso in resultado.Avisos)
                Console.WriteLine("AVISO " + aviso);
            foreach (var candidato in resultado.Perfis.Skip(1))
            {
                var regras = resultado.Regras.Where(x => x.Candidato == candidato).ToList();
                Console.WriteLine($"{candidato} contra {options.Base}: aceitas " +
                                  $"{(regras.Any(x => x.Aceita) ? string.Join(",", regras.Where(x => x.Aceita).Select(x => x.Tag)) : "nenhuma")}; " +
                                  $"recusadas {(regras.Any(x => !x.Aceita) ? string.Join(",", regras.Where(x => !x.Aceita).Select(x => x.Tag)) : "nenhuma")}");
            }

            foreach (var arquivo in Cp300PlacarComparacaoRelatorio.Gravar(resultado, parsed["saida"]))
                Console.WriteLine("Saida: " + arquivo);
            return 0;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"PLACAR-COMPARAR FALHOU: {ex.Message}");
            return 1;
        }
    }
}

internal static class Cp300CadastroRegimesCli
{
    private const string Usage =
        "Uso: dotnet run --project tools/Cp300OfflineReplay -- cadastrar-regimes --db <ia_config.db> --cliente PK2 " +
        "(--regime TAGx=TAGa+TAGb+TAGc... [--regime-mapa \"TAGa=2:2;*:0\"]... | --listar | --desativar | --remover) [--gravar]";

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            var parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var regimeArgs = new List<string>();
            var mapaArgs = new List<string>();
            var acoes = new List<Cp300CadastroRegimesAcao>();
            var gravar = false;
            for (var i = 0; i < args.Length; i++)
            {
                var name = args[i].StartsWith("--", StringComparison.Ordinal) ? args[i][2..] : null;
                switch (name?.ToLowerInvariant())
                {
                    case null:
                        throw new ArgumentException($"Argumento inesperado: {args[i]}");
                    case "gravar":
                        gravar = true;
                        continue;
                    case "listar":
                        acoes.Add(Cp300CadastroRegimesAcao.Listar);
                        continue;
                    case "desativar":
                        acoes.Add(Cp300CadastroRegimesAcao.Desativar);
                        continue;
                    case "remover":
                        acoes.Add(Cp300CadastroRegimesAcao.Remover);
                        continue;
                }

                if (i + 1 >= args.Length)
                    throw new ArgumentException($"Falta valor para {args[i]}");
                var valor = args[++i];
                switch (name.ToLowerInvariant())
                {
                    case "regime": regimeArgs.Add(valor); break;
                    case "regime-mapa": mapaArgs.Add(valor); break;
                    case "db" or "cliente": parsed[name] = valor; break;
                    default: throw new ArgumentException($"Opcao desconhecida: --{name}");
                }
            }

            if (!parsed.ContainsKey("db") || !parsed.ContainsKey("cliente"))
                throw new ArgumentException("Informe --db e --cliente.");
            if (acoes.Count > 1)
                throw new ArgumentException("Use so uma entre --listar, --desativar e --remover.");
            var acao = acoes.Count == 1 ? acoes[0] : Cp300CadastroRegimesAcao.Cadastrar;
            if (acao == Cp300CadastroRegimesAcao.Listar && gravar)
                throw new ArgumentException("--listar nao grava; retire --gravar.");

            var resultado = await Cp300CadastroRegimes.RunAsync(new Cp300CadastroRegimesOptions
            {
                BancoPath = parsed["db"],
                ClienteId = parsed["cliente"],
                Acao = acao,
                Regimes = Cp300Replay.ParseRegimes(regimeArgs, regimeCombinado: true),
                Mapas = Cp300Replay.ParseRegimeMapas(mapaArgs),
                Gravar = gravar,
                Log = Console.Out
            });
            return resultado.Gravado || !gravar ? 0 : 1;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"CADASTRAR-REGIMES FALHOU: {ex.Message}");
            return 1;
        }
    }
}

internal static class CadastroRegrasTagCli
{
    private const string Usage =
        "Uso: dotnet run --project tools/Cp300OfflineReplay -- cadastrar-regras --db <ia_config.db> --cliente <id> " +
        "(--arquivo <regras.json> | --listar | --desativar | --remover) [--gravar] [--appsettings <arquivo>]...";

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            var parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var appsettings = new List<string>();
            var acoes = new List<CadastroRegrasTagAcao>();
            var gravar = false;
            for (var i = 0; i < args.Length; i++)
            {
                var name = args[i].StartsWith("--", StringComparison.Ordinal) ? args[i][2..] : null;
                switch (name?.ToLowerInvariant())
                {
                    case null:
                        throw new ArgumentException($"Argumento inesperado: {args[i]}");
                    case "gravar":
                        gravar = true;
                        continue;
                    case "listar":
                        acoes.Add(CadastroRegrasTagAcao.Listar);
                        continue;
                    case "desativar":
                        acoes.Add(CadastroRegrasTagAcao.Desativar);
                        continue;
                    case "remover":
                        acoes.Add(CadastroRegrasTagAcao.Remover);
                        continue;
                }

                if (i + 1 >= args.Length)
                    throw new ArgumentException($"Falta valor para {args[i]}");
                var valor = args[++i];
                switch (name.ToLowerInvariant())
                {
                    case "appsettings": appsettings.Add(valor); break;
                    case "db" or "cliente" or "arquivo": parsed[name] = valor; break;
                    default: throw new ArgumentException($"Opcao desconhecida: --{name}");
                }
            }

            if (!parsed.ContainsKey("db") || !parsed.ContainsKey("cliente"))
                throw new ArgumentException("Informe --db e --cliente.");
            if (acoes.Count > 1)
                throw new ArgumentException("Use so uma entre --listar, --desativar e --remover.");
            var acao = acoes.Count == 1 ? acoes[0] : CadastroRegrasTagAcao.Cadastrar;
            if (acao == CadastroRegrasTagAcao.Listar && gravar)
                throw new ArgumentException("--listar nao grava; retire --gravar.");
            if (acao == CadastroRegrasTagAcao.Cadastrar && !parsed.ContainsKey("arquivo"))
                throw new ArgumentException("Cadastrar exige --arquivo <regras.json>.");

            var cliente = parsed["cliente"].Trim();
            var proibidas = TagsProibidas.Carregar(appsettings, cliente, Console.Out);
            var resultado = await CadastroRegrasTag.RunAsync(new CadastroRegrasTagOptions
            {
                BancoPath = parsed["db"],
                ClienteId = cliente,
                Acao = acao,
                ArquivoPath = parsed.GetValueOrDefault("arquivo"),
                Gravar = gravar,
                TagProibida = tag => proibidas.IsForbidden(cliente, tag),
                Log = Console.Out
            });
            return resultado.Gravado || !gravar ? 0 : 1;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or FileNotFoundException)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"CADASTRAR-REGRAS FALHOU: {ex.Message}");
            return 1;
        }
    }
}

internal static class Cp300SimularPerfisCli
{
    private const string Usage =
        "Uso: dotnet run --project tools/Cp300OfflineReplay -- simular-perfis " +
        "--entrada <historico.csv> --inicio <yyyy-MM-ddTHH:mm> --fim <yyyy-MM-ddTHH:mm> --saida <candidato.json> " +
        "[--cliente PK2] [--tags TAG22,TAG23,...] [--perfis-atuais <q3.json>] [--verbose]";

    public static async Task<int> RunAsync(string[] args)
    {
        var parsed = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        string[] valued = ["entrada", "inicio", "fim", "saida", "cliente", "tags", "perfis-atuais"];
        for (var i = 0; i < args.Length; i++)
        {
            var name = args[i].StartsWith("--", StringComparison.Ordinal) ? args[i][2..] : null;
            if (name is not null && string.Equals(name, "verbose", StringComparison.OrdinalIgnoreCase))
            {
                parsed[name] = null;
                continue;
            }

            if (name is null || !valued.Contains(name, StringComparer.OrdinalIgnoreCase) || i + 1 >= args.Length)
            {
                Console.Error.WriteLine(name is null ? $"Argumento inesperado: {args[i]}" : $"Opcao invalida ou sem valor: {args[i]}");
                Console.Error.WriteLine(Usage);
                return 2;
            }

            parsed[name] = args[++i];
        }

        if (parsed.GetValueOrDefault("entrada") is not { } entrada || parsed.GetValueOrDefault("saida") is not { } saida ||
            parsed.GetValueOrDefault("inicio") is not { } inicio || parsed.GetValueOrDefault("fim") is not { } fim)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var stdout = Console.Out;
        try
        {
            var options = new Cp300SimularPerfisOptions
            {
                CsvEntrada = entrada,
                JsonSaida = saida,
                Inicio = Cp300ReplayCli.ParseDate(inicio),
                Fim = Cp300ReplayCli.ParseDate(fim),
                ClienteId = parsed.GetValueOrDefault("cliente"),
                Tags = parsed.GetValueOrDefault("tags")?
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                PerfisAtuaisPath = parsed.GetValueOrDefault("perfis-atuais"),
                Log = stdout
            };

            // O runtime escreve no console; sem --verbose, so a ferramenta.
            if (!parsed.ContainsKey("verbose"))
                Console.SetOut(TextWriter.Null);

            var resumo = await Cp300SimularPerfis.RunAsync(options);
            stdout.WriteLine($"Saida: {resumo.JsonSaida}");
            stdout.WriteLine($"Relatorio: {resumo.RelatorioSaida}");
            // Decisao 5 (18/11): com bloqueio, o JSON sai sem a tag e o codigo e 1.
            return resumo.TagsBloqueadas.Count == 0 ? 0 : 1;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"SIMULAR-PERFIS FALHOU: {ex.Message}");
            return 1;
        }
        finally
        {
            Console.SetOut(stdout);
        }
    }
}

internal static class Cp300PlacarCli
{
    private const string Usage =
        "Uso: dotnet run --project tools/Cp300OfflineReplay -- placar " +
        "--replay <replay.csv> --gabarito <dados.csv> --saida <prefixo> " +
        "[--mapa placar_falhas_cp300.json] [--janela-antes 20] [--duracao-minima 3] [--tolerancia-buraco 2] [--cliente PK2] [--sem-extensao]";

    public static int Run(string[] args)
    {
        var parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string[] valued = ["replay", "gabarito", "saida", "mapa", "janela-antes", "duracao-minima", "tolerancia-buraco", "cliente"];
        var semExtensao = false;
        for (var i = 0; i < args.Length; i++)
        {
            var name = args[i].StartsWith("--", StringComparison.Ordinal) ? args[i][2..] : null;
            // BACKLOG 43 (A3): unica opcao sem valor.
            if (string.Equals(name, "sem-extensao", StringComparison.OrdinalIgnoreCase))
            {
                semExtensao = true;
                continue;
            }

            if (name is null || !valued.Contains(name, StringComparer.OrdinalIgnoreCase) || i + 1 >= args.Length)
            {
                Console.Error.WriteLine(name is null ? $"Argumento inesperado: {args[i]}" : $"Opcao invalida ou sem valor: {args[i]}");
                Console.Error.WriteLine(Usage);
                return 2;
            }

            parsed[name] = args[++i];
        }

        if (!parsed.ContainsKey("replay") || !parsed.ContainsKey("gabarito") || !parsed.ContainsKey("saida"))
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        try
        {
            var options = new Cp300PlacarOptions
            {
                CsvReplay = parsed["replay"],
                CsvGabarito = parsed["gabarito"],
                MapaPath = parsed.GetValueOrDefault("mapa"),
                JanelaAntesMinutos = parsed.TryGetValue("janela-antes", out var n)
                    ? int.Parse(n, NumberStyles.Integer, CultureInfo.InvariantCulture) : 20,
                DuracaoMinimaMinutos = parsed.TryGetValue("duracao-minima", out var dur)
                    ? int.Parse(dur, NumberStyles.Integer, CultureInfo.InvariantCulture) : 3,
                ToleranciaBuracoMinutos = parsed.TryGetValue("tolerancia-buraco", out var tol)
                    ? int.Parse(tol, NumberStyles.Integer, CultureInfo.InvariantCulture) : 2,
                ClienteId = parsed.GetValueOrDefault("cliente"),
                SemExtensao = semExtensao
            };
            var resultado = Cp300Placar.Calcular(options);
            foreach (var aviso in resultado.Avisos)
                Console.WriteLine("AVISO " + aviso);
            foreach (var e in resultado.Eventos)
                Console.WriteLine(
                    $"Evento {e.Slot} {e.Codigo:00} {e.Inicio:yyyy-MM-dd HH:mm}-{e.Fim:HH:mm}: " +
                    (e.Detectado
                        ? $"detectado {e.PrimeiroAlarme:HH:mm} em {string.Join("+", e.TagsDeteccao)} ({e.DuracaoDeteccao} min seguidos), atraso {e.AtrasoMinutos} min, {e.SeveridadeNaDeteccao} permil"
                        : "nao detectado") +
                    (e.SinalBreve is { } breve
                        ? $" | sinal breve {breve:HH:mm} em {string.Join("+", e.TagsSinalBreve)} ({e.DuracaoSinalBreve} min), atraso {e.AtrasoSinalBreve} min, {e.SeveridadeSinalBreve} permil"
                        : ""));
            Console.WriteLine(
                $"Alarmes: {resultado.TotalAlarmes} = atribuidos {resultado.AlarmesAtribuidos} + coincidencias {resultado.AlarmesCoincidencia} + falsos fora {resultado.AlarmesFalsosFora}");
            foreach (var arquivo in Cp300PlacarRelatorio.Gravar(resultado, parsed["saida"]))
                Console.WriteLine("Saida: " + arquivo);
            return 0;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"PLACAR CP300 FALHOU: {ex.Message}");
            return 1;
        }
    }
}

internal static class Cp300ReplayCli
{
    private const string Usage =
        "Uso: dotnet run --project tools/Cp300OfflineReplay -- " +
        "--entrada <historico.csv> --saida <replay.csv> " +
        "(--treino-ate <yyyy-MM-ddTHH:mm:ss> | --treino-inicio <data> --treino-fim <data> [--inicio <data>] | " +
        "--perfis <perfis.json> --inicio <data>) " +
        "[--fim <yyyy-MM-ddTHH:mm:ss>] [--cliente PK2] [--tags TAG22,TAG23,...] " +
        "[--appsettings appsettings.json] [--horas-historico N] [--historico-inclui-atual] [--historico-periodo-fim-exclusivo] [--historico-periodo-inclui-fim] [--contadores-relacao-balanco] [--regime-inclui-minuto-leitura] [--historico-causal] " +
        "[--regime TAGx=TAGy]... [--regime-combinado [--regime TAGx=TAGa+TAGb+TAGc]... [--regime-mapa \"TAGa=2:2;*:0\"]...] " +
        "[--detector-congelado] [--detector-estado] [--detector-faixa] [--detector-contador-vida] [--detector-balanco] [--detector-relacao] [--regras <regras.json>] [--tipo-representacao TAGx=digital]... " +
        "[--permitir-falha-no-treino] [--verbose]; --perfis pode repetir (uniao, sem tag repetida)";

    public static async Task<int> RunAsync(string[] args)
    {
        Dictionary<string, string?> parsed;
        IReadOnlyDictionary<string, string> regimes;
        IReadOnlyDictionary<string, string> mapas;
        var perfisArgs = new List<string>();
        var tipos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var regimeArgs = new List<string>();
            var mapaArgs = new List<string>();
            var tipoArgs = new List<string>();
            parsed = Parse(args, regimeArgs, mapaArgs, perfisArgs, tipoArgs);
            // BACKLOG 43: --tipo-representacao TAGx=tipo, repetivel.
            foreach (var tipoArg in tipoArgs)
            {
                var partes = tipoArg.Split('=', 2, StringSplitOptions.TrimEntries);
                if (partes.Length != 2 || partes[0].Length == 0 || partes[1].Length == 0)
                    throw new ArgumentException($"--tipo-representacao deve ser TAG=tipo (ex.: TAG42=digital): '{tipoArg}'.");
                if (!tipos.TryAdd(partes[0], partes[1]))
                    throw new ArgumentException($"--tipo-representacao: {partes[0]} repetida.");
            }
            var regimeCombinado = parsed.ContainsKey("regime-combinado");
            // RC-10: sem --regime-combinado, '+' e --regime-mapa sao recusados.
            regimes = Cp300Replay.ParseRegimes(regimeArgs, regimeCombinado);
            if (mapaArgs.Count > 0 && !regimeCombinado)
                throw new ArgumentException("--regime-mapa exige --regime-combinado.");
            mapas = Cp300Replay.ParseRegimeMapas(mapaArgs);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        if (!parsed.TryGetValue("entrada", out var entrada) || entrada is null ||
            !parsed.TryGetValue("saida", out var saida) || saida is null ||
            (!parsed.ContainsKey("treino-ate") && !parsed.ContainsKey("treino-inicio") && !parsed.ContainsKey("treino-fim") &&
             !parsed.ContainsKey("perfis")))
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        var stdout = Console.Out;
        var verbose = parsed.ContainsKey("verbose");
        try
        {
            var options = new Cp300ReplayOptions
            {
                CsvEntrada = entrada,
                CsvSaida = saida,
                InstanteTreino = OptionalDate(parsed, "treino-ate"),
                TreinoInicio = OptionalDate(parsed, "treino-inicio"),
                TreinoFim = OptionalDate(parsed, "treino-fim"),
                InicioReplay = OptionalDate(parsed, "inicio"),
                PermitirFalhaNoTreino = parsed.ContainsKey("permitir-falha-no-treino"),
                FimReplay = parsed.TryGetValue("fim", out var fim) && fim is not null ? ParseDate(fim) : null,
                ClienteId = parsed.GetValueOrDefault("cliente"),
                Tags = parsed.TryGetValue("tags", out var tags) && tags is not null
                    ? tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    : null,
                AppSettingsPath = parsed.GetValueOrDefault("appsettings") ?? "appsettings.json",
                HorasHistorico = parsed.TryGetValue("horas-historico", out var horas) && horas is not null
                    ? int.Parse(horas, NumberStyles.Integer, CultureInfo.InvariantCulture)
                    : null,
                HistoricoIncluiLeituraAtual = parsed.ContainsKey("historico-inclui-atual"),
                HistoricoPeriodoFimExclusivo = parsed.ContainsKey("historico-periodo-fim-exclusivo"),
                HistoricoPeriodoIncluiFim = parsed.ContainsKey("historico-periodo-inclui-fim"),
                ContadoresRelacaoBalanco = parsed.ContainsKey("contadores-relacao-balanco"),
                RegimeIncluiMinutoDaLeitura = parsed.ContainsKey("regime-inclui-minuto-leitura"),
                HistoricoCausal = parsed.ContainsKey("historico-causal"),
                Regimes = regimes,
                RegimeCombinado = parsed.ContainsKey("regime-combinado"),
                MapasRegime = mapas,
                DetectorValorCongelado = parsed.ContainsKey("detector-congelado"),
                DetectorEstado = parsed.ContainsKey("detector-estado"),
                DetectorFaixa = parsed.ContainsKey("detector-faixa"),
                DetectorContadorVida = parsed.ContainsKey("detector-contador-vida"),
                DetectorBalanco = parsed.ContainsKey("detector-balanco"),
                DetectorRelacao = parsed.ContainsKey("detector-relacao"),
                TiposRepresentacao = tipos,
                PerfisPath = perfisArgs.FirstOrDefault(),
                PerfisAdicionais = perfisArgs.Skip(1).ToList(),
                RegrasPath = parsed.GetValueOrDefault("regras"),
                Log = stdout
            };

            // O runtime escreve muito no console (BASELINE, HISTORICO...).
            // Sem --verbose, so as mensagens da ferramenta aparecem.
            if (!verbose)
                Console.SetOut(TextWriter.Null);

            var summary = await Cp300Replay.RunAsync(options);
            foreach (var ignorada in summary.TagsIgnoradas)
                stdout.WriteLine("Ignorada: " + ignorada);
            stdout.WriteLine($"Saida: {Path.GetFullPath(saida)}");
            return summary.Divergencias == 0 ? 0 : 1;
        }
        catch (ArgumentException ex)
        {
            // Combinacao invalida de opcoes (ex.: --treino-ate com --treino-inicio).
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"REPLAY CP300 FALHOU: {ex.Message}");
            return 1;
        }
        finally
        {
            Console.SetOut(stdout);
        }
    }

    private static DateTime? OptionalDate(Dictionary<string, string?> parsed, string name) =>
        parsed.TryGetValue(name, out var text) && text is not null ? ParseDate(text) : null;

    internal static DateTime ParseDate(string text) =>
        DateTime.ParseExact(text, ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd HH:mm:ss"],
            CultureInfo.InvariantCulture, DateTimeStyles.None);

    private static Dictionary<string, string?> Parse(string[] args, List<string> regimeArgs, List<string> mapaArgs, List<string> perfisArgs,
        List<string> tipoArgs)
    {
        string[] flags = ["historico-inclui-atual", "historico-periodo-fim-exclusivo", "historico-periodo-inclui-fim", "contadores-relacao-balanco", "regime-inclui-minuto-leitura", "historico-causal", "verbose", "permitir-falha-no-treino", "regime-combinado",
            "detector-congelado", "detector-estado", "detector-faixa", "detector-contador-vida", "detector-balanco",
            "detector-relacao"];
        string[] valued = ["entrada", "saida", "treino-ate", "treino-inicio", "treino-fim", "inicio", "fim", "cliente", "tags", "appsettings", "horas-historico",
            "perfis", "regras"];
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Argumento inesperado: {args[i]}");
            var name = args[i][2..];
            if (string.Equals(name, "regime", StringComparison.OrdinalIgnoreCase))
            {
                // Repetivel: --regime TAG27=TAG42 --regime TAG28=TAG43 (ou pares separados por virgula).
                if (i + 1 >= args.Length)
                    throw new ArgumentException("Falta valor para --regime");
                regimeArgs.Add(args[++i]);
            }
            else if (string.Equals(name, "tipo-representacao", StringComparison.OrdinalIgnoreCase))
            {
                // BACKLOG 43, repetivel: --tipo-representacao TAG42=digital.
                if (i + 1 >= args.Length)
                    throw new ArgumentException("Falta valor para --tipo-representacao");
                tipoArgs.Add(args[++i]);
            }
            else if (string.Equals(name, "regime-mapa", StringComparison.OrdinalIgnoreCase))
            {
                // Repetivel, um mapa por opcao: --regime-mapa "TAG42=2:2;*:0".
                if (i + 1 >= args.Length)
                    throw new ArgumentException("Falta valor para --regime-mapa");
                mapaArgs.Add(args[++i]);
            }
            else if (flags.Contains(name, StringComparer.OrdinalIgnoreCase))
                result[name] = null;
            else if (valued.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                    throw new ArgumentException($"Falta valor para --{name}");
                result[name] = args[++i];
                // BACKLOG 43: --perfis repetivel (uniao dos arquivos, na ordem).
                if (string.Equals(name, "perfis", StringComparison.OrdinalIgnoreCase))
                    perfisArgs.Add(result[name]!);
            }
            else
                throw new ArgumentException($"Opcao desconhecida: --{name}");
        }

        return result;
    }
}
