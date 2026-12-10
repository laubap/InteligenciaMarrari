# Como a IA decide: o fluxo completo da IAApi

**Para quem é:** para apresentar a lógica da IA à chefia e à equipe técnica. A linguagem é simples, mas cada etapa diz o arquivo e a classe onde está.

**Data:** 10/12/2026. Branch `feat/intelligence-lab-e2e-validation`, a partir do commit `a123c42`. Escrito só lendo o código, a configuração e os dados de 02/12. Nada foi compilado, testado ou executado. A demo estava no ar e não foi tocada.

**Relação com o `Docs/MAPA_DETECCAO.md` (11/11):** aquele mapa cobre só a detecção estatística da época. Depois dele entraram:
- o regime por estado;
- as regras (faixa, congelado, contador, estado, balanço);
- as relações entre tags;
- o recorte causal;
- o detalhe técnico.

Este documento cobre tudo e passa a ser a visão geral. O mapa antigo fica como histórico (seção 8, item 1).

### Como ler as marcas de evidência

| Marca | Quer dizer |
|---|---|
| **[código]** | Visto no código atual. |
| **[config]** | Valor lido em `appsettings*.json`, em `config/regras/*.json` ou no `tools/Subir-Demo.ps1`. |
| **[log 02/12]** | Visto no log ao vivo `dados/logs/iaapi_20261202_150925.log`. |
| **[replay 02/12]** | Visto na saída do replay offline da tarde de 02/12 (`dados/27_2/correcao_41b/medir_20261203_125434/tarde0212_d2_excl.csv`). |
| **[histórico]** | Registrado no `Docs/BACKLOG.md` ou em outro documento; não foi conferido de novo aqui. |
| **[dedução]** | Conclusão minha, não confirmada no código. Está tudo listado na seção 8. |

---

## 1. Visão geral

```mermaid
flowchart LR
    CLP["CLP do CP300<br/>(simulador)"] -->|tags a cada minuto| PSI4["PSi4 / PowerServer<br/>(historiador: guarda<br/>um ponto por minuto)"]
    PSI4 --> BRIDGE["Bridge<br/>localhost:5001<br/>valores-atuais e /historico"]
    BRIDGE -->|valor atual de todas as tags| API
    BRIDGE -->|histórico de 24 h de cada tag| API
    subgraph API["IAApi (localhost:5145)"]
        LOOP["Ciclo de monitoramento<br/>(1 vez por ~70 s)"] --> NORMAL["Escolhe o 'normal'<br/>(perfil, regime)"]
        NORMAL --> DET["6 detectores<br/>estatísticos"]
        NORMAL --> REG["Regras e relações"]
        DET --> VOTO["Votação ponderada<br/>corte 60"]
        REG --> OU["OU: regra confirmada<br/>também é anomalia"]
        VOTO --> OU
    end
    OU --> BANCO[("Banco ia_config.db<br/>AnomaliasDetectadas<br/>AnomaliasDetalhesTecnicosIa")]
    BANCO --> FRONT["IAFront<br/>(telas, sino)"]
    BANCO --> LIVE["LiveMonitor<br/>(acompanhamento técnico)"]
    CONF["Configuração:<br/>cadastro, arquivo técnico,<br/>treino do perfil, relações"] --> BANCO
```

**As peças, em uma frase cada:**

- **CLP:** o controlador da estação de bombeamento. Aqui é o simulador CP300, não uma planta real.
- **PSi4 / PowerServer:** o "gravador" do processo. Guarda o valor de cada tag minuto a minuto.
- **Bridge:** o "tradutor". Um programa que expõe o PSi4 em HTTP, com duas consultas: o valor atual de várias tags de uma vez e o histórico de uma tag.
- **IAApi:** a IA. A cada ciclo, compara cada tag com o que é normal para ela e decide se é anomalia.
- **Banco (`ia_config.db`):** guarda a configuração (tags, perfis, regras, relações) e o resultado de cada avaliação.
- **Telas:**
  - **IAFront:** a interface do usuário (lista de anomalias, sino, configuração);
  - **LiveMonitor:** um painel técnico, só de leitura, para acompanhar as decisões quase em tempo real.

**Analogia geral:** a IA funciona como um **médico de plantão** que passa em cada leito (tag) a cada minuto e pouco.
- Ele olha o prontuário do paciente: o "normal" daquela tag.
- Seis especialistas dão notas de 0 a 100: os detectores estatísticos.
- A decisão é a **média ponderada** das notas. Se der 60 ou mais, é anomalia.
- Há também **regras fixas**, como "temperatura acima de X é sempre alarme". Basta uma regra confirmar para dar anomalia, qualquer que seja a média.

---

## 2. O ciclo de cada minuto, na ordem em que o código executa

### 2.1 Quem dispara o ciclo e como a leitura chega

**Arquivo:** `Services/MonitoramentoTagsService.cs`, classe `MonitoramentoTagsService` (um `BackgroundService`). [código]

1. **Quais tags:** lê no banco as tags com `IaAtiva = true` (tabela `TagsIaConfig`) e agrupa por cliente.
2. **Valor atual:** faz **uma** consulta ao Bridge com todas as tags do cliente (`Services/BridgeValorAtualService.cs`, `BuscarValoresAtuais`).
   - Se essa consulta falha, o cliente inteiro fica sem avaliação nesse ciclo.
3. **Uma tag por vez:** processa as tags **uma de cada vez**, em sequência (`Services/CurrentValuePredictionService.cs`, `DetectarComValorAtual`).
   - Se uma tag dá erro, só ela é pulada.
   - O valor e o **horário da leitura** (o do Bridge) seguem para a decisão.
4. **Espera:** no fim, espera 1 minuto e recomeça. Por isso o ciclo real é **60 s + o tempo de processar todas as tags**, e algumas tags pulam um minuto de vez em quando.
   - **Exemplo [log 02/12]:** de 16:55 a 17:16, a TAG23 foi avaliada em 16 dos 22 minutos (pulou 16:56, 16:59, 17:03, 17:06, 17:10 e 17:14).
   - **[histórico]** No PREREGISTRO da campanha de dezembro, a avaliação ao vivo é estimada em ~85 % dos minutos.

**Analogia:** o plantonista faz a ronda leito a leito. Quando termina, toma um café de 1 minuto e recomeça. Quanto mais leitos, mais longa a ronda.

### 2.2 Preparação: o que a IA precisa saber da tag

**Arquivos:**
- `Services/PredictionService.cs`, método `Detectar` (orquestrador);
- `Services/AnomalyDetection/Orchestration/PredictionContextLoader.cs`.

[código] A ordem é esta:

1. **Configuração ativa da tag.** Sem ela, a tag não é avaliada.
2. **Horário da leitura** = o do Bridge. Só se vier vazio usa a hora do PC.
3. **Multivariado "sombra" (shadow):** roda, mas **não decide nada** para o PK2.
4. **Perfil treinado** (tabela `PerfisIa`, classe `TagPerfilIa`). **Sem perfil, a tag dá erro e nada é gravado.**
5. **Contexto da tag** (tabela `TagsContextoIa`). O campo `TipoRepresentacao` vira o "tipo da tag" (contínua, digital, contador, set-point...).
6. **Regras cadastradas** da tag (faixa, estado, contador, balanço, relações). São lidas só se a chave daquela regra estiver ligada para o cliente (seção 2.8).

### 2.3 O histórico das últimas 24 h

**Arquivos:**
- `Services/AnomalyDetection/Orchestration/PredictionDetectionPreparationService.cs`, métodos `PrepararAsync` e `RecortarAteLeitura`;
- `Services/BridgeHistoricoService.cs`.

