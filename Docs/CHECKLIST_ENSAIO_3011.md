# Checklist do ensaio de 30/11 (45.7, na cópia do banco)

**01/12:** o passo 7 passou a ser o fluxo da demo no banco novo (`dados\demo_0712`). As seções 1 a 6 continuam sendo as do ensaio de 30/11.

Base: parte A do [ROTEIRO_T43_T46.md](ROTEIRO_T43_T46.md) (comandos completos de cada fase) e [tools/Subir-Demo.ps1](../tools/Subir-Demo.ps1). Cada fase precisa de aprovação no dia. **Nada aqui toca o banco original.**

Variáveis usadas (as da fase A0 do roteiro):

```powershell
$R = 'C:\Users\Laura Marrari\Documents\IA MARRARI\IAApi_RECUPERADO'
$B = 'C:\Users\Laura Marrari\Documents\IA MARRARI\backup_ia_config_2026-11-30_T43T46'
$W = Join-Path $R 'dados\t43t46_20261130'
$U = 'http://localhost:5145/api'   # porta do Subir-Demo (a mesma do roteiro)
```

## 1. Antes de começar

- [ ] Simulador e PSi4 no ar. O Bridge fica **fechado**, porque o Subir-Demo o abre. Se ele já estiver aberto, use `-ReusarBridge`.
- [ ] Planta estável: nenhuma bomba rearmada ou ligada depois de parada longa (mais de 1 h) nas últimas 2 h. Os ciclos normais de liga/desliga do controle de nível fazem parte da operação.
- [ ] Abrir o IAFront no mesmo computador da IAApi (a lista de Anomalias envia o período sem fuso horário).
- [ ] LiveMonitor, Dump do Intelligence Lab, DB Browser e janelas extras do VS Code fechados. Memória livre ≥ 2 GB (o Subir-Demo avisa).
- [ ] **Memória no dia da demo:** em 30/11, a memória física livre chegou a **45 MB** na A7 (16:23; média de 801 MB na janela), com o VS Code aberto e, na mesma janela de tempo, a exportação do CSV e dois replays em outra sessão. No dia: só **simulador, Bridge, API, IAFront e uma aba do navegador**; **nenhuma janela do VS Code**. Avaliar um **PC com 16 GB**.
- [ ] **IAApi:** branch `feat/intelligence-lab-e2e-validation` e `git status` vazio. Depois do `cfddd1a` (Subir-Demo com `-Banco`) mudaram, fora de `Docs/`, só `tools/Subir-Demo.ps1`, `tools/Start-IAApiComLog.ps1` e o teste dele, `tools/Start-IAApiComLog.Tests.ps1` (LLM desligado na subida; último commit `f880a21`). Para conferir: `git diff --stat cfddd1a..HEAD -- . ':!Docs'` deve mostrar só esses 3 arquivos, e `git diff --stat f880a21..HEAD -- . ':!Docs'` deve sair vazio.
- [ ] IAFront na branch `feat/demo-front` (é a `main` + o modo falso do cadastro, que fica desligado no `.env.local`; decisão da responsável, 30/11) com `git status` vazio.
- [ ] **IAFront:** último commit da `feat/demo-front` no dia, que precisa conter o `eb60684` (anotar o commit usado; em 30/11 era o `b290438`): `________`
- [ ] Portão da D2 (fase A0) aprovado: TAG73 = 0 nos 1.440 minutos de 26/11 09:00 → 27/11 09:00.
- [ ] Fase A0 sem desvio: 2 builds sem erro, modelo sem mudanças pendentes, `t43_t46.sql` só com `CREATE`, `ALTER TABLE … ADD` e `INSERT` no histórico. A cópia `regras_PK2_sem_relacoes.json` foi gerada.
- [ ] Fase A1: API parada (`Stop-IAApi.ps1`), portas 5145/7295 livres e `ia_config.db*` sem uso.
- [ ] Fase A2: **cópia de segurança em `$B`** (`ia_config.db*` + `SHA256SUMS.txt`), com hashes iguais aos do original. Anote o hash do `ia_config.db` original: `____________`
- [ ] Fases A3 e A4: cópia de trabalho em **`$W\ensaio\ia_config.db`**, com 34 → 40 migrations e o original intocado.
- [ ] Banco na migration 40 (a API não aplica migrations ao subir).
- [ ] Não usar `..\iniciar-ia.bat` (obsoleto: sobe outra worktree e outro banco).
- [ ] LLM desligado: conferir no config.json da subida que Llm__Habilitado = false

