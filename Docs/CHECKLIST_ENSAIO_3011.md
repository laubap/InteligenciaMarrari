# Checklist do ensaio de 30/11 (45.7, na cópia do banco)

Base: parte A do [ROTEIRO_T43_T46.md](ROTEIRO_T43_T46.md) (comandos completos de cada fase) e [tools/Subir-Demo.ps1](../tools/Subir-Demo.ps1). Cada fase precisa de aprovação no dia. **Nada aqui toca o banco original.**

Variáveis usadas (as da fase A0 do roteiro):

```powershell
$R = 'C:\Users\Laura Marrari\Documents\IA MARRARI\IAApi_RECUPERADO'
$B = 'C:\Users\Laura Marrari\Documents\IA MARRARI\backup_ia_config_2026-11-30_T43T46'
$W = Join-Path $R 'dados\t43t46_20261130'
$U = 'http://localhost:5145/api'   # porta do Subir-Demo (o roteiro usava 5146)
```

## 1. Antes de começar

- [ ] Simulador e PSi4 no ar. O Bridge fica **fechado**, porque o Subir-Demo o abre. Se ele já estiver aberto, use `-ReusarBridge`.
- [ ] LiveMonitor, Dump do Intelligence Lab, DB Browser e janelas extras do VS Code fechados. Memória livre ≥ 2 GB (o Subir-Demo avisa).
- [ ] **IAApi:** branch `feat/intelligence-lab-e2e-validation` e `git status` vazio. O último commit de código é o `cfddd1a` (Subir-Demo com `-Banco`); depois dele, só documentação. Para conferir: `git log --stat cfddd1a..HEAD` deve mostrar só `Docs/`.
- [ ] **IAFront:** branch `main` e `git status` vazio. HEAD `7672ad1` em 27/11. Se a R5b da 45.6 entrar antes do ensaio, anote o novo commit.
- [ ] Portão da D2 (fase A0) aprovado: TAG73 = 0 nos 1.440 minutos de 26/11 09:00 → 27/11 09:00.
- [ ] Fase A0 sem desvio: 2 builds sem erro, modelo sem mudanças pendentes, `t43_t46.sql` só com `CREATE`, `ALTER TABLE … ADD` e `INSERT` no histórico. A cópia `regras_PK2_sem_relacoes.json` foi gerada.
- [ ] Fase A1: API parada (`Stop-IAApi.ps1`), portas 5145/7295 livres e `ia_config.db*` sem uso.
- [ ] Fase A2: **cópia de segurança em `$B`** (`ia_config.db*` + `SHA256SUMS.txt`), com hashes iguais aos do original. Anote o hash do `ia_config.db` original: `____________`
- [ ] Fases A3 e A4: cópia de trabalho em **`$W\ensaio\ia_config.db`**, com 34 → 40 migrations e o original intocado.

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

| Variável | Esperado no ensaio | Por quê |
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
| A8 | 3 prévias sem bloqueio (R², folga e aplicabilidade anotados) e 3 relações aplicadas e ativas | tela "Relações entre tags" ou `POST $U/relacoes-tags/simular` e `/aplicar`; `GET $U/relacoes-tags/PK2` |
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