[código + config]

- **Busca:** pede ao Bridge as últimas **24 h** da tag (`Bridge:HorasHistorico = 24`). Remove valores inválidos (NaN/infinito) e duplicados, e ordena.
- **Recorte causal ("não olhar o futuro"):** como o histórico é pedido alguns segundos depois da leitura, ele pode trazer um ponto do mesmo minuto ou posterior. O recorte joga fora tudo o que não é **anterior** à leitura.
  - Ligado na demo (`AnomalyDetection:HistoricoCausal:Habilitado = true`, `appsettings.Development.json`).
  - Exceção: se os pontos a remover passam mais de 30 min da leitura, não recorta (`HistoricoCausalOptions`).
  - **Exemplo [log 02/12]:** "HISTORICO RECORTADO NA LEITURA ... Leitura=17:11:00 Removidos=1".
- **Higiene final:** `src/IAApi.Engine/Detection/Core/DetectionHistorySanitizer.cs` marca "gap crítico" quando um buraco passa de 5× a cadência mediana.
- **Mínimo de 10 pontos:** com menos de 10 pontos válidos, a tag dá erro e nada é gravado.

### 2.4 A escolha do "normal" (baseline)

O "normal" é: **média**, **desvio padrão**, **deadband** (a variação mínima que importa) e o **histórico** que os detectores vão usar. Há três fontes, nesta ordem de preferência. [código]

**1. Perfil treinado (o padrão).** Média, desvio, `VariacaoMinimaRelevante` (o deadband) e `ConfiancaDeadband`, tudo gravado no banco no último treino (seção 3.3). É o "prontuário" da tag.

**2. Regime operacional: o normal do mesmo estado.** Arquivos `Services/AnomalyDetection/OperationalRegimeBaselineProvider.cs` (`Resolve`) e `OperationalRegimeHistoryResolver.cs`.

- **A ideia:** a corrente de uma bomba é uma coisa com set-point 450 e outra com 380; outra com uma bomba girando e outra com duas. O regime escolhe, nas últimas 24 h, **só os pontos em que o processo estava no mesmo estado de agora**, e calcula o normal com eles.
- **Analogia:** comparar a frequência cardíaca de um paciente correndo com a dele correndo, e não com a dele dormindo.
- **Como o estado é lido:**
  - para cada componente do regime (por exemplo TAG42, TAG43 e TAG46), pega o último ponto até o minuto da leitura, com no máximo 2 min de idade;
  - cada ponto do histórico entra se o estado alinhado dele for igual ao atual (tolerância 0,001);
  - com "mapa", vários valores viram um só. Exemplo: `2:2;*:0` quer dizer "Operando = 2, qualquer outro estado = 0".
- **O mínimo de 30 amostras:** se o mesmo estado tem **menos de 30 pontos** nas 24 h, o regime **não é aplicado**. A tag continua com o **perfil global** e o log registra "BASELINE POR REGIME NAO APLICADO ... Usado=perfil global ... Motivo=Histórico insuficiente para o regime operacional atual." (`OperationalRegimeHistoryResolver.cs:162-171`).
  - O 30 é uma coluna do banco, por tag (`minimoAmostras` no arquivo técnico).
  - Há ainda uma trava extra de 10 pontos em `OperationalRegimeBaselineService.cs`.
- **Quando aplica:** a média, o desvio e o deadband são **recalculados na hora** com esses pontos: limpeza por IQR, média, desvio populacional, deadband = P95 das variações. O histórico dos detectores passa a ser só o desse estado.
- **Exemplo [histórico, 07/12]:** depois da troca de set-point 450 → 380 às 13:47, TAG24 e TAG27–32 ficaram no perfil global de 13:47 a 14:16, até juntar 30 pontos do estado novo nas 24 h.
- **Tags do PK2 com regime** [config, `config/regras/tecnica_PK2_demo.json`]:

  | Tags | Componentes do estado |
  |---|---|
  | TAG24 | TAG46 (set-point) |
  | TAG26 | TAG45 (válvula XV-01) |
  | TAG27–TAG32 | TAG42 e TAG43 (estado das bombas: Operando ou não) e TAG46 (380 ou outro) |

  **As outras tags, inclusive a TAG23, usam sempre o perfil global.**
- **Regime combinado:** os componentes 2 em diante só valem com `AnomalyDetection:RegimeCombinado:Habilitado = true`, ligado na demo. [config]
- **Minuto da troca de estado:** o Bridge devolve o período como `[início, fim)`. Sem correção, o minuto da própria leitura ficaria de fora, e a IA compararia a leitura com o estado anterior.
  - A chave `Bridge:HistoricoPeriodoIncluiFim = true`, ligada na demo, pede 1 minuto a mais e corta no fim. Assim o minuto da leitura entra (`BridgeHistoricoService.cs`).
  - Isso também vale para relações e balanço. [código + config; histórico: BACKLOG tarefa 41]

**3. Comportamento conhecido (só se o regime não foi aplicado).** Arquivo `Services/AnomalyDetection/BehaviorProfiles/Runtime/BehaviorRuntimeBaselineProvider.cs`.
- Tenta reconhecer o trecho recente da série como um "comportamento conhecido" já salvo.
- Só substitui o normal se reconhecer e o comportamento for "Normal".
- **[log 02/12]** Para a TAG23: "Nenhum comportamento Known persistido existe para esta tag". Ou seja, não aplicou.

Se alguma dessas etapas dá erro, a IA **segue com o perfil** ("fail-open"): nunca fica sem normal por causa do regime.

### 2.5 Antes dos detectores: validação e tipo da tag

**Validação** (`Services/AnomalyDetection/DetectionInputValidator.cs`, chamada em `EnsembleDetectionService.Detectar`). [código]
- **Erro:**
  - valor não finito;
  - média ou desvio inválidos;
  - histórico vazio;
  - **leitura mais antiga que o último ponto do histórico**.
- **Com erro:** a leitura é gravada como **não anomalia** (nota 0).
- **Só aviso:** buraco no histórico, duplicados e fora de ordem.

**Tipo da tag** (`src/IAApi.Engine/Detection/Behavior/TagBehaviorProfileResolver.cs` e `Services/AnomalyDetection/DetectorApplicabilityPolicy.cs`). [código]
- O tipo vem de três lugares:
  - o tipo declarado (`TipoRepresentacao`), com confiança 0,99;
  - o nome da tag ("setpoint", "contador", "estado"...);
  - a estatística da série.
- Se a tag é **digital, contador ou set-point com confiança ≥ 0,85**, os **6 detectores estatísticos são desligados** para ela. Sobram só as regras cadastradas.
  - Faz sentido: não tem cabimento calcular "desvio padrão" do estado de uma bomba (0, 2, 4).
- **No PK2** [config, `tiposTag` do arquivo técnico]:
  - TAG40 é contador;
  - TAG42, TAG43 e TAG45 são digitais.
- **Exemplo:** a TAG23 em 02/12 saiu como "Unknown", confiança 0. Os detectores ficaram ligados [replay 02/12].

**Tags "só regras"** (`somenteEvidenciaIndependente`, coluna de `TagsIaConfig`). [código + config]
- Nas temperaturas **TAG34–TAG37**, os 6 detectores estatísticos ficam desligados de propósito.
- Essas tags só alarmam por regra: faixa válida, valor congelado e a relação dinâmica com a corrente.
- Se nenhuma regra se aplica, o resultado é "nenhum detector aplicável" e não é anomalia.

### 2.6 Os 6 detectores estatísticos

