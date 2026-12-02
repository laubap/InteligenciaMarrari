# Inventário do que a demo de 7/12 usa

Data: 27/11/2026 · Branch: `feat/intelligence-lab-e2e-validation` (árvore limpa, último commit `9807531`) · IAFront: `main`, árvore limpa, último commit `7a883f2`.

**Objetivo:** separar, depois da demo, só o que ela usa num projeto novo e limpo. Este documento é só levantamento: nenhum arquivo de código, de configuração ou de `dados/` foi alterado, e não rodei build, testes, API nem scripts.

**Legenda de evidência**
- **[código]**: confirmado lendo o código nesta sessão.
- **[config]**: valor lido nos arquivos de configuração do repositório. Não prova o que está ativo na máquina da demo.
- **[script]**: confirmado lendo `tools/Subir-Demo.ps1`, `tools/Parar-Demo.ps1` ou `tools/Start-IAApiComLog.ps1`.
- **[doc]**: o que os documentos da demo dizem (`Docs/CHECKLIST_ENSAIO_3011.md`, `Docs/PLANO_B_DEMO.md`). É histórico a validar.
- **[varredura]**: resultado de busca automática de referências (método na seção 3.1). Serve como indicação, não como prova.

Nenhum cenário foi validado aqui: não há dados observados neste levantamento.

---

## 1. Fluxo da demo de ponta a ponta

```
Simulador CP300 ──► PowerServer ──► Bridge (5001) ◄──HTTP── IAApi (5145) ◄──proxy Vite── IAFront (5174) ◄── navegador
                                    PowerServerCurrentTagsPropGet.exe       grava em ia_config.db (SQLite)
```

### 1.1 Como a demo sobe [script]

`tools/Subir-Demo.ps1` (padrão `-Cliente PK2`) abre três janelas, nesta ordem, e para se algo falhar:

1. **Conferências.**
   - Verifica se existem o exe do Bridge (`..\PowerServerCurrentTagsPropGet\...\bin\Debug\net48\PowerServerCurrentTagsPropGet.exe`), `IAApi.csproj`, `tools\Start-IAApiComLog.ps1`, `..\IAFront\package.json`, `node_modules` e `npm.cmd`.
   - Exige as portas 5001, 5145 e 5174 livres.
   - Avisa se houver LiveMonitor (5173), IntelligenceLabDump, DB Browser for SQLite ou VS Code extra abertos, ou pouca memória livre.
2. **Bridge.** Abre a janela "Demo - Bridge (5001)" e testa `GET /valor-atual?tagName=PK2.TAG22`.
3. **IAApi.** Abre a janela "Demo - IAApi (log)".
   - Liga as 6 chaves de regra **só nessa janela**, por variável de ambiente: `AnomalyDetection__{ValorCongelado|EstadoEquipamento|FaixaValida|ContadorVida|BalancoMassa|RelacaoTags}__Habilitado=true` e `...__ClientesHabilitados__0=PK2`. Com `-SemChavesRegras`, nada disso é definido.
   - Chama `tools\Start-IAApiComLog.ps1`. Ele faz `dotnet build`, sobe `bin\Debug\net10.0\IAApi.dll` com `ASPNETCORE_ENVIRONMENT=Development` e `ASPNETCORE_URLS=http://localhost:5145`, e grava log e PID em `dados\logs\`.
   - **Não usa** `dotnet run` nem `Properties/launchSettings.json`.
   - Espera `GET /api/regras-tags/PK2` responder 200.
4. **IAFront.** Abre a janela "Demo - IAFront (5174)" e roda `npm.cmd run dev` com `IAAPI_URL` e `VITE_CLIENTE_ID` (sobrepõem o `.env.local`).

`tools/Parar-Demo.ps1` encerra, nesta ordem, IAFront, IAApi (via `tools/Stop-IAApi.ps1`, pelo PID registrado) e Bridge (Ctrl+C e depois força). Em seguida confere se as portas ficaram livres e, se a demo usou cópia do banco, se o banco original continua com o mesmo SHA-256.

### 1.2 O que roda ao subir a IAApi [código]

`Program.cs` (47 linhas):

1. `AddControllers()`.
2. CORS `FrontendCors` só para `http://localhost:5173`. **Não é usado pela demo**: o IAFront chama a API pelo proxy do Vite, servidor para servidor, então o CORS não entra.
3. `AddIAApiApplicationServices(configuration, useBenchmarkMultivariateGroups: false)`, em `Services/DependencyInjection/IAApiApplicationServiceCollectionExtensions.cs`. Registra praticamente tudo, como a lista abaixo mostra.
4. Swagger (só em Development).
5. `LoadExperimentalIncidentSnapshotAsync()` (`Hosting/ExperimentalIncidents/`): retorna logo, porque `ExperimentalIncidentApi:Enabled=false` [config].
6. `UseHttpsRedirection`, `UseCors`, `MapControllers`, `Run`.

Os registros de `AddIAApiApplicationServices`, em ordem:

| Bloco | O que registra | Arquivo |
|---|---|---|
| Banco | `AppDbContext` com `UseSqlite("Data Source=ia_config.db")`, um **caminho relativo ao diretório de trabalho** | `Services/DependencyInjection/IAApiApplicationServiceCollectionExtensions.cs` |
| Diagnóstico | `PerformanceDiagnostics` (`IAAPI_PERF_DIAGNOSTICS`), `PredictionHistoryReuseOptions` | idem |
| Bridge | `IHistoricoService → BridgeHistoricoService` (singleton) e `HttpClient` tipados para `BridgeTagsService` e `BridgeValorAtualService` (`Bridge:BaseUrl`) | `Services/DependencyInjection/BridgeServiceCollectionExtensions.cs` |
| Perfil e treino | `PerfilTagService`, `SimulacaoPerfilStore`, `TreinoPerfilOptions`, `HistoricoLimpezaService`, `TagProfileStatisticsCalculator` | idem + `TagProfileStatisticsServiceCollectionExtensions.cs` |
| Relação entre tags | `RelacaoTagsCalibracaoService`, `RelacaoTagsGravacaoService`, `SimulacaoRelacaoStore`, `RelacaoTagsCalibracaoOptions` | idem |
| Regras (consulta) | `RegrasTagsConsultaService` | idem |
| Intelligence Lab | coletores só com `IntelligenceLab:Enabled=true` (no repo está `false`) | `IntelligenceLabServiceCollectionExtensions.cs` |
| Predição | `PredictionService`, `CurrentValuePredictionService`, risco, contexto, processo, regime, descoberta de comportamento | `RiskAnalysis...`, `AnomalyContextAnalysis...`, `ProcessIntelligence...`, `AddOperationalRegimeServices`, `AddBehaviorMemoryDiscovery` |
| **Segundo plano** | `AddHostedService<MonitoramentoTagsService>()` | idem |
| (sem uso) | `AddSingleton<EnsembleV2Simulator>()`: ninguém injeta (seção 3.3) | idem |
| Rollout runtime | métricas, readiness, snapshots e **`AddHostedService<RuntimeRolloutSnapshotHostedService>()`** | `DependencyInjection/Runtime/RuntimeRolloutServiceCollectionExtensions.cs` |
| Detecção | opções `AnomalyDetection` + chaves das regras, validadores, roteamento por tipo, 6 detectores da média + `EnsembleDetectionService`, detectores de regra **só se a chave estiver ligada** na subida, Isolation Forest | `Services/AnomalyDetection/DependencyInjection/*` |
| Decisão runtime | `PredictionRuntimeDecisionService` e afins (canário só PK7) | `DependencyInjection/Runtime/RuntimeAnomalyDecisionServiceCollectionExtensions.cs` |
| Treino IF | `DadosTreinamentoTagService`, `ModeloTagStatusService` | `Services/ModelTraining/DependencyInjection/` |
| LLM | `LlmOptions`, `OpenAiOptions`, `ILlmProvider → LmStudioLlmProvider`, interpretação (LLM se `Llm:Habilitado`, senão regras) | `DependencyInjection/Llm/`, `Services/AnomalyDetection/Interpretation/DependencyInjection/` |
| Incidentes experimentais | read model em memória e consultas (API desligada) | `DependencyInjection/ExperimentalIncidents/` |
| Multivariado | cadastro, treino, governança, decisão, provider de grupos (`DatabaseGrupoAnaliseProvider`, porque benchmark=false) | `Services/AnomalyDetection/Multivariate/DependencyInjection/` |
| Confiança | `ConfidenceEngine`, `EvidenceBuilder`: ninguém injeta (seção 3.3) | `Services/AnomalyDetection/Confidence/DependencyInjection/` |

**Serviços em segundo plano** (os únicos dois `BackgroundService` do projeto) [código]:

1. **`MonitoramentoTagsService`** (`Services/MonitoramentoTagsService.cs`). É o coração da demo. A cada ciclo:
   - lê `TagsIaConfig` com `IaAtiva=true`;
   - agrupa por cliente (`Services/Monitoring/MonitoramentoTagsBatchPlanner.cs`);
   - busca os valores atuais **em lote** no Bridge;
   - analisa as tags **uma a uma, em sequência**;
   - espera 1 minuto.
2. **`RuntimeRolloutSnapshotHostedService`** (`Hosting/Runtime/Rollout/`). Grava um snapshot em `RuntimeRolloutSnapshots` a cada 5 min (`AnomalyRuntimeSnapshotPersistence:Enabled=true`, `IntervalMinutes=5` [config]). Roda na demo e escreve no banco, mas **nenhuma tela do IAFront lê** esse dado.

O **LiveMonitor** **não** é um serviço da API. É uma ferramenta separada, `tools/IAApi.LiveMonitor` (React/Vite, porta 5173), **proibida durante a demo**: o Subir-Demo avisa se ela estiver aberta.

### 1.3 Como os dados chegam e onde os detectores entram [código]

O mapa detalhado está em `Docs/MAPA_DETECCAO.md` (11/11). Ele continua válido no essencial, mas não cita os detectores de regra (T43–T46), que entraram depois. Resumo do caminho atual:

1. `MonitoramentoTagsService.ExecuteAsync` chama `BridgeValorAtualService.BuscarValoresAtuais` (lote do cliente).
2. `CurrentValuePredictionService.DetectarComValorAtual` monta a `AnomaliaRequest` com o valor e a `DataHora` do Bridge.
3. `PredictionService.Detectar` orquestra os passos 3a a 3e:
   - **3a.** `PredictionContextLoader`: config ativa, perfil (`TagPerfilIa`), contexto e, **se alguma chave de regra estiver ligada**, as regras da tag nas tabelas `TagsFaixasValidasIa`, `TagsEstadosEquipamentoIa`, `TagsContadoresVidaIa`, `TagsValoresCongeladosIa`, `TagsBalancosMassaIa` e `TagsRelacoesIa` (`RegrasTagChaves`).
   - **3b.** `MultivariateShadowRuntimeCoordinator` (multivariado em *shadow*, antes da univariada).
   - **3c.** `PredictionDetectionPreparationService.PrepararAsync`:
     - histórico via `BridgeHistoricoService` (`GET {Bridge}/historico?horas=24`), com recorte causal se `HistoricoCausal` estiver ligado;
     - baseline: perfil, depois regime (`OperationalRegimeBaselineProvider`, regime combinado se `RegimeCombinado` estiver ligado), depois comportamento;
     - séries das regras (`SeriesRegrasService`).
   - **3d.** `PredictionDecisionOrchestrationService.ExecutarAsync`:
     - **`EnsembleDetectionService.Detectar`**: é aqui que os detectores entram;
     - `PredictionRuntimeDecisionService` (PK2 fica no legado: ensemble puro);
     - fusão multivariada (só PK7);
     - interpretação (`PredictionInterpretationService`).
   - **3e.** `PredictionPostDecisionAnalysisService` (tendência, risco, relacionadas) e `PredictionFinalizationService`.

**Detectores** (todos implementam `IAnomalyDetector` e chegam ao ensemble por injeção de `IEnumerable<IAnomalyDetector>`):

| Detector | Arquivo | Registrado quando |
|---|---|---|
| Z-Score (`StatisticalDetector`), MAD, EWMA, RateOfChange, Persistence, LevelShift | `src/IAApi.Engine/Detection/*Detector.cs` | sempre (`LegacyAnomalyDetectionServiceCollectionExtensions.cs`) |
| Isolation Forest | `IsolationForestDetector` | sempre; só é aplicável se existir `Models/IsolationForest/{cliente}/{tag}.iforest.json` (no repo só há PK7 e TESTE, ou seja, **nunca para PK2**) |
| ValorCongelado, EstadoEquipamento, FaixaValida, ContadorVida, BalancoMassa, RelacaoTags | `src/IAApi.Engine/Detection/*Detector.cs` | **só com `AnomalyDetection:<Chave>:Habilitado=true` na subida** (`AddEvidenciaIndependente`). O Subir-Demo liga as 6 para PK2; com `-SemChavesRegras`, nenhum é registrado |

