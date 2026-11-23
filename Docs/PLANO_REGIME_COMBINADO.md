# Plano: regime combinado para as tags das bombas

**Data:** 12/11/2026. **Cliente de referência:** PK2 (simulador CP300). **Situação:** proposta. **Nenhum código, configuração ou threshold foi alterado.**
**Problema:** o baseline por regime aceita **uma** tag de regime por tag analisada. As tags das bombas (B-01: TAG27/29/31; B-02: TAG28/30/32) precisam distinguir pelo menos três estados: **bomba parada**, **bomba sozinha** e **bomba em paralelo com a outra**.
**Fontes:** `Docs/PROBLEMAS_ENCONTRADOS.md` (PROB: P02, P03, P08, P20, P25), `Docs/PROPOSTA_BASELINE_ESTAVEL.md` (PROP), `Docs/RESULTADO_PRESET1.md` (RES §3.3, §4) e `Docs/RESULTADO_PRESET6.md` (RES6 §2.3, §2.6).
**Regra fixa:** TAG60–TAG81 (gabarito do simulador) **nunca** entram como tag analisada nem como tag de regime.

---

## 1. Ponto de partida

### 1.1 O que o código faz hoje (confirmado no código)

| Peça | Arquivo : método | Limitação |
|---|---|---|
| Configuração | `Models/TagRegimeOperationalIa.cs` (`TagRegimeOperacionalIa`: um campo `TagRegime`) | Uma tag de regime por linha |
| Unicidade | `Data/AppDbContext.cs : OnModelCreating` (índice único `ClienteId + TagName`) | Uma linha por tag analisada |
| Busca | `Services/AnomalyDetection/OperationalRegimeBaselineProvider.cs : Resolve` | Uma consulta `BuscarHistoricoPorPeriodo` para a única `TagRegime` |
| Seleção | `Services/AnomalyDetection/OperationalRegimeHistoryResolver.cs : Resolve` → `FindCausalRegimePoint`, `BelongsToSameState` | Compara **um** valor `double` com tolerância; estado = igualdade exata |
| Estatística | `Services/AnomalyDetection/OperationalRegimeBaselineService.cs : Resolve` → `TagProfileStatisticsCalculator.Calculate` (IQR) | Independe do número de tags (recebe o histórico já selecionado) |
| Diagnóstico | `src/IAApi.Engine/Observability/DiagnosticContracts.cs` (`BaselineDiagnostic.RegimeValue`: `double?`) | Um valor só |
| Uso | `Services/AnomalyDetection/Orchestration/PredictionDetectionPreparationService.cs : PrepararAsync` | Troca média, desvio, deadband **e o histórico** quando o regime se aplica (PROP §1) |

**Custo atual (confirmado no código):** `FindCausalRegimePoint` percorre a série de regime desde o início para **cada** ponto da tag analisada. São ≈ n²/2 comparações por leitura (≈1 milhão com 1.440 pontos). Com duas ou três tags de regime, isso multiplica.

### 1.2 O que os dados mostram (confirmado no CSV `dados/cp300_10a11nov.csv`, 10/11 12:30 → 11/11 17:39)

| TAG41 (estação) | TAG42 (B-01) | TAG43 (B-02) | TAG46 (set-point) | Minutos | Classe para a B-01 | Classe para a B-02 |
|---|---|---|---|---|---|---|
| 2 (1 bomba) | 0 | 2 | 450 / 380 | 300 / 240 | parada | sozinha |
| 2 (1 bomba) | 2 | 0 | 450 / 380 | 491 / 60 | sozinha | parada |
| 3 (2 bombas) | 2 | 2 | 450 | 647 | paralelo | paralelo |
| 2 | 2 / 3 | 3 / 2 | 450 | 2 / 2 | transição (Parando) | transição |

- **TAG41 = 3 ⇔ as duas bombas em 2 (Operando)**, sem exceção no arquivo. **TAG41 = 2 não diz qual bomba**: com TAG41 sozinha, "B-01 sozinha" e "B-01 parada" ficam no mesmo regime. **TAG41 só funciona junto com o estado da própria bomba.**
- Valores definidos mas **não observados**: TAG41 = 0/1/4/5/6/7 e TAG42/43 = 1 (Partindo), 4 (Falha), 5 (Manutenção). No trip do preset 6 (16:52), a TAG42 foi para **0**, não para 4 (RES6 §1.3).
- O set-point noturno (380) só aparece com **uma** bomba. "B-01 sozinha à noite" tem 60 min em 24 h, acima do mínimo de 30.
- Na janela de treino do preset 6, as três classes têm amostras de sobra para as duas bombas: parada 445–466, sozinha 445–466, paralelo 520.

### 1.3 Requisitos

1. Separar **parada / sozinha / paralelo** para cada bomba; opcionalmente, o set-point (TAG46) como terceira dimensão (PROB P03 de madrugada).
2. Agrupar estados de transição ou raros sem fragmentar o histórico (PROB P08).
3. **Funcionar nos dois modos:** hoje (24 h móveis) e no futuro (referência treinada por período e por regime; PROP §4, peças A e B). Para isso, o regime precisa de uma **chave estável e serializável** (por exemplo, `B01=sozinha`), que vire a chave dos perfis treinados por regime.
4. Sem regime combinado configurado, o comportamento fica **idêntico** ao atual (regressão byte a byte no replay).
5. Recusar TAG60–TAG81 em qualquer componente do regime.

---

## 2. Opções

### Opção A: regime combinado por tupla de N tags, com agrupamento de estados

**Ideia.** A configuração de uma tag analisada passa a ter **N componentes** (tags de regime). Cada ponto do histórico recebe uma tupla de estados alinhada causalmente (um `FindCausalRegimePoint` por componente). O ponto entra no baseline se a tupla for igual à atual. Cada componente pode ter um **mapa de estados** opcional (por exemplo, `0,3,4,5→0; 1→1; 2→2`) para juntar parada, parando, falha e manutenção.

**Configuração para as bombas:**

| TagName | Componentes (ordem) | Mapa de estados | Classes resultantes |
|---|---|---|---|
| TAG27, TAG29, TAG31 | TAG42; TAG43 | TAG42: `2→2; *→0`; TAG43: `2→2; *→0` | (0,·) parada; (2,0) sozinha; (2,2) paralelo |
| TAG28, TAG30, TAG32 | TAG43; TAG42 | idem | idem para a B-02 |
| Variante | + TAG46 (sem mapa) | — | sozinha × 450/380 |
| Variante com TAG41 | TAG42; TAG41 | TAG41: `3→3; *→2` | equivalente nos dados (§1.2) |

Com o mapa, "parada" junta B-01 parada com a outra sozinha e as duas paradas. Para a bomba parada isso basta: as tags ficam ~0 e a tag já cai em `Discrete` (PROB P20).

**O que muda no código:**

| Arquivo : método | Mudança |
|---|---|
| `Models/TagRegimeOperationalIa.cs` | Nova entidade filha `TagRegimeComponenteIa` (`ConfiguracaoId`, `Ordem`, `TagRegime`, `MapaEstados` opcional, `ToleranciaEstado`). `TagRegime` atual continua sendo o componente 1 (compatível) |
| `Data/AppDbContext.cs : OnModelCreating` + nova migration | Tabela e relação; índice único atual mantido |
| `OperationalRegimeBaselineProvider.cs : Resolve` | Carrega os componentes; uma consulta `BuscarHistoricoPorPeriodo` por componente; recusa componente TAG60–81 |
| `OperationalRegimeBaselineService.cs : Resolve` | Recebe a lista de séries (sobrecarga; a assinatura atual delega) |
| `OperationalRegimeHistoryResolver.cs : Resolve`, `FindCausalRegimePoint`, `BelongsToSameState` | Estado = tupla mapeada; alinhamento por componente; **trocar a busca linear por dois ponteiros** (mesmo resultado, O(n)) |
| `OperationalRegimeHistoryResolution` / `OperationalRegimeBaselineResolution` | Novo `CurrentRegimeKey` (`"TAG42=2|TAG43=0"`); `CurrentRegimeValue` = componente 1, para compatibilidade |
| `DiagnosticContracts.cs` (`BaselineDiagnostic`) e `PredictionDetectionPreparationService.cs : CriarBaselineEfetivo` | Campo `RegimeKey` (aditivo) |
| `tools/Cp300OfflineReplay/Cp300Replay.cs : ParseRegimes`, `ValidateRegimes`, coluna `valor_regime` | Sintaxe `TAG27=TAG42+TAG43`, mapa opcional, coluna `chave_regime` |

- **Risco:** médio.
  - A migration no banco do PK2 exige aprovação.
  - Sem mapa, tuplas raras fragmentam o histórico (P08).
  - O custo de alinhamento sobe se não houver o refactor de dois ponteiros (P10/P11).
- **Esforço:** ≈ 4–6 dias (runtime 3–4, ferramenta e testes 1–2).
- **Com a referência estável:** a chave da tupla mapeada é determinística e vira diretamente a chave dos perfis por regime (`PerfilRegimeIa(ClienteId, TagName, ChaveRegime, …)`, PROP §4-A). O treino por período agrupa os pontos pela mesma chave.

### Opção B: tag de regime derivada (virtual), sem mexer no resolver

**Ideia.** Definir uma **série derivada** calculada a partir de tags de estado, por exemplo `RB01 = 0 parada / 1 sozinha / 2 paralelo` a partir de TAG42 e TAG43. Um *decorator* de `IHistoricoService`, usado só pelo provider de regime, reconhece o nome derivado em `BuscarHistoricoPorPeriodo`, busca as tags-fonte, alinha e devolve a série de códigos. A configuração atual continua igual: `TagRegime = "RB01"`.

| Arquivo : método | Mudança |
|---|---|
| Novo `Services/AnomalyDetection/DerivedRegimeHistoryService.cs : BuscarHistoricoPorPeriodo` | Decorator que monta a série derivada; demais nomes passam direto |
| Nova tabela `RegimesDerivadosIa` (`ClienteId`, `Nome`, `Definicao` JSON com fontes e regras, `Versao`) + migration | Definição auditável e versionada |
| `Services/AnomalyDetection/DependencyInjection/AnomalyDetectionServiceCollectionExtensions.cs` | Injetar o decorator **só** no `OperationalRegimeBaselineProvider` |
| Resolver, service, diagnóstico e ferramenta | **Sem mudança** (o valor continua `double`) |

**Configuração:** `TagsRegimesOperacionaisIa`: TAG27/29/31 → `RB01`; TAG28/30/32 → `RB02`. Em `RegimesDerivadosIa`: `RB01` = regras sobre TAG42 e TAG43 (ou TAG42 e TAG41).

- **Risco:** médio.
  - A lógica fica escondida na camada de dados.
  - O nome virtual pode colidir com uma tag real; é preciso proibir o prefixo `TAG` e o intervalo TAG60–81.
  - O alinhamento é feito duas vezes (decorator e resolver).
  - Mais consultas ao Bridge (duas fontes por tag derivada; P10).
  - Mudar a regra muda o significado dos códigos; a versão é obrigatória para os perfis treinados.
- **Esforço:** ≈ 2–3 dias.
- **Com a referência estável:** funciona (a chave é `RB01=1`), mas o significado da chave depende da versão da definição. Perfis treinados com uma versão não podem ser usados com outra.

### Opção C: classes de regime por regras, nativas no resolver (estação + bomba)

**Ideia.** Em vez de tuplas, a configuração lista **classes nomeadas com condições** sobre várias tags, avaliadas por ponto em ordem de prioridade, por exemplo:
- `B01_PARALELO`: TAG41 = 3 e TAG42 = 2;
- `B01_SOZINHA`: TAG41 = 2 e TAG42 = 2;
- `B01_PARADA`: TAG42 ≠ 2;
- `TRANSICAO`: resto.

A classe vira a chave. Opcionalmente, um sufixo de set-point (`_SP380`).

| Arquivo : método | Mudança |
|---|---|
| Nova entidade `TagRegimeClasseIa` (`ConfiguracaoId`, `Classe`, `Prioridade`, `Condicoes` JSON) + `AppDbContext` + migration | Regras por tag analisada (ou compartilhadas por grupo de tags) |
| `OperationalRegimeBaselineProvider.cs : Resolve` | Busca todas as tags citadas nas regras |
| `OperationalRegimeHistoryResolver.cs : Resolve` | Avalia a classe de cada ponto (alinhamento por tag, dois ponteiros); seleciona os pontos da classe atual |
| Resolutions, `BaselineDiagnostic`, `CriarBaselineEfetivo` | `RegimeKey` = nome da classe |
| Ferramenta de replay | Arquivo de regras (`--regime-classes regras.json`) e coluna `chave_regime` |

- **Risco:** médio-alto. É a mais expressiva, mas tem mais código e mais configuração; uma regra mal escrita classifica errado em silêncio (precisa de um relatório de cobertura por classe).
- **Esforço:** ≈ 6–8 dias.
- **Com a referência estável:** a melhor chave (nome semântico). Mas a referência continua dependendo da versão das regras.

### 2.4 Comparação

| Critério | A: tupla + mapa | B: tag derivada | C: classes por regras |
|---|---|---|---|
| Parada / sozinha / paralelo | Sim (com mapa) | Sim | Sim |
| Set-point como 3ª dimensão | Sim (3º componente) | Sim (na regra) | Sim (sufixo) |
| Transições sem fragmentar | Com mapa | Com regra | Com classe `TRANSICAO` |
| Mudança no resolver/diagnóstico | Média | Nenhuma | Grande |
| Lógica visível na configuração do regime | Sim | Não (fica no decorator) | Sim |
| Chave para a referência estável | Determinística (`TAG42=2\|TAG43=0`) | Código + versão | Nome + versão |
| Generaliza para outras plantas | Bem (qualquer N tags discretas) | Bem | Melhor (condições arbitrárias) |
| Esforço | 4–6 dias | 2–3 dias | 6–8 dias |
| Risco | Médio | Médio | Médio-alto |

**TAG41 × TAG43 como segunda tag (vale para A, B e C):** nos dados as duas são equivalentes (§1.2). A **TAG43** diz o estado exato da outra bomba e é simétrica entre B-01 e B-02. A **TAG41** carrega estados da estação (4 nível baixo, 5 falha, 6 manutenção, 7 emergência) que podem ser úteis como classes próprias, mas não foram observados. **Sugestão:** usar TAG43/TAG42 (a outra bomba) e avaliar a TAG41 depois, como classe "estação em falha/emergência".

---

## 3. Como testar primeiro no replay

### 3.1 Etapa 0: teste da hipótese sem mudar código (vale para as três opções)

A ferramenta de replay já aceita **qualquer** tag do CSV como regime, exceto TAG60–81 (`ValidateRegimes`). Dá para gerar, **fora do repositório** (script no scratchpad; saída em `dados/`, que não é versionada), uma cópia do CSV com séries derivadas e rodar o replay atual:

| Série derivada | Definição | Emula |
|---|---|---|
| `RB01T` / `RB02T` | `10·TAG42 + TAG43` / `10·TAG43 + TAG42` (tupla exata) | Opção A sem mapa |
| `RB01` / `RB02` | 0 = própria ≠ 2; 1 = própria = 2 e outra ≠ 2; 2 = ambas = 2 | Opções A com mapa, B e C |
| `RB01S` / `RB02S` | `RB01 + 10·(TAG46 = 380)` | Variante com set-point |

Os nomes não começam com `TAG`, então não colidem com tags reais nem com o gabarito.

**Execuções**, com o regime recomendado atual (TAG28/30/32 ← TAG43 é **substituído**; TAG26 ← TAG45 e TAG24 ← TAG46 ficam):

| Cenário | Treino | Configs |
|---|---|---|
| Preset 1 | `--treino-ate 2026-11-11T12:55` | recomendado (referência) / + `RB01T,RB02T` / + `RB01,RB02` / + `RB01S,RB02S` |
| Madrugada | `--treino-ate 2026-11-11T00:00` | idem |
| Preset 6 | `--treino-ate 2026-11-11T15:06 --permitir-falha-no-treino` (12 min do preset 1 no treino) e, para comparar, `--treino-inicio/--treino-fim` num período limpo | idem |

**Critérios de aceite (minutos-tag de alarme, B-01 + B-02):**

| Medida | Hoje (regime recomendado) | Meta |
|---|---|---|
| B-01 (TAG27/29/31), preset 1, fora da falha | 23 (RES §4.2) | ≤ 5 |
| B-01, madrugada | 566 (RES §4.3) | ≤ 30 |
| B-02 (TAG28/30/32), preset 6, B-02 sozinha após o failover | 56 (RES6 §2.3) | ≤ 5 |
| Preset 6, falsos fora da falha (todas as tags) | 27 (RES6 §2.4) | ≤ 27 |
| Preset 6, TAG29: primeiro alarme | 15:32, 94 ‰ (RES6 §2.6) | ≤ 15:32, sem alarme da TAG29 antes da falha |
| Fallbacks para o global (`origem_baseline = Global`) | — | Contar e listar; esperar só transições |
| Conferência | 0 divergências | 0 divergências |

**O que esperar** [hipótese]:
- Pela estimativa com proxies (RES §3.3), os alarmes da B-01 caem para 0–1 min por tag.
- A TAG29 **não** deve detectar mais cedo: contra "B-01 sozinha" (164,6 ± 28,2), 199 fica a 1,2σ e 253 a 3,1σ. O ganho esperado está nos **falsos alarmes**, não no tempo de detecção.

### 3.2 Etapa 1: implementar a opção escolhida na ferramenta e no runtime, atrás de configuração

- **Regressão:** sem componentes extras, os replays atuais (preset 1, madrugada, preset 6) ficam **idênticos byte a byte** às saídas atuais.
- **Equivalência:** com a opção implementada, os replays reproduzem os resultados da Etapa 0 (mesmas classes ⇒ mesmos pontos selecionados).
- **Unitários** (`IAApi.Tests/Services/AnomalyDetection/OperationalRegimeHistoryResolverTests.cs`, `…ProviderTests.cs`, `…ServiceTests.cs`, já existentes):
  - tupla com dois componentes;
  - mapa de estados;
  - componente sem leitura na tolerância ⇒ ponto descartado;
  - menos de 30 ⇒ não aplicado;
  - componente TAG60–81 ⇒ recusado;
  - dois ponteiros = busca linear (mesmo resultado).

### 3.3 Etapa 2: produção

Só com aprovação: migration no banco do PK2, cadastro das configurações e ativação por tag, com rollback por `Ativo = false`.

---

## 4. Recomendação

**Opção A (tupla de N tags com mapa de estados opcional), precedida da Etapa 0.**

- **Etapa 0 primeiro:** confirma ou descarta, sem mudar código, que separar parada, sozinha e paralelo resolve P02, P03 e o P03 espelhado na B-02 (RES6 §2.3). Também diz se o set-point precisa ser a terceira dimensão.
- **A em vez de B:** a lógica fica explícita na configuração do regime, sem nomes virtuais nem decorator na camada de dados. A chave é determinística, o que é o mais simples para a referência treinada por regime (PROP F1). O esforço extra é de ~2 dias.
- **A em vez de C:** cobre o caso das bombas (e o set-point) com menos código. O mapa de estados resolve as transições. Se outra planta precisar de condições arbitrárias, C pode ser construída depois sobre A (classes = tuplas mapeadas com nome).
- **Junto com A**, trocar a busca linear do resolver por dois ponteiros. Isso compensa o custo de N componentes e ajuda P10/P11; medir com PERF_DIAG.

**Compatibilidade com a proposta de baseline estável:**
- Hoje (24 h móveis), a tupla seleciona os pontos do mesmo estado nas 24 h.
- No futuro, a mesma chave seleciona o perfil treinado por período para aquele estado. O relatório de treino por período (`pontos por estado`) passa a mostrar a contagem por chave.
- Os riscos de absorção (P25) e de IQR dentro do regime (P01) **continuam** no modo de 24 h móveis. O regime combinado reduz a mistura de estados, mas não substitui a referência estável.

---

## 5. Resultado da etapa 0