**Onde:**
- registro em `Services/AnomalyDetection/DependencyInjection/LegacyAnomalyDetectionServiceCollectionExtensions.cs`;
- detectores em `src/IAApi.Engine/Detection/`. [código]

Cada detector devolve uma **nota de 0 a 100**. Para os quatro primeiros, a nota é `(medida ÷ limite) × 100`, limitada a 100 (`DetectorMath.NormalizarPorLimite`). Ou seja:
- **nota 100 = a medida chegou ao limite;**
- nota 50 = está na metade do caminho.

**Deadband: "variação que não importa".** O perfil guarda a **variação mínima relevante**: o P95 das diferenças entre minutos seguidos no treino. Na TAG23 era 19 [replay 02/12].
- Se a leitura está a menos disso do normal, Z, MAD, EWMA e Mudança de patamar dão **nota 0**, por mais que a estatística diga outra coisa (`src/IAApi.Engine/Detection/Core/BaselineProtectionProfile.cs`).
- Isso evita alarme por ruído miúdo numa tag muito estável.
- O deadband também serve de "piso" para a escala. A escala efetiva é o maior entre:
  - o desvio;
  - deadband ÷ limite;
  - 0,1 % do valor de referência.

**Analogia:** o deadband é o "não me chame por isso". Uma balança que oscila 10 g não é motivo de alarme, por mais que essa oscilação seja rara.

| Detector | O que pergunta | Como calcula (resumo) | Limite (= nota 100) | Peso | Nota 0 quando | Não aplicável quando |
|---|---|---|---|---|---|---|
| **Z-Score** (`StatisticalDetector.cs`) | "Quão longe da média está o valor de agora?" | \|valor − média\| ÷ escala efetiva | 3,0 | 0,15 | dentro do deadband | escala inválida |
| **Mediana e MAD** (`MadDetector.cs`) | O mesmo, mas resistente a picos | \|valor − mediana do histórico\| ÷ (1,4826 × MAD) | 3,5 | 0,15 | dentro do deadband | < 10 pontos |
| **EWMA** (`EwmaDetector.cs`) | "A tendência recente está saindo do normal?" | média móvel exponencial (λ = 0,25, ajustado pela cadência) comparada com a média, em escala corrigida | 3,0 | 0,15 | EWMA dentro do deadband | < 10 pontos |
| **Taxa de variação** (`RateOfChangeDetector.cs`) | "Está mudando rápido demais?" | taxa do último minuto comparada com as taxas do histórico: 0,6745 × \|taxa − mediana das taxas\| ÷ MAD das taxas | 3,5 | 0,10 | **não usa deadband** | < 3 pontos |
| **Persistência** (`PersistenceDetector.cs`) | "Está fora há vários minutos seguidos?" | conta as leituras recentes seguidas "fora" (score robusto ≥ 3,5). Nota = (mín(n ÷ 5; 1) × 0,5 + mín(duração ÷ duração mínima; 1) × 0,5) × 100 | 5 leituras e ≥ 1 min (ou 4× a cadência) | 0,10 | nenhuma leitura fora | < 10 pontos |
| **Mudança de patamar** (`LevelShiftDetector.cs`) | "O nível de base mudou?" | compara a mediana dos últimos 10 min com a dos 20 min anteriores. Nota = (mín(deslocamento ÷ 3; 1) × 0,7 + consistência × 0,3) × 100 (`LevelShiftDetector.cs:130-142`) | deslocamento 3,0 e consistência ≥ 0,8 | 0,10 | dentro do deadband | < 3 pontos em uma das janelas |

- **Peso:** valores do `appsettings.json` [config]. O código tem outros padrões (0,20 / 0,20 / 0,20 / 0,15 / 0,15 / 0,10), mas o appsettings prevalece.
- **Consistência:** fração das leituras recentes do mesmo lado da mediana anterior.
- **Sétimo detector, o Isolation Forest** (`Services/AnomalyDetection/IsolationForestDetector.cs`, peso 0,25):
  - só funciona se existir um modelo treinado em `Models/IsolationForest/{cliente}/{tag}.iforest.json`;
  - **para o PK2 não existe nenhum** (só PK7 e TESTE), então ele fica fora da conta. [código]

### 2.7 A votação e o corte de 60

**Arquivo:** `Services/AnomalyDetection/EnsembleDetectionService.cs`, método `Detectar` (linhas 241-265 e 455-469). [código]

```
nota final = Σ (nota do detector × peso) ÷ Σ (pesos dos detectores aplicáveis)
anomalia  = nota final ≥ 60          (AnomalyDetection:EnsembleThreshold)
```

- **Quem entra:** só entram os detectores **aplicáveis** e que **não são regra**. No PK2, sem o Isolation Forest, a soma dos pesos é 0,15 + 0,15 + 0,15 + 0,10 + 0,10 + 0,10 = **0,75**.
  - Por isso cada detector "vale" peso ÷ 0,75: Z, MAD e EWMA valem 20 % da nota cada; Taxa, Persistência e Patamar valem 13,3 % cada.
- **O "sim/não" de cada detector não entra na decisão.** Só as notas contam. Um detector que "acha anomalia" sozinho, com nota 100, contribui no máximo 20 pontos.
- **Analogia:** um júri de 6 jurados com pesos diferentes, em que cada um dá uma nota de 0 a 100. Ganha "anomalia" se a média ponderada chega a 60.
  - Nenhum jurado decide sozinho.
  - Z + MAD + EWMA, os três no máximo, dão exatamente 60.
  - Na prática, é preciso que **vários detectores concordem ao mesmo tempo**.
- **Nota gravada:** o banco recebe `Score = nota final ÷ 20` (linhas 553-554). Uma nota 60,24 é gravada como **3,01**; a nota 100 vira 5,0. As telas mostram ora a nota de 0 a 100, ora o Score.

### 2.8 As regras

**Onde:** um detector por regra, em `src/IAApi.Engine/Detection/`. [código]
- Cada regra tem uma chave em `AnomalyDetection:<Regra>:Habilitado` + `ClientesHabilitados`, desligada por padrão (`EvidenciaIndependenteOptions.cs`).
- **Na demo**, o `tools/Subir-Demo.ps1` liga as seis para o PK2 por variável de ambiente (linhas 203 e 676-677). [config]
- **Valores:** cadastrados no banco pela importação do arquivo técnico (seção 3.2). Os do PK2 vêm de `config/regras/tecnica_PK2_demo.json` e `config/regras/regras_PK2.json`.

| Regra | O que confere | Quando confirma (PK2) | Tags do PK2 |
|---|---|---|---|
| **Faixa válida** (`FaixaValidaDetector.cs`) | A leitura está dentro da escala do instrumento? | Abaixo do mínimo ou acima do máximo. No limite exato, só se a flag daquele lado estiver ligada. Sem tolerância e sem retenção. | TAG22–37 (ex.: TAG23 de 0 a 2500; TAG27/28 de 0 a 500; TAG34/35 de 0 a 2000) |
| **Valor congelado** (`ValorCongeladoDetector.cs`) | O sensor "travou"? | 10 leituras iguais seguidas **e** 10 min. Não alarma se aquele valor já foi um "repouso conhecido" (bomba parada, válvula fechada). Padrões do código. | tags contínuas |
| **Contador de vida** (`ContadorVidaDetector.cs`) | A comunicação está viva? | O contador deve subir 60 por minuto (volta em 60 000). Confirma se a média da janela de 3 min e o último intervalo ficam abaixo de 54/min (tolerância de 10 %). | TAG40 |
| **Estado do equipamento** (`EstadoEquipamentoDetector.cs`) | O equipamento está em Falha? | Valor = 4 (Falha). Parada (0) não é anomalia. | TAG42 (B-01), TAG43 (B-02), TAG45 (XV-01) |
| **Balanço de massa** (`BalancoMassaDetector.cs`) | O nível do reservatório bate com o que entra menos o que sai? | Resíduo = variação do nível − (vazão TAG26 − vazão TAG25) convertida. Confirma se a média de 10 min fica abaixo de −2,95 em 3 janelas seguidas (só a queda alarma). Salto acima de 30,7 deixa o minuto não avaliável. | TAG22 |
| **Relação entre tags** (`RelacaoTagsDetector.cs`) | A tag está coerente com as tags de que depende? | Ver abaixo. | TAG25 (3 relações, uma por combinação de bombas); TAG34–37 (relação dinâmica com a corrente) |