### 1.4 Onde a anomalia é gravada [código]

`PredictionFinalizationService.Finalizar` chama `Services/AnomaliaHistoricoService.cs : Registrar`, que grava **toda leitura analisada** (anomalia ou não) em `AnomaliasDetectadas`, com `DataDeteccao` = hora do processamento. As dependências vão para `AnomaliaDependenciasDetectadas`. O banco é o `ia_config.db` do diretório de trabalho da API: o da raiz do repo, ou o da pasta da cópia quando o Subir-Demo recebe `-Banco` (o Start-IAApiComLog troca o diretório de trabalho e passa `--contentRoot` [script]).

### 1.5 Como o IAFront lê [código]

- Todas as chamadas usam uma instância axios com `baseURL: "/api"` (`IAFront/src/services/api.ts:4-6`).
- O Vite (`IAFront/vite.config.ts`, porta 5174, `strictPort`) repassa `/api` para `IAAPI_URL` (padrão `http://localhost:5145`).
- O IAFront **não fala com o Bridge** diretamente: as tags do Bridge chegam por `GET /api/tags/bridge/{clienteId}`.
- Não há WebSocket, SignalR nem EventSource: só **polling**.
  - **Sino** (`components/Header/Header.tsx`) e **tela Anomalias**: `GET /api/anomalias?clienteId=PK2&desde=...` a cada **30 s**. O sino **não** usa `/api/notificacoes`, porque ela não filtra por cliente.
  - Gráfico do diagnóstico: `GET /api/tags/historico/{c}/{tag}?horas=N`, que vai até o Bridge via `BridgeHistoricoService`.

---

## 2. Endpoints que o IAFront chama

Fonte: leitura do código do IAFront (só leitura). Os caminhos têm o prefixo `/api`. "Trava" = o botão fica desabilitado sem a variável `VITE_PERMITIR_GRAVAR_*`=1.

| Método e rota | Tela (IAFront) | Controller | Serviços e classes usados |
|---|---|---|---|
| GET `/tags/bridge/{clienteId}` | todas (ClienteProvider, 1×) | `BridgeTagsController` | `BridgeTagsService` → Bridge `GET /tags`; o controller esconde as tags de `TagsProibidasPorCliente` (PK2: TAG60–81) |
| GET `/anomalias?clienteId&desde` | Sino e Anomalias (30 s) | `AnomaliaController` (GET) | `AppDbContext.AnomaliasDetectadas`. O controller também injeta `PredictionService`, `CurrentValuePredictionService` e `FeedbackAnomaliaAnaliseService` (usados pelos POSTs `tag` e `tag/valor-atual`, que o IAFront não chama) |
| GET/POST `/anomalias/{id}/feedback` | Anomalias (diagnóstico e diálogo) | `FeedbackAnomaliaController` | `AppDbContext` (`FeedbackAnomaliasIa`) |
| GET `/tags/historico/{c}/{tag}?horas` | Anomalias (gráfico) | `TagHistoricoController` | `IHistoricoService` → `BridgeHistoricoService` (Bridge `GET /historico`) |
| GET `/categorias-falha-ia/{c}`, POST, DELETE `/{id}` | Anomalias (diálogo), Central IA, Biblioteca | `CategoriasFalhaIAController` | `AppDbContext` |
| GET `/motivos-ia/{c}`, POST, DELETE `/{id}` | idem | `MotivosIAController` | `AppDbContext` |
| POST `/acoes-ia` | Anomalias (diálogo), Biblioteca | `AcoesIAController` | `AppDbContext` |
| GET `/regras-tags/{c}` | Tags (também usado pelo Subir-Demo como "API pronta") | `RegrasTagsController` | `RegrasTagsConsultaService` (`DTOs/RegrasTagsConsulta.cs`) |
| GET `/tags/visao-cliente` | Tags | `PerfilTagController` | `PerfilTagService`, `AppDbContext` |
| GET `/tags/tendencia/{c}/{tag}?horas=6` | Tags (ao expandir a linha) | `TagTendenciaController` | `IHistoricoService`, `AppDbContext` |
| GET e POST `/tags/contexto` | Tags (diálogo de contexto) | `TagContextoController` | `TagContextoIaService` |
| GET `/tags`, POST `/tags/configurar` (trava) | Cadastrar tag, Treino de perfil | `TagConfigController` | `AppDbContext` (`TagsIaConfig`) |
| GET `/tags/perfis`, GET `/tags/perfis/{c}/{tag}` | Treino de perfil | `PerfilTagController` | `PerfilTagService` |
| POST `/tags/treinar-perfil` (simular; gravar com trava) | Treino de perfil | `PerfilTagController` | `PerfilTagService`, `SimulacaoPerfilStore`, `TagProfileStatisticsCalculator`, `HistoricoLimpezaService`, `AvisosTreinoPerfil`, `IHistoricoService` (`DTOs/SimulacaoPerfilResultado.cs`, `GravacaoPerfilSimuladoResultado.cs`, `PerfilTagConsulta.cs`) |
| POST `/tags/perfis/{c}/{tag}/restaurar-anterior` (trava) | Treino de perfil | `PerfilTagController` | `PerfilTagService` (`TagPerfilVersaoIa`) |
| GET `/relacoes-tags/{c}`, `/{c}/{id}`, `/{c}/tags-estado`, `/{c}/estados` | Relações entre tags | `RelacoesTagsController` | `RelacaoTagsCalibracaoService`, `CalibracaoRelacaoTags`, `IHistoricoService` |
| POST `/relacoes-tags/simular` | Relações entre tags | `RelacoesTagsController` | `RelacaoTagsCalibracaoService`, `SimulacaoRelacaoStore` |
| POST `/relacoes-tags/aplicar`, POST `/{c}/{id}/restaurar-anterior`, PATCH `/{c}/{id}/ativar` e `/desativar` (trava) | Relações entre tags | `RelacoesTagsController` | `RelacaoTagsGravacaoService`, `SimulacaoRelacaoStore` (`TagsRelacoesIa`, `TagsRelacoesVersoesIa`) |
| GET `/dashboard-geral` | `/` e `/dashboard` | `DashboardGeralController` | `AppDbContext` |
| GET `/equipamentos` (o POST entra no preparo do checklist A5) | Equipamentos | `EquipamentoController` | `AppDbContext` |
| GET `/equipamentos-dashboard/{id}` | Equipamento | `EquipamentoDashboardController` | `EquipamentoInteligenciaService`, `FailurePredictionService` |
| GET `/processos/{c}`, POST `/processos` | Processos | `ProcessoIaController` | `AppDbContext` |
| GET `/processos-dashboard/{id}` | Processo | `ProcessoDashboardController` | `ProcessoInteligenciaService`, `FailurePredictionService` |
| GET `/conhecimento-ia` | Dashboard da IA | `ConhecimentoIaController` | `AppDbContext` |
| GET e PUT `/configuracao-ia/{c}` | Central IA | `ConfiguracaoIAController` | `AppDbContext` |