**Data:** 12/11/2026. **Nível de evidência:** **confirmado no replay** (código de produção sobre dados do simulador, `tools/Cp300OfflineReplay`). Não é validação em planta: sem Isolation Forest, multivariado nem latência. **Nenhum código do projeto foi alterado.**

### 5.1 Séries derivadas (regras)

Arquivo: `dados/cp300_10a11nov_derivado.csv` = `dados/cp300_10a11nov.csv` + 4 séries por minuto (1.742 minutos), geradas por `e0_derivar.py` (scratchpad da sessão, fora do repositório). Os nomes não começam com `TAG`: não colidem com tags reais nem com o gabarito TAG60–TAG81, que **não** foi usado em nenhuma série.

| Série | Regra (valores do mesmo minuto) | Valores e minutos no arquivo |
|---|---|---|
| `RB01` | 0 = TAG42 ≠ 2 (B-01 parada, parando ou partindo); 1 = TAG42 = 2 e TAG43 ≠ 2 (**B-01 sozinha**); 2 = TAG42 = 2 e TAG43 = 2 (**paralelo**) | 0: 542, 1: 553, 2: 647 |
| `RB02` | Igual, trocando TAG42 ↔ TAG43 | 0: 553, 1: 542, 2: 647 |
| `RB01S` | `RB01` + 10 se TAG46 = 380 (set-point noturno) | 0: 302, 1: 493, 2: 647, 10: 240, 11: 60 |
| `RB02S` | `RB02` + 10 se TAG46 = 380 | 0: 493, 1: 302, 2: 647, 10: 60, 11: 240 |

O paralelo nunca ocorreu com o set-point 380, por isso não existe o código 12.

### 5.2 Execuções

13 tags (TAG22–TAG33 e TAG44), o mesmo arquivo de entrada nas 12 execuções. Saídas em `dados/e0_<cenário>_<config>.csv` e `.log`.

| Config | `--regime` |
|---|---|
| `sem` | — |
| `rec` (regime recomendado atual) | TAG28/30/32 = TAG43, TAG26 = TAG45, TAG24 = TAG46 |
| `comb` (regime combinado) | TAG27/29/31 = RB01, TAG28/30/32 = RB02, TAG26 = TAG45, TAG24 = TAG46 |
| `combs` (combinado + set-point) | TAG27/29/31 = RB01S, TAG28/30/32 = RB02S, TAG26 = TAG45, TAG24 = TAG46 |

| Cenário | Treino e replay |
|---|---|
| Preset 1 | `--treino-ate 2026-11-11T12:55` → 14:25 |
| Madrugada | `--treino-ate 2026-11-11T00:00` → 05:30 |
| Preset 6 | `--treino-ate 2026-11-11T15:06 --permitir-falha-no-treino` → 17:40 (o treino contém os 12 min da obstrução do preset 1) |

**Conferência:** 12 de 12 execuções com 0 erros e 0 divergências. **Regressão:** `sem` e `rec` ficaram idênticas, linha a linha, aos replays anteriores (`replay_preset1_*`, `replay_madrugada_*`, `replay_preset6_*`: 0 diferenças).

### 5.3 Antes/depois contra as metas

Minutos-tag com alarme. ✅ = atende a meta; ❌ = não atende.

| Medida | Meta | `sem` | `rec` (hoje) | `comb` | `combs` |
|---|---|---|---|---|---|
| B-01 (TAG27/29/31), preset 1, fora da falha | ≤ 5 | 23 | 23 | 6 ❌ | **4 ✅** |
| B-01, madrugada | ≤ 30 | 566 | 566 | **6 ✅** | 82 ❌ (79 por fallback na 1ª noite; 3 com regime) |
| B-02 (TAG28/30/32), madrugada (sem meta) | — | 152 | 10 | 130 | 32 (30 por fallback na 1ª noite; 2 com regime) |
| B-02 sozinha após o failover, preset 6 (16:52–17:11) | ≤ 5 | 10 | 56 | 40 ❌ | **0 ✅** |
| Preset 6, falsos fora da falha (todas as tags) | ≤ 27 | 175 | 27 | **20 ✅** | **20 ✅** |
| Preset 6, TAG29: primeiro alarme | ≤ 15:32 | 15:32 | 15:32 | **15:32 ✅** | **15:32 ✅** |
| Preset 6, TAG29 antes da falha | 0 | 0 | 0 | 0 | 0 |
| Preset 6, alarmes no failover (B-01 parada, B-02 sozinha) | — | 64 | 110 | 40 | **0** |
| **Total de alarmes:** preset 1 / madrugada / preset 6 | — | 245 / 1.282 / 325 | 41 / 660 / 223 | 33 / 220 / 144 | **31 / 198 / 104** |

### 5.4 Leitura

1. **Separar parada, sozinha e paralelo resolve a B-01** (P03): madrugada 566 → 6 (`comb`); preset 1 23 → 4–6.
2. **O set-point é necessário para a B-02.**
   - Em `comb`, a B-02 sozinha mistura dia (450) e noite (380). Ela alarmou na madrugada (TAG28/32, 00:43–01:58, 130 min) e no failover do preset 6 (40 min).
   - Em `combs`, os dois casos somem: preset 6 = 0 no failover; madrugada = 2 com regime.
3. **Os 79 + 30 alarmes da madrugada em `combs` são artefato do início do arquivo.** O CSV começa às 12:30 do dia anterior, então não havia uma noite anterior.
   - Os estados noturnos (`RB0xS` = 10/11) tinham menos de 30 amostras e caíram no perfil global (P08): B-01 00:47–01:12 e B-02 00:01–00:30, todos com `origem_baseline = Global`.
   - É o mesmo efeito da TAG24 em 00:01–00:30 (P05).
   - Com uma noite anterior no histórico, provavelmente não aconteceriam [**hipótese**; confirmar com um CSV de 48 h].
   - **Resultado da RC-0 (§5.7.3):** confirmado em parte. Com a noite anterior, o fallback cai de 79 para 9 minutos-tag na B-01 e de 30 para 0 na B-02. Os 9 restantes vêm da alternância das bombas entre as noites, não do início do arquivo.
4. **O failover deixa de gerar alarmes** em `combs`: a B-01 parada vira regime próprio (classificada `Discrete`, detectores bloqueados; P20), e a B-02 sozinha de dia tem baseline próprio.
5. **A detecção não piora nem melhora:** TAG29 às 15:32, como antes. Em `comb`/`combs` há um intervalo em 15:33–15:34 sem alarme (84 contra 86 minutos de falha), e o alarme volta contínuo de 15:35 a 16:51. **Ressalva:** esse intervalo atrasa a detecção confirmada de 15:34 para 15:37 (ver §5.6).
6. **Sinal novo no preset 1** [hipótese, P06/P21]. Em `comb` e `combs`, as 4 tags das bombas alarmam às **13:37–13:38**, dentro da obstrução (777 ‰), quando a B-02 parte e as duas ficam em paralelo.
   - A frequência foi 435 contra 396 ± 7 no regime "paralelo" (≈5σ), e a vibração da B-01 202 contra 142 ± 9.
   - Na partida normal das 13:59–14:01, as mesmas tags ficaram com nota ≤ 6.
   - Pode ser o primeiro efeito visível da obstrução, mas são 2 minutos, num minuto de transição, num único evento. Não conta como detecção até ser repetido.
7. **Sobram fora das bombas:** TAG26 (vazão alta com a válvula aberta, P04) e TAG24/TAG22 (reset e primeira noite). Esses não dependem do regime combinado.

### 5.5 Resumo

- **A variante com set-point (`combs`: própria bomba × outra bomba × set-point) atende todas as metas**, menos a da B-01 de madrugada.
- Na madrugada, 79 dos 82 alarmes vêm do fallback para o perfil global na primeira noite do arquivo, por falta de histórico noturno. Com regime aplicado, são **3**.
- Em relação ao regime recomendado atual: menos 25 % de alarmes no preset 1, menos 70 % na madrugada e menos 53 % no preset 6. Os alarmes do failover zeram, e a detecção da TAG29 continua às 15:32.
- **Decisão:** a Opção A deve suportar **3 componentes** (estado próprio, estado da outra bomba e TAG46), com mapa de estados.
- **Antes de implementar:** confirmar com um CSV que tenha uma noite anterior, para eliminar o artefato do fallback.

### 5.6 Ponto a investigar na implementação da Opção A: atraso da detecção confirmada da TAG29 (preset 6)

**O fato:** o primeiro alarme continua às 15:32, mas a **detecção confirmada** da TAG29 passou de **15:34** (`rec`) para **15:37** (`comb`/`combs`). O atraso vem do intervalo de 15:33–15:34 sem alarme (§5.4, item 5). Em detecção confirmada, o regime combinado **piorou** o resultado em 3 minutos. O item 5 de §5.4 só vale para o primeiro alarme.

**O que já se vê nas saídas da etapa 0** (`dados/e0_preset6_{rec,comb,combs}.csv`, TAG29; confirmado no replay, ainda sem explicação):

| Minuto | Valor | `rec`: nota final / decisão | `comb` | `combs` |
|---|---|---|---|---|
| 15:32 | 253 | 68,5 / 1 | 65,0 / 1 | 64,3 / 1 |
| 15:33 | 256 | 60,9 / 1 | 56,0 / 0 | 54,8 / 0 |
| 15:34 | 249 | 64,4 / 1 | 55,1 / 0 | 53,5 / 0 |
| 15:35 | 268 | 73,4 / 1 | 62,1 / 1 | 61,0 / 1 |

Limiar = 60.
- Em `rec`, o baseline é `Global` (1.434 pontos, sem regime para a TAG29).
- Em `comb`/`combs`, o baseline é `OperationalRegime` com `valor_regime = 1` (B-01 sozinha) em todos esses minutos: 494–495 pontos em `comb` e 434–435 em `combs`. Não houve troca de regime nem fallback no intervalo.
- Nos três casos, a "Taxa de variação" cai de ~79–89 em 15:32 para ~6–7 em 15:33. Em `comb`/`combs`, Z-Score e EWMA já estão saturados em ~100 e não compensam a queda. Em `rec`, a nota fica pouco acima do limiar (60,9).

**A investigar:**
1. Confirmar, no runtime da Opção A (não só no replay com séries derivadas), qual chave de regime e qual baseline estavam ativos às 15:33 e às 15:34. Conferir média, desvio, pontos e `origem_baseline`.
2. Explicar por que a nota final ficou abaixo de 60 com Z-Score e EWMA em 100. Abrir a contribuição de cada detector (Mediana e MAD, Taxa de variação, Persistência, Mudança de patamar) e comparar com `rec`. Hipótese a validar: o baseline do regime tem desvio e MAD menores, o que satura os detectores de nível. Assim, a nota passa a depender dos detectores de dinâmica, que caem quando o valor estabiliza.
3. Verificar se a Persistência e a Mudança de patamar deveriam ter subido num desvio sustentado de ~+85 sobre a média do regime (~170).
4. **Critério de aceite da Etapa 1:** ~~a detecção confirmada da TAG29 no preset 6 não pode ficar depois de 15:34~~. **Substituído em 12/11/2026 por "TAG29 com detecção confirmada até 15:37 no preset 6"** (decisão (a), ver §5.6.2). **Não** ajustar limiar, pesos ou gates sem aprovação.

### 5.6.1 Resultado da RC-1 (12/11/2026)

**Nível de evidência:** **confirmado no replay** (saídas `dados/e0_preset6_{rec,comb,combs}.csv`) e **confirmado no código** (detectores). Mediana e MAD foram recalculados à parte, a partir de `dados/cp300_10a11nov_derivado.csv`, e reproduzem exatamente as notas do detector "Mediana e MAD" do replay (72,3 / 75,9 / 68,3 em `comb`; 68,7 / 69,7 / 62,6 em `combs`). Nenhum código foi alterado.

**Regra de "detecção confirmada"** (`Cp300Placar`): alarme por ≥ 3 minutos seguidos, confirmado no 3º minuto. `rec`: 15:32–15:34 ⇒ **15:34**. `comb`/`combs`: 15:32 sozinho é *sinal breve*; a sequência começa em 15:35 ⇒ **15:37**. O gabarito (TAG73) marca o início da falha às **15:28**.

**Pesos** (`appsettings.json`, IF desligado): Z-Score, Mediana e MAD e EWMA 0,15; Taxa de variação, Persistência e Mudança de patamar 0,10. A nota final é a média ponderada (soma dos pesos = 0,75), então cada ponto de nota vale 0,20 ponto da final nos três primeiros e 0,133 nos outros três. Limiar = 60.

#### Minuto a minuto, TAG29, 15:28–15:40

**`rec`** (regime recomendado; a TAG29 não tem regime): baseline `Global` em todos os minutos, `valor_regime` vazio, média 114,7, desvio 60,2, 1.434 pontos, deadband 25.

| Min | Valor | Z | MAD | EWMA | Taxa | Persist. | Patamar | **Final** | Decisão |
|---|---|---|---|---|---|---|---|---|---|
| 15:28 | 172 | 31,7 | 34,5 | 100 | 49,6 | 0 | 0 | 39,9 | 0 |
| 15:29 | 192 | 42,8 | 54,8 | 100 | 48,2 | 0 | 0 | 45,9 | 0 |
| 15:30 | 199 | 46,7 | 63,0 | 100 | 16,9 | 0 | 0 | 44,2 | 0 |
| 15:31 | 216 | 56,1 | 82,4 | 100 | 41,0 | 0 | 0 | 53,2 | 0 |
| 15:32 | 253 | 76,6 | 100 | 100 | 89,1 | 10,0 | 0 | **68,5** | 1 |
| 15:33 | 256 | 78,2 | 100 | 100 | 7,2 | 32,5 | 0 | **60,9** | 1 |
| 15:34 | 249 | 74,3 | 100 | 100 | 16,9 | 55,0 | 0 | **64,4** | 1 |
| 15:35 | 268 | 84,9 | 100 | 100 | 45,8 | 77,5 | 0 | 73,4 | 1 |
| 15:36 | 274 | 88,2 | 100 | 100 | 14,5 | 100 | 63,0 | 81,3 | 1 |
| 15:37 | 287 | 95,4 | 100 | 100 | 31,3 | 100 | 97,3 | 89,6 | 1 |
| 15:38 | 283 | 93,2 | 100 | 100 | 9,6 | 100 | 97,3 | 86,2 | 1 |
| 15:39 | 333 | 100 | 100 | 100 | 100 | 100 | 100 | 100 | 1 |
| 15:40 | 338 | 100 | 100 | 100 | 12,0 | 100 | 100 | 88,3 | 1 |

**`combs`** (regime combinado + set-point): baseline `OperationalRegime` em todos os minutos, `valor_regime = 1` (B-01 sozinha, set-point 450), sem troca de regime nem fallback. Deadband 29,5–30.

| Min | Valor | Média / desvio (pontos) | Z | MAD | EWMA | Taxa | Persist. | Patamar | **Final** | Decisão |
|---|---|---|---|---|---|---|---|---|---|---|
| 15:28 | 172 | 169,5 / 27,1 (429) | 0 | 0 | 0 | 38,5 | 0 | 0 | 5,1 | 0 |
| 15:29 | 192 | 169,5 / 27,1 (430) | 0 | 0 | 0 | 42,8 | 0 | 0 | 5,7 | 0 |
| 15:30 | 199 | 169,5 / 27,1 (431) | 0 | 0 | 0 | 15,0 | 0 | 0 | 2,0 | 0 |
| 15:31 | 216 | 169,6 / 27,1 (432) | 57,1 | 37,3 | 0 | 36,4 | 0 | 0 | 23,7 | 0 |
| 15:32 | 253 | 169,7 / 27,1 (433) | 100 | 68,7 | 100 | 79,2 | 0 | 0 | **64,3** | 1 |
| 15:33 | 256 | 169,9 / 27,4 (434) | 100 | 69,7 | 100 | 6,4 | **0** | 0 | **54,8** | **0** |
| 15:34 | 249 | 170,1 / 27,7 (435) | 95,1 | 62,6 | 100 | 15,0 | **0** | 0 | **53,5** | **0** |
| 15:35 | 268 | 170,3 / 27,9 (436) | 100 | 77,9 | 100 | 40,7 | 0 | 0 | 61,0 | 1 |
| 15:36 | 274 | 170,3 / 27,9 (437) | 100 | 82,7 | 100 | 12,8 | 0 | 63,0 | 66,7 | 1 |
| 15:37 | 287 | 170,3 / 27,9 (438) | 100 | 93,1 | 100 | 27,8 | 0 | 97,3 | 75,3 | 1 |
| 15:38 | 283 | 170,3 / 27,9 (439) | 100 | 89,9 | 100 | 8,6 | 0 | 97,3 | 72,1 | 1 |
| 15:39 | 333 | 170,3 / 27,9 (440) | 100 | 100 | 100 | 100 | 10,0 | 100 | 88,0 | 1 |
| 15:40 | 338 | 170,3 / 27,9 (441) | 100 | 100 | 100 | 10,7 | 32,5 | 100 | 79,1 | 1 |

**`comb`** segue o mesmo padrão, com média 165,7 / desvio 28,3 às 15:33 (494 pontos, `valor_regime = 1`): MAD 75,9 e 68,3 e Persistência 0 às 15:33–15:34, finais 56,0 e 55,1; Persistência só sai de 0 às 15:39.

#### Mediana e MAD por trás das notas (recalculados; reproduzem o replay)

| Às 15:33 | Pontos | Mediana | MAD | Escala robusta (1,4826·MAD) | z modificado de 256 | Valor a partir do qual o ponto está "fora" (z ≥ 3,5) |
|---|---|---|---|---|---|---|
| `rec` (24 h, todos os estados) | 1.434 | 139,0 | 18,0 | 26,7 | **4,38** | 232 |
| `comb` (B-01 sozinha) | 494 | 163,5 | 23,5 | 34,8 | **2,65** | 285 |
| `combs` (B-01 sozinha, 450) | 434 | 171,0 | 23,5 | 34,8 | **2,44** | 293 |

#### Causa

1. **O que derruba a nota às 15:33–15:34 é a Persistência em 0, junto com o MAD abaixo da saturação.** Diferença de `comb` para `rec`, em pontos da nota final:

   | Detector | 15:33 | 15:34 |
   |---|---|---|
   | Z-Score (satura com o regime) | +4,4 | +4,6 |
   | Mediana e MAD | −4,8 | −6,3 |
   | Persistência | −4,3 | −7,3 |
   | Taxa de variação | −0,1 | −0,3 |
   | EWMA e Mudança de patamar | 0 | 0 |
   | **Total** | **−4,9** (60,9 → 56,0) | **−9,3** (64,4 → 55,1) |

   Só com a Persistência de `rec`, `comb` ficaria em 60,4 e 62,4, acima do limiar, sem o buraco.
2. **Por que a Persistência fica em 0** (confirmado no código, `PersistenceDetector.Detectar`): ela só começa a contar se o **valor atual** estiver "fora", e "fora" é o **mesmo critério do detector Mediana e MAD**: z modificado = 0,6745·|valor − mediana| / MAD ≥ `MadThreshold` (3,5), com mediana e MAD do histórico passado aos detectores. Com o regime, esse histórico é o do regime "B-01 sozinha": mediana mais alta (139 → 164–171) e MAD mais largo (18 → 23,5). O limite de "fora" sobe de 232 para 285–293. Os valores de 15:32–15:38 (249–287) ficam abaixo, e a Persistência só começa com 333, às 15:39.
3. **A hipótese de §5.6 estava só meio certa.**
   - Certo: o **desvio** do regime é bem menor (27–28 contra 60), por isso o Z-Score satura.
   - Errado: o **MAD do regime é maior**, não menor (23,5 contra 18). O global tem mediana 139 e MAD estreito porque é dominado pelos pontos em paralelo (~140), onde 256 parece muito longe.
   - A queda da Taxa de variação de 15:32 para 15:33 (~80–89 → ~6–7) acontece igual nas três configurações; **não** é a causa.