**Relação entre tags: como funciona.** [código; seção 3.4 para a calibração]

- **Modelo estático:** `previsto = intercepto + Σ coeficiente × entrada^p`. Exemplo: a vazão da TAG25 prevista pela frequência (TAG33) e pela pressão (TAG24), só quando a combinação de bombas é a da condição.
- **Modelo dinâmico, com τ:** para grandezas lentas como a temperatura, o previsto anda devagar até o equilíbrio, **1/τ do caminho por minuto**.
  - É um filtro de 1ª ordem: `previsto += (equilíbrio − previsto) ÷ τ`.
  - **Analogia:** uma panela no fogo não esquenta na hora em que se aumenta a chama. O τ diz quanto ela demora.
- **Desvio:** média do resíduo (real − previsto) numa janela de **10 min**.
- **Confirma quando as duas condições valem juntas** (`RelacaoTagsDetector.cs:286-305` e `:415-428`):
  - |desvio| passa da **tolerância** em **3 janelas seguidas**, terminando em T, T−1 e T−2 (persistência 3);
  - **o resíduo do próprio minuto também passa da tolerância, no mesmo sentido**. Assim, a relação que voltou ao normal desliga o alarme no mesmo minuto.
- **"Não avaliável"** (não pesa nem a favor nem contra):
  - minuto faltando;
  - condição de estado falsa em algum minuto da janela (ex.: a bomba da condição parou);
  - valor fora do domínio;
  - descontinuidade, que bloqueia por 10 min.
- **O alarme da relação vira anomalia na tag prevista** (TAG25 ou TAG34–37), não nas entradas.

### 2.9 Como regra e votação se combinam

**Arquivo:** `EnsembleDetectionService.cs`, linhas 246-256, 396-430 e 474-489. [código + replay 02/12]

- **As regras não entram na média.** Elas têm peso 0 e ficam de fora da conta. No CSV do replay aparecem com `peso=0` e `participou=0`.
- **Regra confirmada = anomalia, qualquer que seja a média ("OU").** A nota final vira o máximo entre a média e 100, ou seja, 100.
- **Regra nunca apaga alarme.** Se a média deu ≥ 60 e nenhuma regra confirmou, continua sendo anomalia. Regra não aplicável ou não confirmada não muda nada.
- **Sem nenhum detector estatístico aplicável** (tags digitais, contador, "só regras"): a regra decide sozinha.
- **Analogia:**
  - a votação é o **júri**;
  - as regras são o **alarme de incêndio**: se ele toca, é emergência, não importa o que o júri ache;
  - e o alarme não pode mandar o júri calar.

### 2.10 Decisão final e mensagem

- **Decisão final** (`src/IAApi.Application/Runtime/Decision/RuntimeAnomalyDecisionResolver.cs`). [código + config]
  - Existe uma camada "runtime/canário" que poderia mudar a decisão, mas ela só vale para o cliente PK7 (`RuntimeDecision.AllowedClientIds = ["PK7"]`).
  - A fusão multivariada também é só do PK7 e está desligada (`MultivariateOperationalPromotion.Enabled = false`).
  - **Para o PK2, a decisão final é exatamente a do ensemble + regras.**
- **Pós-decisão** (`Services/AnomalyDetection/Orchestration/PredictionPostDecisionAnalysisService.cs`). [código]
  - Calcula tendência, tags relacionadas, **risco** e mensagem.
  - **Não muda a decisão.**
  - O risco (`Services/RiskScoreService.cs`) soma pontos:
    - anomalia: +35;
    - Score ≥ 6: +25; ≥ 3: +15; ≥ 2: +5;
    - criticidade da tag;
    - tags relacionadas anômalas.
  - Classifica em normal, baixo, médio, alto (≥ 60) ou crítico (≥ 80).
- **Interpretação em texto:** pode ser feita por um modelo de linguagem (`Llm:Habilitado = true` no appsettings). Nunca muda a decisão. **[log 02/12]** As 1480 interpretações saíram todas com "Gerado por LLM: False", ou seja, o texto padrão.

### 2.11 O que é gravado: anomalia, detalhe técnico e sino

**Toda leitura é gravada, anômala ou não** (`Services/AnomaliaHistoricoService.cs`, `Registrar`, chamado por `PredictionFinalizationService`). Tabela `AnomaliasDetectadas`. [código]
- **Campos principais:**
  - `EhAnomalia` (sim/não);
  - `Score` (nota ÷ 20);
  - mensagem;
  - risco;
  - **`DataDeteccao` = hora do processamento**, não a hora da leitura. Exemplo: a leitura das 17:11:00 foi gravada às ~17:11:28.
- Não há coluna "origem" ou "regra": quando uma regra confirma, a frase dela vai na mensagem (ex.: "Bomba B-01 em Falha (estado 4)").

**Detalhe técnico: só para as anomalias** (`Services/DetalheTecnico/DetalheTecnicoCaptura.cs`). Tabela `AnomaliasDetalhesTecnicosIa`. [código]
- **Hora da leitura:** `DataHoraLeitura`, a do Bridge.
- **JSON** com:
  - a nota, a nota mínima (60);
  - a faixa normal e a origem do normal (perfil, regime, comportamento);
  - cada detector com nota, peso e explicação;
  - as regras;
  - as relações, marcando a decisiva.
- **Consulta:** `GET /api/anomalias/{id}/detalhe-tecnico`. Leituras anômalas com até 5 min entre elas formam um episódio.

**O sino** (fica no IAFront, não na IAApi). Arquivos do IAFront: `src/components/Header/Header.tsx`, `src/services/anomalias.ts` (`listarNotificacoes`) e `src/utils/episodiosAnomalia.ts`. [código]
- A cada **30 s**, pede `GET /api/anomalias?clienteId=...&desde=agora − 24 h`.
- Fica só com as leituras em que **`ehAnomalia` é verdadeiro ou o risco é alto/crítico**.
- Agrupa em **episódios**: mais de 5 min sem leitura anômala da mesma tag começa outro episódio.
- Mostra no máximo **10 avisos**, um por episódio.
- **Consequência:** o sino pode mostrar "Risco elevado" numa leitura que **não** é anomalia, se o risco somar ≥ 60 por criticidade e relacionadas. Pelas contas do `RiskScoreService`, isso é possível; se acontece no PK2 não foi verificado.

---

## 3. Os fluxos de configuração

### 3.1 Cadastro de tags

[código]