## 2. Subir

| Fase | Comando |
|---|---|
| A5: tags, equipamentos e perfis (chaves **desligadas**) | `.\tools\Subir-Demo.ps1 -Banco "$W\ensaio\ia_config.db" -SemChavesRegras` |
| entre A5 e A6 (a A6 é com a API parada) | `.\tools\Parar-Demo.ps1` |
| A7 e A8: chaves **ligadas** | `.\tools\Subir-Demo.ps1 -Banco "$W\ensaio\ia_config.db"` |

No resumo de cada subida:
- [ ] `Banco em uso: …\dados\t43t46_20261130\ensaio\ia_config.db (COPIA)`;
- [ ] SHA-256 dos originais **IGUAL**;
- [ ] última escrita da cópia **mudou** depois do 1º ciclo;
- [ ] Bridge, IAApi e IAFront **NO AR**.

## 3. Chaves e travas: valor esperado

**IAApi.** O Subir-Demo liga as chaves só na janela da API, sem gravar nada em disco. Confira no `dados\logs\iaapi_<data>.config.json` e na rota `GET $U/regras-tags/PK2`.

| Chave | A5 (`-SemChavesRegras`) | A7/A8 |
|---|---|---|
| `ValorCongelado`, `EstadoEquipamento`, `FaixaValida`, `ContadorVida`, `BalancoMassa`, `RelacaoTags`: `Habilitado` | ausente (`false`) | `true` |
| as mesmas: `ClientesHabilitados` | `[]` | `["PK2"]` |
| `HistoricoCausal:Habilitado` (appsettings.Development) | `true` | `true` |
| `RegimeCombinado:Habilitado` (appsettings.Development) | `true` | `true` |

**IAFront.** O Subir-Demo só define `IAAPI_URL = http://localhost:5145` e `VITE_CLIENTE_ID = PK2`. As demais variáveis vêm do `.env.local`, que você confere à mão. O Vite só lê esse arquivo na subida: depois de mudar algo, rode `Parar-Demo` e `Subir-Demo` de novo.

| Variável | Esperado nas fases A5 a A9 (o passo 7 tem a lista dele, em 7.2) | Por quê |
|---|---|---|
| `VITE_PERMITIR_GRAVAR_RELACAO` | `1` | A8 pela tela (aplicar relação, na cópia) |
| `VITE_PERMITIR_GRAVAR_PERFIL` | ausente ou ≠ `1` | o perfil da A5 é gravado pela API (PowerShell), não pela tela |
| `VITE_PERMITIR_GRAVAR_CADASTRO` | ausente ou ≠ `1` | as tags da A5 são criadas pela API |
| `VITE_RELACOES_TAGS_FAKE` | ausente ou ≠ `1` | |
| `VITE_TREINO_PERFIL_FAKE` | ausente ou ≠ `1` | |
| `VITE_REGRAS_TAGS_FAKE` | ausente ou ≠ `1` | |
| `VITE_ANOMALIAS_FAKE` | ausente ou ≠ `1` | |

Só o valor exato `"1"` liga cada trava ou modo FAKE (conferido no código do IAFront).

## 4. Passos da parte A: o que conferir e onde

