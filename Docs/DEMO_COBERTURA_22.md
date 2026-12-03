# Demo: o que a IA detecta nas falhas do simulador CP300

Versão de 30/11/2026, com as injeções manuais de 27/11 (05, 08, 09 e 11) e a da 05 repetida na B-02 em 30/11. Resume `Docs/COBERTURA_FALHAS_CP300.md` e as tarefas 43 a 46 do `Docs/BACKLOG.md`.

## Como ler

- **As 22 falhas dos presets** do simulador, mais a **05** e a **11**, que só entram por injeção manual (medidas em 27/11; a 05, de novo em 30/11): 24 linhas.
- **Tempo até detectar:** minutos entre o início da falha marcado pelo simulador e o primeiro alarme que dura pelo menos 3 minutos seguidos. "+0" quer dizer no mesmo minuto.
- **De onde vêm os números:** dados do **simulador**, reproduzidos fora da planta (replay), uma rodada por preset. Não é validação em planta real.
- **Regras novas:** estado do equipamento, contador de vida, faixa válida, valor parado, balanço do reservatório e relação entre tags. Estão prontas e medidas no replay, mas **ainda desligadas no ambiente ao vivo**. O ensaio com elas está previsto para 30/11.

## As 22 falhas dos presets + 2 injetadas à mão (05 e 11)

