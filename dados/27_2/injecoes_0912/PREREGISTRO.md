# Pré-registro: injeções ao vivo IA × CLP de 08 a 11/12/2026 (injecoes_0912)

Gravado em 08/12/2026, antes de qualquer injeção. Hashes em `injecoes_0912.sha256`.

**Revisão de 08/12, antes da 1ª injeção** (pedida pela responsável; o hash foi regravado e o novo vai no `Docs/BACKLOG.md`, tarefa 41):

1. **Início antecipado:** a campanha começa **hoje, 08/12, só com a 10**, assim que a demo estiver no ar e o checklist estiver completo. **Da 08 em diante fica para 09/12**, na ordem fixa. A pasta continua `injecoes_0912`, e o dia real de cada injeção é registrado.
2. **Checklist:** acrescentado "nenhum rearme de bomba nos últimos 60 min", incluindo o W94. A partida fria logo depois de um rearme derrubou a 05 em 27/11 e em 30/11.
3. **Tags da falha:** conferidas no código do simulador. A 03, a 05 e a 10 foram corrigidas num mapa da campanha, `placar_mapa_0912.json`. O mapa da ferramenta não muda. Detalhes na seção "Tags da falha".

**2ª revisão de 08/12, ~17:00, depois da 10 e antes da 08** (decisões da responsável; tomadas sem olhar nenhum resultado da IA na 10; o hash foi regravado e o novo vai no `Docs/BACKLOG.md`, tarefa 41):

1. **Dias:** a campanha pode continuar **até 11/12**, na ordem fixa. O que não couber num dia passa para o dia seguinte, na mesma ordem. Só a falha que não couber até 11/12 vira "não injetada". Isto substitui a regra "se o dia acabar antes, as que faltarem não são injetadas".
2. **Regra do set-point:** em cada dia, uma injeção só começa se o **fim dela + 60 min** (a janela do CLP) terminar **antes da próxima troca de set-point** (TAG46).
3. **Item 5 continua por dia:** a referência é o set-point na 1ª injeção de cada dia. Não é por período de set-point.
4. **Novo item do checklist (rodízio):** não começar se a hora da última troca da TAG44 + 4 h cair entre o início da injeção e o fim + 10 min. A hora da última troca é registrada em cada injeção.

**3ª revisão de 08/12, ~17:05, antes da 08** (decisão da responsável; hash regravado; o novo vai no `Docs/BACKLOG.md`, tarefa 41): o item 8 do checklist passa a cobrir também o rodízio atrasado (texto abaixo, no checklist). Isto substitui o texto do item 4 da 2ª revisão.

**4ª revisão de 10/12, antes de qualquer leitura de temperatura de 10/12 e antes da 09** (decisão da responsável; hash regravado; o novo vai no `Docs/BACKLOG.md`, tarefa 41): o item 6 do checklist ganha critério em números, com patamar e tolerância por bomba e regra separada para bomba parada (texto abaixo, no checklist). Os números vêm só de dados de antes da 1ª injeção: 08/12 antes da 10 e 09/12 antes da 08. A fonte de cada número está no `EXECUCAO.md`, entrada de 10/12. Isto substitui o texto anterior do item 6 ("de volta à faixa de antes da 1ª injeção").

**5ª revisão de 10/12, ~14:00, antes da 09 e antes de qualquer resultado de 10/12** (decisão da responsável, por agenda: ela não trabalha em 11/12; hash regravado; o novo vai no `Docs/BACKLOG.md`, tarefa 41):

1. **10/12 é o último dia da campanha.** Isto substitui o "até 11/12" da 2ª revisão (item 1).
2. **Hoje entram a 09 e, se couber, a 04**, na ordem fixa. A 04 só começa se o início dela for **até 16:38**, além das regras do checklist (o item 8 dá 16:50 hoje; vale o mais cedo).
3. **O que não for injetado hoje vira "não injetada" por motivo de agenda:** a **05**, sempre, e a **04**, se não couber até 16:38. A decisão é tomada antes de qualquer resultado de 10/12 e não depende de resultado nenhum.
4. A 04 e a 05 já eram **exploratórias** no plano (tabela das injeções). As principais (10, 08, 03 e 09) entram todas.

