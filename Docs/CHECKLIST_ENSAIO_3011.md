# Checklist do ensaio de 30/11 (45.7, na cópia do banco)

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

| Variável | Esperado nas fases A5 a A9 (no passo 7, as três `GRAVAR` ficam em `1`) | Por quê |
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

## 7. Ensaio do fluxo da demo pela tela

Roda na mesma cópia (`$W\ensaio`), com as chaves ligadas, depois da A8. A A9 trabalha numa 3ª cópia, então a `ensaio` continua com tudo. Se a demo já estiver parada, suba de novo com `.\tools\Subir-Demo.ps1 -Banco "$W\ensaio\ia_config.db"`.

- [ ] **Escolher a tag:** uma tag de processo que ainda não foi cadastrada nem treinada, fora das 20 da A5/A7. Nunca um rótulo TAG60–TAG81, que a lista de tags proibidas recusa. Tag escolhida: `________`
- [ ] Confirmar que ela não existe na cópia: não aparece em `GET $U/tags/visao-cliente` nem em `GET $U/regras-tags/PK2`.
- [ ] **Travas em `1`** no `.env.local`: `VITE_PERMITIR_GRAVAR_CADASTRO`, `VITE_PERMITIR_GRAVAR_PERFIL` e `VITE_PERMITIR_GRAVAR_RELACAO`, com os 4 modos FAKE desligados. Depois, `.\tools\Parar-Demo.ps1` e o mesmo `Subir-Demo -Banco`: o script não reinicia só o IAFront, e o Vite só lê o arquivo na subida.
- [ ] Na tela, os botões de gravar aparecem **habilitados**, sem a mensagem "Ligue VITE_PERMITIR_GRAVAR_… para liberar".

| Etapa | Na tela | O que foi gravado (endpoint) |
|---|---|---|
| 1. Cadastrar | "Tags" → "Cadastrar tag" (`/tags/cadastrar`); preencher e gravar; mensagem de sucesso | `POST $U/tags/configurar` (`iaAtiva = true`) → 200; a tag aparece em `GET $U/tags/visao-cliente` |
| 2. Treinar | "Configuração" → "Treino do perfil" (`/configuracao/treino-perfil`); escolher a tag e o **período** (o da D2, 26/11 09:00 → 27/11 09:00, ou outro aprovado); ver a prévia, os avisos e os bloqueios; "Aplicar" | `POST $U/tags/treinar-perfil` (simular, depois gravar) → 200; o perfil aparece em `GET $U/tags/perfis/PK2/<tag>` |
| 3. Relacionar | "Configuração" → "Relações entre tags" (`/configuracao/relacoes-tags`) → nova; entradas, condição (opcional) e período; ver a prévia (R², folga, aplicabilidade); "Aplicar" | `POST $U/relacoes-tags/simular` e `/aplicar` → 200; a relação fica ativa em `GET $U/relacoes-tags/PK2`, e `GET $U/regras-tags/PK2` mostra a tag como `prevista` |
| 4. Ver a IA vigiando | "Tags" com a tag na lista e as "Regras desta tag"; "Anomalias", se houver alarme | a tag aparece em `Predição finalizada cliente PK2` no log a cada ciclo; anomalias em `GET $U/anomalias?clienteId=PK2&desde=…` |

- [ ] **Relação criada ao vivo na frente do público:** usar uma **sem o aviso `r2_baixo`** (R² ≥ 0,9 na prévia). Anotar qual foi no ensaio: prevista `________`, entradas `________`, período `________`, R² `____`. As 4 de temperatura entram pela API no A8 e mostram `r2_baixo` (aviso, não bloqueio); não usar nenhuma delas nesta etapa.
- [ ] Conferir com dados reais: sino só com avisos do PK2, um por episódio; Ver detalhes abre o episódio; gráfico "Momento da anomalia" marca a hora certa numa anomalia com mais de 6 h (IAFront eb60684).
- [ ] Anotar o tempo de cada etapa e o que a tela mostrou de diferente do esperado: `________`
- [ ] **No fim:** desligar no `.env.local` as travas que **não** serão usadas na demo (apagar a linha ou deixar ≠ `1`) e, se for continuar, rodar `Parar-Demo` e `Subir-Demo` de novo. Travas que ficam ligadas para a demo: `________`

## 8. Injeção de uma falha ao vivo

Roda na cópia, com as chaves ligadas e a tela aberta em "Anomalias". A injeção é feita **pelo operador, no simulador**, com autorização no dia. A IAApi nunca escreve no CLP.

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