| Fase | Conferir | Onde |
|---|---|---|
| A5 | `regras-tags` responde `200` e `[]` | `GET $U/regras-tags/PK2` |
| A5 | Equipamentos que faltavam criados (`Bomba B-01`, `Bomba B-02`, `Válvula de entrada XV-01`) | `POST $U/equipamentos` → 200 |
| A5 | 8 tags com `iaAtiva = false` → tipo (`contador` na TAG40, `digital` na TAG42/43/45) → perfil simulado **sem bloqueio** e gravado → `iaAtiva = true` | `POST $U/tags/configurar`, `$U/tags/contexto`, `$U/tags/treinar-perfil`; avisos em `$W\logs\perfil_sim_*.json` |
| A5 | Na cópia: `TagsIaConfig` +8, `PerfisIa` +8. O original continua IGUAL | `d3c_ler_copia.py comparar` |
| A6 | Arquivo versionado recusado (código 2); simulação; gravação: faixa 16, contador 1, estado 3, balanço 1, congelado 0, relações 0, `somente-evidencia` 4 (TAG34–37); 2ª gravação recusada (código 1) | `cadastrar-regras` e `--listar` (API parada) |
| A7 | 15 min depois: 0 erros de banco, 0 `OptionsValidationException`, 0 regras não lidas, 0 `RECUSADO`/`FAIL-OPEN`; regime `APLICADO` nas 8 tags com regime | log da janela "Demo - IAApi (log)" (buscas da fase A7) |
| A7 | **20 tags** com regra. Faixa `ligada` na TAG22–37; `somenteRegras` na TAG34–37; contador na TAG40; estado na TAG42/43/45; TAG22 `nivel`, TAG25/26 `vazao` | `GET $U/regras-tags/PK2` e resumo do Subir-Demo |
| A7 | Rótulos: 6 na TAG42/43 e 5 na TAG45 | `GET $U/relacoes-tags/PK2/tags-estado` |
| A7 | Na TAG40/42/43/45, os 6 detectores da média sem nenhum alarme | tela Anomalias do IAFront ou Intelligence Lab |
| A8 | **7** prévias sem bloqueio (3 da TAG25 e 4 de temperatura, TAG34–TAG37, decisão D3 de 27/11; R², folga e aplicabilidade anotados) e **7** relações aplicadas e ativas. Nas 4 de temperatura, nenhuma descontinuidade no período normal; intercepto, coeficiente e tolerância comparados com os do `regras_PK2.json`; elas entram **pela API** e mostram `r2_baixo` e `estados_misturados` (avisos, não bloqueio) | tela "Relações entre tags" ou `POST $U/relacoes-tags/simular` e `/aplicar`; `GET $U/relacoes-tags/PK2` |
| A8 | 15 min depois: 0 `RELACAO ENTRE TAGS NAO APLICADA` | log da API |
| A9 | `Parar-Demo` → rollback numa 3ª cópia: `--desativar` (Ativo = 0) e `Down` até a T37. O schema volta ao de antes; ficam só as tags e os perfis criados pela API | `cadastrar-regras --listar`, `d3c_ler_copia.py comparar antes → rollback` |

**PARAR** em qualquer desvio, seguindo os "PARAR se" de cada fase do roteiro. A primeira ação é sempre `.\tools\Parar-Demo.ps1`.

## 5. O que anotar

| Item | Como | Valor |
|---|---|---|
| Hora de início e fim de cada fase | relógio | |
| Ciclo (A7, A8) | `Predição finalizada cliente PK2` no log em 15 min → tempo médio por ciclo e por tag. Alerta acima de ~1,5 min por tag; na RC-12, ~1,1 min por tag | |
| **Alarmes falsos por hora ao vivo** | Com o simulador em operação normal e as chaves ligadas, conte as anomalias de um período de pelo menos 60 min, sem falha injetada (TAG73 = 0), na tela Anomalias ou em `GET $U/anomalias?clienteId=PK2&desde=…`. Divida pelas horas. Separe as anomalias das regras novas das da média. Referência: 19,6/h no preset 5 de 19/11, antes das regras | início ___ fim ___ total ___ por hora ___ (regras ___ / média ___) |
| **Tempo até detectar** (só se houver injeção no dia) | início da falha no gabarito (TAG73 = 1) → primeira anomalia da tag | falha ___ início ___ 1º alarme ___ atraso ___ min |
| Avisos dos perfis e das prévias | arquivos em `$W\logs` | |
| Desvios do roteiro | o que mudou e por quê | |

## 6. Como voltar atrás

- [ ] `.\tools\Parar-Demo.ps1`: encerra IAFront, IAApi e Bridge (este só se foi a demo que o abriu), confere as portas 5001, 5145 e 5174 e **recalcula o SHA-256 dos `ia_config.db*` originais**. Esperado: **IGUAL** e código de saída 0.
- [ ] Conferir de novo contra a fase A2: `Compare-Object $hO (Get-ChildItem -LiteralPath $R -Filter 'ia_config.db*' | Get-FileHash -Algorithm SHA256) -Property Hash` deve sair vazio.
- [ ] O original nunca foi apontado pela API: em toda subida, o resumo mostrou `(COPIA)`.
- [ ] As cópias (`$W\antes`, `$W\ensaio`, `$W\rollback`) e o backup `$B` ficam guardados para a conferência de 1/12. Nada é apagado no dia.
- [ ] Se o original aparecer **DIFERENTE**: não suba mais nada, guarde os logs e restaure a partir de `$B` (fase 2 do D3c) só com aprovação.
- [ ] Rode esta seção também ao fim dos passos 7 e 8.