## Objetivo

**Só relato, sem critério de aprovação.** Para cada falha injetada, registrar quem avisou primeiro: a IA ou o CLP do simulador, e com quantos minutos de diferença. **Todas as injeções são relatadas**, inclusive quando o CLP vem primeiro, quando só o CLP avisa e quando ninguém avisa. É simulador CP300, não planta real.

## Configuração (fixa a partir deste registro)

- Código: **`cdf0f32`**, o commit de 08/12 depois dos 3 merges (`feat/comparacao-clp`, `feat/treino-por-estado`, `feat/apagar-relacao`), na branch `feat/intelligence-lab-e2e-validation`, com testes 2638/2638 e `Compare-Replay.ps1` com 0 diferenças em 12 execuções (registrado também no `Docs/BACKLOG.md`, tarefa 41). `global.json` modificado localmente, como em 07/12 e 08/12.
  - Os 3 merges **não mudam a detecção**. A comparação IA × CLP só lê. O treino por estado só aparece na simulação do treino. O apagar relação só vale para relação inativa. A prova é o Compare-Replay com 0 diferenças.
- `tools/Subir-Demo.ps1 -ReusarBridge`, ambiente Development, banco `dados/demo_0712/banco/ia_config.db` (cópia), chave `Bridge:HistoricoPeriodoIncluiFim` ligada.
- Perfis D2 das 20 tags, as 4 relações de temperatura (ids 1–4), as 3 da TAG25 (ids 5, 8, 7) e o balanço do reservatório (TAG22), como estão no banco da demo. Os 7 carimbos são os mesmos de `dados/27_2/aovivo_0812/PREREGISTRO.md`.
- **Migration T48 e reimportação do arquivo técnico com a seção `comparacaoClp`: em 09/12 cedo, antes da 08.** A 10 de 08/12 roda sem as duas.
  - Nenhuma das duas muda a decisão. A T48 só cria a tabela `ComparacoesClpIa`, e a seção só é lida pela tela IA × CLP.
  - A comparação deste registro é feita pelo script, não pela tela.
  - **A API não aplica migrations sozinha** (conferido no código). O banco da demo está na T47 (conferido no `__EFMigrationsHistory`, só leitura). Sem a T48, a importação recusa o arquivo que tem a seção. Por isso, em 09/12:
    1. parar a API;
    2. fazer backup de `ia_config.db`, `ia_config.db-wal` e `ia_config.db-shm`;
    3. aplicar só a T48 nesse banco;
    4. subir a demo;
    5. fazer a reimportação.

  O backup e a T48 dependem de autorização da responsável. Use o `config/regras/tecnica_PK2_demo.json` deste hash.
  - A responsável vê a prévia (`/simular`) antes de aplicar.
  - Se a prévia mostrar qualquer mudança fora da `comparacaoClp` (perfil, regra, limite, relação, regime), **não aplicar** e registrar o desvio.
  - A `comparacaoClp` não entra na decisão da IA.
- **Proibido entre a 1ª e a última injeção de cada dia:** retreinar, criar, alterar ou apagar relações, regimes, regras, thresholds ou appsettings, e reiniciar a API. Também não se mexe no set-point (TAG46) nem nos limites do CLP. Se a API cair, registrar o horário. Uma injeção em andamento nesse momento é relatada como "API fora do ar".

## Condições de início de cada dia (08/12 a 11/12; se uma falhar, não começa; registrar e adiar)