**Total: 20 controllers chamados pelo IAFront.** Os outros 29 arquivos de `Controllers/` estão na seção 3.

**Modos falsos do IAFront (plano B)** [código]:
- `VITE_ANOMALIAS_FAKE`, `VITE_REGRAS_TAGS_FAKE`, `VITE_RELACOES_TAGS_FAKE` e `VITE_TREINO_PERFIL_FAKE` respondem no navegador, sem chamar a API, e mostram a faixa "Dados de exemplo".
- Não cobrem o POST de feedback, `/acoes-ia`, Bridge, dashboards, equipamentos, processos, tendência, contexto e cadastro de tag.

---

## 3. Classificação de pastas e arquivos da IAApi

### 3.1 Como a classificação foi feita [varredura]

1. **Alcance a partir do que a demo usa.** Parti de `Program.cs`, `Data/AppDbContext.cs`, `Services/MonitoramentoTagsService.cs` e dos 20 controllers da seção 2. Segui toda referência por nome de tipo no código de produção (sem comentários), mais a ligação interface → implementação. Resultado: **317 de 468** arquivos `.cs` de produção (fora testes, tools e migrations) são alcançáveis.
   - **Limitação:** a busca é por nome, então tende a incluir demais (qualquer menção conta). Classes de extensão de DI e validadores são chamados por método ou por reflexão e não aparecem nessa busca. Por isso estão na seção 5.
2. **Referências zero.** Para cada tipo declarado em produção, contei as citações fora do próprio arquivo, separando produção, testes (`IAApi.Tests/`) e `tools/`.
3. **Registrado mas nunca injetado.** Tipos que só aparecem no registro de DI e em nenhum construtor ou `GetRequiredService`.

Total versionado: **959 arquivos**. Fora do git e fora desta conta: `dados/` (7,3 GB), `ia_config.db*`, `bin/`, `obj/`, `ModelsML/`, `TestResults/`, `.claude/`.

### 3.2 Tabela por pasta

| Pasta (arquivos versionados) | Classificação | Detalhe e prova |
|---|---|---|
| raiz: `Program.cs`, `IAApi.csproj`, `appsettings.json`, `appsettings.Development.json`, `global.json`, `.gitignore` | **usado na demo** | `global.json` fixa o SDK 10.0.301 para o `dotnet build` do Start-IAApiComLog |
| `Properties/launchSettings.json` (1) | **conferir** | O Subir-Demo não usa (sobe a DLL com `ASPNETCORE_URLS`). Útil para `dotnet run`/VS |
| `IAApi.http` (1) | **provavelmente sem uso** | template `GET /weatherforecast/`; o endpoint não existe. Só citado no BACKLOG e em PROBLEMAS como "nada chama" |
| `package-lock.json` (1) | **provavelmente sem uso** | lock npm vazio; não há `package.json` na raiz |
| `README.md` (1) | desatualizado | manda usar `..\IAApi` e `dotnet run`; não cita os scripts |
| `CLAUDE.md` (1), `Docs/` (28) | documentação | Os relevantes para a demo: `MAPA_DETECCAO`, `PLANO_B_DEMO`, `CHECKLIST_ENSAIO_3011`, `DEMO_COBERTURA_22`, este inventário |
| `Data/` (2) | **usado na demo** | `AppDbContext.cs`. `AppDbContextFactory.cs` não tem referência no código, mas é usado pelo `dotnet ef` em tempo de design: **conferir** (manter) |
| `Models/` (39 `.cs`) | **usado na demo** | todos alcançáveis (entidades do `AppDbContext` e request/response) |
| `Models/IsolationForest/` (7 `.json`, PK7 e TESTE) | **conferir** | carregados por caminho em string (`IsolationForestPersistenceService`: `Models/IsolationForest/{cliente}/{tag}.iforest.json`). Não há arquivo de PK2, então não entram na demo PK2 |
| `Migrations/` (81 = 40 migrations + Designer + snapshot) | **usado na demo** (esquema) | A API **não** roda `Migrate()` ao subir (busca por `Migrate\|EnsureCreated` só acha testes). O banco precisa já estar migrado. A última é `T46_RelacaoDinamica` |
| `Controllers/` (49) | **20 usados na demo**; 27 sem chamada do IAFront; 2 helpers | Lista dos 27 abaixo da tabela |
| `DTOs/` (7) | **usado na demo** | perfil, relação, regras, grupo |
| `Configuration/` (5) | 2 usados (`TreinoPerfil`, `RelacaoTags`); 3 de rollout e incidentes experimentais: **sem uso na demo** | |
| `Contracts/` (2) | **sem uso na demo** | só pelos controllers de rollout runtime |
| `DependencyInjection/` (4), `Hosting/` (2) | **usado na demo** (registro e subida) | `Hosting/Runtime/Rollout/RuntimeRolloutSnapshotHostedService.cs` roda e grava, mas nenhuma tela lê |
| `Services/` raiz (30) | **usado na demo** | monitor, Bridge (3), Prediction, perfil, risco, tendência, processo, equipamento, contexto, simulação |
| `Services/Monitoring/` (1), `Services/RegrasTags/` (1), `Services/RelacoesTags/` (4), `Services/Diagnostics/` (1) | **usado na demo** | |
| `Services/DependencyInjection/` (7) | **usado na demo** | registro |
| `Services/AnomalyDetection/` raiz (25) | **usado na demo**, exceto 2 | `EnsembleV2Simulator.cs`: registrado e nunca injetado. `EnsembleSimulationCollector.cs`: nenhuma referência. **Provavelmente sem uso** |
| `Services/AnomalyDetection/Orchestration/` (10), `Presentation/` (4), `Runtime/` (4), `Observability/` (1) | **usado na demo** | caminho da predição |
| `Services/AnomalyDetection/RegrasTag/` (3) | 2 usados; `RegrasTagArquivo.cs` = **ferramenta de preparo** | `RegrasTagArquivo` só tem referência em testes e em `tools/Cp300OfflineReplay` (`cadastrar-regras`) |
| `Services/AnomalyDetection/Interpretation/` (13) | 12 usados; `OpenAiAnomalyInterpretationService.cs` **provavelmente sem uso** | Nenhuma referência e não está registrado. `OpenAI:Habilitado=false` |
| `Services/AnomalyDetection/BehaviorProfiles/` (55) | **19 usados**; 36 fora do alcance | Os 19 são o caminho do baseline comportamental (`Runtime/`, `History/`, `Persistence/` parcial, `Discovery/`). Fora: `BehaviorProfileInferenceV2`, `Maturity/`, `Readiness/`, `Structural/`, `DeclaredTagType*`. Parte só é usada por `tools/IAApi.Benchmarks` (**ferramenta**) e parte só pelo `BehaviorMemoryDiscoveryController` (não chamado) |
| `Services/AnomalyDetection/Multivariate/` (31) | **20 usados** (shadow e decisão); 11 de governança, treino e revisão **sem chamada na demo** | Shadow roda em toda predição (seção 1.3). Treino, backtest, qualificação, revisão e auditoria só pelos controllers multivariados (não chamados). `MultivariateModelQualityAuditor` só em testes |
| `Services/AnomalyDetection/Confidence/` (2) | **provavelmente sem uso** | `LegacyDetectorResultV2Adapter` só em testes. O registro do `ConfidenceEngine` existe, mas nada o injeta |
| `Services/AnalysisGroups/` (8) | 6 usados; `GrupoAnaliseCadastroService` e `GrupoAnaliseValidator` só pelo `GrupoAnaliseController` (não chamado). `JsonGrupoAnaliseProvider` só com `useBenchmarkMultivariateGroups=true` (`tools/IAApi.Benchmarks`) | |
| `Services/ModelTraining/` (5) | **sem uso na demo** (só os controllers de IF e janelas, não chamados) | `IsolationForestTrainingService`, `DadosTreinamentoTagService`, `ModeloTagStatusService` |
| `src/IAApi.Engine/` (79) | **usado na demo**: Detection 43/49, RegimePolicy 12/12, Runtime 25/25, Observability 4/5 | Fora: `Detection/Confidence/*` e `Detection/Evidence/*` (só `ConfidenceEngine`, não injetado), `Observability/ReadingAcquisitionDiagnostic.cs` (só testes) |
| `src/IAApi.Application/` (44) | Llm 3/3, Observability 2/2, Runtime 6/19 **usados**; `IntelligenceLab/Evaluation` (11) = **testes e ferramentas** (replay, manifesto, cenários sintéticos); `Incidents/Experimental` (7) e Rollout queries/snapshots = **sem uso na demo** | |
| `src/IAApi.Infrastructure/` (13) | Llm 6/6, Observability 4/4 (só com IntelligenceLab ligado), Runtime 2/4 **usados**; Incidents (2) e os leitores/escritores EF de snapshot **só pelo rollout** | `OllamaLlmProvider` só em testes |
| `Lib/` (2: `Marrari.PowerServer.dll` e `.pdb`) | **provavelmente sem uso**, **conferir** | Referenciado no `IAApi.csproj`, mas a busca por `Marrari.PowerServer`/`using Marrari` não acha código; `PowerServer` só aparece em comentários. Quem fala com o PowerServer é o Bridge |
| `config/regras/` (2) | **ferramenta de preparo** | a API **não** lê `regras_PK2.json` (seção 4) |
| `IAApi.Tests/` (187) | **usado só nos testes** | Nos 184 `.cs`: 108 cobrem só código que fica; 46 citam código que sai; 30 dependem de ferramentas (`IAApi.Benchmark.*`, `Cp300OfflineReplay`, `IntelligenceLab*`). Mais 2 CSVs golden do replay e o csproj |
| `tools/` (170) | ver tabela 3.4 | |