## 7. Ensaio do fluxo da demo pela tela (banco novo)

Atualizado em 01/12. Roda no **banco da demo**, criado do zero, e não na cópia `ensaio`. Ordem: **cadastrar → importar → treinar → relacionar → notificação → detalhe técnico**.

- **Por que importar antes de treinar:** tag sem perfil não é avaliada. Com a importação antes, quando o treino grava o perfil a tag já tem tipo, regime e regras. Na ordem inversa, ela seria avaliada sem eles entre um passo e outro, o que pode gerar falso no sino.
- **Esperado até treinar:** o log mostra `Falha ao monitorar tag …` (perfil ainda não treinado) para cada tag cadastrada, a cada ciclo. Não é erro.

### 7.1 Banco

```powershell
$D = Join-Path $R 'dados\demo_0712'          # banco\ (uso), banco_vazio\ (só leitura), SHA256SUMS.txt
```

- [ ] `banco\ia_config.db`: 41 migrations (até `T47_DetalheTecnico`), nenhuma linha nas outras tabelas. Vazio, o SHA-256 é `92ee43e0e9d99a6fee661a10619b7a441d6a333da52d2d1dbec8b660f9765ce1`, igual ao de `banco_vazio`.
- [ ] **Recomeçar do zero** (entre ensaios e na véspera), com a API parada:

```powershell
.\tools\Parar-Demo.ps1
$g = "$D\guardado_$(Get-Date -Format yyyyMMdd_HHmmss)"; New-Item -ItemType Directory $g | Out-Null
Get-ChildItem "$D\banco" -Filter 'ia_config.db*' | Move-Item -Destination $g       # guarda o usado
Copy-Item "$D\banco_vazio\ia_config.db" "$D\banco\ia_config.db"
Set-ItemProperty "$D\banco\ia_config.db" IsReadOnly $false                          # a cópia vazia é só leitura
(Get-FileHash "$D\banco\ia_config.db").Hash.ToLower()                               # = o SHA-256 acima
```

### 7.2 Antes de subir

- [ ] **IAApi:** `git status` vazio e HEAD com `9ca24f3` ou depois. Commit do dia: `________`
- [ ] **IAFront:** `feat/demo-front`, com as telas Configuração técnica e Configuração da IA e o Detalhe técnico. Commit do dia: `________`
- [ ] **`.env.local` do IAFront:** em `1`, as quatro travas `VITE_PERMITIR_GRAVAR_CADASTRO`, `VITE_PERMITIR_GRAVAR_TECNICA`, `VITE_PERMITIR_GRAVAR_PERFIL` e `VITE_PERMITIR_GRAVAR_RELACAO`. `VITE_PERIODO_VALIDADO=2026-11-26T09:00/2026-11-27T09:00`.
- [ ] **Desligados (ausentes ou ≠ `1`)**, os 8 modos FAKE: `VITE_ANOMALIAS_FAKE`, `VITE_CADASTRO_TAG_FAKE`, `VITE_DETALHE_TECNICO_FAKE`, `VITE_IMPORTACAO_TECNICA_FAKE`, `VITE_PAINEL_IA_FAKE`, `VITE_REGRAS_TAGS_FAKE`, `VITE_RELACOES_TAGS_FAKE`, `VITE_TREINO_PERFIL_FAKE`.
- [ ] Subir com as chaves ligadas: `.\tools\Subir-Demo.ps1 -Banco "$D\banco\ia_config.db"`. No resumo: banco `…\dados\demo_0712\banco\ia_config.db (COPIA)`, originais **IGUAL**.
- [ ] `GET $U/regras-tags/PK2` = `[]`, e a tela Tags vazia.

### 7.3 Passos