1. **Histórico contínuo:** o maior buraco no histórico **bruto** do Bridge nas últimas 24 h é de no máximo 5 min em todas as tags monitoradas. É a mesma leitura que valeu em 08/12, pelo Bridge e não pelo "Maior gap" do log, que nas tags com regime vem filtrado por estado.
2. **Aquecimento:** a API está no ar há pelo menos 30 min antes da 1ª injeção.
3. **Sem falha injetada nas 24 h anteriores à 10 de 08/12:** W60/W64/W68/W72 = 0, ou seja, TAG61/65/69/73 = 0. Quem confere é a responsável. A partir de 09/12 esta condição não se aplica, porque a 10 de 08/12 já entrou. Fica o checklist de cada injeção.
   - **Limitação já sabida:** a partir de 09/12, a janela móvel de 24 h do baseline por regime pode conter injeções do dia anterior. Em 09/12, por exemplo, contém a 10 de 08/12, com a vibração e o mancal da bomba alvo alterados. O efeito disso não é testado; só é relatado.
4. **Sem carga extra:** nenhum replay ou build rodando. Memória livre e paginação ficam registradas no início.
5. **7 carimbos** iguais aos do aovivo_0812 (`GET /api/relacoes-tags/PK2/{id}`) e hashes deste registro conferidos.

## Injeções (ordem fixa)

As injeções são manuais, pelo simulador, **feitas pela responsável**: W03 código, W04 alvo, W05 intensidade ‰, W06 modo, W07 rampa (s), W08 duração (s) e W09 = 1 para injetar.

| Ordem | Falha | Tipo | W04 (alvo) | W05 | W06 (modo) | W07 (rampa) | W08 (duração) |
|---|---|---|---|---|---|---|---|
| 1 (**08/12**) | 10 Desbalanceamento | principal | bomba em Operando no instante (1 ou 2, escrito explicitamente) | 900 | 1 linear | 2400 | 2400 (40 min) |
| 2 (09/12 em diante) | 08 Falha de ventilação do motor | principal | idem | 1000 | 0 súbita | — | 2400 (40 min) |
| 3 (09/12 em diante) | 03 Obstrução do filtro de sucção | principal | **0** (falha da estação; o placar resolve pela bomba principal, TAG44) | 900 | 1 linear | 1800 | 2400 (40 min) |
| 4 (09/12 em diante) | 09 Falta de lubrificação do mancal | principal | bomba em Operando (1 ou 2) | 1000 | 2 acelerada | 2400 | 2400 (40 min) |
| 5 (09/12 em diante) | 04 Desgaste do rotor | exploratória | idem | 700 | 1 linear | 2400 | 2400 (40 min) |
| 6 (09/12 em diante) | 05 Sobrecarga mecânica do motor | exploratória | idem | 700 | 1 linear | 300 | 1800 (30 min) |

- A 05 repete os parâmetros de 30/11 na B-02, tirados do dado: TAG63 sobe 140 ‰ por minuto até 700 em 5 min, e a falha durou 30 min.
- **Dia real:** a 10 entrou em 08/12. Da 08 em diante, de 09/12 a 10/12 (5ª revisão: 10/12 é o último dia), na ordem fixa. O dia de cada injeção vai no relato.
- **Ordem fixa** (2ª revisão de 08/12). O que não couber num dia passa para o dia seguinte, na mesma ordem. Só a falha que não couber até 10/12 (5ª revisão) entra no relato como "não injetada"; em 10/12, a 05 e, se não couber até 16:38, a 04, por motivo de agenda. Nunca se troca a ordem para escolher quais rodar.
- **Regra do set-point** (2ª revisão de 08/12). Em cada dia, uma injeção só começa se o fim dela + 60 min (a janela do CLP) terminar antes da próxima troca de set-point (TAG46).
  - Os horários previstos das trocas vêm do histórico da TAG46 (em 07/12 e 08/12: ~13:46 e ~18:47) e são conferidos no Bridge no começo de cada dia.
  - "Fim" é o início + W08: 40 min, ou 30 min na 05.