| Nº | Falha | Situação | Como a IA percebe | Tempo até detectar | Se ainda não detecta: por quê, e o que destravaria |
|---|---|---|---|---|---|
| 01 | Parada inesperada da bomba | **Detectada** | O estado da bomba vai para "Falha" | **+0** (nas duas bombas) | — |
| 02 | Obstrução na saída da bomba | **Depende da planta** | — | — | A bomba se esforça mais, mas tudo continua dentro da faixa normal, e a falha é curta. **Destrava:** a curva da bomba (vazão × pressão × potência), fornecida pelo **fabricante da bomba** |
| 03 | Filtro de sucção entupindo | **Detectada** | A pressão de sucção cai fora do normal | **+9** | — |
| 04 | Desgaste do rotor | **Detectada** | A corrente do motor sobe fora do normal para aquele estado das bombas | **+25** (preset 2) e **+17** (preset 2b) | Detectar mais cedo também depende da curva da bomba (ver 02) |
| 05 | Sobrecarga no motor | **Detectada** (com ressalva) | A corrente do motor sobe fora do normal para aquele estado das bombas | **+20** (B-02, injeção manual de 30/11; sinal breve na potência às +15) | **Ressalva:** a B-01 ligou às 15:41 (ciclo do nível), logo após o 1º alarme, e o critério de 3 minutos seguidos só se completou às 15:41 (antes disso, 2 minutos de alarme). Medir de novo, sem troca de bomba no meio. Na injeção de 27/11 (B-01 parada) não foi detectada, e na de 30/11 de manhã (B-01) ficou inconclusiva |
| 06 | Vazamento na tubulação de saída | **Depende da planta** | — | — | A água perdida passa pelo medidor de saída e, para a IA, parece consumo maior. **Destrava:** um 2º medidor de vazão na rede, fornecido pelo **cliente** |
| 07 | Vazamento no reservatório | **Parcial** | O nível cai mais rápido do que a entrada menos a saída explica | **+9** com o nível alto; não detectada com o nível baixo | Pega vazamentos a partir de ~9 m³/h. Com o nível baixo, o vazamento ficou logo abaixo do limite. Ficar mais sensível gera alarme depois que o vazamento acaba. **Destrava:** definir com o **cliente (operação)** o equilíbrio entre sensibilidade e alarme residual |
| 08 | Falha na refrigeração do motor | **Detectada** (com ressalva) ² | A temperatura do motor sobe mais do que a carga do motor explica | **+8** (B-01, injeção manual de 27/11, configuração da demo com treino D2, conferência offline); +4 com a calibração da validação (P1+P2) | **Ressalva:** na configuração da demo (treino D2), o aviso veio 3 min antes do desarme; com a calibração da validação (P1+P2), 7 min. A validação cega formal ficou "não avaliável": ela exige a bomba operando em mais da metade da falha, e a própria falha desarma a bomba (B-01). A outra injeção do dia, na B-02, foi detectada em +28, mas com a falha 11 também ativa; essa bomba operou 14 de 40 min e parou sem entrar em "Falha" |
| 09 | Falta de lubrificação no mancal | **Detectada** | A vibração da bomba sobe fora do normal; depois, a temperatura do mancal sobe mais do que a carga do motor explica | **+29** (injeção manual de 27/11) | Na validação cega, com a regra fixada antes do dado, a temperatura do mancal também detectou (+38) |
| 10 | Desbalanceamento da bomba | **Detectada** | A vibração sobe fora do normal | **+7** | — |
| 11 | Válvula de entrada travada | **Detectada** | Quando a válvula tenta abrir, a vazão de entrada e o nível do reservatório saem do normal | **+16** (no minuto em que a válvula tentou abrir; injeção manual de 27/11) | — |
| 12 | Pressão oscilando | **Em estudo** | — | — | Com 1 leitura por minuto, uma oscilação de 30 minutos não se distingue do vaivém normal. Três métodos testados, nenhum passou. **Destrava:** mais rodadas da falha (a coleta de hoje já ajuda) ou falhas mais longas, **estudo nosso** |
| 20 | Sensor de pressão travado | **Detectada** | O valor fica parado tempo demais e a IA aponta o próprio sensor | **+10** | — |
| 21 | Medidor de vazão desviando aos poucos | **Detectada** ¹ ² | A vazão deixa de bater com a potência e a pressão | **+22** | — |
| 22 | Ruído no sensor de corrente | **Depende da planta** | — | — | O sistema grava 1 valor por minuto, e nessa média o ruído some. **Destrava:** leitura a cada segundo. Precisa de confirmação da **equipe do sistema de coleta (PSi4)**; a parte do Bridge é nossa, depois da demo |
| 23 | Sensor de nível com quedas intermitentes | **Detectada** | A leitura vai para o limite da escala, o que indica falha do instrumento | **+16** (sinal breve desde +2) | — |
| 24 | Sensor de pressão lendo 30 % abaixo | **Detectada** | As bombas passam a trabalhar mais do que o normal | **+0** | Hoje a IA alarma pelo efeito nas bombas; apontar o sensor certo depende da curva da bomba (ver 02) |
| 25 | Sensor de temperatura sem atualizar | **Detectada** | O valor fica parado tempo demais | **+10** | — |
| 26 | Fio do sensor de vibração rompido | **Detectada** | A vibração vai a zero com a bomba rodando | **+0** | — |
| 27 | Sensor de pressão de sucção saturado | **Detectada** | A leitura vai para o topo da escala | **+0** | — |
| 30 | Comunicação interrompida | **Detectada** | O contador de vida do CLP para de avançar | **+1** | — |
| 31 | Comunicação atrasada | **Depende da planta** | — | — | O dado chega atrasado, mas sem o horário de origem, e o contador de vida não atrasa junto. **Destrava:** um carimbo de horário da origem que acompanhe os valores, a cargo da **automação (CLP/PSi4)** |
| 32 | Perda de amostras | **Detectada** | O contador de vida avança menos do que deveria | **+10** | — |
| 33 | Dados velhos | **Detectada** | Vários valores ficam parados ao mesmo tempo | **+8** | — |

¹ Confirmar com mais uma rodada do preset 3 no ensaio de 30/11.