4. **Contaminação do baseline pela falha: descartada como causa.** O histórico do regime às 15:33 contém 14 minutos com TAG73 ≠ 0 (13:28–13:36 do preset 1 e 15:28–15:32 do próprio preset 6). Sem eles, o z modificado de 256 vai de 2,65 para 2,76 (`comb`) e de 2,44 para 2,62 (`combs`): continua abaixo de 3,5. O gabarito foi usado só para essa conferência, nunca como entrada.
5. **Em resumo:** a seleção do regime funcionou como projetado (regime 1, sem troca, sem fallback). O atraso é consequência de um baseline **mais correto**. Contra a operação normal da B-01 sozinha, 249–256 é um desvio moderado (z modificado 2,2–2,7) e não extremo. Em `rec`, a detecção às 15:34 foi ajudada pela mistura de estados no baseline global, que é exatamente o que o regime combinado corrige. A previsão de §3.1 ("a TAG29 não deve detectar mais cedo; o ganho está nos falsos alarmes") se confirma, agora com o custo de 3 minutos na confirmação.

#### Isso muda o desenho da Opção A?

- **Não muda a tupla, o mapa, a chave nem a ordem das tarefas.** O efeito vem dos detectores e do ensemble aplicados a um baseline correto. A Opção A real vai selecionar os mesmos pontos que `combs` e, portanto, **deve reproduzir 15:37** (a confirmar na RC-11).
- **O critério de aceite original da RC-11 (item 4: "não depois de 15:34") falharia como estava escrito.** Pela regra do próprio plano, isso exigiria parar antes da RC-12. Opções apresentadas (a decisão está em §5.6.2):
  - (a) aceitar o atraso de 3 min como custo conhecido, em troca de −53 % de alarmes no preset 6 e failover sem alarmes, e mudar o critério para "detecção confirmada ≤ a da etapa 0 `combs` (15:37)"; ou
  - (b) manter o critério e tratar a sensibilidade dos detectores dentro do regime como tarefa separada (backlog 7). Isso muda a decisão e exige aprovação; **nenhum limiar, peso ou gate foi alterado**.
- **Duas observações para o futuro, sem mudar a Opção A:**
  - **Fontes diferentes de escala** (confirmado no código): Z-Score e EWMA usam média e desvio **depois** da limpeza IQR (`TagProfileStatisticsCalculator`). Mediana e MAD e Persistência usam o histórico do regime **antes** da limpeza (comentário em `OperationalRegimeBaselineService.Resolve`). Por isso o Z satura (escala 27) enquanto o MAD não (escala 35). Isso já acontece hoje com o regime de uma tag; mudar altera a decisão e fica fora deste plano.
  - **"B-01 sozinha" não é homogêneo** [hipótese]: a TAG29 no regime 1 tem mediana ~197 em 11/11 12:55–14:25 e ~152 no resto das 24 h. Pode faltar uma dimensão (demanda ou válvula), o que a Opção A suportaria como 4º componente. Investigar só se a RC-0 ou a RC-11 mostrarem que importa.

### 5.6.2 Decisão (12/11/2026): opção (a), atraso de 3 minutos aceito como custo conhecido

**Novo critério da RC-11, item 4:** TAG29 com **detecção confirmada até 15:37** no preset 6 (antes: até 15:34). O primeiro alarme continua com meta ≤ 15:32 (§3.1).

**Justificativa:**
- **Baseline mais correto.** O atraso não é defeito da seleção de regime. Ele vem de comparar a TAG29 com a operação normal da B-01 sozinha, em vez de um baseline global que mistura parada, sozinha e paralelo (§5.6.1, causa 5).
- **Menos alarmes no preset 6.** Em `combs`, contra o regime recomendado atual (`rec`), o total de alarmes cai 53 % (223 → 104 minutos-tag) e os falsos fora da falha caem de 27 para 20 (§5.3).
- **Zero alarmes no failover** (B-01 parada, B-02 sozinha): 110 → 0 minutos-tag (§5.3).

**O que não muda:**
- Nenhum limiar, peso ou gate foi alterado.
- A opção (b) (sensibilidade dos detectores dentro do regime) e a heterogeneidade do regime "B-01 sozinha" viraram itens futuros do backlog (14 e 15), fora deste plano.
- Se a Opção A real ficar **depois de 15:37** na RC-11, vale a regra original: documentar a causa e parar antes da RC-12.

### 5.7 Resultado da RC-0 (13/11/2026): CSV com a noite anterior e equivalência da tupla pura

**Nível de evidência:** **confirmado no replay** (código de produção sobre dados do simulador, sem IF, multivariado nem latência; não é validação em planta). Nenhum código de runtime, configuração ou limiar foi alterado. Único arquivo versionado alterado: `tools/Cp300OfflineReplay/Compare-Replay.ps1` (execuções da RC-0 na referência, com aprovação; §6.3, RC-2).

**Entrada:** `dados/cp300_09a13nov.csv`, exportado pela equipe: 09/11 12:30 → 13/11 07:59, 43 tags, 5.474 minutos por tag. O arquivo de pedaços tem 1.978 pedaços, todos `ok`. Faltam 16 minutos por tag, sempre buracos de 1 minuto, que já existiam no CSV antigo.
- **Trecho comum com `cp300_10a11nov.csv`** (10/11 12:30 → 11/11 17:39): **idêntico** nas 27 tags em comum (confirmado por `diff` das linhas ordenadas).
- O CSV novo traz também TAG34–TAG40 e TAG69–TAG78. O gabarito (TAG60–TAG81) não entrou em nenhuma série nem em `--tags`/`--regime`.

**Séries derivadas:** `dados/cp300_09a13nov_derivado.csv` = entrada + 6 séries por minuto (5.474 minutos, nenhum incompleto), geradas por `rc0_derivar.py` (scratchpad da sessão, fora do repositório).
- **Atualização 16/11:** a exportação completa estendeu o CSV até 13/11 22:59 (6.372 minutos), e o derivado foi regerado com o mesmo script. O trecho até 13/11 07:59 é idêntico, e as execuções `rc0_*` dão o mesmo resultado (BACKLOG, tarefa 30, "Pendências"). Os números desta seção valem para o trecho até 07:59.
- `RB01`/`RB02`/`RB01S`/`RB02S` seguem as **mesmas regras** de §5.1. Rodado sobre o CSV antigo, o script reproduz **byte a byte** o `cp300_10a11nov_derivado.csv` da etapa 0 (descontadas as séries novas).
- `RT01S` = `10·map(TAG42) + map(TAG43) + 100·(TAG46 = 380)`, com `map` = `2→2; *→0` (a configuração alvo de §6.2). `RT02S` é o espelho, com TAG43 primeiro.

| Série | Valores e minutos |
|---|---|
| `RB01S` | 0: 1.128, 1: 1.094, 2: 2.053, 10: 600, 11: 599 |
| `RT01S` | 2: 1.128, 20: 1.094, 22: 2.053, 102: 600, 120: 599 |
| `RB02S` | 0: 1.094, 1: 1.128, 2: 2.053, 10: 599, 11: 600 |
| `RT02S` | 2: 1.094, 20: 1.128, 22: 2.053, 102: 599, 120: 600 |

Estados no arquivo: TAG42 ∈ {0: 1.724, 2: 3.746, 3: 4}; TAG43 ∈ {0: 1.688, 1: 1, 2: 3.781, 3: 4}; TAG46 ∈ {380: 1.199, 450: 4.275}.

#### 5.7.1 Tupla pura × `RB0xS`

- **Resultado (confirmado nos dados):** a tupla pura e `RB0xS` formam **a mesma partição** nos 5.474 minutos, para as duas bombas. A correspondência é uma bijeção: `RB 0 ↔ RT 2`, `1 ↔ 20`, `2 ↔ 22`, `10 ↔ 102` e `11 ↔ 120`.
- **Minutos diferentes:** **0**.
- **Ambas as bombas fora de 2:** não ocorre em nenhum minuto. A classe (0,0,·), que é onde a tupla pura e a "parada domina" se separariam, não aparece nos dados.
- **Transições:** os 9 minutos com um estado fora de {0, 2} (TAG42 ou TAG43 = 3, e uma vez TAG43 = 1) caem na mesma classe nos dois esquemas, por causa do `*→0`. São eles: 10/11 08:46, 15:24 e 17:21; 11/11 13:41 e 16:18; 12/11 07:32 e 20:47; 13/11 00:47 e 04:47.
- **Decisão de §6.2 confirmada:** tupla pura na primeira versão, com o mapa da configuração alvo. Nenhum ajuste de mapa é necessário.
- **Na RC-11:** como as classes são as mesmas, a lista de "minutos diferentes" pedida no item 2 é vazia.

#### 5.7.2 Execuções

12 execuções, uma para cada cenário de §5.2 (preset 1, madrugada e preset 6) com cada configuração (`sem`, `rec`, `comb` e `combs`). Os argumentos são os mesmos de §5.2, trocando só a entrada por `--entrada dados/cp300_09a13nov_derivado.csv`. Saídas em `dados/rc0_<cenário>_<config>.csv` e `.log`.

**Conferência:** 12 de 12 execuções com código 0, 0 erros e 0 divergências.

**Referência da RC-2:** `rec` e `combs` dos três cenários entraram em `dados/rc2_referencia/` (§6.3, RC-2). Eles se chamam `rc0_<cenário>_<config>` e têm o mesmo SHA-256 das saídas desta seção.

- **Preset 1:** as 4 saídas são **idênticas byte a byte** às `e0_preset1_*` (CSV por SHA-256; log linha a linha, fora `Saida:`). Era o esperado: o treino e as janelas começam em 10/11 12:55, e esse trecho é igual nos dois CSVs.
- **Preset 6:** as saídas são iguais às `e0_preset6_*`, **mais o minuto 17:40**. O CSV antigo terminava em 17:39, e o replay vai até 17:40 inclusive. São 13 leituras a mais e nenhuma linha removida ou alterada. Às 17:40 não há alarme, e as anomalias são as mesmas: 325 / 223 / 144 / 104.
  - Por isso, as metas de §5.3 do preset 1 e do preset 6 **não mudam**, inclusive a TAG29 às 15:32.
- **Madrugada:** muda. O treino [10/11 00:00, 11/11 00:00) e as janelas móveis agora contêm a noite de 10/11.

Madrugada (11/11 00:00 → 05:30), em minutos-tag com alarme. A contagem é a mesma de §5.3 e reproduz exatamente os números da etapa 0. Entre parênteses, os minutos com `origem_baseline = Global`.

| Config | B-01 (TAG27/29/31): etapa 0 → RC-0 | B-02 (TAG28/30/32): etapa 0 → RC-0 | Total: etapa 0 → RC-0 |
|---|---|---|---|
| `sem` | 566 (566) → 716 (716) | 152 → 172 | 1.282 → 1.437 |
| `rec` (hoje) | 566 (566) → 716 (716) | 10 → 184 | 660 → 944 |
| `comb` | 6 → **0** | 130 → 14 | 220 → 58 |
| `combs` | 82 (79) → **30 (9)** | 32 (30) → **0** | 198 → **74** |

#### 5.7.3 Aceite

| Critério | Resultado |
|---|---|
| B-01 de madrugada em `combs` ≤ 30 minutos-tag | ✅ **30**, exatamente no limite |
| … **sem** `origem_baseline = Global` por falta de histórico noturno | ⚠️ **Parcial.** O fallback cai de 79 para **9** na B-01 e de 30 para **0** na B-02, mas não some |
| Tupla pura = `RB0xS` em todos os minutos, ou lista de diferenças + decisão | ✅ 0 minutos diferentes (§5.7.1) |

**Os 9 fallbacks** (TAG27, TAG29 e TAG31 às 00:43, 00:44 e 00:45; os três minutos com alarme):
- **Causa (confirmado no replay, no código e na contagem):** às 00:43 a B-01 para, e o estado passa a `RB01S = 10` (B-01 parada com set-point 380). Nas janelas [t − 24 h, t) dessa classe havia 27, 28 e 29 pontos às 00:43, 00:44 e 00:45. O mínimo é `MinimoAmostrasPorRegime = 30` (padrão em `Models/TagRegimeOperationalIa.cs`, verificado em `OperationalRegimeHistoryResolver`). Às 00:46 a classe chega a 30 pontos, e o regime volta a ser aplicado.
- **Por que há poucos pontos mesmo com a noite anterior:** as bombas se alternam de uma noite para outra.
  - Na noite de 10/11, a B-01 ficou parada com 380 só em 00:01–00:33 (33 min) e em 04:34–05:00 (27 min); no resto da noite operou sozinha (00:34–04:33, 240 min).
  - Na noite de 11/11, ela opera sozinha até 00:42 e fica parada de 00:43 a 04:42.
  - Às 00:43 de 11/11, o bloco de 00:01–00:33 do dia anterior já saiu da janela de 24 h, e sobram os 27 minutos de 04:34–05:00.
- **Leitura:** é o mesmo mecanismo de §5.4 item 3 (classe rara abaixo do mínimo, P08). A causa agora é a alternância das bombas com a janela móvel de 24 h, não o início do arquivo. **Não depende** de tupla pura × `RB0xS`, que dão as mesmas classes.
- **Na B-02**, os mesmos 3 minutos também caem no global (classe `RB02S = 11` com 27–29 pontos), mas sem alarme.

**Os outros 21 alarmes da B-01 em `combs`** (TAG27 9, TAG29 1 e TAG31 11, entre 00:01 e 00:19) têm **regime aplicado**, na classe 11 (B-01 sozinha com 380):
- **Fatos (confirmado no replay):**
  - Às 00:01 o set-point cai de 450 para 380, com a B-01 já operando sozinha.
  - A TAG31 fica em 349–355 de 00:02 a 00:20 e acomoda até ~341 em 00:35.
  - O baseline da classe 11 é 341,1 ± 3,8. Ele vem quase todo de 10/11 00:34–04:33, quando a B-01 partiu **de parada** já no patamar baixo (339–346).
  - A TAG27 mostra o mesmo padrão: 150–161 contra 143 ± 5.
- **[Hipótese] Causa:** a acomodação depois da troca de set-point não está representada no histórico da classe, e o desvio do regime é estreito, como em §5.6.1.
- **Em `comb`** (sem o set-point), a B-01 tem 0 alarmes na madrugada.
- **Não investigado além disso.**

**Decisão (13/11/2026, responsável): RC-0 concluída com ressalva.**
- Os 9 fallbacks ficam registrados como efeito conhecido da janela móvel de 24 h com alternância das bombas.
- Contar de novo na RC-11 (item 3, `origem_baseline = Global`).
- Nenhum limiar foi alterado, inclusive `MinimoAmostrasPorRegime`.
- [Hipótese] A referência treinada por período e por regime (PROP §4) não dependeria da janela de 24 h e deve eliminar esse caso. Fica fora deste plano (§6.4).

#### 5.7.4 Observações (não mudam o desenho da Opção A)

- **`comb` × `combs` com a noite anterior.** Na madrugada, `comb` passa a ter menos alarmes que `combs` (58 contra 74; B-01 0 contra 30; B-02 14 contra 0).
  - O set-point continua necessário para a B-02 (failover do preset 6: 40 → 0; madrugada: 14 → 0).
  - Mas ele cria classes noturnas menores e baselines mais estreitos para a B-01.
  - A decisão dos 3 componentes (§5.5) fica como está; a RC-11 mede de novo.
- **TAG24 ← TAG46:** o fallback de 00:01–00:30 da primeira noite (§5.4 item 3, P05) também some com a noite anterior. Em `rec`, `comb` e `combs`, a TAG24 cai de 30 para 1 alarme.
- **`rec` (o regime de hoje) piora com 48 h:** B-01 566 → 716 e B-02 10 → 184 (TAG32 00:44–04:35, regime aplicado). **Não investigado.**
  - Contra esse `rec`, o `combs` reduz os alarmes da madrugada em 92 % (944 → 74).
  - Os números da madrugada de §5.3 valem para o CSV de 10–11/11; com a noite anterior, valem os desta seção.

---

## 6. Plano de implementação (Opção A com três componentes)

**Data:** 12/11/2026. **Situação:** plano; **nada implementado e nada aprovado.** Cada tarefa exige aprovação explícita antes de começar (`CLAUDE.md`).
**Escopo:** o regime de cada tag de bomba passa a ser uma tupla de **3 componentes** (estado da própria bomba, estado da outra bomba e TAG46), com mapa de estados opcional por componente (§5.5). Entram também a busca do resolver com dois ponteiros e a regressão byte a byte com a chave desligada.

**Pontos conferidos nesta sessão (confirmado no código):**
- `OperationalRegimeHistoryResolver.Resolve` chama `FindCausalRegimePoint` uma vez por ponto da tag analisada, e cada chamada percorre a série de regime desde o índice 0.
- `OperationalRegimeBaselineProvider.Resolve` lê **uma** linha de `TagsRegimesOperacionaisIa` e faz **uma** consulta `BuscarHistoricoPorPeriodo`. Ainda **não** recusa TAG60–TAG81 (o item 11 do backlog não foi implementado).
- `AddOperationalRegimeServices` registra resolver, service e provider como `Scoped`, sem opções próprias. As opções de detecção vêm da seção `AnomalyDetection`.
- **Não há migration automática** no startup da API (`Database.Migrate` não é chamado em nenhum lugar). O replay usa `EnsureCreatedAsync` no SQLite em memória, então uma tabela nova aparece lá sem migration.
- O replay grava as colunas fixas de `Cp300Replay.Colunas`, que terminam em `valor_regime` e `motivo_baseline`.
- `ReplayDiagnosticJsonlExporter` serializa com `JsonIgnoreCondition.Never` (um campo novo nulo aparece no JSON).

### 6.1 A chave

- **Nome proposto:** `AnomalyDetection:RegimeCombinado:Habilitado`, padrão **`false`**, numa classe de opções nova. Não muda `AnomalyDetectionOptions` nem o `appsettings.json`: o padrão vem do código.
- **Com a chave desligada:**
  - o provider **não lê** a tabela de componentes e **ignora** `MapaEstados`;
  - o resolver segue pelo caminho atual (um componente, tolerância numérica);
  - `RegimeKey` fica nulo e **não aparece** em JSON, log nem CSV;
  - a ferramenta de replay recusa `+` e mapa, e não grava a coluna `chave_regime`.
  - **Exigência:** saídas do replay idênticas byte a byte às atuais (tarefa RC-2).
- **Com a chave ligada**, só usa regime combinado a tag que tiver componentes cadastrados; as demais seguem iguais.
- **Rollback:** desligar a chave (volta ao comportamento atual sem tocar no banco) ou `Ativo = false` por tag (volta ao baseline global daquela tag).

### 6.2 Decisões de projeto (fechadas na RC-4, 13/11/2026)

| Decisão | Opções | Recomendação |
|---|---|---|
| Onde fica o componente 1 | (a) `TagRegime` atual + coluna nova `MapaEstados` (nula) na tabela atual; a tabela filha guarda só os componentes 2..N. (b) Tabela filha com os componentes 1..N, e `TagRegime` tem de bater com o componente 1 | **(a)**: a linha atual continua válida sozinha, sem duplicar o componente 1 |
| Tupla pura × "parada domina" | Tupla pura: (0,0,·) e (0,2,·) são classes diferentes. Com dominância, "própria parada" ignora os outros componentes, como o `RB01` da etapa 0 | **Tupla pura** na primeira versão. Nos dados de 10–11/11 a B-01 parada sempre teve a B-02 em 2 (§1.2), então deve dar o mesmo resultado; **conferir na RC-0**. **Conferido na RC-0 (13/11/2026):** mesma partição que `RB0xS` nos 5.474 minutos de 09–13/11, 0 minutos diferentes (§5.7.1) |
| Valor fora do mapa, sem `*` | (a) passa sem mudar; (b) ponto descartado | **(a)**, e o relatório de cobertura do replay lista esses valores |
| Comparação com mapa | Mapear e comparar exato × comparar com `ToleranciaEstado` | Mapear (a entrada do mapa casa com `ToleranciaEstado`) e comparar exato. **Ajustada na RC-6 (13/11/2026):** exato só com os dois lados mapeados; com algum lado fora do mapa, `ToleranciaEstado` (decisão 2 abaixo) |
| Lag e tolerância de alinhamento | Por componente × da configuração | **Da configuração** (os mesmos para os 3 componentes); por componente só se a RC-0 mostrar necessidade. **Aprovada na RC-6 (13/11/2026)** (decisão 1 abaixo) |
| Formato da chave | `TAG42=2\|TAG43=0\|TAG46=380`: valores **mapeados**, `InvariantCulture`, na ordem dos componentes | Esse; é a futura chave dos perfis por regime (PROP §4-A) |