- **Fim de cada injeção:** sem cancelar (W09 = 2 proibido). A falha roda a duração de W08 inteira, mesmo com desarme no meio.
- **Rearme** depois de um desarme: só depois que o slot zerar (TAG61/65/69 = 0). O horário fica registrado, e a injeção seguinte só começa **60 min depois do rearme** (item 4 do checklist).
- **Espaçamento:** a próxima começa no mínimo 30 min depois do fim da anterior **e** só com o checklist abaixo completo. Se o checklist não fechar em 60 min, injetar assim mesmo e registrar o item que faltou. As tags afetadas saem pela P21, e isso também é relatado.

### Checklist no simulador antes de cada injeção (a responsável confere e anota o horário)

1. W72 = 0 (nenhuma anomalia ativa) e W60/W64/W68 = 0 (slots vazios).
2. W73 = 0 (nenhum preset ou cenário rodando).
3. TAG48 e TAG49 anotados como estiverem. **Não limpar a lista de alarmes do CLP com o W94 = 1 nos 60 min antes da injeção**: o "Desliga Alarme" também rearma as bombas em Falha (item 4).
4. **Nenhum rearme de bomba nos últimos 60 min.** Isso vale para qualquer forma de rearme:
   - W94 = 1 ("Desliga Alarme"; no código do simulador, `MAQUINA_21`, ele dispara o rearme `RSTQ` das bombas em Falha);
   - entrada ED2;
   - tecla OK;
   - rearme automático do inversor.

   Na tela, conferir também que TAG42 e TAG43 não saíram de 4 (Falha) nos últimos 60 min. A bomba alvo deve estar em Operando (TAG42 ou TAG43 = 2) há pelo menos 10 min. Anotar quais bombas estão operando e o valor de TAG44 (principal).
5. Set-point (TAG46) igual ao da 1ª injeção do dia. A referência é por dia, não por período de set-point (2ª revisão de 08/12). Em 08/12 era 380.
6. **Temperaturas de enrolamento e de mancal (TAG34–TAG37), antes de toda injeção a partir da 08** (4ª revisão de 10/12). O item existe para evitar calor residual de uma falha anterior. Cada bomba é julgada pelo estado dela no momento da leitura: B-01 (TAG34 e TAG36) pela TAG42, B-02 (TAG35 e TAG37) pela TAG43.
   - **Bomba fora de Operando (TAG42/43 ≠ 2):** TAG34/35 ≤ **40,8 °C** e TAG36/37 ≤ **31,0 °C**. **Sem limite inferior**: estar mais fria não é problema. Não se exige estabilidade.
   - **Bomba em Operando (TAG42/43 = 2):** as duas condições, em cada tag da bomba:
     - **estável:** máximo − mínimo das leituras minuto a minuto dos últimos 10 min ≤ **1,0 °C**;
     - **não acima do patamar:** TAG34/35 ≤ **40,8 °C** e TAG36/37 ≤ **31,0 °C** (patamar de operação estável com set-point 380 antes das injeções, + 1,0 °C).
   - Os limites valem para o set-point 380 com uma bomba em Operando. Em outro regime (ex.: duas bombas em Operando ou set-point ≠ 380), o item 6 não bloqueia: registrar como "não avaliável", com os 4 valores e o regime.
   - Se o item não fechar em 60 min, vale a regra dos 60 min: injetar assim mesmo e registrar o item como não cumprido, com os valores do momento.
   - Anotar a hora e os 4 valores. Para a bomba em Operando, anotar também o mínimo e o máximo dos 10 min.
   - **Limitação:** a variação a 380 foi estimada pelos resumos de 08 e 09/12, não por série minuto a minuto.
7. LiveMonitor: nenhuma anomalia nas tags da falha nos últimos 20 min. Este item só serve para não perder tag pela P21: olha a lista da IA, não o resultado da injeção anterior.
8. **Rodízio** (3ª revisão de 08/12): anotar a hora da última troca da TAG44 (no Bridge).
   - **Não começar se a última troca da TAG44 + 4 h for anterior ao fim da injeção + 10 min — inclusive quando esse horário já passou sem rodízio.** Nesse caso, esperar o rodízio acontecer e a nova principal estar em Operando há pelo menos 10 min (item 4) antes de começar.
   - Na prática, para uma injeção de 40 min, a hora de início tem de ser no máximo a última troca + 4 h − 50 min. Na 05, de 30 min, no máximo a última troca + 4 h − 40 min.
   - O rodízio da principal acontece a cada 4 h de operação (`ROT = 4` no código do simulador). Quando a principal falha ou para, a reserva assume, a TAG44 troca e o contador recomeça (`ESTADO 25`, `RTH = 0`). Uma troca por desarme também conta como "última troca".