² **Ao vivo, hoje, provavelmente não detectaria (03/12).** A 08 e a 21 são detectadas pela relação entre tags, medida no replay. Ao vivo, o histórico do Bridge não traz o minuto da leitura, e a relação só é avaliada com todas as tags nesse minuto. No replay que imita o Bridge, a 08 (27/11 e preset 2) e a 21 (preset 3) deixam de ser detectadas; a 07 (preset 2, pelo balanço do reservatório) também. Correção em planejamento (BACKLOG 41.B). Inferência de código + replay; ainda não confirmada ao vivo.

## Resumo (sobre 24 falhas)

| Situação | Quantas | Quais |
|---|---|---|
| Detectadas | **18 de 24** (a 05 com ressalva) | 01, 03, 04, 05 (com ressalva), 08 (com ressalva), 09, 10, 11, 20, 21, 23, 24, 25, 26, 27, 30, 32, 33 |
| Parcial | **1 de 24** | 07 |
| Em estudo | **1 de 24** | 12 |
| Dependem da planta ou de terceiros | **4 de 24** | 02 (fabricante da bomba), 06 (2º medidor na rede), 22 (coleta por segundo), 31 (horário de origem) |

**18 de 24 detectadas (a 05 com ressalva).** Em 24/11, antes das regras novas, eram **8 de 24**.

## Frases para o slide

- **As regras novas acrescentaram só 1 minuto de alarme falso em cerca de 29 horas de teste por tag, em 20 tags (358 → 359).**
- **Quando o simulador trocou as bombas, a IA detectou a falha na outra bomba** no mesmo minuto (+0), com o mesmo cadastro e sem nenhum ajuste.
- **Falha de comunicação percebida em 1 minuto** pelo contador de vida do CLP.
- **Na falha de refrigeração do motor, a IA avisou 3 minutos antes de a bomba desarmar.**
- **Tudo por cadastro:** nenhuma tag fixa no código. Outro cliente usa as mesmas regras só cadastrando os equipamentos.

## A IA percebe antes

**Em 7 das 21 detecções, a IA alarmou com a falha ainda entre 16 % e 56 % da força máxima, com o equipamento operando e todos os valores dentro da faixa — quando um alarme tradicional por limite de faixa não teria disparado.**

| Falha | Onde | Rampa | Tempo até detectar | Força da falha no alarme | Como a IA percebeu |
|---|---|---|---|---|---|
| 03 Filtro de sucção entupindo | Preset 2 (18/11) | 30 min | +9 | 284 ‰ | média estatística |
| 03 Filtro de sucção entupindo | Preset 2b (25/11) | 30 min | +9 | 284 ‰ | média estatística |
| 04 Desgaste do rotor | Preset 2 (18/11) | 40 min | +25 | 445 ‰ | média por estado das bombas |
| 04 Desgaste do rotor | Preset 2b (25/11) | 40 min | +17 | 305 ‰ | média por estado das bombas |
| 10 Desbalanceamento da bomba | Preset 6 (11/11) | 40 min | +7 | **161 ‰** | média por estado das bombas |
| 09 Falta de lubrificação no mancal | Injeção manual (27/11) | 40 min | +29 | 558 ‰ | média por estado das bombas (vibração) |
| 21 Medidor de vazão desviando | Preset 3 (13/11) | 40 min | +22 | 335 ‰ | relação entre tags |