**Controllers sem chamada do IAFront** (27 + 2 helpers):

| Controller | Rota | Quem mais usa | Classificação |
|---|---|---|---|
| `AnomaliaController` POST `tag` e `tag/valor-atual` | `api/anomalias` | testes | o arquivo fica (o GET é usado); os POSTs são **conferir** |
| `AnomaliaDashBoardController`, `AnomaliaHistoricoController`, `NotificacoesController` | `api/anomalias-dashboard`, `api/anomalias-historico`, `api/notificacoes` | testes de consistência | sem uso na demo |
| `ClienteTagsController` | `api/clientes/{c}/tags` | — | provavelmente sem uso (o IAFront usa `tags/bridge`) |
| `TagDependenciaController`, `TagRelacoesController` | `api/tags/dependencias`, `api/tags/{t}/relacoes` | — | sem uso na demo (as dependências vêm do banco no caminho da predição) |
| `ProcessoEquipamentoController`, `ProcessoInteligenciaController` | `api/processo-equipamentos`, `api/processos-inteligencia` | — | sem uso na demo |
| `IsolationForestTrainingController`, `JanelasTreinamentoController` | `api/ml/isolationforest`, `api/janelas-treinamento` | — | sem uso na demo |
| `GrupoAnaliseController`, `GrupoAnaliseTreinamentoController` + 6 `Multivariate*Controller` | `api/grupos-analise/...`, `api/diagnosticos-multivariados` | testes | sem uso na demo (preparo do multivariado) |
| `BehaviorMemoryDiscoveryController` | `api/behavior-memory` | testes | sem uso na demo |
| `RuntimeDecisionMetricsController`, `RuntimeRolloutEvolutionController`, `RuntimeRolloutHistoryController` | `api/anomaly-runtime/*` | testes | sem uso na demo |
| `IntelligenceLabDiagnosticsController`, `IntelligenceLabHealthController` (+ `IntelligenceLabLocalReadAccess`) | `api/intelligence-lab/*` | LiveMonitor, `tools/IntelligenceLabDump` | **ferramenta de medição** |
| `ExperimentalIncidentsController` | `api/experimental/incidents` | — | sem uso (API desligada) |
| `DetectorTesteController`, `DevController` (+ `LocalDevelopmentRequestGuard`) | `api/dev/*` | testes | ferramenta de desenvolvimento |

### 3.3 Provavelmente sem uso: a prova