**Fechamento (13/11/2026, RC-4):**
- **Aprovadas pela responsável:** componente 1 = opção (a) (`TagRegime` atual + coluna nula `MapaEstados`; tabela filha só com os componentes 2..N, entra na RC-5); **tupla pura** na primeira versão, com o mapa configurável por componente para corrigir se a RC-0 mostrar diferença (a RC-0, feita em 13/11/2026, não mostrou diferença: §5.7.1); valor fora do mapa e sem `*` **passa sem mudança** e entra no relatório de cobertura (RC-10).
- **Adotadas conforme a recomendação na implementação da RC-4 e aprovadas pela responsável em 13/11/2026, depois da entrega:** comparação = mapear com `ToleranciaEstado` e comparar exato; formato da chave `TAG42=2|TAG43=0|TAG46=380`.
- **Decisões da RC-6 (13/11/2026, responsável):**
  1. **Aprovado:** `LagMinutos` e `ToleranciaAlinhamentoMinutos` da configuração valem para **todos** os componentes (recomendação da tabela acima). É também o que o modelo da RC-5 permite (a tabela de componentes não tem lag nem tolerância de alinhamento).
  2. **Valor fora do mapa e sem `*`:** passa sem mudança (como antes) e é comparado com `|Δ| ≤ ToleranciaEstado`, **igual a um componente sem mapa** (não exato). Isso ajusta a linha "Comparação com mapa" da tabela: a comparação exata vale só quando **os dois lados** foram mapeados (entrada ou `*`); se **algum** lado ficou fora do mapa, vale a tolerância (no caso misto, o valor mapeado de um lado contra a leitura do outro).

**Configuração alvo das bombas** (cadastrada só na RC-12):

| TagName | Componente 1 (mapa) | Componente 2 (mapa) | Componente 3 (mapa) |
|---|---|---|---|
| TAG27, TAG29, TAG31 | TAG42 (`2→2; *→0`) | TAG43 (`2→2; *→0`) | TAG46 (`380→380; *→450`) |
| TAG28, TAG30, TAG32 | TAG43 (`2→2; *→0`) | TAG42 (`2→2; *→0`) | TAG46 (`380→380; *→450`) |

### 6.3 Tarefas, em ordem

Coluna "muda comportamento":
- **não**: só documento, análise, teste ou ferramenta offline;
- **não (provado)**: código de runtime que tem de dar resultado idêntico, garantido por teste de equivalência e pela regressão da RC-2;
- **só com a chave**: código novo que só age com `RegimeCombinado:Habilitado = true` (padrão `false`);
- **sim**: ativação, só na última tarefa.

| # | Tarefa | Depende de | Muda comportamento |
|---|---|---|---|
| RC-0 | CSV de 48 h e equivalência da tupla (dados) — **concluída com ressalva em 13/11/2026 (§5.7)** | — | não |
| RC-1 | Análise do atraso da TAG29 com as saídas da etapa 0 — **concluída em 12/11/2026 (§5.6.1)** | — | não |
| RC-2 | Referência congelada e regressão byte a byte — **concluída em 12/11/2026** | — | não |
| RC-3 | Resolver com dois ponteiros — **concluída em 13/11/2026** | RC-2 | não (provado) |
| RC-4 | Chave, mapa de estados e chave de regime (classes isoladas) — **concluída em 13/11/2026** | RC-0 | não |
| RC-5 | Modelo `TagRegimeComponenteIa` + migration — **concluída em 13/11/2026** | RC-4 | não |
| RC-6 | Resolver com N componentes — **concluída em 13/11/2026** | RC-3, RC-4 | não (provado) |
| RC-7 | Bloqueio de rótulos por cliente (backlog 11) — **concluída em 13/11/2026** | — | não (lista vazia por padrão) |
| RC-8 | Service e provider com componentes, atrás da chave — **concluída em 13/11/2026** | RC-5, RC-6, RC-7 | só com a chave |
| RC-9 | `RegimeKey` no diagnóstico e no log — **concluída em 13/11/2026** | RC-8 | só com a chave (observabilidade) |
| RC-10 | Replay com regime combinado — **concluída em 13/11/2026** | RC-8, RC-9 | não (ferramenta) |
| RC-11 | Equivalência com a etapa 0, critério da TAG29 e custo — **aprovada com ressalvas em 16/11/2026 (§7); decisão: 3 componentes (§7.9)** | RC-0, RC-1, RC-10 | não |
| RC-12 | Ativação no ambiente de teste do PK2 — **não aprovada; depois das tarefas 6 e 27, em sessão acompanhada, junto com o `HistoricoCausal` (§7.9)** | RC-11 + tarefas 6 e 27 + aprovação | **sim** |

RC-0, RC-1, RC-2 e RC-7 são independentes entre si. RC-3 pode começar logo depois da RC-2.

#### RC-0. CSV de 48 h e equivalência da tupla (dados, sem código)
- **Objetivo:**
  1. Exportar um CSV com **uma noite anterior** (≥ 48 h, cobrindo os presets 1 e 6) e repetir a etapa 0 (`rec` × `combs`), para eliminar o artefato do fallback da primeira noite (§5.4 item 3, §5.5).
  2. No mesmo script fora do repositório, gerar a série da **tupla pura** (`10·map(TAG42) + map(TAG43) + 100·(TAG46 = 380)`, e o espelho para a B-02) e comparar minuto a minuto com `RB01S`/`RB02S`. Isso fecha a decisão "tupla pura × parada domina" (§6.2).
- **Arquivos:** nenhum do repositório. Exportação com `tools/Cp300Export/Export-Cp300Historico.ps1`, feita pela equipe **com autorização** (acessa o Bridge). Script no scratchpad, saídas em `dados/`. Resultado registrado como §5.7 deste documento.
- **Resultado (13/11/2026): concluída com ressalva** (§5.7).
  - CSV `dados/cp300_09a13nov.csv` (09/11 12:30 → 13/11 07:59).
  - Tupla pura = `RB0xS` em todos os minutos.
  - B-01 de madrugada em `combs` = 30 (meta ≤ 30). Restam 9 minutos-tag em fallback para o global (00:43–00:45), por causa da alternância das bombas entre as noites; aceitos como ressalva pela responsável.
  - Execuções incluídas na referência da RC-2.
- **Aceite:**
  - B-01 de madrugada em `combs` ≤ 30 minutos-tag, **sem** `origem_baseline = Global` por falta de histórico noturno;
  - a tupla pura classifica igual a `RB0xS` em todos os minutos, ou existe a lista dos minutos diferentes e a decisão tomada.
- **Muda comportamento:** não.

#### RC-1. Análise do atraso da detecção confirmada da TAG29 (sem código)
- **Objetivo:** responder os itens 2 e 3 de §5.6 **antes** de mexer no código, com as saídas que já existem (`dados/e0_preset6_{rec,comb,combs}.csv`). O replay já grava, por detector, `nota_detector`, `peso`, `contribuicao`, `media`, `desvio` e `pontos_historico`.
  - Abrir a contribuição de cada detector às 15:32–15:35 nos três casos.
  - Verificar por que Persistência e Mudança de patamar não sobem num desvio sustentado de ~+85.
  - Marcar a hipótese "o baseline do regime, mais estreito, satura os detectores de nível, e a nota passa a depender dos detectores de dinâmica" como confirmada ou descartada.
- **Arquivos:** só leitura dos CSVs e dos detectores em `src/IAApi.Engine/Detection/`. Resultado no fim de §5.6.
- **Aceite:** tabela por detector e minuto (nota, peso, contribuição) para `rec` × `combs`, com a conclusão marcada como **confirmado no replay** ou **hipótese**. Nenhum limiar, peso ou gate alterado.
- **Muda comportamento:** não.

#### RC-2. Referência congelada e regressão byte a byte
- **Objetivo:** ter, antes de qualquer mudança de runtime, uma forma repetível de provar "idêntico ao atual".
  1. **Referência com dados do simulador (fora do Git):** com o código atual, rodar os replays `sem` e `rec` do preset 1, da madrugada e do preset 6 (comandos de §5.2), mais os da RC-0. Guardar num manifesto os comandos e o SHA-256 de cada `.csv`.
  2. **Script de comparação** (novo, `tools/Cp300OfflineReplay/Compare-Replay.ps1`): roda os mesmos comandos e compara os `.csv` **byte a byte** (hash) e os `.log` linha a linha, ignorando só linhas de tempo de execução, se existirem (verificar).
  3. **Teste automatizado, sem dados industriais:** em `IAApi.Tests/Cp300Replay/Cp300OfflineReplayTests.cs`, um teste golden que roda o replay sobre um CSV sintético pequeno (bomba, outra bomba e set-point) **com uma configuração `--regime` simples** e compara a saída com um arquivo de referência versionado.
- **Arquivos:** `tools/Cp300OfflineReplay/Compare-Replay.ps1` (novo), `IAApi.Tests/Cp300Replay/Cp300OfflineReplayTests.cs`, `IAApi.Tests/Cp300Replay/Golden/` (novo). O manifesto e as saídas reais ficam em `dados/` (não versionado).
- **Aceite:** o script rodado duas vezes no código atual dá 0 diferenças; o teste golden passa; a suíte completa continua verde.
- **Muda comportamento:** não.
- **Resultado (12/11/2026, commit `e617d71`, sem mudança de runtime):**
  - **Referência:** `Compare-Replay.ps1 -Gerar` rodou as 6 execuções `sem`/`rec` de §5.2 sobre `dados/cp300_10a11nov_derivado.csv` e gravou `dados/rc2_referencia/manifesto.json` (comandos, SHA-256 da entrada, do `appsettings.json` e de cada `.csv`) com cópia dos `.csv`/`.log`. Os 6 `.csv` têm o mesmo SHA-256 dos `e0_*_{sem,rec}.csv` e os logs são iguais linha a linha (fora `Saida:`).
  - **Linhas ignoradas no log:** só `Saida: <caminho absoluto>`. Conferido no código: o replay não grava hora de execução nem duração.
  - **Duas rodadas** (`dados/rc2_rodadas/rodada1` e `rodada2`): **0 diferenças** nas 6 execuções (CSV e log).
  - **Golden:** `Golden_BombasComRegime_SaidaIdenticaAReferencia` (B-01 TAG29/TAG42, B-02 TAG30/TAG43, set-point TAG46; `--regime TAG29=TAG42, TAG30=TAG43`; pico de +100 na TAG29 por 5 min → 5 alarmes) compara a saída inteira com `IAApi.Tests/Cp300Replay/Golden/replay_bombas_regime.csv`, normalizando só fim de linha e BOM. Regravar de propósito: `IAAPI_ATUALIZAR_GOLDEN=1` (o teste grava e falha).
  - **Testes executados:** só os da ferramenta (`Cp300OfflineReplayTests` + `Cp300PlacarTests`): 32/32. **A suíte completa não foi rodada** nesta tarefa.
  - ~~**Pendente:** incluir as execuções da RC-0 no manifesto quando o CSV de 48 h existir (`-Gerar -Sobrescrever`, ou um manifesto à parte).~~ Feito na RC-0 (abaixo).
  - **Uso nas tarefas seguintes:** `.\tools\Cp300OfflineReplay\Compare-Replay.ps1` (código 0 = 0 diferenças; ~6 min com as 12 execuções).
- **Execuções da RC-0 na referência (13/11/2026, com aprovação da responsável):**
  - **Mudança no script `Compare-Replay.ps1`:** o script agora aceita **uma entrada por execução**. O manifesto grava `entrada` e `entrada_sha256` em cada execução, e a comparação confere o SHA-256 de todas as entradas antes de rodar. Manifestos antigos, com uma entrada única no topo, continuam aceitos: testado com uma cópia no formato antigo, 0 diferenças.
  - **Execuções novas:** 6, `rc0_{preset1,madrugada,preset6}_{rec,combs}`, sobre `dados/cp300_09a13nov_derivado.csv` (§5.7).
  - **Pré-checagem:** antes de regenerar, uma comparação com a referência antiga no código atual (commit `d89eb0c`; única mudança local: o script) deu **0 diferenças** nas 6 execuções. A nova referência não grava nenhuma regressão.
  - **`-Gerar -Sobrescrever`:** `dados/rc2_referencia/manifesto.json` agora tem **12 execuções** (`tarefa = "RC-2 + RC-0"`). Os 6 `.csv` antigos têm o mesmo SHA-256 dos `e0_*_{sem,rec}`, e os 6 novos, o dos `rc0_*` avulsos.
  - **Comparação depois de regenerar** (`dados/rc2_rodadas/rc0_pos_gerar`): **0 diferenças em 12 execuções**, CSV e log.
  - **Achado no script, sem correção, fora da RC-0:** com entrada ausente ou alterada, a comparação para antes de rodar, mas sai com código **1**, não com o 2 documentado. Com `$ErrorActionPreference = 'Stop'`, o `Write-Error` encerra o script antes do `exit 2`. O comportamento já existia antes desta mudança.

#### RC-3. Resolver com dois ponteiros
- **Objetivo:** dentro do laço, trocar a busca linear de `FindCausalRegimePoint` por um ponteiro que só avança. O alinhamento cai de ≈ n²/2 para O(n + m) comparações, **com o mesmo resultado**.
  - A lista da tag analisada já está ordenada e o `LagMinutos` é fixo, então os instantes esperados são crescentes e o ponteiro da série de regime nunca volta.
  - Manter exatamente a regra atual: o candidato é o **último** ponto com `DataHora ≤ esperado` (com timestamps repetidos, o último na ordem do `OrderBy`, que é estável), seguido dos mesmos testes de idade (`< 0` e `> tolerância`).
  - O ponto atual (`currentTimestamp − Lag`) continua com busca própria (linear, ou binária com a mesma regra), porque pode estar fora da ordem do laço.
- **Arquivos:** `Services/AnomalyDetection/OperationalRegimeHistoryResolver.cs`; `IAApi.Tests/Services/AnomalyDetection/OperationalRegimeHistoryResolverTests.cs`.
- **Aceite:**
  - teste de equivalência com a implementação linear atual, copiada para o teste como oráculo. Séries aleatórias com semente fixa, timestamps repetidos, buracos maiores que a tolerância, tolerância 0, lag > 0, entrada fora de ordem e pontos inválidos. Mesmos `Applied`, `Reason` e contagens, e **mesma lista** de pontos selecionados;
  - RC-2 com 0 diferenças;
  - custo medido antes/depois: tempo do replay do preset 6 e, numa sessão autorizada, `PERF_DIAG` da etapa `Preparation.RegimeBaseline`. Só registrar o número; a meta é "não piora".
- **Muda comportamento:** não (provado pelos aceites acima). Por isso fica sem chave. Se a equivalência falhar, a tarefa não é entregue.
- **Resultado (13/11/2026, sem mudança de comportamento):**
  - **Código:** em `OperationalRegimeHistoryResolver.Resolve`, o laço do histórico usa `regimeCursor` (quantidade de pontos de regime com `DataHora ≤ esperado`), que só avança; o candidato é `regimeOrdered[regimeCursor − 1]`, o mesmo da busca linear, inclusive com timestamps repetidos. Os testes de idade (`< 0` e `> tolerância`) foram para o helper `AcceptWithinTolerance`, usado pelos dois caminhos. O ponto atual (`currentTimestamp − Lag`) continua com a busca linear `FindCausalRegimePoint`. Assinatura, mensagens e contrato não mudaram.
  - **Equivalência** (`OperationalRegimeHistoryResolverTests`): a implementação linear anterior (commit `b8f7eab`) foi copiada para o teste como oráculo (`LinearOracle`). `Resolve_TwoPointerSearch_MatchesLinearOracle_OnRandomSeries`: 3000 cenários com semente fixa (1–3000), com lag 0–5, tolerância 0–5, `ToleranciaEstado` 0/0,001/0,6, timestamps repetidos, buracos de 6–24 min, passos fora da grade de minutos, `DateTimeKind` misto, entrada embaralhada e pontos inválidos (NaN, infinito, `DataHora` padrão, nulo). Compara `Applied`, `Reason`, `CurrentRegimeValue`, as três contagens e a lista selecionada **por referência e na ordem**. O teste também exige cobertura mínima (> 300 casos aplicados, não aplicados, com pontos sem alinhamento e com timestamps repetidos). `..._WithRepeatedTimestamps` (5 combinações de lag/tolerância): valores diferentes no mesmo instante, alvo em ordem inversa, 16 instantes atuais.
  - **Sensibilidade do teste:** trocar `<=` por `<` no ponteiro (mutação temporária, desfeita) fez 9 dos 11 testes do resolver falharem.
  - **Executado:** `dotnet test -c Release`, filtro `OperationalRegime|Cp300|PredictionServiceDeadbandWiring|PredictionHistoryReuse|IntelligenceLabBehaviorBaselineEndToEnd`: **128/128** (122 da RC-7 + 6 novos). `Compare-Replay.ps1 -Configuracao Release`: **0 diferenças** em 6 execuções (`dados/rc2_rodadas/20261113_115220`). **A suíte completa não foi rodada.**
  - **Custo** (replay pelo `Compare-Replay.ps1 -SemBuild -Somente`, Release, tempo total do processo, 2 rodadas): `preset6_rec` 17,7 / 17,7 s antes → 16,3 / 17,8 s depois; `preset6_sem` 32,8 (1ª rodada, aquecimento) / 15,3 s → 18,6 / 15,8 s. Diferença dentro do ruído: neste volume o resolver não domina o tempo do replay. Meta "não piora" atendida. `PERF_DIAG` de `Preparation.RegimeBaseline` **não medido** (exige sessão autorizada com a API).

#### RC-4. Chave, mapa de estados e chave de regime (classes isoladas)
- **Objetivo:**
  1. Fechar as decisões de §6.2 com os resultados da RC-0.
  2. Criar `RegimeCombinadoOptions` (`Habilitado = false`) e registrá-la em `AddAnomalyDetectionConfiguration` a partir de `AnomalyDetection:RegimeCombinado`, **sem** mexer no `appsettings.json`.
  3. Criar `OperationalRegimeStateMap`: parse e aplicação do mapa, em sintaxe ASCII (`2:2;*:0`), com erro para sintaxe inválida, valores não finitos e entradas repetidas.
  4. Criar `OperationalRegimeKey`: monta `TAG42=2|TAG43=0|TAG46=380` com `InvariantCulture`.