- **Ativar ou desativar uma tag:** `POST /api/tags/configurar` (`Controllers/TagConfigController.cs`) grava `TagsIaConfig` (`IaAtiva`). **Pela tela:** sim (Tags).
- **Apagar:** `DELETE /api/tags/{cliente}/{tag}` recusa se a tag tiver qualquer configuração ou histórico.
- **Contexto da tag:** `POST /api/tags/contexto` grava em `TagsContextoIa` o tipo (`TipoRepresentacao`), descrição, criticidade e equipamento. **Pela tela:** sim (diálogo de contexto).
- **Sem perfil treinado, a tag cadastrada não é avaliada** (seção 2.2).

### 3.2 Importação do arquivo técnico

**Arquivos:**
- `Controllers/ImportacaoTecnicaController.cs`;
- `Services/ImportacaoTecnica/ImportacaoTecnicaService.cs` e `ItemTecnico.cs`.

**Pela tela:** sim (Configuração técnica). [código]

**Analogia:** é o "manual técnico" da planta. Diz quais tags são digitais, qual é a escala de cada instrumento, quais estados são falha, quais regimes existem.

- **Prévia** (`POST /api/importacao-tecnica/{cliente}/simular`): não grava. Mostra, item a item:
  - **entra:** novo;
  - **muda:** existe com outro valor;
  - **sai:** existe no banco e não está no arquivo, numa seção presente;
  - **igual**;
  - **ignorada:** tag não cadastrada.
  - Mostra também os avisos: `secao_ausente`, `detector_desligado`, `tag_sem_perfil`, `tipo_muda_deteccao`...
- **Aplicar** (`.../aplicar?hash=`): numa transação só, refaz a prévia e confere que o hash é o mesmo que o usuário viu. Grava, relê o banco para conferir e confirma.
- **Regra das seções:**
  - seção presente **substitui** a do cliente;
  - `[]` limpa;
  - seção ausente não é tocada.
  - A importação **não cadastra tags** e **não mexe nas relações** (`relacoesTags` é ignorada).

| Seção | Tabela | Afeta a decisão? |
|---|---|---|
| `tiposTag` | `TagsContextoIa.TipoRepresentacao` | Sim: o tipo pode desligar os detectores estatísticos (2.5). |
| `equipamentosTag` | `TagsContextoIa.Equipamento` | Não, só texto. |
| `regimes` | `TagsRegimesOperacionaisIa` + `TagsRegimesComponentesIa` | Sim: o normal por estado (2.4). |
| `faixaValida`, `estadoEquipamento`, `contadorVida`, `balancoMassa` | uma tabela por regra | Sim: regras (2.8). |
| `valorCongelado` | `TagsValoresCongeladosIa` | Gravado, mas o detector ainda usa os padrões do código (seção 8). |
| `somenteEvidenciaIndependente` | `TagsIaConfig` | Sim: "só regras" (2.5). |
| `comparacaoClp` | `ComparacoesClpIa` | Não: só a tela IA × CLP lê. |

### 3.3 Treino do perfil

**Arquivos:**
- `Controllers/PerfilTagController.cs`;
- `Services/PerfilTagService.cs` (`TreinarPerfil`, `SimularPerfilPorPeriodo`, `GravarPerfilSimulado`);
- `Services/TagProfileStatisticsCalculator.cs`;
- `Services/HistoricoLimpezaService.cs`.

[código]

**Analogia:** o treino "tira a foto" do comportamento normal da tag num período escolhido e guarda como prontuário.

**Caminho da tela, em duas etapas:**
1. **Simular com um período** (`inicio`/`fim`, de [início, fim)):
   - exige pelo menos **720 pontos** e no máximo **7 dias**;
   - **não grava**;
   - o candidato fica 15 min na memória da API.
2. **Gravar o candidato** (`simulacaoId`): grava exatamente o que foi mostrado. Recusa se o perfil atual mudou nesse meio-tempo.

**Caminho antigo**, sem a tela: treinar com as "últimas 24 h" e gravar direto.

**O que é calculado:**
1. **Limpeza por IQR:** ficam só os valores entre Q1 − 1,5 × IQR e Q3 + 1,5 × IQR, para não "aprender" picos.
2. **Média** e **desvio padrão** (populacional), mínimo e máximo.
3. **Deadband** (`VariacaoMinimaRelevante`) = **P95 das diferenças absolutas entre valores consecutivos**. Se esse P95 for ~0, usa a variação média.
4. **Confiança do deadband**, de 65 a 98: depende de quantos pontos havia, de quantos outliers e de quantas diferenças zero.

**O que é guardado:**
- tabela `PerfisIa`: média, desvio, deadband, confiança e totais;
- a versão anterior vai para `PerfisVersoesIa`, para poder **restaurar**;
- carimbo (hash) da linha, para detectar alteração concorrente.

**Avisos da prévia** (não bloqueiam): período curto, buracos, maioria de zeros, valor congelado, ≥ 10 % removidos pelo IQR, anomalias no período, mudança grande em relação ao perfil atual.

**"Treino por estado"** (`Services/EstadosRegimeTreino.cs`) é **só informativo**. Mostra, para tags com regime, quantos pontos cada estado teria; não entra no perfil gravado.

**[histórico]** Os perfis da demo ("D2") foram treinados pela tela com o período 26/11 09:00 → 27/11 09:00 para as 20 tags (decisão de 03/12, BACKLOG).

### 3.4 Calibração das relações

**Arquivos:**
- `Controllers/RelacoesTagsController.cs`;
- `Services/RelacoesTags/RelacaoTagsCalibracaoService.cs` e `CalibracaoRelacaoTags.cs`;
- `Services/RelacoesTags/RelacaoTagsGravacaoService.cs`.

**Pela tela:** sim (Relações entre tags). [código]

1. **Prévia** (`POST /api/relacoes-tags/simular`):
   - **Escolhas na tela:** tag prevista, até 4 entradas (com expoente de 0,5 a 3), condição de estado (ex.: TAG42 = 2 e TAG43 = 0), período (até 7 dias) e, opcionalmente, τ.
   - **Dados:** 1 ponto por minuto. Valem só os minutos com todas as tags **e** a condição verdadeira.
   - **Mínimo:** **300 minutos válidos**.
2. **Fórmula:** mínimos quadrados com intercepto: `previsto = b0 + Σ bi × entrada_i^p`.
3. **Tolerância:**
   - calcula o desvio médio (real − previsto) em janelas de 10 min;
   - `tolerância = 6 × 1,4826 × MAD desses desvios`, ou seja, ~6 "desvios robustos";
   - grava pronta na linha; a detecção não recalcula.
4. **τ:** **não é estimado pela API**: vem digitado no pedido (1 a 2000 min).
   - Com τ, o ajuste é feito em "malha aberta", com o filtro de 1ª ordem.
   - O botão "Sugerir τ" do IAFront chama uma rota que a IAApi não tem; só funciona no modo falso.
5. **Persistência** = 3 janelas e **janela** = 10 min: padrões do código, a tela não muda.
6. **Avisos** (não bloqueiam): R² < 0,9, aplicável em < 20 % do tempo, folga alta, buracos, congelado, anomalias no período, estados misturados.
   - **Atenção:** minutos com anomalia **não** são retirados do ajuste.
7. **Aplicar:** grava o candidato em `TagsRelacoesIa`, ativo, e a versão anterior em `TagsRelacoesVersoesIa`.
   - Há também **desativar** (o rollback), **ativar**, **restaurar anterior** e **apagar** (só relação inativa).
   - O **carimbo** é o hash da linha. A detecção não usa; serve para recusar alteração concorrente.

### 3.5 Isolation Forest (não usado no PK2)

`POST /api/ml/isolationforest/treinar` (`Services/ModelTraining/IsolationForestTrainingService.cs`) gera um arquivo de modelo por tag. Não há tela para isso, e **não existe modelo para o PK2**. [código]