| Item | O que procurei | Resultado |
|---|---|---|
| `Services/AnomalyDetection/EnsembleV2Simulator.cs` | o nome do tipo em todo `.cs` fora de testes | só a declaração e o `AddSingleton` em `IAApiApplicationServiceCollectionExtensions.cs:81`. Nenhum construtor nem `GetRequiredService` |
| `Services/AnomalyDetection/EnsembleSimulationCollector.cs` | o nome em produção, testes e tools | zero referências |
| `Services/AnomalyDetection/Interpretation/OpenAiAnomalyInterpretationService.cs` | o nome em todo o repo | zero referências. Não é registrado (o seletor só escolhe entre LocalLlm e RuleBased) |
| `ConfidenceEngine`, `EvidenceBuilder` (`src/IAApi.Engine/Detection/Confidence/`, `Evidence/`) + `ConfidenceServiceCollectionExtensions` | o nome fora da própria pasta | só o registro de DI e `tools/IAApi.Benchmarks`. O `EvidenceBuilder` citado em `BehaviorProfileInferenceV2.cs` é **outra** classe, privada, com o mesmo nome |
| `Services/AnomalyDetection/Confidence/LegacyDetectorResultV2Adapter.cs` | o nome | só 1 teste |
| `Services/AnomalyDetection/Multivariate/MultivariateModelQualityAuditor.cs` | o nome | só 1 teste |
| `src/IAApi.Engine/Observability/ReadingAcquisitionDiagnostic.cs` | o nome | só 1 teste |
| `src/IAApi.Infrastructure/Llm/Providers/OllamaLlmProvider.cs` | o nome | só 1 teste. O provider registrado é o `LmStudioLlmProvider` |
| `tools/IntelligenceLabEvaluator/` (2) | o nome em código, scripts, csproj e testes | nenhuma referência; só citado em `Docs/BACKLOG.md` e `Docs/AUDITORIA_STATUS.md` |
| Pacotes `Microsoft.ML`, `protobuf-net.ServiceModel`, `System.ServiceModel.*` (no `IAApi.csproj`) | `using Microsoft.ML`, `ProtoBuf`, `System.ServiceModel` em todo `.cs` | nenhuma ocorrência. **Conferir** num build do projeto novo sem eles |
| Pacote `OpenAI` | `using OpenAI` / `OpenAI.` | só em `OpenAiAnomalyInterpretationService.cs` (sem uso) |
| `IAApi.http`, `package-lock.json` | ver tabela 3.2 | — |
| `..\iniciar-ia.bat` (fora do repo) | — | **obsoleto e arriscado**: sobe `..\IAApi` (outra worktree, branch `chore/repository-cleanup`, outro `ia_config.db`) com `dotnet run` |

### 3.4 `tools/` (170 arquivos)

| Item | Arq. | Classificação | Evidência |
|---|---|---|---|
| `Subir-Demo.ps1`, `Parar-Demo.ps1`, `Start-IAApiComLog.ps1`, `Stop-IAApi.ps1` | 4 | **usado na demo** | chamados entre si (`Subir-Demo.ps1:434,670`; `Parar-Demo.ps1:197,230`); `Docs/PLANO_B_DEMO.md`, `Docs/CHECKLIST_ENSAIO_3011.md` |
| `Start-IAApiComLog.Tests.ps1` | 1 | usado só nos testes | 51 verificações com `dotnet` falso |
| `README.md` | 1 | documentação | |
| `Cp300OfflineReplay/` | 14 | **ferramenta de preparo e medição** | replay, placar, `cadastrar-regras` (preparo do banco, fase A6, com a API parada), `cadastrar-regimes`, `Compare-Replay.ps1`, `Medir-Perfis.ps1`. Referenciado por `IAApi.Tests.csproj` (16 testes em `Cp300Replay/`) |
| `Cp300Export/` | 2 | ferramenta de medição | exporta `GET /historico` do Bridge e `GET /api/anomalias` para CSV |
| `D3c/d3c_ler_copia.py` | 1 | ferramenta de preparo e conferência | compara cópias do banco (`mode=ro`); usado no checklist |
| `CalibracaoAvisosTreino/` | 2 | ferramenta (histórica) | calibrou os limites de `AvisosTreinoPerfil` uma vez |
| `IntelligenceLabDump/` | 1 | ferramenta de medição; **proibida na demo** | o Subir-Demo avisa se estiver rodando |
| `IAApi.LiveMonitor/` | 24 | ferramenta de medição; **proibida na demo** | o Subir-Demo avisa se a porta 5173 estiver em uso |
| `IAApi.Benchmarks/` | 111 | usado só nos testes e no laboratório | `ProjectReference` em `IAApi.Tests.csproj`; 8 testes usam `IAApi.Benchmark.*`; último commit em 20/10 |
| `IntelligenceLabReplay/`, `IntelligenceLabScenarioGenerator/`, `IntelligenceLabComparer/` | 7 | usado só nos testes | `ProjectReference` em `IAApi.Tests.csproj` |
| `IntelligenceLabEvaluator/` | 2 | provavelmente sem uso | seção 3.3 |

Os `rodar_*.py` e `comandos*.txt` ficam em `dados/27_2/*/` (fora do git). São registros e ferramentas de medição e não entram no projeto novo.

---

## 4. Configuração usada na demo

### 4.1 appsettings e variáveis [config] [script]

Valores sensíveis não foram lidos nem reproduzidos.