- **Arquivos:** novos `Services/AnomalyDetection/RegimeCombinadoOptions.cs`, `OperationalRegimeStateMap.cs` e `OperationalRegimeKey.cs`; `Services/AnomalyDetection/DependencyInjection/AnomalyDetectionServiceCollectionExtensions.cs`; testes novos em `IAApi.Tests/Services/AnomalyDetection/`.
- **Aceite:** testes do parse (válido, inválido, `*`, tolerância), da chave (cultura pt-BR × invariante, ordem) e das opções (padrão `false`, leitura da seção). Nada chama essas classes ainda; RC-2 com 0 diferenças.
- **Muda comportamento:** não.
- **Resultado (13/11/2026, sem mudança de comportamento):**
  - **Decisões de §6.2:** fechadas (ver "Fechamento" em §6.2); comparação e formato da chave aprovados em 13/11/2026, depois da entrega. Feita antes da RC-0, por decisão da responsável; a tupla pura fica sujeita à conferência da RC-0, com o mapa como ajuste. **Conferida na RC-0 (13/11/2026): sem diferença, sem ajuste de mapa (§5.7.1).**
  - **`RegimeCombinadoOptions`** (novo): seção `AnomalyDetection:RegimeCombinado`, `Habilitado = false` por padrão no código; registrada em `AddAnomalyDetectionConfiguration`. O `appsettings.json` não mudou (há teste que confere que ele não tem a seção). Nada lê a opção ainda (RC-8).
  - **`OperationalRegimeStateMap`** (novo): `Parse`/`TryParse` da sintaxe `chave:valor;…;*:valor`, `InvariantCulture`, sem separador de milhar (`2,5` é erro). Erro para texto vazio, entrada vazia (inclusive `;` no fim), forma inválida, número inválido ou não finito (`NaN`, `Infinity`, `1e400`), valor `*`, chave repetida (numericamente: `2` e `2.0`) e `*` repetido. `Apply(valor, ToleranciaEstado)`: casa com a **primeira** entrada numérica, na ordem escrita, com `|valor − chave| ≤ tolerância`; senão o `*`; senão `OutOfMap` com o valor sem mudança (status exposto para o relatório da RC-10). Leitura não finita = `OutOfMap`; tolerância negativa ou não finita = exceção. `ToString()` dá a forma canônica.
  - **`OperationalRegimeKey`** (novo): `Build(componentes)` ⇒ `TAG42=2|TAG43=0|TAG46=380`, na ordem dos componentes, valores com `"R"` e `InvariantCulture`, `-0` ⇒ `0`, tag sem espaços nas pontas. Erro para lista vazia, tag vazia, tag com `|` ou `=`, tag repetida (sem diferenciar caixa) e valor não finito.
  - **Testes** (`IAApi.Tests/Services/AnomalyDetection/RegimeCombinadoClassesTests.cs`, 65): opções (padrão `false`, leitura da seção, seção ausente, sem efeito nas outras opções, `appsettings.json` sem a seção); parse válido e 25 inválidos; independência da cultura pt-BR; aplicação com tolerância, curinga, fora do mapa, ordem de prioridade, não finitos; chave (formato do plano, ordem B-01 × B-02, pt-BR = invariante, `-0`, erros) e a configuração alvo das bombas de ponta a ponta (mapa + chave).
  - **Executado:** `dotnet test -c Release` com filtro `OperationalRegime|RegimeCombinado|Cp300|PredictionServiceDeadbandWiring|PredictionHistoryReuse|IntelligenceLabBehaviorBaselineEndToEnd|AnomalyDetectionOptions|DependencyInjection`: **205/205**. Sem avisos de compilação nos arquivos novos. `Compare-Replay.ps1 -Configuracao Release`: **0 diferenças** em 6 execuções (`dados/rc2_rodadas/20261113_120512`). **A suíte completa não foi rodada.**

#### RC-5. Modelo e migration
- **Objetivo:** entidade `TagRegimeComponenteIa` (`Id`, `ConfiguracaoId`, `Ordem` ≥ 2, `TagRegime`, `MapaEstados` nulo, `ToleranciaEstado`), relação com `TagRegimeOperacionalIa`, índice único (`ConfiguracaoId`, `Ordem`) e, se a opção (a) de §6.2 for a escolhida, coluna nula `MapaEstados` na tabela atual. O índice único atual (`ClienteId`, `TagName`) não muda.
- **Arquivos:** `Models/TagRegimeOperationalIa.cs` (ou um arquivo novo para a entidade filha), `Data/AppDbContext.cs : OnModelCreating`, migration nova em `Migrations/` e `AppDbContextModelSnapshot.cs`.
- **Aceite:**
  - migration aplicada (`Up`) e revertida (`Down`) num SQLite vazio de teste;
  - testes atuais do provider, service e resolver passam sem mudança;
  - RC-2 com 0 diferenças (o replay cria a tabela vazia via `EnsureCreated`);
  - **não aplicar** no banco do PK2 (isso é a RC-12).
- **Muda comportamento:** não (tabela vazia, nada lê).
- **Resultado (13/11/2026, sem mudança de comportamento):**
  - **Modelo:** `Models/TagRegimeComponenteIa.cs` (novo): `Id`, `ConfiguracaoId`, `Ordem`, `TagRegime`, `MapaEstados` (nulo), `ToleranciaEstado` (padrão 0,001). `TagRegimeOperacionalIa` ganhou `MapaEstados` (`string?`, nulo; opção (a) de §6.2). Sem propriedades de navegação (nenhuma consulta existente muda).
  - **`AppDbContext`:** `DbSet` `TagsRegimesComponentesIa`; FK `ConfiguracaoId` → `TagsRegimesOperacionaisIa.Id` com `Cascade`; índice único (`ConfiguracaoId`, `Ordem`); `CHECK "Ordem" >= 2` (`CK_TagsRegimesComponentesIa_Ordem`). Índice (`ClienteId`, `TagName`) sem mudança.
  - **Migration:** `Migrations/20261113160248_RC5_AddTagRegimeComponente` (gerada por `dotnet ef migrations add`, que não abre conexão; antes, `has-pending-model-changes` confirmou o snapshot em dia, então ela contém só a RC-5) + `AppDbContextModelSnapshot.cs`. `Up`: `AddColumn MapaEstados` + `CreateTable` + índice. `Down`: `DropTable` + `DropColumn` (no SQLite, recriação da tabela com cópia dos dados).
  - **Não aplicada em nenhum banco real:** nem no `ia_config.db` local (SHA-256 e data do `.db` e do `-wal` iguais antes e depois) nem no PK2 (RC-12).
  - **Testes** (`IAApi.Tests/Services/AnomalyDetection/RegimeCombinadoMigrationTests.cs`, 7, só SQLite em memória): modelo sem mudanças pendentes em relação ao snapshot; RC-5 é a última migration, logo depois de `B325_AddRichBehaviorSnapshotIdentity`; `Migrate()` da cadeia inteira num banco vazio cria tabela, colunas, índices e aceita os componentes da configuração alvo (TAG43, TAG46); recusa `Ordem` 0 e 1, `Ordem` repetida e configuração inexistente; remover a configuração remove os componentes; `Down` até a migration anterior apaga a tabela e a coluna, mantém as 11 colunas e o índice antigos e a linha da configuração, e o `Up` seguinte volta com `MapaEstados` nulo; `EnsureCreated` (caminho do replay) cria a tabela vazia.
  - **Executado:** `dotnet test -c Release` com o filtro da RC-4 (`OperationalRegime|RegimeCombinado|Cp300|PredictionServiceDeadbandWiring|PredictionHistoryReuse|IntelligenceLabBehaviorBaselineEndToEnd|AnomalyDetectionOptions|DependencyInjection`): **212/212** (205 + 7). Sem avisos de compilação nos arquivos novos. `Compare-Replay.ps1 -Configuracao Release`: **0 diferenças** em 6 execuções (`dados/rc2_rodadas/20261113_130511`). **A suíte completa não foi rodada.**

#### RC-6. Resolver com N componentes
- **Objetivo:** nova sobrecarga `Resolve(configuração, componentes, histórico alvo, séries de regime, instante atual)`:
  - um ponteiro por componente (técnica da RC-3);
  - estado do ponto = tupla de valores **mapeados**; componente sem leitura na tolerância ⇒ ponto descartado (não conta como alinhado);
  - estado atual: todos os componentes precisam existir, senão "não aplicado" com motivo;
  - `OperationalRegimeHistoryResolution` ganha `CurrentRegimeKey` (nulo no caminho atual); `CurrentRegimeValue` continua sendo o componente 1;
  - **a assinatura atual não muda.** Ela só pode delegar à sobrecarga (com 1 componente sem mapa) se o teste de equivalência provar resultado igual.
- **Arquivos:** `Services/AnomalyDetection/OperationalRegimeHistoryResolver.cs`; `OperationalRegimeHistoryResolverTests.cs`.
- **Aceite (unitários de §3.2):**
  - tupla com 2 e com 3 componentes; mapa de estados;
  - componente sem leitura na tolerância ⇒ ponto descartado;
  - menos que `MinimoAmostrasPorRegime` ⇒ não aplicado;
  - 1 componente sem mapa pela sobrecarga = caminho atual (mesmo oráculo da RC-3);
  - num trecho sintético com a lógica das bombas, a tupla pura reproduz as classes esperadas;
  - RC-2 com 0 diferenças.
- **Muda comportamento:** não (provado). A sobrecarga só é chamada a partir da RC-8.
- **Resultado (13/11/2026, sem mudança de comportamento):**
  - **Código** (`OperationalRegimeHistoryResolver.cs`): sobrecarga `Resolve(configuração, componentes adicionais (TagRegimeComponenteIa, Ordem crescente ≥ 2), histórico alvo, séries de regime [componente 1, 2, …], instante atual)`. Componente 1 = `TagRegime` + `MapaEstados` + `ToleranciaEstado` da configuração (opção (a)).
    - um ponteiro por componente (técnica da RC-3); ponto do alvo só é alinhado se **todos** os componentes têm leitura causal na tolerância, senão é descartado (não conta em `AlignedSamples`);
    - estado atual: busca linear por componente; faltou um ⇒ "não aplicado" com a mensagem atual + ` Componente k (TAG).`;
    - componente com mapa: mapeia (entrada casa com a `ToleranciaEstado` do componente); os dois lados mapeados (entrada ou `*`) ⇒ compara exato; algum lado fora do mapa sem `*` (passa sem mudança) ⇒ `|Δ| ≤ ToleranciaEstado` (decisão 2 de §6.2). Sem mapa (nulo ou só espaços): `|Δ| ≤ ToleranciaEstado`, igual ao caminho atual; no código, "sem mapa" é tratado como "tudo fora do mapa", então é o mesmo teste;
    - `LagMinutos` e `ToleranciaAlinhamentoMinutos` da configuração para todos os componentes (decisão 1 de §6.2, aprovada);
    - `OperationalRegimeHistoryResolution.CurrentRegimeKey` (novo, `init`; parâmetro opcional no fim de `CreateApplied`/`CreateNotApplied`): preenchida pela sobrecarga quando o estado atual é determinado (`TAG42=2|TAG43=0|TAG46=380`, valores mapeados); **nula no caminho atual**. `CurrentRegimeValue` = leitura sem mapa do componente 1;
    - validações novas só na sobrecarga ("não aplicado" com motivo): Ordem < 2 ou não crescente, componente nulo, tag vazia ou com `|`/`=`, tag repetida (sem diferenciar caixa), `ToleranciaEstado` do componente inválida, `MapaEstados` com sintaxe inválida. Número de séries ≠ 1 + componentes ⇒ `ArgumentException` (erro do chamador);
    - as validações da configuração foram para `ValidateConfiguration`, usada pelas duas formas (mesmas mensagens, mesma ordem). **A assinatura atual não muda e não delega** para a sobrecarga; o laço dela é o mesmo da RC-3.
  - **Testes** (`OperationalRegimeHistoryResolverComponentsTests.cs`, mesma classe `partial` dos testes da RC-3, 38 casos):
    - **1 componente sem mapa = caminho atual:** oráculo linear da RC-3 (`LinearOracle`) em 3000 cenários aleatórios (mesmo gerador) + o teste de timestamps repetidos (5 combinações) + mapa nulo/vazio/espaços (300 cenários cada): mesmos `Applied`, `Reason`, `CurrentRegimeValue`, contagens e lista selecionada (por referência e na ordem); a chave é `TAG=valor` sempre que há estado atual e o caminho atual continua com chave nula;
    - **N componentes:** oráculo de tupla escrito à parte (busca linear por componente e por ponto, com a regra de comparação da decisão 2), 3000 cenários com 2–3 componentes, mapas variados (com e sem `*`, fora do mapa), estados persistentes com ruído pequeno em 30% das leituras (±0,0004), buracos, repetições, pontos inválidos e entrada embaralhada: mesmos `Applied`, `CurrentRegimeValue`, chave, contagens e lista; cobertura mínima exigida (> 200 aplicados, não aplicados, com mapa, com pontos descartados, com 3 componentes, e > 50 cenários em que a tolerância decidiu uma comparação com valor fora do mapa);
    - **Decisão 2:** fora do mapa sem `*` com valores próximos (5 e 5,0005 juntos; 5,5 separado; igual ao componente sem mapa); caso misto (2 → 7 mapeado contra 7 e 7,0005 fora do mapa ⇒ mesma classe); dois lados mapeados continuam exatos mesmo dentro da tolerância (10 × 10,5 com tolerância 0,6 ⇒ classes diferentes);
    - **§3.2:** tupla de 2 componentes; 3 componentes com a lógica das bombas e os mapas da configuração alvo (agora em 59 ⇒ `TAG42=2|TAG43=0|TAG46=450`, minutos 40–59; em 25 ⇒ (0,2,380) sem juntar com (0,0,450): **tupla pura**); mapa em 1 componente agrupa 1 e 0; fora do mapa sem `*`; componente sem leitura na tolerância ⇒ ponto descartado; abaixo de `MinimoAmostrasPorRegime` ⇒ não aplicado com contagens e chave; estado atual sem um componente ⇒ não aplicado; série vazia; 15 componentes inválidos; mapa inválido no componente 1; validações da configuração com o mesmo motivo do caminho atual; erros de argumento.
  - **Sensibilidade:** trocar `<=` por `<` no ponteiro da sobrecarga (mutação temporária, desfeita e conferida por comparação com cópia) fez **16** dos 47 testes do resolver falharem (antes da decisão 2). Depois da decisão 2, voltar à comparação exata para valores fora do mapa (mutação temporária, restaurada da cópia e conferida com `cmp`) fez **3** dos 49 testes falharem (os 2 unitários da decisão 2 e o aleatório de tupla).
  - **Executado (depois das decisões, 13/11/2026):** `dotnet test -c Release` com o filtro da RC-5: **250/250** (212 + 38). Sem avisos de compilação nos arquivos alterados. `Compare-Replay.ps1 -Configuracao Release`: **0 diferenças** em 6 execuções (`dados/rc2_rodadas/20261113_133208`; a rodada anterior às decisões, `20261113_132248`, também deu 0). **A suíte completa não foi rodada.** Runtime: `OperationalRegimeBaselineService` continua chamando a assinatura atual (conferido no código).

#### RC-7. Bloqueio de rótulos por cliente (backlog 11)
- **Objetivo:** implementar o item 11 do backlog já pensando em vários componentes: lista configurável, **por cliente**, de tags proibidas como regime, **vazia por padrão**. O provider recusa ("não aplicado", com motivo claro) uma `TagRegime` da lista. A mesma função vale para os componentes na RC-8.
- **Arquivos:** `Services/AnomalyDetection/OperationalRegimeBaselineProvider.cs`; local da lista por cliente a definir na tarefa (seção de configuração ou tabela de configuração do cliente já existente); `OperationalRegimeBaselineProviderTests.cs`.
- **Aceite:** com a lista TAG60–TAG81 e `TagRegime = TAG73`, não aplica e registra o motivo; com tag válida ou lista vazia, resultado idêntico ao atual; RC-2 com 0 diferenças.
- **Muda comportamento:** não com a lista vazia (padrão). A lista do PK2 só é cadastrada na RC-12.
- **Resultado (13/11/2026, sem mudança de comportamento com a configuração padrão):**
  - **Local da lista:** seção de configuração `AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente` (cliente → lista de tags), classe nova `Services/AnomalyDetection/OperationalRegimeForbiddenTagsOptions.cs`, registrada em `AddAnomalyDetectionConfiguration`. **Vazia por padrão**; o `appsettings.json` não mudou. Comparação de cliente e tag sem diferenciar maiúsculas/minúsculas e ignorando espaços nas pontas; a tag bate por inteiro (sem faixa nem prefixo: cadastrar TAG60…TAG81 uma a uma).
  - **Provider:** `OperationalRegimeBaselineProvider` ganhou o parâmetro opcional `IOptions<OperationalRegimeForbiddenTagsOptions>?` (nulo = lista vazia; chamadores atuais, inclusive o replay, não mudaram). Logo depois da checagem de `TagRegime` vazia, `IsForbidden(clienteId, TagRegime)` ⇒ "não aplicado" com o motivo (tag, cliente e nome da seção) e a linha `BASELINE POR REGIME RECUSADO`, **sem** consulta ao histórico. A RC-8 deve usar o mesmo `IsForbidden` para cada componente.
  - **Testes** (`OperationalRegimeBaselineProviderTests`): TAG73 com a lista TAG60–TAG81 do PK2 ⇒ não aplica, motivo registrado, 0 consultas; tag válida com lista, lista vazia e lista só de outro cliente ⇒ resultado idêntico ao provider sem lista (aplicação, motivo, amostras, estatísticas, histórico selecionado, janela consultada); `IsForbidden` (caixa, espaços, limites TAG59/60/81/82, outro cliente); leitura da seção e padrão vazio.
  - **Executado:** `dotnet test -c Release` com filtro `OperationalRegime|Cp300|PredictionServiceDeadbandWiring|PredictionHistoryReuse|IntelligenceLabBehaviorBaselineEndToEnd`: **122/122**. `Compare-Replay.ps1 -Configuracao Release`: **0 diferenças** em 6 execuções (`dados/rc2_rodadas/20261113_114021`). Release porque um processo `IAApi` em execução travava `bin/Debug` (não foi parado). **A suíte completa não foi rodada.**

#### RC-8. Service e provider com componentes, atrás da chave
- **Objetivo:**
  - `OperationalRegimeBaselineProvider.Resolve`: com `RegimeCombinado:Habilitado = false`, **nenhuma** linha nova é lida e o caminho atual fica intacto. Com `true` e componentes cadastrados: carregar os componentes em ordem, recusar componentes da lista da RC-7, fazer uma consulta `BuscarHistoricoPorPeriodo` por componente com a mesma janela; falha em qualquer consulta ⇒ "não aplicado" (fallback global, como hoje).
  - `OperationalRegimeBaselineService.Resolve`: sobrecarga com a lista de séries; a assinatura atual não muda.
  - `OperationalRegimeBaselineResolution` ganha `CurrentRegimeKey`.
- **Arquivos:** `OperationalRegimeBaselineProvider.cs`, `OperationalRegimeBaselineService.cs`; `OperationalRegimeBaselineProviderTests.cs`, `OperationalRegimeBaselineServiceTests.cs`.
- **Aceite:**
  - chave desligada **com** componentes cadastrados = resultado idêntico a sem componentes, inclusive sem consulta extra ao histórico (conferir com um `IHistoricoService` falso que conta as chamadas);
  - chave ligada: 3 consultas, tupla correta, componente proibido recusado, falha de consulta ⇒ fallback;
  - RC-2 com 0 diferenças.