---

## 4. Ao vivo × replay × placar

| Aspecto | **Ao vivo** (API) | **Replay offline** (`tools/Cp300OfflineReplay/Cp300Replay.cs`) | **Placar** (`tools/Cp300OfflineReplay/Cp300Placar.cs`) |
|---|---|---|---|
| Para que serve | Detectar de verdade, com a demo no ar | Reprocessar um período gravado, com a mesma lógica, sem mexer em nada | Dar nota à IA contra as falhas injetadas |
| De onde vêm os dados | Bridge (valor atual e histórico) | Um CSV exportado do Bridge; banco em memória; não acessa Bridge nem banco real | O CSV de decisões do replay (ou exportado da IA ao vivo) + o CSV com os slots de falha |
| Frequência | Um ciclo a cada ~70 s; algumas tags pulam minutos | **Toda tag, todo minuto**, sem atraso | — |
| Histórico de 24 h | `[agora − 24 h, agora]` + recorte causal (< leitura) | `[t − 24 h, t)`, causal por construção | — |
| Histórico por período (regime, relação, balanço) | Com `HistoricoPeriodoIncluiFim` (ligada na demo): `[início, fim]` | Modo `incl` `[início, fim]` (padrão); `excl` imita o Bridge sem correção; `excl_f` = `excl` + a mesma correção da API | — |
| Código da decisão | `PredictionService.Detectar` | **O mesmo** `PredictionService`, com as peças montadas à mão | — |
| O que não existe no replay | — | multivariado sombra, comportamento conhecido, runtime/canário, Isolation Forest, detalhe técnico, texto do LLM | — |
| Hora gravada | Hora do processamento (`DataDeteccao`) | Hora da leitura | — |

- **[histórico, BACKLOG tarefa 41]** Na tarde de 02/12 (perfis `d2`), o replay em modo `excl` reproduziu as decisões ao vivo daquele dia em 1480 de 1480. Naquele dia, a correção `HistoricoPeriodoIncluiFim` ainda não existia.
- **[dedução]** Com a correção ligada (demo atual), o ao vivo deve corresponder ao `excl_f`, que na medição de 03/12 deu igual ao `incl`. O BACKLOG diz que isso **falta conferir ao vivo**.

**Placar:**
- **Falha:** cada falha injetada é reconhecida pelos slots do simulador:
  - código em TAG61, TAG65 e TAG69;
  - alvo em TAG62, TAG66 e TAG70 (1 = B-01, 2 = B-02, 0 = a bomba principal pela TAG44).
- **Tags que contam:** o mapa `placar_falhas_cp300.json` diz quais tags cada falha deve afetar.
- **Exclusão:** uma tag que alarmou nos 20 min antes da falha é excluída.
- **"Detectado":** a primeira sequência de **3 minutos seguidos** com alarme numa tag da falha, dentro do período da falha. Sequências menores são relatadas como "sinal breve".

**Script da campanha de dezembro.** A campanha usa um script próprio de medição. Pelo PREREGISTRO, há duas definições:
- **IA3:** a primeira leitura em que uma tag da falha completa 3 leituras avaliadas seguidas com alarme;
- **IA1:** a primeira leitura com alarme.

**`Compare-Replay.ps1`:** roda 12 replays e compara byte a byte com uma referência congelada. **"0 diferenças" prova só que o replay padrão não mudou depois de uma alteração.** Não compara replay com o ao vivo. [código]

**LiveMonitor** (`tools/IAApi.LiveMonitor`):
- só lê da API, sem disparar detecção (`GET /api/anomalias` a cada 2 s, gráfico de 2 h a cada 60 s);
- mostra a hora do processamento e, com chave, o diagnóstico de cada detector;
- **não mostra replay nem placar.** [código]

---

## 5. Exemplo passo a passo: falha 03, 02/12, TAG23 (pressão de sucção)

**Fontes:**
- log ao vivo `dados/logs/iaapi_20261202_150925.log`;
- replay `tarde0212_d2_excl.csv`, que reproduz as decisões daquele dia [histórico, BACKLOG];
- BACKLOG.

**Contexto [histórico]:**
- falha 03 (obstrução do filtro de sucção) injetada às **17:05** de 02/12, no simulador;
- perfis das 20 tags treinados pela tela às 15:38:44;
- a TAG23 não tem regime nem regra além de faixa e congelado.

**Passo 1. Leitura.**
- Às 17:11:28, a ronda chegou à TAG23. O Bridge informou o valor **1253** com horário **17:11:00**.
- O histórico de 24 h veio com 1427 pontos. O recorte causal tirou 1, o próprio 17:11. [log 02/12]

**Passo 2. O normal.**
- **Baseline global** (perfil): **média 1349,35**, **desvio 53,63**, **deadband 19**, confiança 0,94 [replay 02/12].
  - O texto do log diz "média histórica 1349,3138": ver seção 8.
- Motivo registrado: "Baseline global do perfil ativo mantido porque o baseline de regime operacional não foi aplicado". A TAG23 não tem regime.
- Comportamento conhecido: nenhum ("Nenhum comportamento Known persistido") [log 02/12].

**Passo 3. Validação e tipo.**
- Entrada válida.
- Tipo "Unknown", confiança 0: os 6 detectores ficam ligados [replay 02/12].

**Passo 4. Os detectores às 17:11** [replay 02/12; o log ao vivo confirma Z 59,87, MAD 37,70, Taxa 100 e nota final 60,22].

| Detector | Medida | Nota | Peso | Contribuição (nota × peso ÷ 0,75) |
|---|---|---|---|---|
| Z-Score | \|1253 − 1349,35\| ÷ 53,63 = **1,80** (limite 3) | 59,9 | 0,15 | 11,98 |
| Mediana e MAD | score robusto 1,32 (limite 3,5) | 37,7 | 0,15 | 7,54 |
| EWMA | média exponencial em 1294,2, caindo | 90,7 | 0,15 | 18,14 |
| Taxa de variação | **−43 por minuto**, muito fora das taxas normais | **100** | 0,10 | 13,33 |
| Persistência | 0 leituras seguidas fora | 0 | 0,10 | 0 |
| Mudança de patamar | a mediana recente começou a descer | 69,3 | 0,10 | 9,25 |
| **Nota final** | | | **0,75** | **60,24 ≥ 60 → ANOMALIA** |

- **O Z sozinho estava "dentro do limite"** (1,80 < 3). Mesmo assim, a combinação de uma queda rápida (Taxa 100), da tendência (EWMA 91) e do começo de mudança de patamar passou do corte. É o "júri" funcionando: nenhum detector sozinho decidiu.
- **Regras:**
  - faixa válida: 1253 está dentro de 0–2500, não confirma;
  - valor congelado: 1 leitura igual, não confirma;
  - estado, contador, balanço e relação: não cadastrados para a TAG23.
  - Peso 0, fora da média: nenhuma regra mudou a decisão [log e replay 02/12].
- **Decisão final:** o PK2 está fora do canário, então vale o ensemble [log 02/12: "LegacyScore=60.22"].

**Passo 5. Gravação.**
- Linha em `AnomaliasDetectadas` com `EhAnomalia = true` e `Score = 3,01` (60,22 ÷ 20). `DataDeteccao` ≈ 17:11:28, a hora do processamento.
- Mensagem: "Foi detectada uma anomalia na tag 'PK2.TAG23', com score 60.22/100 e severidade 'Alta' ... Taxa de variação" [log 02/12].
- **[código atual]** Com a versão de hoje, essa leitura também geraria uma linha em `AnomaliasDetalhesTecnicosIa`. Não conferi se ela existia em 02/12.