| Etapa | Na tela | Conferir |
|---|---|---|
| 1. Cadastrar | "Tags" → "Cadastrar tag", as **20**: TAG22 a TAG37, TAG40, TAG42, TAG43 e TAG45. Nunca TAG60–TAG81 | a lista de tags do Bridge só tem `PK2.`; `GET $U/tags` mostra as 20 |
| 2. Importar | "Configuração" → "Configuração técnica" → arquivo `config\regras\tecnica_PK2_demo.json` → prévia → "Aplicar" | **57 entra**, 0 muda, 0 sai, 0 ignorado; 3 equipamentos criados; nenhum erro nem `detector_desligado`. Avisos esperados: `tag_sem_perfil` (20), `tipo_muda_deteccao`, `equipamento_sera_criado` (3), `secao_ausente` (valor congelado). Gerar a prévia de novo: tudo igual |
| 3. Configuração da IA | "Configuração" → "Configuração da IA" | **12 de 13** detectores ligados (o Isolation Forest não tem modelo); histórico causal e regime combinado ligados |
| 4. Treinar | "Configuração" → "Treino do perfil" (decisões de 02/12 e 03/12, seção 7.5): **as 20, num lote só**, no período 26/11 09:00 → 27/11 09:00 (D2), **TAG23 junto** (opção (i)) | sem bloqueio; `GET $U/tags/perfis` com as 20, todas da D2. Anotar avisos por tag: `________` |
| 5. Relacionar | "Configuração" → "Relações entre tags", as **7** da seção 7.4 | `GET $U/relacoes-tags/PK2` com 7 ativas; `GET $U/regras-tags/PK2` com TAG25 e TAG34–TAG37 como `prevista` |
| 6. IA vigiando | "Tags" com as regras de cada tag | 15 min depois: as 20 em `Predição finalizada … Concluída`; regime `APLICADO` nas 8 tags; 0 `RELACAO ENTRE TAGS NAO APLICADA`; 0 `Detalhe técnico da anomalia … não foi gravado` |
| 7. Notificação | sino (injeção da seção 8) | um aviso por episódio, só do PK2; a mensagem **não** traz "Risco" |
| 8. Detalhe técnico | Ver detalhes | detectores com nota, medido × faixa, relação esperado × medido, equipamento da tag, estado dos equipamentos, outras tags e gráfico com a faixa; valores na escala de engenharia; `detalheDisponivel = true` |

- [ ] Anotar o tempo de cada etapa e o que a tela mostrou de diferente: `________`

### 7.4 As 7 relações, para digitar

Período de todas: **26/11/2026 09:00 → 27/11/2026 09:00**. Os coeficientes não se digitam: saem da prévia. As colunas "visto em 30/11" são do ensaio pela API, com o mesmo período, e servem para conferir a prévia.

**Vazão (3):** tag prevista `PK2.TAG25`; entradas `PK2.TAG33` e `PK2.TAG24`; tempo de resposta vazio.

| # | Nome | Condição | R² visto em 30/11 | Tolerância vista (leitura / m3/h) |
|---|---|---|---|---|
| 1 | Vazão pela potência e pressão (só B-01) | TAG42 = 2 (Operando) e TAG43 = 0 (Parada) | 0,991 | 71,5 / 7,15 |
| 2 | Vazão pela potência e pressão (só B-02) | TAG42 = 0 (Parada) e TAG43 = 2 (Operando) | 0,993 | 61,7 / 6,17 |
| 3 | Vazão pela potência e pressão (B-01 e B-02) | TAG42 = 2 e TAG43 = 2 (Operando) | 0,978 | 58,9 / 5,89 |

**Temperatura (4):** sem condição. Na entrada, **digitar o texto inteiro com `^2` e teclar Enter** (não escolher da lista): o `^2` é o quadrado da corrente.

| # | Tag prevista | Nome | Entrada | Tempo de resposta τ (min) | Sentido | Multiplicador | R² visto em 30/11 | Tolerância vista (leitura / °C) |
|---|---|---|---|---|---|---|---|---|
| 4 | `PK2.TAG34` | Temperatura do enrolamento pela corrente do motor (resposta lenta) | `PK2.TAG27^2` | **44,8** | Queda | **8** | 0,884 | 326,8 / 32,7 |
| 5 | `PK2.TAG35` | Temperatura do enrolamento pela corrente do motor (resposta lenta) | `PK2.TAG28^2` | **30,5** | Queda | **8** | 0,876 | 306,8 / 30,7 |
| 6 | `PK2.TAG36` | Temperatura do mancal pela corrente do motor (resposta lenta) | `PK2.TAG27^2` | **65,1** | Queda | **8** | 0,797 | 155,6 / 15,6 |
| 7 | `PK2.TAG37` | Temperatura do mancal pela corrente do motor (resposta lenta) | `PK2.TAG28^2` | **34,9** | Queda | **8** | 0,713 | 166,1 / 16,6 |