- **Muda comportamento:** **só com a chave** ligada **e** componentes cadastrados.
- **Resultado (13/11/2026, sem mudança de comportamento com a chave desligada, que é o padrão):**
  - **Provider** (`OperationalRegimeBaselineProvider`):
    - ganhou o parâmetro opcional `IOptions<RegimeCombinadoOptions>?` (nulo = desligada). Os chamadores atuais, inclusive o replay, não mudaram; na API, a injeção de dependências passa a opção da seção (ainda sem a seção = desligada).
    - Com a chave desligada, `TagsRegimesComponentesIa` **não é lida** e o caminho é o atual, ignorando `MapaEstados`.
    - Com a chave ligada, depois da checagem da RC-7 do componente 1, ele carrega os componentes da configuração ordenados por `Ordem`. Erro ao ler ⇒ "não aplicado".
    - Antes de qualquer consulta ao histórico, recusa componente com `TagRegime` vazia ou da lista da RC-7, pelo mesmo `IsForbidden`, com motivo `Componente k (TAG) ...` e a linha `BASELINE POR REGIME RECUSADO ... Componente=k`.
    - Com componentes, depois da consulta atual do componente 1, faz **uma consulta `BuscarHistoricoPorPeriodo` por componente, com a mesma janela**. Falha em qualquer uma ⇒ "não aplicado" com o componente no motivo (fallback global).
    - Com a chave ligada e **sem** componentes, segue o caminho atual (§6.1: só a tag com componentes usa o regime combinado).
  - **Service** (`OperationalRegimeBaselineService`):
    - sobrecarga `Resolve(configuração, componentes 2..N, alvo, séries [1..N], instante)`, que converte as séries e delega à sobrecarga do resolver da RC-6;
    - a assinatura atual não muda; o trecho comum (fallbacks e estatística) foi extraído para `BuildFromHistoryResolution`, sem mudança de lógica.
  - **Resolução:** `OperationalRegimeBaselineResolution.CurrentRegimeKey` (novo, `init`; parâmetro opcional no fim de `CreateNotApplied`), copiado da resolução do resolver. **Nulo no caminho atual.** Ainda não vai para diagnóstico nem log (RC-9).
  - **Testes** (20 novos):
    - `OperationalRegimeBaselineProviderTests`: 14 casos, com o `FakeHistoricoService` estendido (série por tag, falha por tag, lista de chamadas);
    - `OperationalRegimeBaselineServiceTests`: 6 casos.
    - **Chave desligada** (nula e `false`) com componentes e `MapaEstados` = resultado idêntico ao da configuração sem componentes e sem mapa (todos os campos, histórico e chamadas: só TAG42).
    - Chave desligada com a tabela de componentes **apagada** ⇒ continua aplicando (prova que não lê); ligada ⇒ fallback.
    - **Chave ligada, 3 componentes** (TAG42/TAG43/TAG46 com os mapas de §6.2): 3 consultas na mesma janela e na ordem; tupla `TAG42=2|TAG43=0|TAG46=450`; 15 de 30 alvos selecionados (o caminho atual pega 30). O resultado é igual ao do service chamado direto.
    - Ligada sem componentes = caminho atual.
    - Componente proibido (TAG73) recusado com 0 consultas.
    - Falha na consulta do componente 2 ou 3 ⇒ fallback (parando na falha); falha no componente 1 ⇒ fallback sem consultar os outros.
    - Componente sem leitura ⇒ "não aplicado".
    - Injeção de dependências: a seção ausente, `false` e `true` dão 1, 1 e 3 consultas.
    - Service: sem adicionais e sem mapa = assinatura atual (com a chave preenchida só na sobrecarga); 2 componentes; amostras insuficientes mantêm a chave; número de séries errado ⇒ exceção.
  - **Sensibilidade:** chave forçada sempre ligada ⇒ 6 dos 14 testes RC-8 do provider falham; sempre desligada ⇒ 8 falham. Mutação temporária, restaurada e conferida com `cmp`.
  - **Executado:**
    - relacionados (`OperationalRegime|RegimeCombinado|Cp300|PredictionServiceDeadbandWiring|PredictionHistoryReuse|IntelligenceLabBehaviorBaselineEndToEnd|AnomalyDetectionOptions|DependencyInjection|HistoricoCausal|PredictionServiceObservabilityEquivalence|PerformanceDiagnostics`): **314/314**;
    - `Compare-Replay.ps1`: **0 diferenças em 12 execuções** (`dados/rc2_rodadas/rc8_sem_hc`), e com `-HistoricoCausal` também 0 (`rc8_com_hc`);
    - **suíte completa: 987/987**.
  - O replay ainda não tem como ligar a chave nem cadastrar componentes (RC-10).

#### RC-9. `RegimeKey` no diagnóstico e no log
- **Objetivo:** campo aditivo `RegimeKey` em `BaselineDiagnostic` (`src/IAApi.Engine/Observability/DiagnosticContracts.cs`), preenchido em `PredictionDetectionPreparationService.PrepararAsync` / `CriarBaselineEfetivo`, e a chave na linha de log do regime aplicado. É só instrumentação: não entra em nenhuma decisão.
- **Cuidado com contrato e regressão:** `ReplayDiagnosticJsonlExporter` usa `JsonIgnoreCondition.Never`. Onde o diagnóstico for serializado (exportador, endpoint de diagnóstico), a propriedade nova precisa de `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]` para o JSON ficar igual com a chave desligada. Levantar todos os pontos de serialização na tarefa.
- **Arquivos:** `DiagnosticContracts.cs`, `Services/AnomalyDetection/Orchestration/PredictionDetectionPreparationService.cs`; testes do diagnóstico e da preparação.
- **Aceite:** com a chave desligada, JSON do diagnóstico e log idênticos aos atuais (teste); com a chave ligada, `RegimeKey` presente; RC-2 com 0 diferenças.
- **Muda comportamento:** não na decisão. A saída de diagnóstico só muda com a chave ligada.
- **Resultado (13/11/2026, sem mudança na decisão; com a chave desligada, diagnóstico, JSON e log iguais aos anteriores):**
  - **Contrato** (`src/IAApi.Engine/Observability/DiagnosticContracts.cs`):
    - `BaselineDiagnostic` ganhou o parâmetro opcional `regimeKey` no **fim** do construtor (chamadores atuais sem mudança; vazio ou só espaços ⇒ nula; o valor é aparado) e a propriedade `RegimeKey`, declarada por último;
    - a propriedade tem `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]`. O atributo vale para qualquer serializador, então não foi preciso mexer nas opções de nenhum deles.
  - **Pontos de serialização levantados:**
    1. `ReplayDiagnosticJsonlExporter` (`JsonIgnoreCondition.Never`, enum como texto): os nulos antigos continuam gravados; a `regimeKey` nula não aparece.
    2. `IntelligenceLabDiagnosticsController.GetById` (`GET /intelligence-lab/diagnostics/{id}`), com as opções padrão do `AddControllers` (web, enum numérico, nulos gravados): idem.
    3. `InMemoryDiagnosticCollector`: só repassa o `BaselineDiagnostic` na cópia revisada, sem serializar.
    - A listagem do controller usa o resumo, que não tem baseline. Nenhum outro serializador grava `IntelligenceLabReadingDiagnostic`; o `Dump-Diagnostics.ps1` só lê o JSON do endpoint.
  - **Preparação** (`PredictionDetectionPreparationService`):
    - guarda `CurrentRegimeKey` da resolução do regime (RC-8) quando o regime é aplicado e passa a chave a `CriarBaselineEfetivo` (parâmetro opcional), que só a preenche com o regime aplicado (como `RegimeValue`);
    - a linha `BASELINE POR REGIME APLICADO` ganha `Chave=<chave> ` entre `Regime=` e `Amostras=` **só** quando a chave existe; sem chave, o texto é o mesmo de antes;
    - nada disso entra no `DetectorInput` nem em decisão.
  - **Testes** (12 novos):
    - `DiagnosticContractsTests` (7): chave opcional e normalizada; construtor antigo ⇒ nula; JSON web sem chave **igual ao literal do contrato anterior**; com chave, `regimeKey` como última propriedade.
    - `ReplayDiagnosticJsonlExporterTests` (2): baseline sem chave no JSONL igual ao literal anterior (com os nulos de `behaviorCode` e `behaviorSnapshotVersion`); com chave, `regimeKey` presente.
    - `OperationalRegimeBaselineProviderTests` (3), preparação real com o provider da RC-8:
      - chave desligada ⇒ `RegimeKey` nula, JSON sem a propriedade e linha de log sem `Chave=`;
      - ligada ⇒ `TAG42=2|TAG43=0|TAG46=450` no diagnóstico, no JSON e no log;
      - regime não aplicado (componente sem leitura) ⇒ baseline global sem chave.
    - O auxiliar `Diagnostic(...)` do teste do exportador e o `FakeHistoricoService` (histórico da tag analisada) foram estendidos.
  - **Sensibilidade:** sem o `JsonIgnore` (mutação temporária, restaurada e conferida com `cmp`), 3 testes falham: os dois literais e o da chave desligada.
  - **Executado:**
    - relacionados (`OperationalRegime|RegimeCombinado|Cp300|PredictionServiceDeadbandWiring|PredictionHistoryReuse|IntelligenceLab|AnomalyDetectionOptions|DependencyInjection|HistoricoCausal|PerformanceDiagnostics|Diagnostic`): **505/505**;
    - `Compare-Replay.ps1`: **0 diferenças em 12 execuções** (`dados/rc2_rodadas/rc9_sem_hc`) e também com `-HistoricoCausal` (`rc9_com_hc`);
    - **suíte completa: 999/999**.

#### RC-10. Replay com regime combinado
- **Objetivo:** em `tools/Cp300OfflineReplay`:
  - opção `--regime-combinado`, que liga a chave no replay; sem ela, `+` e `--regime-mapa` são recusados com erro;
  - sintaxe `--regime TAG27=TAG42+TAG43+TAG46` e `--regime-mapa "TAG42=2:2;*:0"` (o mapa vale para aquela tag de regime em todas as configurações);
  - `ValidateRegimes`: recusar TAG60–TAG81 em **qualquer** componente; componente que não existe no CSV ⇒ erro;
  - cadastrar os componentes no SQLite em memória;
  - coluna `chave_regime` **só** com `--regime-combinado` (sem ela, `Colunas` não muda e a saída é byte a byte a atual);
  - no `.log`, cobertura por chave na janela de treino (pontos por classe e valores fora do mapa).
- **Arquivos:** `tools/Cp300OfflineReplay/Cp300Replay.cs` (`ParseRegimes`, `ValidateRegimes`, `Colunas`, montagem do banco), `Program.cs` (uso), `README.md`; `IAApi.Tests/Cp300Replay/Cp300OfflineReplayTests.cs`.
- **Aceite:** testes de parse (válido, TAG73 em qualquer posição, `+` sem `--regime-combinado`); teste golden da RC-2 inalterado; um teste golden novo com `--regime-combinado` sobre o CSV sintético.
- **Muda comportamento:** não (ferramenta offline).
- **Resultado (13/11/2026, sem mudança de runtime; sem a opção, saída do replay igual byte a byte):**
  - **Opções** (`Cp300Replay.cs`, `Program.cs`):
    - `--regime-combinado` (`Cp300ReplayOptions.RegimeCombinado`): o provider do replay recebe `RegimeCombinadoOptions { Habilitado = true }` e a lista de tags proibidas TAG60–TAG81 do cliente (defesa extra; a ferramenta já recusa antes). Sem a opção, o provider é construído **exatamente como antes** (sem opções);
    - `--regime TAG27=TAG42+TAG43+TAG46`: `ParseRegimes(entradas, regimeCombinado)`; sem a opção, `+` é recusado com erro (código 2). Componente vazio (`TAG42++TAG43`, `TAG42+`) é erro;
    - `--regime-mapa "TAG42=2:2;*:0"` (repetível, um mapa por opção; `ParseRegimeMapas`, sintaxe conferida por `OperationalRegimeStateMap`, guardado na forma canônica): vale para aquela tag de regime em todas as configurações. Sem `--regime-combinado`, recusado (código 2).
  - **`ValidateRegimes`:** recusa TAG60–TAG81 em **qualquer** componente (a mensagem diz a posição), a tag analisada como componente, componente repetido (sem diferenciar caixa), componente ausente do CSV, mapa com sintaxe inválida e mapa de tag que não é componente de nenhum `--regime`. Com 1 componente, mensagens e ordem iguais às anteriores.
  - **Banco em memória:** componente 1 na linha de `TagsRegimesOperacionaisIa` (com `MapaEstados`); componentes 2..N em `TagsRegimesComponentesIa` (`Ordem` 2..N, `ToleranciaEstado` 0,001 do modelo), como a configuração alvo de §6.2. Um regime de 1 componente segue o caminho atual do runtime (§6.1); se tiver mapa, o log avisa que ele é ignorado.
  - **Saída:** `Colunas` não mudou; `ColunasDaSaida(true)` acrescenta `chave_regime` no fim, preenchida com `BaselineEfetivo.RegimeKey` (RC-9), **só** com a opção. `valor_regime` continua sendo a leitura do componente 1.
  - **Log:** com a opção, a linha `Regime combinado: ligado ...`, a configuração de cada tag com os mapas e, para regimes de 2 ou mais componentes, `pontos por chave` no treino e na primeira janela móvel (chave no formato de `OperationalRegimeKey`, valores mapeados) com `fora do mapa` por componente (decisão de §6.2: passa sem mudança e entra no relatório). Alinhamento simplificado, igual ao da contagem por estado (último estado até 2 min antes, lag 0). Sem a opção, o log é o anterior.
  - **Testes** (`Cp300OfflineReplayTests`, 11 novos; o golden da RC-2 não mudou):
    - parse de componentes e mapas (válidos e inválidos; `+` sem a opção);
    - TAG73 nas posições 1, 2 e 3, TAG60 e TAG81 ⇒ recusa com a posição;
    - recusas: `+` e mapa sem a opção (opções montadas direto, sem a CLI), componente ausente, repetido ou igual à tag analisada, mapa de tag que não é componente, mapa inválido; nenhuma saída gravada;
    - **equivalência:** com `--regime-combinado` e só regimes de 1 componente sem mapa, a saída é o golden da RC-2 mais a coluna `chave_regime` vazia;
    - **golden novo** `IAApi.Tests/Cp300Replay/Golden/replay_bombas_regime_combinado.csv` (CSV sintético das bombas; `TAG29=TAG42+TAG43+TAG46` e `TAG30=TAG43+TAG42`, mapas de §6.2), sem e com `HistoricoCausal`, contra a mesma referência. Nele, a TAG30 (2 componentes, 3 classes de 40 pontos) aplica o regime com chave `TAG43=…|TAG42=…`. A TAG29 (3 componentes) cai no global em todas as leituras, porque as 6 classes do CSV sintético têm cerca de 20 pontos (< 30). É um limite do CSV sintético, não um resultado sobre os dados do simulador;
    - log: cobertura por chave (6 classes somando 120 na B-01; 3 × 40 na B-02) e `TAG46=450` fora do mapa quando o mapa não tem `*`.
    - CLI conferida à parte: `+` sem a opção, mapa sem a opção, mapa inválido e `--regime-mapa` sem valor ⇒ código 2.
  - **Sensibilidade:** `chave_regime` sempre vazia (mutação temporária, restaurada e conferida com `cmp`) ⇒ os 2 casos do golden novo falham.
  - **Executado:**
    - ferramenta (`Cp300`): **44/44**;
    - `Compare-Replay.ps1 -Configuracao Release`: **0 diferenças em 12 execuções** (`dados/rc2_rodadas/rc10_sem_hc`) e também com `-HistoricoCausal` (`rc10_com_hc`);
    - **suíte completa: 1010/1010** (999 + 11).
  - O replay real com `--regime-combinado` sobre os CSVs do simulador fica para a RC-11.

#### RC-11. Equivalência com a etapa 0, critério da TAG29 e custo
- **Objetivo:** rodar a Opção A real no replay e conferir contra a etapa 0.
  1. **Regressão:** RC-2 completa com o código final e a chave desligada: 0 diferenças, byte a byte.
  2. **Equivalência:** preset 1, madrugada e preset 6 (e o CSV de 48 h da RC-0) com `--regime-combinado` e a configuração de §6.2, comparados com `e0_*_combs`. Todas as colunas iguais, exceto `valor_regime` (a etapa 0 grava o código `RB0xS`; a Opção A grava o componente 1), `motivo_baseline` e a coluna nova `chave_regime`. Qualquer diferença tem de estar só nos minutos listados na RC-0.
  3. **Metas de §3.1** com os números da Opção A, incluindo a contagem de `origem_baseline = Global`.
  4. **TAG29 (§5.6, itens 1 e 4):** chave de regime, média, desvio, pontos e `origem_baseline` às 15:33 e 15:34. **Critério: TAG29 com detecção confirmada até 15:37 no preset 6.** Se ficar depois, documentar a causa e **parar** antes da RC-12. Não ajustar limiar, pesos nem gates.
     - **Origem do critério:** decisão (a) de 12/11/2026 (§5.6.2). O critério anterior era 15:34; o atraso de 3 min, explicado na RC-1 (§5.6.1), foi aceito como custo conhecido.
  5. **Custo:** tempo do replay do preset 6 com a chave desligada × ligada (3 componentes), já com a RC-3.
- **Arquivos:** nenhum código. Resultado como §7 deste documento; saídas em `dados/`.
- **Aceite:** itens 1 a 5, com nível de evidência **confirmado no replay** (sem IF, multivariado nem latência; não é validação em planta).
- **Muda comportamento:** não.
- **Resultado (16/11/2026): aprovada com ressalvas** (§7).
  - Regressão: 0 diferenças, sem e com `-HistoricoCausal`. Equivalência: 0 linhas diferentes em 8 comparações (3 e 2 componentes).
  - Metas de §3.1 atendidas, com a B-01 de madrugada no limite (30). TAG29 confirmada às 15:37, no limite. CPU +8 %, dentro da variação.
  - Ressalvas: 174 minutos-tag de fallback por poucos pontos nas bombas (72 com alarme), na primeira noite depois de um rodízio (item 24); custo de I/O não medido.
  - Tabela com e sem set-point em §7.6. **Decisão da responsável (16/11/2026): 3 componentes** (§7.9).
  - **[23/11] RC-12 aceita com ressalvas (§8).** ~~**RC-12 não aprovada:**~~ fica para depois das tarefas 6 e 27, numa sessão acompanhada, junto com a chave do `HistoricoCausal` (§7.9). **[17/11]** Da tarefa 6, só a 6.0b (feita); ver §7.9.1.

#### RC-12. Ativação no ambiente de teste do PK2 (última etapa; exige aprovação explícita)
- **[23/11/2026] Aceita com ressalvas** (ensaio de 19/11 no preset 5; resultado em §8). O regime continua ligado por padrão em Development.
- ~~**Situação (16/11/2026): NÃO aprovada.**~~ Por decisão da responsável (§7.9), vem depois da **tarefa 6** (cadência do ciclo) e da **tarefa 27** (retreino do perfil do PK2). **[17/11] Pré-requisitos revistos em §7.9.1:** da tarefa 6, só a 6.0b (feita); preparação recomendada: tarefa 38 do backlog. Será feita numa **sessão acompanhada**, junto com a ativação da chave `AnomalyDetection:HistoricoCausal`. Componentes: os 3 de §6.2.
- **Objetivo:**
  - aplicar a migration da RC-5 no banco do PK2, com backup antes;
  - cadastrar a lista de rótulos TAG60–TAG81 do PK2 (RC-7);
  - cadastrar os componentes e mapas de §6.2 para TAG27–TAG32;
  - ligar `AnomalyDetection:RegimeCombinado:Habilitado = true` **só** nesse ambiente.
- **Arquivos:** configuração do ambiente e dados do banco do PK2; nenhum código.
- **Aceite:**
  - num preset 1 e num preset 6 do simulador, o diagnóstico (`tools/IntelligenceLabDump/Dump-Diagnostics.ps1`) mostra `RegimeKey` e `origem_baseline = OperationalRegime` nas tags das bombas, sem erros;
  - alarmes das bombas na mesma ordem de grandeza do replay (RC-11);
  - registrar como **validação no simulador**, não em planta real.
- **Rollback:** chave em `false` (imediato, sem tocar no banco); depois `Ativo = false` por tag; `Down` da migration só se necessário.
- **Muda comportamento:** **sim**. É a única tarefa que muda a detecção.

### 6.4 Fora deste plano
- Referência treinada por período e por regime (PROP §4): vai usar a chave da RC-4, mas é outra entrega.
- TAG41 como classe "estação em falha/emergência" (§2.4).
- Correções da TAG26, TAG24 e TAG22 (§5.4, item 7) e o item 13 do backlog.
- O sinal de 13:37–13:38 no preset 1 (§5.4, item 6): só repetir a observação na RC-11; não conta como detecção.
- Sensibilidade dos detectores dentro do regime (backlog 14) e heterogeneidade do regime "B-01 sozinha" (backlog 15), ambas saídas da RC-1 (§5.6.2).

---

## 7. Resultado da RC-11 (16/11/2026): Opção A real no replay

**Nível de evidência:** **confirmado no replay** (código de produção sobre dados do simulador, `tools/Cp300OfflineReplay`, sem Isolation Forest, multivariado nem latência). **Não é validação em planta nem da IA real.** Nenhum código, configuração, limiar, peso ou gate foi alterado.
- As contagens de alarme saem do **placar** (`placar`, mapa versionado com `efeitosPorCanal`).
- O que o placar não separa (B-02 em 16:52–17:11, TAG29 minuto a minuto, fallbacks) foi contado por script de leitura no scratchpad. O script foi conferido contra os números já publicados da RC-0: B-02 no failover 56 / 40 / 0; TAG29 confirmada às 15:34 / 15:37 / 15:37.

### 7.1 Execuções