**Os minutos em volta** [replay 02/12, todo minuto; ao vivo, só os minutos avaliados]:

| Minuto | Valor TAG23 | Nota (replay) | Nota (ao vivo) | Decisão | O que pesou |
|---|---|---|---|---|---|
| 17:04 | 1334 | 7,2 | 7,23 | normal | quase tudo no deadband |
| 17:05 | 1335 | 6,5 | 6,50 | normal | (falha injetada neste minuto) |
| 17:06 | 1312 | 21,8 | não avaliado | normal | Taxa 63 |
| 17:07 | 1308 | 22,7 | 22,71 | normal | EWMA começa (35) |
| 17:08 | 1277 | 43,3 | 43,26 | normal | Taxa 85, EWMA 56, Z 45 |
| 17:09 | 1302 | 37,0 | 36,95 | normal | o valor subiu um pouco |
| 17:10 | 1296 | 26,4 | não avaliado | normal | Patamar volta a 0 |
| **17:11** | **1253** | **60,2** | **60,22** | **ANOMALIA** | 1º alarme (+6 min) |
| 17:12 | 1247 | 55,4 | 55,32 | normal | Taxa caiu para 17 (queda de só 6) |
| 17:13 | 1230 | 63,7 | 63,67 | ANOMALIA | EWMA 100, Patamar 100 |
| 17:14 | 1169 | 81,0 | não avaliado | ANOMALIA | Z 100, Taxa 100 |
| 17:15 | 1160 | 71,9 | 71,89 | ANOMALIA | Z 100, EWMA 100 |
| 17:16 | 1091 | 88,0 | 88,00 | ANOMALIA | todos altos; Persistência 10 |

- **Ao vivo:** o 1º alarme foi às 17:11 (**+6 min**).
- **Placar** (3 minutos seguidos): a detecção conta a partir de 17:13 (**+8 min**), porque 17:12 ficou em 55,4.
- **A lição do 17:12:** a nota oscila perto do corte no começo de uma falha lenta. Basta a taxa de queda diminuir num minuto para a média cair abaixo de 60.

---

## 6. Tabela de parâmetros

Legenda da última coluna:
- **"Tela"**: muda por uma tela do IAFront;
- **"Arquivo técnico"**: muda importando o arquivo pela tela Configuração técnica;
- **"Não"**: só mudando o appsettings, uma variável de ambiente ou o código, e reiniciando a API.

| Parâmetro | Valor atual | Onde fica | Muda pela tela? |
|---|---|---|---|
| Corte da votação (`EnsembleThreshold`) | 60 | `appsettings.json` | Não |
| Pesos Z / MAD / EWMA | 0,15 / 0,15 / 0,15 | `appsettings.json` (código: 0,20 cada) | Não |
| Pesos Taxa / Persistência / Patamar | 0,10 / 0,10 / 0,10 | `appsettings.json` (código: 0,15 / 0,15 / 0,10) | Não |
| Peso do Isolation Forest | 0,25 (sem efeito no PK2) | `appsettings.json` | Não |
| Limite do Z | 3,0 | `appsettings.json` | Não |
| Limite do MAD | 3,5 | `appsettings.json` | Não |
| EWMA: λ e limite | 0,25 e 3,0 | `appsettings.json` | Não |
| Limite da Taxa de variação | 3,5 | `appsettings.json` | Não |
| Persistência: leituras e minutos | 5 e 1 | `appsettings.json` | Não |
| Patamar: janelas, limite e consistência | 20 min / 10 min, 3,0, 0,8 | `appsettings.json` | Não |
| `MinHistoryPoints` | 30 (**sem efeito** no caminho ao vivo) | `appsettings.json` | Não |
| Mínimo de pontos para avaliar | 10 | código (`PredictionDetectionPreparationService`) | Não |
| Janela do histórico | 24 h | `appsettings.json` (`Bridge:HorasHistorico`) | Não |
| Recorte causal | ligado; tolerância de 30 min | `appsettings.Development.json` + código | Não |
| Período inclui o fim (correção 41.B) | ligado | `appsettings.Development.json` | Não |
| Regime combinado | ligado | `appsettings.Development.json` | Não |
| Tags proibidas como regime | TAG60–81 do PK2 | `appsettings.Development.json` | Não |
| Intervalo do ciclo | 1 min + processamento | código (`MonitoramentoTagsService`) | Não |
| Runtime/canário e fusão multivariada | só PK7; promoção desligada | `appsettings.json` | Não |
| Perfil: média, desvio, deadband, confiança | por tag (ex.: TAG23 1349,35 / 53,63 / 19 / 0,94 em 02/12) | banco (`PerfisIa`) | **Tela** (Treino do perfil) |
| Limpeza do treino (IQR) | fator 1,5 | código (`HistoricoLimpezaService`) | Não |
| Deadband do treino | P95 das diferenças consecutivas | código (`TagProfileStatisticsCalculator`) | Não |
| Treino por período: limites | ≥ 720 pontos, ≤ 7 dias, prévia vale 15 min | código (`TreinoPerfilOptions`) | Não |
| Regime: tags e componentes | TAG24, TAG26, TAG27–32 (2.4) | banco (`TagsRegimesOperacionaisIa`) | **Arquivo técnico** |
| Regime: lag, alinhamento, mínimo, tolerância | 0 min, 2 min, **30 amostras**, 0,001 | banco | **Arquivo técnico** |
| Tipo da tag | TAG40 contador; TAG42/43/45 digital | banco (`TagsContextoIa`) | **Tela** (contexto) ou **arquivo técnico** |
| "Só regras" | TAG34–37 | banco (`TagsIaConfig`) | **Arquivo técnico** |
| Chaves das 6 regras | ligadas para o PK2 | variável de ambiente no `tools/Subir-Demo.ps1` | Não |
| Faixa válida | por tag (ex.: TAG23 0–2500) | banco | **Arquivo técnico** |
| Valor congelado | 10 leituras, 10 min, 30 anteriores, 0,60, repouso 10 min | código (`EvidenciaIndependenteOptions`) | Não |
| Contador de vida | +60/min, máximo 59999, tolerância 10 %, janela 3 min | banco (avanço e máximo) + código | Arquivo técnico (parte) |
| Estado anômalo | 4 = Falha (TAG42, TAG43, TAG45) | banco | **Arquivo técnico** |
| Balanço de massa | déficit −2,95; salto 30,7; janela 10; persistência 3 | banco (déficit e salto) + código | Arquivo técnico (parte) |
| Relações: coeficientes, tolerância, τ, condição | por relação | banco (`TagsRelacoesIa`) | **Tela** (Relações entre tags) |
| Relações: janela, persistência, multiplicadores | 10 min, 3, tolerância 6×, descontinuidade 8× | código (`EvidenciaIndependenteOptions`) | Não |
| Calibração: mínimos e avisos | ≥ 300 min, ≤ 4 entradas, ≤ 7 dias; R² 0,9; 20 %; folga 0,8 | código (`RelacaoTagsCalibracaoOptions`) | Não |
| Isolation Forest | 100 árvores, amostra 256, janela 10, limiar 0,62, mínimo 50 | `appsettings.json` | Não |
| Interpretação por LLM | ligada | `appsettings.json` (`Llm`) | Não |
| Risco: cortes | médio 35, alto 60, crítico 80 | código (`RiskScoreService`) | Não |
| Sino | a cada 30 s, últimas 24 h, episódio 5 min, 10 avisos | IAFront (`VITE_ANOMALIAS_HORAS`, `VITE_EPISODIO_INTERVALO_MIN`) | Não (configuração do front) |
| Detalhe técnico: episódio | 5 min | código (`DetalheTecnicoService`) | Não |