9. Escrever W03–W08 conforme a tabela, conferir os valores na tela e então W09 = 1. Anotar o horário.

## Tags da falha (conferidas no código do simulador em 08/12; valem para a IA3 e a IA1)

Fonte: `Docs/Simulador/SIM_ANOMALIAS_CP300.c`, planta (`MAQUINA_26`, estados 13–16). Cada falha entra em `FSV[código]` na B-01 e em `FSV[código + 13]` na B-02 (`MAQUINA_28`, estado 5); a 03 é comum (`FSV[3]`).

- "Alvo" é a bomba do W04. Na 03, é a principal pela TAG44.
- **TAG42 e TAG43 (estado) não contam em nenhuma falha.** A bomba em Falha é o próprio desarme do CLP, não um aviso da IA.

| Falha | B-01 alvo | B-02 alvo | Mecanismo no código | Mudança contra o mapa da ferramenta |
|---|---|---|---|---|
| 10 | TAG29 vibração, **TAG36 mancal** | TAG30, **TAG37** | vibração += FSV × 0,7 × rotação²; mancal += FSV × 0,8 × rotação (~ +6 °C a 900 ‰ e 80 % de rotação) | **+ mancal** |
| 08 | TAG34 enrolamento | TAG35 | a refrigeração do enrolamento cai até 80 % | igual |
| 03 | TAG23 sucção, TAG24, **e corrente, vibração e frequência das duas bombas** (TAG27–TAG32) | idem | a sucção cai e gera cavitação, **comum às bombas que giram**: tira altura (a malha sobe a rotação) e entra na corrente e na vibração | **+ frequência da alvo e corrente, vibração e frequência da outra** (só sente se estiver girando) |
| 09 | TAG36 mancal, TAG29 vibração | TAG37, TAG30 | mancal + 65 °C; vibração acima de 500 ‰ | igual |
| 04 | TAG31, TAG27 da alvo; TAG33; TAG28, TAG30, TAG32 da outra | espelhado | perda de altura e de rendimento: a malha sobe a rotação e a outra bomba assume vazão | igual |
| 05 | TAG27 corrente, TAG33, TAG34 enrolamento, **TAG36 mancal, TAG29 vibração** | TAG28, TAG33, TAG35, **TAG37, TAG30** | potência no eixo + 6 kW (corrente e enrolamento); mancal += FSV × rotação; vibração += 0,8 mm/s | **+ mancal e vibração**, como no mapa de 27/11 (`injecoes_2711/mapa_05_11.md`), sem o estado |

- **A correção da 03 foi feita depois de ver os dados de 02/12** (TAG27, TAG31 e TAG32 alarmaram fora do mapa). A razão é o código da cavitação, mas o caso de 02/12 não serve para avaliar a correção.
- O mapa da ferramenta (`tools/Cp300OfflineReplay/placar_falhas_cp300.json`) não muda. O script relata também a categoria por ele, como **secundária**, para comparar com os resultados anteriores.

## Expectativa do CLP (pelo mecanismo, antes do dado; não é critério)

Limites do CLP (programa, linha 3786): TWA 1300 / TWT 1500 (°C × 10), TBA 900 / TBT 1000, VBA 710 / VBT 1100 (mm/s × 100), IAL 362 / ITR 397 (A × 10).