- **Entrada:** `dados/cp300_09a13nov.csv`, sem séries derivadas (os componentes TAG42, TAG43 e TAG46 vêm do próprio CSV). Mesmas 13 tags de §5.2. Todas as execuções com `--regime-combinado --historico-causal`. Build Debug da árvore limpa em `62298d8`.
- **Configurações:**
  - `combr` (3 componentes, configuração alvo de §6.2): `TAG27/29/31=TAG42+TAG43+TAG46`, `TAG28/30/32=TAG43+TAG42+TAG46`, `TAG26=TAG45`, `TAG24=TAG46`; mapas `TAG42=2:2;*:0`, `TAG43=2:2;*:0` e `TAG46=380:380;*:450`. A TAG24 tem 1 componente: segue o caminho atual, e o mapa da TAG46 é ignorado nela (aviso no log);
  - `comb2r` (2 componentes, **sem set-point**): igual, sem `+TAG46` e sem o mapa da TAG46.
- **Cenários** (argumentos de §5.2 e da RES3):

| Cenário | Treino | Replay |
|---|---|---|
| Preset 1 | `--treino-ate 2026-11-11T12:55` | → 11/11 14:25 |
| Madrugada de 11/11 | `--treino-ate 2026-11-11T00:00` | → 11/11 05:30 |
| Preset 6 | `--treino-ate 2026-11-11T15:06 --permitir-falha-no-treino` | → 11/11 17:40 |
| 18 h normais de 12/11 (RES3 §2) | `--treino-inicio 2026-11-11T18:00 --treino-fim 2026-11-12T14:15 --permitir-falha-no-treino` | 12/11 14:15 → 13/11 07:59 |
| Preset 3 de 13/11 (RES3 §4) | `--treino-inicio 2026-11-12T15:00 --treino-fim 2026-11-13T15:00` | 13/11 15:00 → 22:59 |

- **Conferência:** 10 de 10 execuções com código 0; **0 erros, 0 divergências** e 0 valores descartados.
- **Saídas** (não versionadas):
  - `dados/rc11_<cenário>_{combr,comb2r}.{csv,log}`;
  - `dados/rc11_placar/`: placar das 10 saídas e das referências `rc0_*`, `p3_*` e `p3b_*` (estas com o prefixo `ref_`).
- Scripts de leitura no scratchpad da sessão, fora do repositório: `rc11_run.sh`, `rc11_analise.py`, `rc11_classes.py` e `rc11_custo.sh`.

### 7.2 Itens 1 e 2: regressão e equivalência

1. **Regressão (chave desligada):** `Compare-Replay.ps1` deu **0 diferenças em 12 execuções**, sem e com `-HistoricoCausal` (`dados/rc2_rodadas/rc11_sem_hc` e `rc11_com_hc`; CSV comparado por SHA-256, log linha a linha).
2. **Equivalência:** comparação linha a linha das 29 colunas comuns, fora `valor_regime`, `motivo_baseline` e `chave_regime` (as três que o item 2 permite diferir).

| Execução real | Referência (séries derivadas) | Linhas | Linhas diferentes |
|---|---|---|---|
| Preset 1 / madrugada / preset 6, `combr` | `rc0_*_combs` | 7.098 / 25.818 / 12.090 | **0 / 0 / 0** |
| Preset 1 / madrugada / preset 6, `comb2r` | `rc0_*_comb` | 7.098 / 25.818 / 12.090 | **0 / 0 / 0** |
| 12/11 normais, `combr` | `p3_combs` | 82.992 | **0** |
| Preset 3 de 13/11, `combr` | `p3b_combs` | 37.440 | **0** |

- O `rc11_preset3b_combr.csv` é **idêntico byte a byte** ao `p3b_combr.csv` da RES3 §4.3.
- A lista de "minutos diferentes" da RC-0 era vazia (§5.7.1), e a Opção A real não teve nenhum minuto diferente.
- As referências `rc0_*` e `p3_*` rodaram sem `--historico-causal` e sobre o CSV derivado. A igualdade confirma de novo que, sem `--historico-inclui-atual`, o recorte causal não muda nada (P31).
- **CSV de 10–11/11:** não foi rodado de novo nesta tarefa.
  - Presets 1 e 6: as saídas `rc0_*` já eram iguais às `e0_*` (§5.7.2), então a equivalência vale por transitividade.
  - Madrugada de 10–11/11 (artefato da primeira noite do arquivo): fica só com os números da etapa 0 (§5.3).

### 7.3 Item 3: metas de §3.1 com a Opção A real (`combr`)

| Medida | Meta | `rec` (hoje) | **`combr`** | |
|---|---|---|---|---|
| B-01 (TAG27/29/31), preset 1, fora da falha (placar) | ≤ 5 | 23 | **4** | ✅ |
| B-01, madrugada de 11/11 | ≤ 30 | 716 | **30** (9 com `Global`) | ✅ **no limite** |
| B-02 sozinha após o failover, preset 6 (16:52–17:11) | ≤ 5 | 56 | **0** | ✅ |
| Preset 6, falsos fora da falha, todas as tags | ≤ 27 | 27 (RES6) / 13 (placar) | **20** (critério da RES6; igual a `combs`, pela equivalência) / **13** (placar) | ✅ |
| Preset 6, TAG29: primeiro alarme | ≤ 15:32 | 15:32 | **15:32** (sinal breve de 1 min) | ✅ |
| Preset 6, TAG29 antes da falha | 0 | 0 | **0** | ✅ |
| Conferência | 0 divergências | 0 | **0** | ✅ |
| Fallbacks para o global | contar e listar; esperar só transições | — | ver §7.5 | ⚠️ **não são só transições** |

- **Totais de alarmes em `combr`:** preset 1 **31**, madrugada **74**, preset 6 **104**, 12/11 normais **297** e preset 3 de 13/11 **324**. São os mesmos de `combs` (§5.3 e §5.7.2; RES3 §2.2 e §4.4).
- **Placar por evento:**
  - **Preset 1:** a obstrução não foi detectada. Houve sinal breve nas TAG31/30/32 às **13:37** (2 min). É o sinal de §5.4, item 6 (TAG29–32 às 13:37; TAG31/32 às 13:38), que se repetiu. Como combinado, **não conta como detecção** (§6.4).
  - **Preset 6:** desbalanceamento detectado na TAG29. A sequência começa às 15:35 e é **confirmada às 15:37**; atraso de 7 min.
  - **Preset 3 de 13/11:** **5 de 7** falhas (20, 23, 24, 26 e 27), igual à RES3 §4.4.
- **Madrugada de 13/11** (dentro das 18 h normais de 12/11; 00h–05h pelo placar): B-01 **16**, B-02 **69**, total 113.

### 7.4 Item 4: TAG29 no preset 6

| Min | Valor | Nota final | Decisão | Origem | Chave | Média | Desvio | Pontos |
|---|---|---|---|---|---|---|---|---|
| 15:32 | 253 | 64,3 | 1 | `OperationalRegime` | `TAG42=2\|TAG43=0\|TAG46=450` | 169,7 | 27,1 | 433 |
| **15:33** | 256 | **54,8** | 0 | `OperationalRegime` | `TAG42=2\|TAG43=0\|TAG46=450` | **169,9** | **27,4** | **434** |
| **15:34** | 249 | **53,5** | 0 | `OperationalRegime` | `TAG42=2\|TAG43=0\|TAG46=450` | **170,1** | **27,7** | **435** |
| 15:35 | 268 | 61,0 | 1 | `OperationalRegime` | `TAG42=2\|TAG43=0\|TAG46=450` | 170,3 | 27,9 | 436 |
| 15:37 | 287 | 75,3 | 1 | `OperationalRegime` | `TAG42=2\|TAG43=0\|TAG46=450` | 170,3 | 27,9 | 438 |

- **Chave às 15:33 e 15:34:** B-01 sozinha, com o set-point de dia. Não houve troca de chave nem fallback no intervalo. Pontos (434–435) e notas são os de `combs` (§5.6), como a equivalência previa.
- **Critério (detecção confirmada até 15:37): ✅ 15:37, exatamente no limite** (decisão (a), §5.6.2). Nenhum limiar, peso ou gate foi ajustado.
- Em `comb2r`, o mesmo comportamento: chave `TAG42=2|TAG43=0`, 494–495 pontos, notas 56,0 / 55,1 e confirmação às 15:37.

### 7.5 Fallbacks por poucos pontos (`origem_baseline = Global`)

Contagem nas tags com regime (TAG24, TAG26 e TAG27–TAG32). Para conferir a causa, contei os pontos da classe em [t − 24 h, t), usando o estado do mesmo minuto (aproximação do resolver).
- **Todos estão abaixo de `MinimoAmostrasPorRegime` = 30.**
- Nenhum foi por componente sem leitura.

| Cenário | `combr`: bombas (com alarme) | Classe e pontos na janela | `comb2r`: bombas | TAG26 (nas duas) |
|---|---|---|---|---|
| Preset 1 | 0 | — | 0 | 0 |
| Madrugada de 11/11 | **18** (**9**, B-01: TAG27/29/31 às 00:43–00:45) | B-01 parada + 380: 27–29; B-02 sozinha + 380: 27–29 | 0 | 1 (01:28; TAG45 = 1, 4 pontos) |
| Preset 6 | 0 | — | 0 | 0 |
| 12/11 normais | **156** (**63**, B-02: TAG28/30/32 às 00:52–01:12 de 13/11) | Rodízio de 13/11 00:47: B-02 parada + 380 e B-01 sozinha + 380, de **14 a 29** pontos entre 00:47 e 01:12; 30 às 01:13 | 0 | 7 (TAG45 = 1 ou 3, 1–4 pontos) |
| Preset 3 de 13/11 | 0 | — | 0 | 4 (TAG45 = 1 ou 3, 3–4 pontos) |
| **Total** | **174 minutos-tag (72 com alarme)** | | **0** | 12 (iguais em `rec`, que tem o mesmo regime) |

- **Não são só transições.**
  - **Bombas:** os fallbacks acontecem **na primeira noite com set-point 380 depois de um rodízio** que troca a bomba que fica sozinha ou parada. A classe nova tem poucos pontos na janela móvel de 24 h. É o mecanismo da RC-0 (§5.7.3), agora também na B-02 (RES3 §2.3, P08).
  - **TAG26:** são minutos de transição da válvula (TAG45 = 1 ou 3) e não dependem do regime combinado.
- **Destino:** item 24 do backlog (referência estável por regime). Nenhum limiar foi alterado, inclusive `MinimoAmostrasPorRegime`.

### 7.6 Comparação com e sem set-point (dia e madrugada)

Minutos-tag de alarme, pelo placar:
- `comb2r` = 2 componentes (própria bomba × outra bomba);
- `combr` = 3 componentes (+ TAG46).

Em negrito, o melhor de cada linha.

| Período | Medida | Sem set-point (`comb2r`) | Com set-point (`combr`) |
|---|---|---|---|
| **Dia:** preset 1 | B-01 fora da falha (meta ≤ 5) / total | 6 ❌ / 33 | **4 ✅ / 31** |
| **Dia:** preset 6 | B-02 sozinha após o failover (meta ≤ 5) / total | 40 ❌ / 144 | **0 ✅ / 104** |
| **Dia:** preset 6 | TAG29 confirmada / falsos fora (placar) | 15:37 / 13 | 15:37 / 13 |
| **Dia:** 12/11 14:15–23:59 e 13/11 06:00–07:59 | falsos: B-01 / B-02 / total | **47** / 173 / 281 | 48 / **75** / **184** |
| **Dia:** preset 3 de 13/11 | falhas detectadas (de 7) / falsos fora | 4 (perde a 26) / 62 | **5 / 37** |
| **Madrugada** de 11/11 (CSV 09–13/11) | B-01 / B-02 / total | **0** / 14 / **58** | 30 (9 `Global`) / **0** / 74 |
| **Madrugada** de 13/11 (00h–05h) | B-01 / B-02 / total | 78 / **4** / **110** | **16** / 69 (63 `Global`) / 113 |
| Madrugada de 11/11, CSV 10–11/11 (etapa 0, §5.3; artefato da 1ª noite) | B-01 / B-02 / total | **6** / 130 / 220 | 82 (79 `Global`) / **32** / **198** |
| **Soma dos 5 cenários desta tarefa** | total de alarmes | 1.028 | **830** |
| Fallbacks das bombas | minutos-tag (com alarme) | **0** | 174 (72) |

**Leitura** (confirmado no replay; o mecanismo foi conferido nas médias do regime):
1. **Sem set-point, quem perde é a bomba que opera sozinha à noite depois de ter operado sozinha de dia.** A classe "sozinha" mistura dia (≈ 450) e noite (≈ 380).
   - Aconteceu com a B-02 no failover do preset 6 (40 → 0) e na madrugada do CSV de 10–11/11 (130).
   - Em 13/11, depois do rodízio de 00:47, aconteceu com a **B-01**: TAG31 em 334–346 contra média 438 ± 21 na classe `TAG42=2|TAG43=0`. Foram 77 alarmes da B-01 nessa classe, quase todos entre 00:47 e 01:59.
   - Na madrugada de 11/11, o efeito não aparece em `comb2r` porque a B-01 já tinha operado sozinha à noite nas 24 h anteriores.
2. **De dia, o set-point também ajuda**, porque a janela de 24 h leva a noite anterior para dentro da classe "sozinha". No preset 3 sem set-point:
   - a TAG29 alarmou 4 vezes entre 20:37 e 20:43, antes da falha 26, com a B-01 sozinha (chave `TAG42=2|TAG43=0`, média 160 ± 29);
   - por isso ficou excluída pela regra do placar, e a falha não contou;
   - os falsos subiram de 37 para 62.
3. **Com set-point, o preço são os fallbacks da §7.5:** 72 minutos-tag de alarme (9 + 63), sempre na primeira noite depois de um rodízio. Sem eles, `combr` teria 65 alarmes na madrugada de 11/11 e 50 na de 13/11 [hipótese: supõe que o regime aplicado não alarmaria nesses minutos].
4. **Saldo:**
   - com set-point, todas as metas de §3.1 são atendidas, e o total de alarmes é menor (830 contra 1.028), com vantagem em 4 das 5 janelas desta tarefa;
   - sem set-point, falham duas metas (B-01 no preset 1 e B-02 no failover);
   - nas madrugadas, cada configuração ganha numa.

**Recomendação:** manter os **3 componentes**. **Decidido pela responsável em 16/11/2026: 3 componentes (§7.9).** A recomendação se apoia em §5.5 e §6.2. O ponto fraco do set-point (os fallbacks) tem solução encaminhada no item 24. O ponto fraco sem set-point (classe "sozinha" misturando dia e noite) não tem.

### 7.7 Item 5: custo

Preset 6 (2.015 leituras), com a mesma entrada (`cp300_09a13nov_derivado.csv`) e `--historico-causal` em todas as execuções.
- Execuções em sequência, sem outra carga na máquina: uma de aquecimento (descartada) e 3 repetições.
- Medida: tempo de parede do processo inteiro (leitura do CSV, treino e replay).

| Configuração | Chave | Release (média; faixa) | Debug (média) |
|---|---|---|---|
| `sem` (sem regime) | desligada | 16,0 s (15,4–16,7) | 20,8 s |
| `rec` (regime de hoje) | desligada | 16,1 s (16,0–16,3) | 20,1 s |
| `combs` (séries derivadas, 1 componente) | desligada | 15,2 s (15,0–15,4) | 18,5 s |
| **`combr` (3 componentes)** | **ligada** | **16,4 s** (15,9–16,8) | 19,4 s |
| `comb2r` (2 componentes) | ligada | 17,5 s (16,0–19,5) | 18,7 s |

- **Chave desligada × ligada, com as mesmas classes (`combs` × `combr`):** +1,2 s em Release (+8 %, ≈ 0,6 ms por leitura) e +0,9 s em Debug.
  - A diferença é da ordem da variação entre repetições (até 3,5 s no `comb2r`).
  - Contra o regime de hoje (`rec`), a diferença é de +0,3 s.
  - Conclusão: **custo de CPU desprezível** com a busca de dois ponteiros (RC-3).
- As 3 repetições deram saídas idênticas entre si, e Release = Debug (conferido com `cmp`).
- **Não medido aqui: o custo de I/O em produção.**
  - O provider faz **uma consulta de histórico por componente** (RC-8): 3 consultas por tag de bomba, ou 18 por ciclo nas 6 tags, contra 6 hoje.
  - No replay, o histórico vem do CSV.
  - Medir na RC-12 com o PERF_DIAG, junto com o tempo de ciclo (P10, P11 e tarefa 6).

### 7.8 Veredito da RC-11: **aprovada com ressalvas**

| Item | Resultado |
|---|---|
| 1. Regressão byte a byte, chave desligada | ✅ 0 diferenças em 12 execuções, sem e com `-HistoricoCausal` |
| 2. Equivalência com a etapa 0 / RC-0 | ✅ 0 linhas diferentes em 8 comparações (3 e 2 componentes) |
| 3. Metas de §3.1 | ✅ todas atendidas; ⚠️ B-01 de madrugada exatamente no limite (30) |
| 3. Fallbacks (`Global`) | ⚠️ 174 minutos-tag nas bombas (72 com alarme), não só transições → item 24 |
| 4. TAG29 até 15:37 | ✅ 15:37, exatamente no limite; chave, média, desvio e pontos registrados |
| 5. Custo | ✅ CPU: +8 % no tempo de parede, dentro da variação; ⚠️ I/O de produção não medido |
| Tabela com e sem set-point | ✅ feita (§7.6); ✅ **decisão da responsável registrada em 16/11/2026: 3 componentes** (§7.9) |

**Ressalvas:**
1. Duas metas ficaram **sem folga** (B-01 de madrugada = 30; TAG29 = 15:37). Uma variação pequena nos dados pode passar do limite.
2. Os fallbacks da primeira noite depois de um rodízio vão aparecer também no PK2 enquanto o baseline for de 24 h móveis (item 24).
3. O custo de I/O das 3 consultas por tag não foi medido.
4. Simulador, com uma execução de cada cenário; não é planta nem IA real.

**O que falta para a RC-12** (atualizado em 16/11/2026, depois da decisão da §7.9):
1. ~~Registrar a decisão dos componentes~~ **Feito:** 3 componentes (§7.9).
2. **Aprovação explícita da RC-12**, que muda a detecção no ambiente de teste do PK2. **Ainda não aprovada** (§7.9).
3. **Pré-requisitos definidos pela responsável** (§7.9; **[17/11] revistos em §7.9.1**):
   - ~~**tarefa 6** (cadência do ciclo) concluída: sem ela, o diagnóstico vê ~1 minuto em cada 10 (P26);~~ **[17/11]** da tarefa 6, só a **6.0b** (feita; ~2,2 min por tag);
   - **tarefa 27** (retreino do perfil do PK2, P32) concluída: o perfil de 30/10 é o que entra nos fallbacks para o global;
   - **sessão acompanhada**, junto com a ativação da chave `AnomalyDetection:HistoricoCausal` (tarefa 25, P31) no mesmo ambiente.
4. **Na própria RC-12:**
   - backup do banco e migration da RC-5;
   - lista de rótulos TAG60–TAG81 (RC-7);
   - componentes e mapas de §6.2 (3 componentes);
   - chave ligada só nesse ambiente;
   - medição do tempo de ciclo com as 3 consultas por tag;
   - registro como validação no simulador.

### 7.9 Decisão dos componentes (16/11/2026, responsável)

- **Decisão:** o regime das tags das bombas tem **3 componentes**: estado da própria bomba, estado da outra bomba e TAG46 (set-point). É a configuração alvo de §6.2:
  - TAG27/29/31 = TAG42 + TAG43 + TAG46;
  - TAG28/30/32 = TAG43 + TAG42 + TAG46;
  - mapas `2→2; *→0` nas bombas e `380→380; *→450` na TAG46.
- **Base:** a comparação com e sem set-point da §7.6.
  - Com set-point, todas as metas de §3.1 são atendidas, e o total de alarmes é menor (830 contra 1.028).
  - Sem set-point, falham a B-01 no preset 1 e a B-02 no failover.