- τ arredondado como no ensaio de 30/11 (D3). Os da conferência são 44,786 (TAG34), 30,530 (TAG35), 65,097 (TAG36) e 34,903 (TAG37). Em 30/11 o multiplicador ficou vazio, e o padrão da API é 8.
- [ ] Prévias da temperatura: **nenhuma descontinuidade** no período. Avisos esperados `r2_baixo` e `estados_misturados`, que não bloqueiam.
- [ ] **Se a tela recusar o `^2`**, criar as 4 pela API (bloco D3 da fase A8 do [ROTEIRO_T43_T46.md](ROTEIRO_T43_T46.md)) e anotar.
- [ ] **Ao vivo, na frente do público:** usar só uma das 3 da vazão (sem `r2_baixo`). As 4 de temperatura já devem estar criadas. Escolhida: `________`
- [ ] Sem a relação da TAG34, a 08 na B-01 perde o aviso dela (medido no replay de 27/11).

### 7.5 Perfis: as 20 na D2 (TAG23 = (i), decisão de 03/12)

As medições (`c27`) usaram os perfis antigos (30/10 na TAG22–TAG33; 10/11 nas outras). Medido no replay em 01/12, só trocando os perfis das 20 pelos da D2 (`dados/27_2/demo_0712/perfis_d2_20261201_151408`; script pré-registrado):

| Janela | Alarmes | Falsos fora das falhas | Alarmes dentro das falhas, em tag que a falha não explica | Eventos detectados |
|---|---|---|---|---|
| 27/11 09:00–16:53 | 704 → 775 | 82 → 85 (TAG23 8 → 11; as outras iguais) | 301 → 365 | 4 de 7 → 4 de 7 (11 um minuto antes, só pela TAG22) |
| 30/11 14:30–16:20 | 39 → 41 | 3 → 3 | 15 → 17 (TAG23 0 → 2) | 05 → 05 (igual, +20) |

Em 27/11, o aumento está dentro das falhas 11 e 08: TAG25 +25, TAG33 +24, TAG23 +22, TAG22 +7, TAG28 +7 e TAG32 +5; caem TAG29 (−12), TAG31 (−8) e TAG27 (−6).

**Madrugada de 01/12 17:30 → 02/12 09:00** (931 min, todos sem falha; script pré-registrado `rodar_tag23_noite.py`, CSV `dados/cp300_0212.csv`): falsos **5,8 → 7,8 /h** no total (90 → 121). A diferença é quase toda da **TAG23: 1,0 → 3,0 /h** (16 → 47), também de noite (22:00–06:00: 2 → 13). A TAG26 fica em ~2 /h nos dois (31 → 30); as outras não mudam ou mudam em 1 ou 2.

- [x] **As 19 na D2** (decisão da responsável, 02/12).
- [x] **TAG23 = (i), na D2 junto com as outras, num lote só** (decisão da responsável, 03/12; motivos no BACKLOG 47). A outra opção era (ii), sozinha em 12/11 15:00 → 13/11 15:00 (`dados/27_2/cand_1215_1315.json`, σ 56,6; o da D2 tem σ 53,6).
  - Ao vivo em 02/12 (simulador; a tela treinou as 20 na D2 às 15:38:44): TAG23 com 0 falsos e a falha 03 com 1º alarme às 17:11 (+6). Presets: 161 (i) × 159 (ii) falsos fora das falhas, mesmas detecções.
  - **Perfil da `c27` (30/10, σ 71,3) descartado para a demo (02/12):** o período exato foi achado e reproduz o perfil campo a campo (29/10 15:22:03 → 30/10 15:22; dados do Bridge de 30/10 10:54 a 15:21, 230 pontos; evidência em `dados/27_2/demo_0712/perfil_tag23_3010/`). Mas a prévia pela API recusa (400, "231 pontos; o mínimo é 720"), e a responsável decidiu **não baixar** a trava de pontos mínimos.
  - **Madrugada de 02/12 17:30 → 03/12 09:00**, pré-registrada em 02/12 antes de existir o dado: `c27` × (i) × (ii), `dados/27_2/demo_0712/rodar_tag23_noite_0312.py` (hashes em `tag23_noite_0312.sha256`). Exportar depois das 09:01 de 03/12 com o comando do cabeçalho do script, com o Bridge aberto. Resultado (03/12): **inválida para comparar**: B-01 e B-02 em Falha (TAG42 = TAG43 = 4) desde 17:35 de 02/12, em 926 dos 931 min; TAG23 com 0 falsos nos três (saída `tag23_noite_0312_20261203_105924`).
  - **Presets 2, 2b, 3 e 6** (replay, simulador; configuração completa da demo = arquivo técnico + as 7 relações do `regras_PK2.json`; pré-registrado em `rodar_presets_perfis.py`, saída `dados/27_2/demo_0712/presets_perfis_20261202_144409`). Controle: a `c27` aqui é igual à T46.3a nos 4 presets (0 diferença na decisão final). **A detecção não muda:** as mesmas 16 de 24 falhas nos três conjuntos, com a mesma tag e o mesmo atraso. Falsos fora das falhas (minutos-tag), `c27` → (i) → (ii):

    | Preset | Falsos | Onde muda |
    |---|---|---|
    | 2 (18/11) | 59 → 62 → 61 | TAG22 5 → 7 → 7; TAG23 0 → 1 → 0 |
    | 2b (25/11) | 47 → 47 → 47 | — |
    | 3 (13/11) | 36 → 38 → 37 | TAG22 2 → 4 → 4; TAG23 4 → 5 → 4; TAG33 1 → 0 → 0 |
    | 6 (11/11) | 14 → 14 → 14 | — |
    | **Total** | **156 → 161 → 159** | |

    Não detectadas nos três: 06 e 12 (presets 2 e 2b), 08 e 07 (2b), 22 (3), 09 (6). **Limitação:** as relações não são as recalibradas na D2 que a tela vai gerar.