- **03:** desarme esperado. Foi observado em 02/12: código 02 e desarme em +30.
- **08:** alarme de temperatura de enrolamento e desarme esperados. Houve desarme observado em 27/11.
- **09:** alarme TBA provável (+65 °C no mancal).
- **10:** VBA incerto na velocidade atual (+7 mm/s só a 100 % de rotação).
- **04 e 05:** incertos.

## Medição (só depois da última injeção e da janela dela; nenhuma olhada parcial)

O comando roda **uma vez por dia**, porque cada dia tem o log da sua sessão da demo. **Todas as rodadas acontecem só depois da última injeção da campanha e da janela dela.** Da raiz do repositório:

```
python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py <log da IAApi de 08/12> <início da 10 − 30 min> <fim da 10 + 60 min>
python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py <log da IAApi do dia> <início da 1ª injeção do dia − 30 min> <fim da última do dia + 60 min>
```

(a segunda linha se repete para cada dia com injeção, de 09/12 a 10/12)

- O script só lê o log da IAApi e o Bridge. Não escreve em nada.
- Ele rodou em 08/12 nos dados de 02/12 (falhas 27 e 03) e de 08/12 (sem injeção), só para testar o código. Esses números não entram no relato da campanha.
- **Injeção:** um bloco de minutos com o código da falha num slot (TAG61/65/69). Alvo é o TAG62/66/70 no 1º minuto. O alvo 0 é resolvido pela TAG44 no último minuto antes do início.
- **Tags da falha:** as do `placar_mapa_0912.json` (seção acima), com a mesma regra de resolução do placar. A categoria pelo mapa da ferramenta é secundária.
- **P21:** uma tag da falha com alarme da IA nos 20 min antes do início fica excluída, e isso é relatado.
- **IA3 (principal):** a primeira leitura em que uma tag da falha não excluída completa 3 leituras avaliadas seguidas com alarme, em [início, fim + 10].
- **IA1 (secundária):** a primeira leitura com alarme, nas mesmas condições da IA3.
- **CLP:** o primeiro minuto em [início, fim + 60] em que TAG49 sobe com TAG48 ≠ 4, ou em que TAG48 muda para um código diferente de 0 e de 4. A janela é cortada 1 min antes da próxima injeção.
- **Desarme:** a bomba em Falha (TAG42 ou TAG43 = 4) na mesma janela do CLP.
- **Antecedência:** CLP − IA, em minutos, com sinal (negativa quer dizer CLP primeiro).
- **Categoria por injeção:** IA primeiro, mesmo minuto, CLP primeiro, só IA, só CLP ou nenhum. A principal é pela IA3. A categoria pela IA1 também é relatada.
- **Também é relatado:**
  - o estado das bombas, a principal e o set-point no início;
  - a sequência de TAG48 e TAG49;
  - alarmes da IA em tags fora da falha, dentro da janela;
  - alarmes da IA fora das janelas [início − 20, fim + 60], em minutos-tag por hora, pelo minuto da leitura. A IA ao vivo avalia ~85 % dos minutos.
- As anotações do checklist entram junto com a saída do script, sem filtro.

## Desvios

Todo desvio vai para o `Docs/BACKLOG.md`, tarefa 41, com horário e motivo:

- parâmetro diferente da tabela;
- falha que não entrou;
- desarme fora do esperado;
- rearme;
- API fora do ar;
- reimportação não aplicada;
- item do checklist que faltou.

Nenhum desvio é decidido olhando resultados parciais.

## Hashes

Ficam em `injecoes_0912.sha256` e são conferidos antes da 1ª injeção com `Get-FileHash -Algorithm SHA256`, da raiz do repositório. Arquivos:

- este `PREREGISTRO.md`;
- `medir_injecoes_0912.py`;
- `appsettings.json` e `appsettings.Development.json`;
- `tools/Subir-Demo.ps1`;
- `config/regras/regras_PK2.json`;
- `config/regras/tecnica_PK2_demo.json` (versão com a `comparacaoClp`);
- `tools/Cp300OfflineReplay/placar_falhas_cp300.json`;
- `placar_mapa_0912.json` (mapa da campanha).