- **Custo conhecido, aceito com a decisão:** os fallbacks por poucos pontos na primeira noite depois de um rodízio (§7.5: 174 minutos-tag, 72 com alarme). Ficam com o item 24 do backlog. Nenhum limiar foi alterado.
- **A RC-12 NÃO está aprovada.** Ela fica para depois:
  - da **tarefa 6** (cadência do ciclo);
  - da **tarefa 27** (retreino do perfil do PK2).
- **Forma:** numa **sessão acompanhada**, junto com a chave `AnomalyDetection:HistoricoCausal`. A aprovação explícita continua sendo exigida nessa sessão.
- **Nada foi alterado** no código, na configuração nem no banco por esta decisão.

#### 7.9.1 Pré-requisitos da RC-12 revistos (17/11/2026, responsável)

*Substitui a lista "depois da tarefa 6 e da tarefa 27" acima. Registro em `BACKLOG.md` (tarefa 6 e linha RC-12) e em `PLANO_PRODUTO.md` §9.*

- **Tarefa 6:** a RC-12 **não depende mais da 6.1–6.4**, que ficam **pausadas** até investigar o custo fixo de ~4 s por requisição do Bridge. Da tarefa 6, o pré-requisito passa a ser só a **6.0b, já feita** (17/11): reuso do histórico da predição, ciclo do PK2 de ~61 s, ~2,2 min por tag e idade p95 da leitura de ~1,7 min.
  - Como o reuso só liga em Development, a sessão da RC-12 sobe em **Development com `-HistoricoCausal -ReusarHistorico`**.
- **Lista atual:**
  1. RC-11 (feita, com ressalvas; 3 componentes);
  2. **6.0b** (feita);
  3. chave **`AnomalyDetection:HistoricoCausal` ligada** na mesma sessão (tarefa 25);
  4. **tarefa 27**: perfil do PK2 retreinado (27.6) antes do ensaio;
  5. **tarefa 35**: migration RC-5 no banco local (35.1 e 35.2 feitas em 17/11);
  6. **ensaio antes da demo** (`PLANO_PRODUTO.md`, passo D8). Na demo, a ativação só acontece se o ensaio passar;
  7. **aprovação explícita** na sessão.
- **Cadastro:** pela tela do IAFront, sempre salvo inativo (`PLANO_PRODUTO.md` D5–D7). A RC-12 fica só com a ativação. **[código]** Uma linha com `Ativo = true` e a chave do regime combinado desligada aplica só o componente 1, sem mapa.
- **Custo de I/O (§7.7) [código + inferência]:**
  - as 3 consultas do regime por tag de bomba são síncronas e em sequência (`OperationalRegimeBaselineProvider.cs:335-341`, `:389-409`): +18 requisições por ciclo nas 6 tags;
  - com ~4 s por requisição (6.0b), o ciclo do PK2 iria de ~61 s para ~140 s (~3,5 min por tag), **não medido**.
  - As 6 tags usam as mesmas 3 tags de estado (TAG42, TAG43, TAG46). **Preparação da RC-12: tarefa 38 do backlog** (buscar cada tag de regime uma vez por ciclo e cliente e reaproveitar): 18 → 3 requisições.
- **Nada foi alterado** no código, na configuração nem no banco por esta revisão.

---

## 8. Resultado da RC-12 (ensaio de 19/11/2026; análise da sessão C em 23/11/2026)

**Veredito da responsável (23/11/2026): RC-12 aceita com ressalvas. O regime combinado continua ligado por padrão** (Development; decisões D3 e D4).

**Nível de evidência:** validação **no simulador**, não em planta. Números da API: log (`PERF_DIAG`) e Dump do Intelligence Lab. Números do replay: `tools/Cp300OfflineReplay`, offline. **Todos os falsos foram medidos com o preset 2 de 18/11 nas 24 h** e tendem a ser otimistas (início do `ROTEIRO_RC12.md`); não se comparam direto com a 27.2.

### 8.1 Sessão B (19/11) e coleta (fase 10)

- **Cadastro no original:** `GRAVADO: Cadastrar no cliente PK2 (8 configuracao(oes), 12 componente(s) agora)` (`dados/rc12_20261119/cadastro_original.txt`).
- **Backup:** `backup_ia_config_2026-11-19_RC12`, `ia_config.db` com 1.777.664 bytes, SHA-256 `1E213C65…E950`.
- **API:** subida às 11:52:38 (Development; `HistoricoCausal`, `RegimeCombinado`, `PerfDiag` e `ReusarHistorico` ligados; log `dados/logs/iaapi_20261119_115238.log`).
- **`$T0` = 19/11 13:12.** O ensaio foi cortado às **17:00** (não em `$T0` + 330 min). A API foi parada à força às ~17:15: o `Stop-IAApi.ps1` passou dos 15 s (P45).
- **A API parou de avaliar às 16:37:44** por falha do Bridge (§8.5). A janela estável 2 (16:42 em diante) não tem leitura da API.
- **Dump:** uma passada de teste às 13:05 e a coleta contínua de 13:16 a 16:50 (62 passadas; última gravação às 16:50:18). Sem lacunas nem detalhes perdidos; `evictedTotal` = 1.051 no fim, sem perda (lido antes do descarte).
- **CSV do Bridge:** `cp300_preset5.csv`, de 18/11 11:12 a 19/11 17:10, exportado às 17:17–17:18.
- **TAG73 nas 24 h antes do `$T0`:** **235 min** em [18/11 13:12, 19/11 13:12), com 1.439 pontos na janela (`tag73_24h_antes_T0.txt`). Trechos: 15:24–15:28 (5), 16:14–16:53, 17:24–18:03, 18:24–19:03, 19:24–20:03 (40 cada), 20:24–20:53 (30) e 21:14–21:53 (40). O replay com regime avisou o mesmo número.
- **`SHA256SUMS.txt`** com 10 arquivos (CSV, pedaços, TAG73, log da API e 6 do Dump). O log e o `config.json` foram copiados para `logs\` **antes** do hash, para o log entrar na lista.
- **Q3 da fase 3:** SHA-256 `BB4C3C15…05DF`, diferente do D3c (`D33500D8…F121`) só pelo campo `origem` (caminho da cópia). As 12 linhas são idênticas. O roteiro passou a comparar só as linhas.
- **Pendente:** exportar as anomalias da API (`Export-AnomaliasIaReal.ps1`). A API já estava parada.

### 8.2 Critérios de aceite (D6 e D7)

| # | Critério | Medido | Situação |
|---|---|---|---|
| 1 | Saúde (sessão B) | 0 erros de banco e 0 `RECUSADO`/`FAIL-OPEN` na sessão inteira; 0 timeouts até 16:37:44. Depois: 4 timeouts de tag e 44 falhas de lote (Bridge, §8.5) | ✅ até a falha do Bridge |
| 2 | Ciclo ≤ 10 s; idade p95 ≤ 2 min; intervalo por tag ≤ 1,5 min; 18 buscas de regime por ciclo | Ciclo médio **14,4 s** (p50 11,7; p95 23,0; 165 ciclos; ~12,9 s sem o último, cortado pelo Bridge). Idade p95 **1,09 min** (máx. 2,04). Intervalo por tag 1,25 min em média (p95 1,45; máx. 1,99). **20** buscas de regime por ciclo | ❌ ciclo · ✅ idade · ✅ intervalo · 20 ≠ 18, explicado |
| 3 | Dump ≥ 95 % | **1.976 de 1.976** predições do preset capturadas (2.816 de 2.816 desde a subida) | ✅, com a ressalva abaixo |
| 4 | Regime nas bombas ≥ 95 % na janela estável; TAG24/TAG26 com chave nula; fallbacks com causa | Janela estável 1: TAG27–32 com `OperationalRegime` e `RegimeKey` em **99 de 99** leituras cada; TAG24/TAG26 com regime e chave nula em 99 de 99 | ✅ (janela estável 2 não medida) |
| 5 | Falsos na janela estável ≤ ~15/h e ≤ 25 % do replay sem regime | **45 em 138 min = 19,6/h**, contra 167 sem regime (72,6/h): **26,9 %** | ❌ nos dois limites |
| 6 | Equivalência API × replay ≥ 99 % / ≥ 99 % / ≥ 95 % | Origem e chave iguais em **97,93 %**; decisão igual em **99,19 %**; \|Δnota\| ≤ 1 em **97,77 %** | ❌ · ✅ · ✅ (divergências explicadas, §8.4) |

- **Critério 2:**
  - o ciclo cresce ao longo do dia: 12h 7,0 s; 13h 9,6; 14h 11,2; 15h 15,9; 16h 24,2 (p50 de 16,0). Causa em §8.5;
  - as 20 buscas são as 18 das bombas e mais 1 da TAG24 (TAG46) e 1 da TAG26 (TAG45) [log]. O critério não contou o regime de 1 componente. Com a busca do histórico de cada tag, são 32 requisições ao Bridge por ciclo do PK2;
  - a API avaliou 1.952 dos 2.472 minutos-tag possíveis até 16:37 (79 %); 24 leituras foram avaliadas duas vezes.
- **Critério 3, ressalva:** de 13:12 a 16:59, só 71 % dos minutos-tag têm avaliação, porque a API parou às 16:37.
- **Critério 4, fallbacks** (todos no trecho transitório; a causa vem dos valores do CSV, o motivo do Dump é genérico):
  - **TAG24, 15:34–15:54 (16 leituras):** TAG46 = 500 (set-point 5,00), valor que não existia nas 24 h (450: 1.120 min; 380: 319). Era o previsto no roteiro;
  - **TAG27–32, 15:54–16:03 (8 leituras cada):** parada da estação. A chave com TAG42 = TAG43 = 0 aparece só 1 min nas 24 h;
  - **TAG26, 16:06 (1 leitura):** TAG45 = 3 às 16:05, estado com 3 pontos nas 24 h.
  - No trecho transitório, a cobertura do regime foi de 87,7–87,9 % nas bombas, 75,8 % na TAG24 e 98,5 % na TAG26.

### 8.3 Falsos do preset 5 (replay, 13:12–16:59; preset 5 = tudo é falso)

Replays com o Q3 da fase 3 no `--perfis`, `--historico-causal`, de 13:12 a 16:59. Com regime: `combr` + `--permitir-falha-no-treino`. Saídas em `dados/rc12_20261119/sessao_c/` (`p5_combr`, `p5_sem`).

| Janela | Minutos | Com regime | Sem regime |
|---|---|---|---|
| Estável 1 (13:12–15:12) | 120 | 45 | 85 |
| Estável 2 (16:42–16:59, cortada) | 18 | 0 | 82 |
| **Estável, total** | **138** | **45 (19,6/h)** | **167 (72,6/h)** |
| Transitório (15:12–16:42) | 90 | 125 | 185 |

- **Por tag na janela estável (com regime / sem):** TAG23 17/17, TAG28 9/22, TAG26 7/22, TAG27 4/15, TAG24 2/1, TAG31 2/15, TAG33 2/2, TAG25 1/1, TAG29 1/15, TAG30 0/21, TAG32 0/36, TAG22 0/0.
  - **A TAG23 (sem regime) é a principal fonte de falsos estáveis:** 17 de 45. Sem ela, 28 contra 150.
  - A janela estável 2 tem 18 min em vez de 120. Com ela inteira, a razão provavelmente cairia [inferência].
- **Transitórios (com regime / sem):** set-point 3,80: 39/34 (TAG27 e TAG31, 18 cada); set-point 5,00: 29/43 (TAG24, 18); parada: 45/48; partida: 12/41; rodízio: 0/19.
- **API (Dump), nos minutos que ela avaliou:** janela estável 1 com 47 anomalias em 1.188 leituras (o replay, nos mesmos minutos, deu 41); transitório com 95 em 788 (replay: 92). A diferença vem do minuto da troca de estado (§8.4).

### 8.4 Equivalência API × replay (critério 6)

- **Pares:** 1.976 (tag, minuto da leitura), com a chave sem o prefixo `PK2.`; nenhuma leitura da API sem par no replay. 1.564 pares com nota exatamente igual; p95 de \|Δnota\| = 0,13.
- **72 das 74 divergências** caem no minuto em que um componente do regime mudou de valor: TAG43 às 14:15, 14:46 e 16:18; TAG45 às 14:07, 14:22, 15:09, 15:34, 16:05–16:06 e 16:23; TAG46 às 15:13 e 15:33; parada às 15:53 e partida às 16:03. Nesse minuto, **a API usa o estado anterior e o replay usa o novo**.
- **As outras 2:** TAG27 às 14:27 e 14:28 (\|Δnota\| 1,7 e 1,4). A classe tem 1 ponto de diferença (borda da janela de 24 h).
- **Fora dos minutos de troca:** 0 divergências de origem, chave ou decisão.
- **Causa [código + dados]:**
  - o provider pede ao Bridge o histórico de cada componente com `fim = t` (`OperationalRegimeBaselineProvider.cs:302-341`, `:389-409`);
  - o Bridge devolve `[inicio, fim)`: na exportação, cada pedaço de 2 h tem no máximo 120 pontos e começa no `inicio`;
  - o replay serve `[inicio, fim]` (`Cp300Replay.cs:1388`, `inclusiveEnd: true`).
- **Efeito em produção:** a cada troca de estado, a API compara a leitura com a classe do estado anterior. Isso gerou **6 dos 47** falsos da API na janela estável 1 (TAG26 às 14:07, 14:22 e 15:09; TAG30 às 14:15; TAG28 e TAG32 às 14:46); 1 falso só no replay (TAG28 às 14:15). Nesses minutos, o replay é otimista em relação à API.
- **Decisão da responsável (23/11):** corrigir **do lado da API**, incluindo o minuto atual na busca do componente. Nova tarefa 41 do backlog (prioridade alta), só planejamento por enquanto.

### 8.5 Lentidão à tarde e falha do Bridge

- **Lentidão [log]:**
  - tempo por predição do PK2: 585 ms (12h) → 801 (13h) → 929 (14h) → 1.323 (15h) → 1.510 ms (16h);
  - ciclo às 12:30: 6,6 s = 4,3 de transporte do Bridge + 0,5 de decodificação + 1,8 do resto da IAApi; às 16:00: 16,9 s = 7,9 + 2,3 + 6,7;
  - cada busca ao Bridge: 130 ms (12h) → 210 (15h) → 318 ms (16h), com o mesmo tamanho de resposta (~1.437 pontos);
  - etapas internas da IAApi também 2 a 3 vezes mais lentas (`BehaviorBaseline` de 38 para 123 ms; `Finalization` de 40 para 138; `Decision` de 16 para 45; `Bridge.Decode` de 64 para 173);
  - o número de buscas de regime é constante (20 por ciclo) e não explica o aumento; a lentidão cresce de forma contínua, sem padrão periódico.
- **Memória [eventos do Windows]:** a máquina tem 7,7 GB de RAM; "pouca memória virtual" às 14:59, 15:26 e 16:00 (java.exe ~1,7 GB, chrome 1,77 GB, node ~1,2 GB, powershell.exe PID 90380 de 0,9 a 1,2 GB). O Kestrel avisou de travamento de mais de 1 s às 12:52 e às 16:00:52.
- **Dump [código + arquivos]:** a cada passada, ele reescreve o JSON inteiro (87 MB no fim) e o CSV inteiro; a última passada levou 4 min 19 s só no CSV.
- **Hipótese mais forte [inferência]:** falta de memória na máquina deixou o Bridge e a IAApi mais lentos ao longo da tarde, com contribuição do Dump. Não foi confirmado que o PID 90380 era o Dump. As decisões não foram afetadas (§8.4).
- **Falha do Bridge [log]:**
  - 16:37:44–16:50:40: o Bridge aceita a conexão e não responde; timeouts de 60 s nas TAG30–33 (o ciclo fechou 8 de 12 em 253 s) e depois nos lotes;
  - 16:50:40: conexão derrubada pelo Bridge (10054): o processo terminou;
  - 16:51:44–17:13:03: conexão recusada em `localhost:5001` (10061) a cada ciclo. O erro das 17:13 é a última dessas falhas;
  - **[eventos do Windows]** o VS Code foi declarado travado e fechado às 16:50:35, 5 s antes da queda; o Dump gravou pela última vez às 16:50:18. Se o Bridge e o Dump estavam em terminais do VS Code, isso explica a queda dos dois [inferência, não confirmado]. Nenhum evento de falha do Bridge; ele estava de volta às 17:17;
  - a causa do travamento das 16:37 não é visível do lado da IAApi; é compatível com a falta de memória [inferência].

### 8.6 Preset 2 de 18/11 (14:53–22:25): perfil do banco × candidato, como na 27.2

- **Como foi medido [replay, offline]:** mesmos passos do `Medir-Perfis.ps1`, rodados à mão, porque o script regera o candidato a partir do CSV e este não cobre 12–13/11. Banco = Q3 da fase 3; candidato = `dados/27_2/cand_1215_1315.json` (`ACA562E4…C22B`, o mesmo da 27.2); TAG22–TAG33; `--historico-causal`; regra P21; regra da decisão 9; estado TAG43; sem regra de noite. Saídas em `dados/rc12_20261119/sessao_c/preset2_sem` e `preset2_combr`.
- **Limitação:** o CSV começa em 18/11 11:12. O histórico tinha **221 min** no início da janela e 673 min no fim, nunca 24 h. **Não se compara direto com a 27.2;** medir de novo com 24 h de histórico (pendência).

| | Sem regime: banco | Sem regime: candidato | `combr`: banco | `combr`: candidato |
|---|---|---|---|---|
| Eventos detectados (de 7) | 4 | 3 | 3 | 2 |
| Falsos fora das falhas | 295 | 283 | 98 | 87 |
| Coincidências | 115 | 160 | 119 | 117 |

- **Eventos:**
  - sem regime, banco: parada do inversor (A01, +0, TAG31+TAG28+TAG30+TAG32), entupimento (A03, +9, TAG23), oscilação (A12, +6, TAG32+TAG28) e vazamento do reservatório (A07, +36, TAG26);
  - com a `combr`: perde a oscilação e o vazamento do reservatório e ganha o desgaste do rotor (A04, +25, TAG27);
  - o candidato perde a parada do inversor nos dois modos (causa não investigada).
- **Regra da decisão 9 (igual nos dois modos):** aceitas TAG23, TAG24, TAG25, TAG26, TAG29 e TAG33; recusadas TAG22 (falsos de 4 → 6) e TAG27, TAG28, TAG30, TAG31 e TAG32 (perdem a detecção da parada do inversor).
- **Falsos por tag com a `combr` (banco → candidato):** TAG22 4 → 6, TAG25 1 → 0, TAG26 30 → 30, TAG27 12 → 12, TAG28 19 → 12, TAG29 11 → 11, TAG30 4 → 0, TAG31 13 → 13, TAG32 4 → 3.
- **B-02 sem regime:** o mesmo padrão da 27.2 (o banco alarma com TAG43 = 2; o candidato, com TAG43 = 0). Com a `combr`, só há falsos com TAG43 = 2.
- **Decisão da responsável (23/11): na demo, retreinar só a TAG29** (a TAG27 foi recusada no preset 2). Substitui "TAG29 e TAG27 (TAG31 opcional)" da 27.2.

### 8.7 Decisões, pendências e lições para a demo (responsável, 23/11/2026)

- **RC-12 aceita com ressalvas;** o regime continua ligado por padrão.
- **Nova tarefa (prioridade alta):** tarefa 41 do backlog (estado do componente no minuto da troca). Só planejar depois; nada implementado.
- **Pendências:**
  - TAG23 sem regime, principal fonte de falsos estáveis;
  - medir o preset 2 de novo com 24 h de histórico;
  - exportar as anomalias da API do ensaio;
  - o Dump reescreve o JSON inteiro a cada passada.
- **Lições para a demo:**
  - o PC tem pouca RAM (7,7 GB);
  - Bridge e API em janelas próprias, fora do VS Code;
  - sem o Dump;
  - fechar programas pesados.
- **Retreino na demo:** só a TAG29.
- **Nada foi alterado** no código, na configuração nem no banco pela sessão C.