| Origem | Chave | Valor na demo | Quem lê |
|---|---|---|---|
| `appsettings.json` | `Bridge:BaseUrl`, `Bridge:HorasHistorico` | `http://localhost:5001`, 24 | `BridgeServiceCollectionExtensions`, `BridgeHistoricoService`, `TagHistoricoController` |
| `appsettings.json` | `AnomalyDetection:*` (pesos, limiares, `EnsembleThreshold=60`, `IsolationForest:*`) | ver `Docs/MAPA_DETECCAO.md` §2 | detectores e ensemble |
| `appsettings.json` | `AnomalyDetection:RuntimeDecision`, `MultivariateDecisionFusion` (canário só PK7), `MultivariateOperationalPromotion:Enabled=false`, `MultivariateOperationalReadiness` | PK2 fica no legado | decisão runtime e multivariado |
| `appsettings.json` | `ConfidenceEngine:*` | — | só o `ConfidenceEngine` (sem uso) |
| `appsettings.json` | `AnomalyRuntimeMetrics`, `AnomalyRuntimeReadiness`, `AnomalyRuntimeSnapshotPersistence` (Enabled, 5 min) | — | rollout runtime e hosted service de snapshot |
| `appsettings.json` | `Llm:Habilitado=true`, `Llm:BaseUrl` (LM Studio na rede local), `Llm:model`, `TimeoutSegundos=120` | **ligado** | `LocalLlmAnomalyInterpretationService` (ver seção 5) |
| `appsettings.json` | `OpenAI:*` (`Habilitado=false`) | — | só `OpenAiOptions` |
| `appsettings.json` | `IntelligenceLab:Enabled=false`, `ExperimentalIncidentLayer:*`, `ExperimentalIncidentApi:Enabled=false` | desligados | — |
| `appsettings.json` | `Benchmark:*` (caminhos locais de bancos sintéticos) | — | só `tools/IAApi.Benchmarks` (**sem uso na API**) |
| `appsettings.Development.json` | `AnomalyDetection:HistoricoCausal:Habilitado=true`, `RegimeCombinado:Habilitado=true`, `RegimeOperacional:TagsProibidasPorCliente:PK2` (TAG60–81) | ligados | preparação e regime; teste `AppSettingsDevelopmentRc12Tests` |
| Start-IAApiComLog (env) | `ASPNETCORE_ENVIRONMENT=Development`, `ASPNETCORE_URLS`, `Logging__*`, `AnomalyDetection__HistoricoCausal__Habilitado`, `AnomalyDetection__RegimeCombinado__Habilitado` (valor efetivo dos appsettings), `IAAPI_PERF_DIAGNOSTICS=0`, `IAAPI_EXPERIMENT_REUSE_PREDICTION_HISTORY=0` | sempre explícitos | |
| Subir-Demo (env, só na janela da API) | `AnomalyDetection__<6 chaves>__Habilitado=true` e `__ClientesHabilitados__0=PK2` | ligados, exceto com `-SemChavesRegras` | registro dos detectores de regra + `RegrasTagChaves` |

### 4.2 Banco e migrations [código]

- SQLite `ia_config.db` (+ `-wal`, `-shm`), fora do git, aberto pelo caminho relativo `Data Source=ia_config.db`, **escrito em código** (`IAApiApplicationServiceCollectionExtensions.cs` e `AppDbContextFactory.cs`), sem chave de configuração.
- A demo pode usar uma cópia: `Subir-Demo -Banco <pasta>\ia_config.db`, que troca o diretório de trabalho da API. Backup e cópia são passos manuais do checklist (`$B`, `$W`) [doc].
- 40 migrations, de `20260616144524_InitialCreate` até `20261126171245_T46_RelacaoDinamica`. A API não aplica migrations sozinha: o banco usado na demo precisa estar na T46 [doc: o checklist fala em levar a cópia de 34 para 40].
- Tabelas que a demo lê ou escreve: `TagsIaConfig`, `PerfisIa`, `PerfisVersoesIa`, `TagsContextoIa`, `TagDependenciasIa`, regimes, as 6 tabelas de regra, `TagsRelacoesIa`/`Versoes`, `AnomaliasDetectadas`, `AnomaliaDependenciasDetectadas`, feedback/motivos/categorias/ações, processos e equipamentos, `GruposAnaliseIa` (shadow), comportamento, `RuntimeRolloutSnapshots` (hosted service).

### 4.3 `config/regras/regras_PK2.json` [código] [script]

- **A API não lê este arquivo.** A busca por `regras_PK2` e `regras/` fora de Docs só acha o teste `IAApi.Tests/RelacaoTags/RotulosEstadosTests.cs` e o README do replay. O Subir-Demo também não lê.
- As regras chegam ao detector pelas **tabelas do banco**, gravadas antes pelo `cadastrar-regras` do `tools/Cp300OfflineReplay` (com a API parada; ele recusa o arquivo enquanto houver a seção `relacoesTags`). As relações são criadas pela tela (`api/relacoes-tags`).
- O arquivo também é a entrada `--regras` do replay offline.
- **No projeto novo:** é ferramenta de preparo, não configuração da API.

### 4.4 IAFront [código]

- `.env.local` (fora do git): define só `VITE_CLIENTE_ID=PK2`. O Subir-Demo também define `IAAPI_URL` e `VITE_CLIENTE_ID` na janela do front.
- Variáveis lidas pelo código: `VITE_CLIENTE_ID` (padrão PK7), `IAAPI_URL` (só no Vite; padrão `http://localhost:5145`), `VITE_ANOMALIAS_HORAS` (24), `VITE_EPISODIO_INTERVALO_MIN` (5), `VITE_PERIODO_VALIDADO`, as travas `VITE_PERMITIR_GRAVAR_CADASTRO|PERFIL|RELACAO` e os 4 modos `VITE_*_FAKE`.
- `VITE_RELACOES_TAGS_FAKE` e `VITE_PERMITIR_GRAVAR_RELACAO` faltam no `.env.example`.
- No `.env.local` atual, todas as travas e todos os modos falsos estão **desligados** [código; vale para a máquina inspecionada].

---

## 5. Cuidados: parecem sem uso, mas podem ser carregados — conferir