- **21 detecções** = falhas detectadas nos replays dos presets 2, 2b, 3 e 6 (configuração completa, T46.3a), nas injeções manuais de 27/11 (09, 11 e as duas 08) e na da 05 em 30/11 (B-02, com ressalva; alarme com a severidade já em 700 ‰, então fora da tabela). A mesma falha conta uma vez por rodada. **Ressalva:** a 08 na B-02 foi detectada com a falha 11 também ativa, e a bomba parou sem entrar em "Falha" (correção de 30/11).
- **Força da falha:** severidade marcada pelo simulador no minuto do primeiro alarme; 1000 ‰ = força máxima. As 7 estavam na rampa, ainda subindo.
- **Dentro da faixa:** nenhuma regra de faixa válida disparou. A faixa cadastrada é a escala de fábrica dos instrumentos (`config/regras/regras_PK2.json`). Os limites de alarme de processo do CLP (vibração alta, corrente alta) não foram conferidos.
- **Ressalva:** simulador, não planta real; uma rodada por falha em cada janela (a 10 só no preset 6). No simulador, **nenhuma falha em rampa chegou a trip**, nem até 60 min depois do fim. Por isso, para essas 7, não dá para dizer "X minutos antes do trip", só "com a falha ainda fraca e o equipamento operando". As exceções, fora da tabela, são a 08 (injeção manual de 27/11) e, ao vivo, a **03 de 02/12, que levou ao desarme das duas bombas** (caso principal, abaixo).
- **No preset 6, a 09 ficou fora pela P21:** as duas tags dela (vibração e temperatura do mancal da B-01) já estavam em alarme nos 20 min antes, durante a 10, que começou antes na mesma bomba. A contagem não atribui um alarme que já vinha de antes; não conta como falha de detecção.

**Aviso antes do desarme: 08 (falha na refrigeração do motor), injeção manual de 27/11 na B-01.** A relação entre a temperatura do motor e a carga (TAG34) alarmou antes de a bomba desarmar (15:56, estado "Falha"): **na configuração da demo (treino D2), o aviso veio 3 min antes do desarme; com a calibração da validação (P1+P2), 7 min**.
- Horário do alarme: +8 (15:53) com o treino D2, em conferência offline de 30/11 (`dados/27_2/d3_recalibracao/`); +4 (15:49) com P1+P2, no replay de 27/11.
- A 08 entra com força máxima desde o início (1000 ‰, sem rampa), por isso não está entre as 7 da tabela.
- Uma rodada só. A validação cega formal ficou "não avaliável" porque a bomba operou só 11 dos 40 min da falha (ver a linha 08 acima).
- **Depende da relação entre tags, que hoje ao vivo provavelmente não é avaliada** (nota ² da tabela; BACKLOG 41.B). Medido só no replay.

### ★ Caso principal de previsão da demo: 03 ao vivo em 02/12, até o desarme das bombas

**IA 24 min antes da parada (primeiro alarme ao vivo 17:11, desarme 17:35), com a falha ainda a 186 ‰ e sem nenhum alarme do CLP antes do desarme.** Ensaio ao vivo no simulador, com a configuração da demo: as 20 tags treinadas pela tela na D2 às 15:38:44, mesmo dia.

| Horário (02/12) | O que aconteceu | Fonte |
|---|---|---|
| **17:05** | Falha 03 (filtro de sucção entupindo) injetada no slot A (TAG61 = 3, TAG73 = 1). Força 6 ‰, subindo 30 ‰ por minuto. Sem cancelamento (W09 = 2, "Cancelar Todas", não foi enviado), a falha rodou até 17:44 | `cp300_0212_tarde.csv` |
| **17:11** | **1º alarme da IA:** TAG23 (pressão de sucção) com **1253 mbar** (~1335 antes da falha), pela taxa de variação. Força 186 ‰ | log da API (`iaapi_20261202_150925.log`) |
| **17:13** | **Alarme contínuo** (≥ 3 min seguidos, confirmado às 17:15). Força 246 ‰. A partir de 17:15, também Z-Score e MAD | replay `excl` da validação 2c, igual ao log ao vivo em 1480 de 1480 decisões |
| 17:10–17:34 | CLP sem nenhum alarme ativo (TAG49 = 0) | `cp300_0212_tarde_clp.csv`, `cp300_0212_queda_bombas.csv` |
| **17:34** | TAG23 com **56 mbar** (o trip por baixa sucção do CLP é < 350 mbar) | `cp300_0212_queda_bombas.csv` |
| **17:35** | **CLP desarma B-01 e B-02** (TAG42 = TAG43 = 4, "Falha"). TAG48 = 2 (último alarme: "Falha Bomba B-02"), TAG49 = 2 alarmes ativos. **Sem o alarme 10** ("Pressão de Sucção Baixa") | `cp300_0212_queda_bombas.csv` |
| 17:44 | Último minuto com a falha ativa (17:45: TAG61 = TAG73 = 0). As bombas ficaram em Falha a noite toda, sem rearme | `cp300_0212_queda_bombas.csv`, `cp300_0312.csv` |