## 8. Injeção de uma falha ao vivo

Roda no banco do passo 7, com as chaves ligadas e a tela aberta em "Anomalias". A injeção é feita **pelo operador, no simulador**, com autorização no dia. A IAApi nunca escreve no CLP.

- [ ] **Duas candidatas em rampa, uma de cada vez** (seção "A IA percebe antes" de [DEMO_COBERTURA_22.md](DEMO_COBERTURA_22.md)):
  - **03 (filtro de sucção entupindo), rampa de 30 min**, como no preset 2 (bomba principal, 900 ‰). Esperado: **+9**, com a falha a 284 ‰. Repetiu nas duas bombas (P2 e P2b). O catálogo prevê um possível trip por baixa sucção; no P2 e no P2b não houve, mas se houver, anote.
  - **10 (desbalanceamento), rampa de 40 min**, como no preset 6 (bomba principal, 900 ‰). Esperado: **+7**, com a falha a 161 ‰. Uma detecção só (P6).
- [ ] Entre uma e outra: encerrar a falha e esperar **20 min de operação normal** (TAG73 = 0) antes da próxima.
- [ ] Para cada candidata, anotar no primeiro alarme:

  | | 03 | 10 |
  |---|---|---|
  | Hora da injeção / do 1º alarme | `__:__` / `__:__` | `__:__` / `__:__` |
  | Atraso (esperado) | `+___` (+9) | `+___` (+7) |
  | Severidade no gabarito (TAG63/67/71 do slot) | `____ ‰` | `____ ‰` |
  | Valores dentro da faixa? (nenhum alarme de faixa válida nem bomba em Falha) | sim / não | sim / não |
  | Tag e origem do alarme (regra ou média) | `____` | `____` |

- [ ] **Escolher para a demo a que alarmar de forma mais confiável** (no tempo esperado, com severidade baixa e valores dentro da faixa). Escolhida: `____`.
- [ ] **Reserva: 01 (parada inesperada), +0.** Quando usar: [PLANO_B_DEMO.md](PLANO_B_DEMO.md), item 4.
- [ ] Falha injetada no dia: `____`. Tempo esperado pela tabela: `+___ min`.
- [ ] Antes de injetar: nenhuma outra falha ou preset em curso (TAG73 = 0) e simulador em operação normal há pelo menos 20 min. Parâmetros de injeção: os do preset em que a falha aparece; a tabela de registros está no protocolo 46.V do BACKLOG.
- [ ] **Hora da injeção:** `__:__` (no relógio e no gabarito: TAG73 = 1).
- [ ] **Hora do primeiro alarme na tela:** `__:__` (tag `____`, regra ou média `____`). Atraso: `___ min`, contra `+___` na tabela.
- [ ] **Hora do fim da falha:** `__:__` (TAG73 volta a 0).
- [ ] **O alarme apaga quando a falha termina?** sim / não. Hora do último alarme da falha: `__:__`. Minutos de alarme depois do fim: `___`.
- [ ] Alarmes em outras tags durante a falha (anotar quais): `________`