| Item | Por que pode ser carregado | Status |
|---|---|---|
| Classes `*ServiceCollectionExtensions` e `Hosting/*` | chamadas por método de extensão (o nome da classe não aparece em lugar nenhum) | conferir: ficam, enxutas |
| `AnomalyDetectionOptionsValidators.cs` | registrado como `IValidateOptions<>`, que o .NET chama por reflexão ao ler as opções. Com chave ligada, `ValidateOnStart` derruba a subida se a configuração for inválida | conferir: fica |
| Detectores de regra (6) | só são registrados se a chave estiver ligada **na subida**, por variável de ambiente que não está em nenhum appsettings | conferir: ficam (a demo liga) |
| Controllers | descobertos por reflexão (`MapControllers`); nenhum é citado pelo nome. "Sem chamada do IAFront" não quer dizer "sem chamada": ferramentas (`Cp300Export`, `IntelligenceLabDump`, LiveMonitor), o checklist (`POST /equipamentos`, `/tags/configurar`) e testes também chamam | conferir cada um da lista 3.2 |
| `Data/AppDbContextFactory.cs` | usado pelo `dotnet ef` (migrations) em tempo de design | conferir: fica |
| `Models/IsolationForest/*.iforest.json` | lidos por caminho montado em string (`{cliente}/{tag}`) | conferir: não há PK2 |
| `ModelsML/Multivariate` (fora do git) | `MultivariateModelPersistenceService` monta o caminho `ModelsML/...` em string. O shadow multivariado do grupo `CP300-B01-Piloto` [doc: `INVENTARIO_PK2.md`] pode carregar modelo dali | conferir antes de descartar a pasta |
| `IEnumerable<IAnomalyDetector>` | o ensemble recebe todos os detectores registrados. Remover um registro muda o denominador da média ponderada e, portanto, a decisão | conferir: **não remover nenhum detector registrado sem medir** |
| `RuntimeRolloutSnapshotHostedService` e `RuntimeDecisionMetrics` | o hosted service roda e grava no banco. `RuntimeDecisionMetrics` é usado no caminho da decisão | conferir: o hosted service pode sair do projeto novo; as métricas no caminho ficam |
| `LocalLlmAnomalyInterpretationService` (`Llm:Habilitado=true`) | chamado a cada **nova** anomalia (`RequiresNewInterpretation = EmitAnomaly && EmitNewEvidence`). Se o LM Studio da rede não responder, cai no fallback por regras, mas pode esperar até `TimeoutSegundos=120` dentro do ciclo sequencial | conferir: na demo, decidir se o LLM fica ligado. Mudar exige aprovação |
| Multivariado em shadow | roda em **toda** predição antes da univariada, mesmo sem decidir para PK2 | conferir: fica até medir o impacto de tirar |
| `JsonGrupoAnaliseProvider` | escolhido por parâmetro (`useBenchmarkMultivariateGroups`), não por configuração | sai junto com `tools/IAApi.Benchmarks` |
| `appsettings.Development.json` | só vale com `ASPNETCORE_ENVIRONMENT=Development`, que o Start-IAApiComLog define. Num `dotnet run` com outro perfil, HistoricoCausal, RegimeCombinado e tags proibidas ficariam desligados | conferir: no projeto novo, levar essas chaves para o appsettings principal ou manter o ambiente |
| `Lib/Marrari.PowerServer.dll` | referência de assembly no csproj; nenhum `using` encontrado | conferir: compilar sem ela |
| Pacotes `Microsoft.ML`, `protobuf-net.ServiceModel`, `System.ServiceModel.*`, `OpenAI` | nenhum `using` encontrado | conferir: compilar sem eles |
| CORS `http://localhost:5173` | não afeta a demo (proxy). 5173 é a porta do LiveMonitor | conferir: ajustar se o front algum dia chamar a API direto |
| Comentários `// Copia anterior: ../...` dentro de `regras_PK2.json` | apontam para `dados/27_2/...` | não são lidos pela API |

---

## 6. Proposta de estrutura do projeto novo

### 6.1 Pastas

```
IAApi.Demo/                      (nome a decidir)
├─ IAApi.Demo.sln
├─ global.json
├─ README.md                     como subir, parar e preparar o banco
├─ src/
│  ├─ IAApi.Api/                 Program.cs, Controllers/ (20), DTOs/, Configuration/ (2),
│  │                             DependencyInjection/ (um arquivo por bloco, só o que a demo registra),
│  │                             appsettings.json (+ Development), Properties/
│  ├─ IAApi.Engine/              detectores (6 da média + IF + 6 de regra), ensemble, roteamento,
│  │                             RegimePolicy, Runtime/Decision, Regime
│  ├─ IAApi.Application/         orquestração da predição (Prediction*, preparação, finalização),
│  │                             interpretação, risco, tendência, perfil, relações, regras, LLM (contratos)
│  ├─ IAApi.Infrastructure/      AppDbContext, Models/, Migrations/, Bridge (3 serviços),
│  │                             LLM (LmStudio), persistência de modelos
│  └─ IAApi.Monitoring/          MonitoramentoTagsService + BatchPlanner (ou dentro de IAApi.Api)
├─ tests/
│  └─ IAApi.Tests/               só os testes que cobrem o que ficou
├─ tools/
│  ├─ demo/                      Subir-Demo.ps1, Parar-Demo.ps1, Start-IAApiComLog.ps1 (+ .Tests),
│  │                             Stop-IAApi.ps1
│  └─ preparo/                   cadastrar-regras (extraído do Cp300OfflineReplay), d3c_ler_copia.py
├─ config/regras/                regras_PK2.json + README (entrada do preparo, não da API)
└─ docs/                         MAPA_DETECCAO, PLANO_B_DEMO, CHECKLIST, este inventário
```

**Decisões que ficam para depois (exigem aprovação):**
1. **Migrations:** manter as 40, para abrir o `ia_config.db` atual sem conversão, ou recomeçar com uma `InitialCreate` nova (3 arquivos), o que exige recriar o banco. Recomendo manter as 40 na primeira versão.
2. **Multivariado shadow, LLM e hosted service de rollout:** levar como estão (comportamento idêntico ao da demo) ou tirar, com nova medição.
3. Onde fica o replay e o placar (`Cp300OfflineReplay`): num repositório de ferramentas à parte, porque dependem de `IAApi.Tests` e do motor.

### 6.2 Estimativa de arquivos (versionados)

Estimativa pela varredura da seção 3.1. Como a busca por nome tende a incluir demais, o número de "fica" é um teto.

| Grupo | Hoje | Ficaria | Sairia |
|---|---|---|---|
| Código de produção `.cs` (raiz + `src/`, sem migrations) | 468 | ~335 (317 alcançáveis + ~15 de DI e hosting + validadores + factory) | ~133 |
| Migrations | 81 | 81 (ou 3, se recomeçar) | 0 (ou 78) |
| Arquivos que não são `.cs` fora de testes, tools, migrations, Docs e config (`appsettings*`, 4 csproj, `global.json`, `launchSettings`, `.gitignore`, README, `CLAUDE.md`, `RegimePolicy/TRANSITIONS.md`, `IAApi.http`, `package-lock.json`, `Lib/` 2, `Models/IsolationForest` 7) | 23 | ~12 | ~11 |
| `IAApi.Tests/` | 187 | ~110 (108 `.cs` + csproj + revisão) | ~77 |
| `tools/` | 170 | ~11 (6 da demo + ~5 de preparo: `cadastrar-regras` extraído, D3c) | ~159 |
| `config/regras/` | 2 | 2 | 0 |
| `Docs/` | 28 | ~5 | ~23 |
| **Total** | **959** | **~556** | **~403** |

O que mais pesa na saída: `tools/IAApi.Benchmarks` (111), testes ligados a ferramentas ou a código removido (~77), os 36 arquivos de `BehaviorProfiles` fora do caminho, governança e treino multivariado (11), Intelligence Lab Evaluation e incidentes experimentais (~20), rollout runtime (~20) e 27 controllers.

**Antes de remover qualquer coisa no projeto novo:**
1. Compilar.
2. Rodar os testes que ficaram (offline).
3. Rodar o replay offline do PK2 com o mesmo banco e as mesmas chaves, e comparar o placar com o do projeto atual. Com resultado igual, a separação não mudou a detecção.