- **Antecedência sobre o desarme:** 24 min, do primeiro alarme ao vivo (17:11) ao desarme (17:35).
- **O placar formal NÃO conta esta rodada:** a TAG23 alarmou com a falha 27 (sensor de sucção saturado, 16:39–16:48) nos 20 min anteriores à injeção da 03, e o placar exclui a tag que já alarmava antes da falha (`tags_excluidas_alarme_antes` TAG23 = 4 min; medição 41.B de 03/12). A 03 desta rodada entra na demo como caso ao vivo, não como detecção do placar.
- **Lição para a demo:** injetar a 03 sem nenhuma falha nos 20 min anteriores, para a rodada valer também no placar.
- **A parada da B-01 às 17:11 (volta às 17:20) foi ciclo normal** (TAG42 de 2 para 0, sem passar por 4), e não explica o alarme. A TAG23 usa a média estatística global (não depende do estado das bombas), o replay deu o mesmo alarme com e sem o estado do minuto, e a pressão continuou caindo depois que a B-01 voltou (874 mbar às 17:20, 56 às 17:34).
- **Ressalvas:** simulador, não planta real; uma rodada só. O CLP mostra só o **último** alarme (TAG48); que o 2º alarme ativo às 17:35 seja o 01 ("Falha Bomba B-01") é inferência. O desarme por baixa sucção é compatível com o dado (56 mbar às 17:34), mas o CLP registrou falha de bomba, não o código 10. Na mesma tarde, a 27 (sensor de sucção saturado, 16:39–16:48) foi alarmada pelo próprio CLP (código 18, "Falha de Sensor (Fora de Faixa)").

## Alarmes falsos

| Medição | O que é | Alarmes falsos |
|---|---|---|
| **Preset 5 ao vivo** (19/11) | Ensaio ao vivo, só operação normal. **Antes das regras novas; nova medição ao vivo no ensaio de 30/11** | **45 em 138 min** de operação estável (19,6 por hora, somando todas as tags). Sem o regime por estado das bombas seriam 167 (72,6 por hora). A meta de ~15 por hora não foi atingida; a pressão de sucção sozinha responde por 17 dos 45 |
| **27.2** (09 a 13/11) | Replay de 5 janelas: presets 1, 3 e 6, uma madrugada e 18 h de operação normal | **358** minutos com alarme falso, somando as tags, em 34.980 (≈ 1 %), antes das regras novas; **359** com elas |
| **Preset 2b** (25/11) | Preset 2 rodado de novo, com 24 h de histórico antes | **47** (no preset 2 de 18/11 eram 58). **0 vieram das regras novas** |

## Limites

- Simulador, não planta real; uma rodada por preset.
- **Relação entre tags e balanço do reservatório (08, 21 e 07):** medidos no replay; ao vivo, hoje, provavelmente não são avaliados porque o Bridge não devolve o minuto da leitura (nota ²; BACKLOG 41.B). A média por estado das bombas tem o mesmo problema só no minuto da troca de estado (BACKLOG 41).
- Os números vêm do replay; ao vivo, a IA tem atrasos e leituras próprios. As regras novas ainda não rodaram ao vivo; o ensaio está previsto para 30/11.
- As 05, 08, 09 e 11 vêm de uma injeção manual cada (a 08, de duas), em 27/11, medidas no replay com a configuração completa (`dados/27_2/injecoes_2711/saida_20261127_152731` e `saida_20261127_165653`; detalhe na 46.V do `Docs/BACKLOG.md`).