---

## 7. Glossário

- **Tag:** uma variável medida do processo (ex.: TAG23 = pressão de sucção). Cada uma tem um valor por minuto.
- **Perfil (baseline):** o "normal" aprendido de uma tag: média, desvio padrão e deadband, calculados num período escolhido.
- **Regime operacional:** o estado do processo que muda o normal de uma tag (quais bombas giram, qual set-point). Com regime, o normal é calculado só com os pontos do mesmo estado.
- **Desvio padrão (σ):** o tamanho típico da variação em torno da média.
- **IQR (intervalo interquartil):** a distância entre o 1º e o 3º quartil. Serve para tirar picos do treino (fica o que está a até 1,5 IQR dos quartis).
- **P95:** o valor abaixo do qual estão 95 % dos casos.
- **Deadband (variação mínima relevante):** a variação que não interessa. Dentro dela, os detectores dão nota 0. No treino, é o P95 das diferenças entre minutos seguidos.
- **Z-Score:** quantos desvios padrão o valor está longe da média.
- **Mediana:** o valor do meio; não se deixa puxar por picos.
- **MAD (desvio absoluto mediano):** a mediana das distâncias à mediana. É o "desvio padrão robusto": multiplicado por 1,4826, equivale ao σ quando os dados são normais.
- **EWMA (média móvel exponencial):** uma média que dá mais peso aos minutos recentes (λ = 0,25: cada minuto novo pesa 25 %). Mostra a **tendência**.
- **Taxa de variação:** quanto o valor mudou por minuto.
- **Mudança de patamar (level shift):** o nível de base mudou e ficou. Compara a mediana dos últimos 10 min com a dos 20 min anteriores.
- **Persistência:** quantos minutos seguidos a tag ficou "fora".
- **Ensemble / votação:** a média ponderada das notas dos detectores. Anomalia se der ≥ 60.
- **Nota (0–100) e Score (0–5):** a nota é o resultado da votação; o banco grava `Score = nota ÷ 20`.
- **Evidência independente / regra:** um detector de regra fixa (faixa, congelado, estado, contador, balanço, relação). Fica fora da média; se confirma, é anomalia ("OU").
- **Relação entre tags:** uma fórmula que prevê uma tag a partir de outras. Alarma quando a tag real se afasta do previsto por mais que a tolerância.
- **Tolerância (da relação):** quanto o desvio médio de 10 min pode se afastar do previsto. É 6 × o desvio robusto medido na calibração.
- **τ (tau, constante de tempo):** quantos minutos uma grandeza lenta (ex.: temperatura) leva para responder. A cada minuto, o previsto anda 1/τ do caminho até o equilíbrio.
- **Persistência (da relação):** quantas janelas seguidas o desvio precisa ficar fora (3).
- **Condição de estado:** a situação em que uma relação vale (ex.: só B-01 operando). Fora dela, a relação é "não avaliável".
- **Carimbo:** o hash de uma linha de configuração. Serve para recusar alterações feitas em cima de uma versão desatualizada.
- **Recorte causal:** tirar do histórico tudo o que não é anterior à leitura, para a IA não "ver o futuro".
- **Fail-open:** se uma etapa opcional falha, a IA segue com o padrão em vez de parar.
- **Canário:** ligar uma lógica nova só para um cliente de teste (aqui, o PK7).
- **Replay:** reprocessar dados gravados com a mesma lógica, fora da API.
- **Placar:** a conta de quantas falhas injetadas a IA detectou, e com quanto atraso.
- **Episódio:** leituras anômalas seguidas da mesma tag, com no máximo 5 min entre elas. O sino mostra um aviso por episódio.

---

## 8. O que eu não tenho certeza

Tudo abaixo é dedução, inferência dos relatórios de leitura ou ponto não conferido.

1. **Este documento × `MAPA_DETECCAO.md`:** proponho que este substitua o mapa de 11/11 como visão geral, com o mapa mantido só como histórico. Pela regra do `CLAUDE.md`, isso deveria ser registrado no `Docs/BACKLOG.md`. **Não registrei**, porque o pedido era fazer commit só deste arquivo.
2. **Ao vivo de hoje = replay `excl_f` (= `incl`):** é dedução. Ela vem de a chave `HistoricoPeriodoIncluiFim` estar ligada no Development. O BACKLOG (tarefa 41) diz que falta conferir ao vivo.
3. **Ambiente da demo:** assumi Development. Confirmado só no registro da subida de 10/12 (`Ambiente: Development`); não conferi as outras subidas.
4. **Valores das relações no banco da demo:** não abri o banco. Os números de exemplo das relações (seção 2.8) vêm do `regras_PK2.json`, que o próprio arquivo marca como "só para o replay". As relações da demo foram calibradas pela tela e podem ter outros coeficientes e tolerâncias.
5. **Média da TAG23 em 02/12:**
   - o log ao vivo diz "média histórica 1349,3138", e o replay `d2` usa 1349,34979;
   - as notas diferem na 2ª casa (60,22 × 60,24), sem mudar a decisão em nenhum minuto avaliado;
   - a causa (perfil exportado num instante um pouco diferente, ou arredondamento na mensagem) não foi conferida.
6. **O bloco "LIMPEZA DE HISTORICO POR IQR" com ~200 pontos no log da TAG23:** deduzo que seja a caracterização do episódio recente pelo comportamento conhecido. O episódio crescia 1 ponto por minuto e começava perto da troca de set-point das ~13:46. Não confirmei no código. Não afeta a decisão.
7. **Linha "B3.20.11 RUNTIME ... Regime=TransitionSuspected" no log:** é o contexto funcional do runtime. Para o PK2, pelo código, não muda a decisão, mas não estudei o que ele calcula.
8. **Tipo declarado → bloqueio dos detectores nas TAG40/42/43/45:** a importação grava `TipoRepresentacao`. Não conferi se os textos do arquivo ("contador", "digital") batem exatamente com os que o `TagBehaviorProfileResolver` reconhece (ele exige igualdade exata).
9. **Valor congelado por tag:** a seção `valorCongelado` é gravada no banco. Pelo relatório de leitura, o detector ainda usa só os padrões do código. Não conferi linha a linha.
10. **Confiança do deadband:** pelo que li, ela só é registrada e não muda nenhuma nota. Não fiz busca exaustiva de todos os usos.
11. **"Sugerir τ" sem rota na IAApi:** vem do relatório de leitura do IAFront. Não conferi pessoalmente.
12. **LLM:** está `Habilitado = true`, mas em 02/12 todas as 1480 interpretações saíram sem LLM. A causa provável (servidor do modelo fora do ar) não foi conferida. Em nenhum caso muda a decisão.
13. **Sino com "Risco elevado" sem anomalia:** é possível pelas contas do `RiskScoreService` e pelo filtro do front. Não verifiquei se acontece no PK2.
14. **Frequência de avaliação:** os ~85 % dos minutos vêm do PREREGISTRO da campanha. No exemplo de 02/12, a TAG23 foi avaliada em 16 de 22 minutos (73 %). O número varia com a carga da máquina.
15. **Detalhe técnico em 02/12:** a tabela foi criada pela migration T47 (01/12). Não conferi se a anomalia das 17:11 de 02/12 gerou detalhe técnico naquele dia.
16. **Persistência:** o critério de leitura "fora" (score robusto ≥ 3,5) e a duração mínima vieram do relatório de leitura. Conferi no código só a fórmula da nota.
