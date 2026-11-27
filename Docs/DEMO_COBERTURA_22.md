# Demo: o que a IA detecta nas falhas do simulador CP300

Versão de 27/11/2026. Resume `Docs/COBERTURA_FALHAS_CP300.md` e as tarefas 43 a 46 do `Docs/BACKLOG.md`.

## Como ler

- **As 22 falhas dos presets** do simulador, mais a **05** e a **11**, que só entram por injeção manual e serão medidas hoje. Por isso a tabela tem 24 linhas.
- **Tempo até detectar:** minutos entre o início da falha marcado pelo simulador e o primeiro alarme que dura pelo menos 3 minutos seguidos. "+0" quer dizer no mesmo minuto.
- **De onde vêm os números:** dados do **simulador**, reproduzidos fora da planta (replay), uma rodada por preset. Não é validação em planta real.
- **Regras novas:** estado do equipamento, contador de vida, faixa válida, valor parado, balanço do reservatório e relação entre tags. Estão prontas e medidas no replay, mas **ainda desligadas no ambiente ao vivo**. O ensaio com elas está previsto para 30/11.

## As falhas

| Nº | Falha | Situação | Como a IA percebe | Tempo até detectar | Se ainda não detecta: por quê, e o que destravaria |
|---|---|---|---|---|---|
| 01 | Parada inesperada da bomba | **Detectada** | O estado da bomba vai para "Falha" | **+0** (nas duas bombas) | — |
| 02 | Obstrução na saída da bomba | **Depende da planta** | — | — | A bomba se esforça mais, mas tudo continua dentro da faixa normal, e a falha é curta. **Destrava:** a curva da bomba (vazão × pressão × potência), fornecida pelo **fabricante da bomba** |
| 03 | Filtro de sucção entupindo | **Detectada** | A pressão de sucção cai fora do normal | **+9** | — |
| 04 | Desgaste do rotor | **Detectada** | A corrente do motor sobe fora do normal para aquele estado das bombas | **+25** (preset 2) e **+17** (preset 2b) | Detectar mais cedo também depende da curva da bomba (ver 02) |
| 05 | Sobrecarga no motor | **A confirmar hoje** | Esperado: a corrente do motor sobe sem a frequência subir | a medir hoje | Nunca apareceu em preset; injeção manual hoje |
| 06 | Vazamento na tubulação de saída | **Depende da planta** | — | — | A água perdida passa pelo medidor de saída e, para a IA, parece consumo maior. A conta do reservatório fecha e as relações entre as tags continuam coerentes. **Destrava:** um medidor de vazão depois do ponto do vazamento, a cargo do **cliente (instrumentação da rede)**. Alternativa em estudo: referência de consumo por hora do dia |
| 07 | Vazamento no reservatório | **Parcial** | O nível cai mais rápido do que a entrada menos a saída explica | **+9** com o nível alto; não detectada com o nível baixo | Pega vazamentos a partir de ~9 m³/h. Com o nível baixo, o vazamento ficou logo abaixo do limite. Ficar mais sensível gera alarme depois que o vazamento acaba. **Destrava:** definir com o **cliente (operação)** o equilíbrio entre sensibilidade e alarme residual |
| 08 | Falha na refrigeração do motor | **A confirmar hoje** | Esperado: a temperatura do motor sobe mais do que a carga do motor explica | a medir hoje | Na conferência anterior, fora da IA, a regra detectou em +12. Injeção manual hoje, com a regra fixada antes |
| 09 | Falta de lubrificação no mancal | **A confirmar hoje** | Esperado: a temperatura do mancal sobe mais do que a carga do motor explica | a medir hoje | No preset, a falha começou junto com outra falha na mesma bomba. Injeção manual isolada hoje |
| 10 | Desbalanceamento da bomba | **Detectada** | A vibração sobe fora do normal | **+7** | — |
| 11 | Válvula de entrada travada | **A confirmar hoje** | Esperado: a válvula vai para "Falha", ou a vazão de entrada cai com a válvula aberta | a medir hoje | Nunca apareceu em preset; injeção manual hoje |
| 12 | Pressão oscilando | **Em estudo** | — | — | Com 1 leitura por minuto, uma oscilação de 30 minutos não se distingue do vaivém normal. Três métodos testados, nenhum passou. **Destrava:** mais rodadas da falha (a coleta de hoje já ajuda) ou falhas mais longas, **estudo nosso** |
| 20 | Sensor de pressão travado | **Detectada** | O valor fica parado tempo demais e a IA aponta o próprio sensor | **+10** | — |
| 21 | Medidor de vazão desviando aos poucos | **Detectada** (no limite) | A vazão deixa de bater com a potência e a pressão | **+22** | Detecção com pouca folga; falta confirmar com outra rodada do simulador |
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

## Resumo

| Situação | Quantas | Quais |
|---|---|---|
| Detectadas | **14** | 01, 03, 04, 10, 20, 21, 23, 24, 25, 26, 27, 30, 32, 33 |
| Parcial | **1** | 07 |
| Em estudo | **1** | 12 |
| Dependem da planta ou de terceiros | **4** | 02 (fabricante da bomba), 06 (medidor na rede), 22 (coleta por segundo), 31 (horário de origem) |
| A confirmar hoje | **4** | 05, 08, 09, 11 |

Das 22 falhas dos presets, **14 detectadas**. Em 24/11, antes das regras novas, eram **8**.

## Frases para o slide

- **0 alarme falso a mais com as regras novas:** 358 → 358 nas janelas de 09 a 13/11 e 58 → 58 no preset 2. No preset 2b, nenhum dos falsos veio das regras.
- **Quando o simulador trocou as bombas, a IA detectou a falha na outra bomba** no mesmo minuto (+0), com o mesmo cadastro e sem nenhum ajuste.
- **Falha de comunicação percebida em 1 minuto** pelo contador de vida do CLP.
- **Tudo por cadastro:** nenhuma tag fixa no código. Outro cliente usa as mesmas regras só cadastrando os equipamentos.

## Alarmes falsos

| Medição | O que é | Alarmes falsos |
|---|---|---|
| **Preset 5 ao vivo** (19/11) | Ensaio ao vivo, só operação normal, **antes das regras novas** | **45 em 138 min** de operação estável (19,6 por hora, somando todas as tags). Sem o regime por estado das bombas seriam 167 (72,6 por hora). A meta de ~15 por hora não foi atingida; a pressão de sucção sozinha responde por 17 dos 45 |
| **27.2** (09 a 13/11) | Replay de 5 janelas: presets 1, 3 e 6, uma madrugada e 18 h de operação normal | **358** minutos com alarme falso, somando as tags, em 34.980 (≈ 1 %). **O mesmo número antes e depois das regras novas** |
| **Preset 2b** (25/11) | Preset 2 rodado de novo, com 24 h de histórico antes | **47** (no preset 2 de 18/11 eram 58). **0 vieram das regras novas** |

Observação: as relações de temperatura preparadas para a 08 e a 09, que ainda dependem da medição de hoje, acrescentaram 1 minuto de alarme logo depois do fim da falha (358 → 359 e 58 → 59) e nenhum outro.

## Limites

- Simulador, não planta real; uma rodada por preset.
- Os números vêm do replay; ao vivo, a IA tem atrasos e leituras próprios. As regras novas ainda não rodaram ao vivo; o ensaio está previsto para 30/11.
- As linhas "a confirmar hoje" serão atualizadas depois da medição.
