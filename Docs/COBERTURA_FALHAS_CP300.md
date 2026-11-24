# Cobertura das falhas do simulador CP300 pela IAApi

Data: 2026-11-24 · Branch `feat/intelligence-lab-e2e-validation` (commit `70f35b4`, com `Docs/BACKLOG.md` e `Docs/CENARIOS_CP300.md` alterados e não commitados) · **Só leitura: nenhum código, banco ou replay novo.**

## Fontes e evidência

- **Catálogo e presets:** `Docs/Simulador/SIM_ANOMALIAS_CP300.c` (catálogo, linhas 57–79; tabela `SCN` dos presets, estados 61–66 da `MAQUINA_12`), `Docs/CENARIOS_CP300.md` §4 e `tools/Cp300OfflineReplay/placar_falhas_cp300.json` (falha → tags que contam).
- **Medições (replay offline, simulador, uma semente, uma rodada por preset):**
  - **27.2** (presets 1, 3, 6 e madrugada; CSV de 09–13/11): `dados/27_2/tag23/comparacao_p27_2.md` e os replays `dados/27_2/tag23/preset{1,3,6}_combr.csv`;
  - **presets 2 e 4 com 24 h de histórico** (CSVs de 17–18/11 e 22–23/11): `dados/27_2/presets_2e4/` e `dados/27_2/parada_inesperada/`;
  - **ensaio ao vivo de 19/11** (RC-12 sessão B, preset 5): só operação normal, sem código de falha. Serve de referência para falsos: 45 falsos estáveis em 138 min, 17 deles na TAG23 (`PLANO_REGIME_COMBINADO.md` §8).
- **Configuração de referência da coluna "Situação hoje":** `combr` (regime combinado das bombas, TAG24←TAG46, TAG26←TAG45), perfis do banco da RC-12 (`dados/rc12_20261119/antes/q3_PerfisIa_PK2.json`), `--historico-causal` e placar P21 (sem alarme na tag nos 20 min antes; ≥ 3 min seguidos). TAG22, TAG23, TAG25 e TAG33 não têm regime: usam sempre o **perfil global**.
- **Detector:** em todas as detecções medidas, quem decide é a **média ponderada do ensemble** (limiar 60), puxada por Z-Score, MAD e EWMA (com Taxa de variação e Mudança de patamar em alguns minutos). Nenhum detector sozinho decide. Isolation Forest e multivariado não entram na decisão do PK2 (`MAPA_DETECCAO.md` §1, itens 9–12).
- **Legenda:** **[medido]** = replay/placar já gravado; **[código]** = lido no código; **[catálogo]** = descrição do simulador; **[inferência]** = previsão não medida.

## Detectores e recursos que já existem (fora a média do ensemble)

| Recurso | Situação | Serve para |
|---|---|---|
| `ValorCongeladoDetector` (BACKLOG 33.C) | Código pronto e testado (passos 1 e 2, sem commit); **desligado** (`AnomalyDetection:ValorCongelado:Habilitado = false`); entra por "OU", fora da média; no replay com `--detector-congelado`. **Nunca medido com dados reais** (passo 3 pendente) [código] | valor parado ≥ 10 min fora de um "repouso conhecido": 20, 25, 30, 33 |
| Ruído excessivo (BACKLOG 33.R) | Só proposta; opções criadas, detector não implementado; viabilidade incerta (checagem offline: razão máx. 5,7 na falha 22) [código + BACKLOG] | 22 e talvez 12 |
| Multivariado (grupo `CP300-B01-Piloto`, Mahalanobis, TAG27/29/31) | Só *shadow*; fusão restrita a PK7; ~2 h de treino [código + config] | relações entre tags: 02, 04, 21 |
| Regime por estado (`combr`, mapas) | Ativo no replay e no ambiente de teste (Development) [código] | troca de bombas, set-point, válvula |

Não existe hoje: regra de faixa válida (0/4095), regra sobre o heartbeat TAG40, balanço de massa, referência por hora do dia nem regra sobre o estado "Falha" (TAG42/TAG43 = 4) [código].

## Inventário por código

Tamanho: **pequeno** = medir, configurar ou uma regra simples (≈ 1 sessão); **médio** = detector novo com desenho conhecido ou reaproveitado, com medição tipo 33.M (2–4 sessões); **grande** = relação entre tags/multivariado ou viabilidade incerta.

| Código e nome | Presets | Tags afetadas e como o sinal muda | Situação hoje | O que seria preciso | Tamanho |
|---|---|---|---|---|---|
| **01** Parada inesperada (inversor) | 2 | Principal: corrente e frequência → 0 (degrau); a reserva assume (tags da outra bomba sobem, degrau); TAG24 cai. **Mudança de estado:** TAG42 = 4 (Falha) por 20 min, além dos 5 min da injeção [medido no CSV] | **Não detectada** com 24 h de histórico: o regime vê "B-01 parada, B-02 ligada" como normal (o mapa `*:0` junta 4 com 0). Antes, com 221 min de histórico, detectada às +0 pelo **perfil global** (chave com 16 pontos < 30) [medido] | Tratar o estado 4. Testado o mapa `2:2;4:4;*:0`: volta a +0 (TAG31, **perfil global**), mas com +78 falsos de 15:29–15:43, quando a injeção já acabou e a bomba continua em Falha; e deixaria de detectar quando a chave com 4 juntar 30 pontos em 24 h [medido + inferência]. Alternativa: regra explícita "estado da bomba = Falha" (o CLP já tem o alarme 01/02). **Atualização 24/11 (tarefa 43, A3):** com o `EstadoEquipamentoDetector` (cadastro TAG42/43 `4=Falha`, chave ligada só no replay), **detectada às +0 (15:24) na TAG42** no preset 2; 0 falsos a mais com a extensão do evento no placar (até a bomba sair de Falha, 15:43) e +15 sem ela; 0 falsos a mais em 09–13/11 [medido, `dados/27_2/estado/resumo.md`] | médio → **feito (A3)** |
| **02** Obstrução do recalque | 1 | Principal e auxiliar: frequência ↑, corrente ↑, TAG33 ↑ (rampa de 10 min, 800 ‰); auxiliar liga; a pressão segue regulada. Efeito fica **dentro da faixa normal** (P06) | **Não detectada.** Notas até 71–73 só em 13:37–13:38 (2 min, abaixo dos 3); TAG27 excluída por alarme antes (P21) [medido] | Relação entre tags (curva da bomba: frequência/corrente × vazão × pressão) — o univariado não tem sinal (P06). O multivariado existe, mas só em *shadow* | grande |
| **03** Entupimento do filtro de sucção | 2 | TAG23 ↓ (rampa de 30 min, 900 ‰); com cavitação, vibração ↑ (TAG29/30) e corrente ruidosa; TAG24 ↓ | **Detectada** às **+9 min** pela TAG23 (ensemble, **perfil global**; com o regime da tarefa 42 também +9, pelo regime). TAG30 às +23 [medido] | Nada para detectar | — |
| **04** Desgaste do rotor | 2 | Frequência ↑ para a mesma pressão, corrente ↑, TAG33 ↑ (rampa de 40 min, 700 ‰); auxiliar pode ligar | **Detectada** às **+25 min** pela TAG27 (ensemble, **regime**); TAG31/32 às +29 [medido] | Detectar antes: relação curva da bomba (a mesma da 02) | grande (só para antecipar) |
| **05** Sobrecarga mecânica do motor — **⚠ a confirmar** | **nenhum** (só injeção manual W03–W09) | Catálogo: atrito até +6 kW → corrente da bomba ↑ e TAG33 ↑ sem subir a frequência; temperatura do enrolamento ↑ (TAG34/35, fora da IA) [catálogo] | **Nunca medida** | Injeção manual ≥ 10 min e replay. Um degrau grande de corrente deve passar no ensemble com regime [inferência]; a relação corrente × frequência seria a forma robusta | pequeno (medir) |
| **06** Vazamento na linha de recalque | 2 | Súbito, 600 ‰, depois do FT-01: TAG25 ↑, frequência ↑, corrente e TAG33 ↑ (degrau); TAG22 cai mais rápido. Para a IA, **parece consumo maior** | **Não detectada.** Alarmes em rajadas de 1–2 min (máx. 68); TAG27/TAG28 excluídas por alarmes antes (P21) [medido] | Referência de vazão por hora do dia (perfil diário de 24 h); o balanço de massa não ajuda, porque o vazamento fica depois do medidor [inferência] | grande (viabilidade incerta) |
| **07** Vazamento no reservatório | 2 | Súbito, ~9 m³/h: TAG22 cai mais rápido (rampa); TAG26 liga com mais frequência | **Não detectada.** TAG22 com nota máx. **59,96** (limiar 60; **perfil global**); TAG26 com 1 minuto [medido] | Balanço de massa: ΔTAG22 contra (TAG26 − TAG25). O vazamento fica antes do medidor, então aparece no resíduo (~3 unidades de nível por minuto) [inferência] | médio |
| **08** Falha de refrigeração do motor | 2 | Só a temperatura do enrolamento (TAG34/35, **fora da IA**) sobe; trip a 150 °C → failover | **Não detectada.** Não houve trip na janela; TAG27/28 sem alarme (máx. 51,6) [medido] | Monitorar TAG34/35 (`iaAtiva` + perfil; a temperatura depende da carga e do ambiente, então provavelmente com regime ou relação) | pequeno a médio |
| **09** Perda de lubrificação | 6 | Mancal TAG36/37 (**fora da IA**) até +65 °C (rampa acelerada); com dano > 50 %, vibração ↑; trip → reserva | **Não detectada como evento próprio:** começa durante a 10 na mesma bomba; a TAG29 já alarmava → excluída (P21). A TAG29 segue alarmando (até 946) [medido] | Monitorar TAG36/37; e decidir como o placar trata falhas sobrepostas | pequeno a médio |
| **10** Desbalanceamento | 6 | TAG29/30 ↑ (rampa de 40 min, 900 ‰, até ~+6 mm/s) | **Detectada** às **+7 min** pela TAG29 (ensemble, **regime**) [medido] | Nada | — |
| **11** Válvula de entrada XV-01 travada — **⚠ a confirmar** | **nenhum** (só injeção manual) | Catálogo: abertura limitada a (1000 − intensidade) ‰ → vazão de entrada TAG26 ↓ com a válvula aberta; TAG22 não recupera [catálogo] | **Nunca medida** | Injeção manual e replay. O regime TAG26 ← TAG45 (estado da XV-01) já compara a vazão com a válvula aberta [inferência]. **Atualização 24/11 (A3):** TAG45 cadastrada no detector de estado (`4=Falha`) e incluída na falha 11 do placar; TAG45 = 4 nunca apareceu nos CSVs, então **a medida depende da injeção de sexta, 27/11 (A6)** | pequeno (medir) |
| **12** Oscilação da malha de pressão | 2 | Consumo oscilante, período de 6 min, ±25 %: TAG24, TAG25, frequências, correntes e TAG33 **oscilam** | **Não detectada.** Alarmes só nos picos (minutos soltos), nunca 3 seguidos [medido] | Detector de oscilação/variância em janela; talvez coberto pela 33.R (diferenças de 1 min) [inferência] | médio |
| **20** Sensor congelado (TAG24) | 3 | TAG24 **travada** no set-point (30 min); a malha segue a leitura errada e as bombas mudam | **Detectada** às **+14 min**, mas **pela TAG32** (ensemble, **regime**; efeito da malha, P41). A própria TAG24 nunca alarma (nota máx. 3,4) [medido] | `ValorCongeladoDetector` (existe, desligado): previsão de detecção na TAG24 aos ~10 min [inferência da 33.C]. Falta medir (passo 3) e aprovar a ativação | pequeno |
| **21** Drift (TAG25) | 3 | TAG25 em **rampa lenta** (40 min, 600 ‰), dentro da faixa normal da demanda | **Não detectada** (nota máx. 55,8; **perfil global**) [medido]. Na relação vazão × potência, o resíduo chega a ≈ 4,5 σ (P06, análise de dados) | Relação entre tags (vazão × potência) | médio a grande |
| **22** Ruído excessivo (TAG27) | 3 | TAG27 com **ruído** até 10× (800 ‰), média zero | **Não detectada** com a `combr` (2 minutos soltos, máx. 62,7; regime). Sem regime era detectada às +9 (histórico, RES3 §4) [medido] | Ruído excessivo (33.R; proposto, viabilidade incerta) | médio |
| **23** Intermitente (TAG22) | 3 | Quedas a 0/4095 de 20–120 s, até 1 a cada 5 min (**degraus curtos**) | **Detectada** às **+16 min** pela TAG22 (ensemble, **perfil global**); as primeiras quedas (+2, +12) foram minutos soltos [medido] | Regra de faixa válida (0/4095 = fora de faixa, como o alarme 18 do CLP), para pegar a 1ª queda | pequeno |
| **24** Valor errado — ganho (TAG24, −30 %) | 3 | TAG24 lê 30 % abaixo; a malha compensa e a leitura fica no set-point; a pressão real e as bombas sobem (**relação entre tags**) | **Detectada** às **+0** pela TAG27 e pela TAG28 (ensemble, **regime**; efeito da malha). A TAG24 nunca alarma (máx. 5,1) [medido] | Nada para detectar. Para apontar o sensor certo: relação pressão × bomba (P41) | médio (opcional) |
| **25** Sem atualização (TAG34) | 3 | TT-01 retém o valor de 2 a ~32 min (**valor travado**); tag **fora da IA** | **Nunca medida** (tag fora do replay) | Monitorar TAG34 + `ValorCongeladoDetector` (só pega retenções ≥ 10 min) | pequeno |
| **26** Circuito aberto (TAG29) | 3 | TAG29 → 0 com a bomba rodando (**degrau**) | **Detectada** às **+0** pela TAG29 (ensemble, **regime**) [medido] | Nada | — |
| **27** Saturação (TAG23) | 3 | TAG23 → 2500, topo da escala (**degrau**) | **Detectada** às **+0** pela TAG23 (ensemble, **perfil global**) [medido] | Nada | — |
| **30** Interrupção de comunicação | 4 | Todas as medições congeladas, **TAG40 para** (Δ = 0/min nos 15 min) [medido no CSV] | **Não detectada** (nenhum alarme ≥ 3 min) [medido] | Regra sobre o heartbeat TAG40 (Δ ≈ 60/min no normal). O `ValorCongeladoDetector` pegaria aos ~10 min [inferência] | pequeno |
| **31** Atraso de comunicação | 4 | Valores atrasados até ~7,5 min; no histórico de 1/min o sinal parece normal (TAG40 com Δ 59–61; poucas repetições) [medido no CSV] | **Não detectada** [medido] | Sem sinal visível a 1/min. Precisaria medir a idade do dado na origem (carimbo do CLP contra o relógio). Os rótulos (TAG60) não podem ser entrada da IA | grande (viabilidade incerta) |
| **32** Perda de amostras | 4 | Amostras repetidas em blocos de 1–3 min; TAG40 avança menos (Δ mediano 46/min, mín. 0) [medido no CSV] | **Não detectada** [medido] | A mesma regra do heartbeat da 30 (Δ TAG40 < ~55/min). Blocos curtos demais para o `ValorCongeladoDetector` | pequeno |
| **33** Dados velhos | 4 | Todas as medições congeladas por 20 min, **TAG40 normal** [medido no CSV] | **Não detectada** [medido] | `ValorCongeladoDetector` (previsão aos ~10 min) ou regra "várias tags congeladas ao mesmo tempo" [inferência] | pequeno |

## Resumo

- **24 códigos** no catálogo; **22** aparecem em presets. **05 e 11 não estão em nenhum preset** (conferido na tabela `SCN`); só por injeção manual. Continuam "a confirmar" no mapa do placar.
- **Detectadas hoje (8):** 03, 04, 10, 20, 23, 24, 26 e 27. Em 20 e 24, a detecção vem de outra tag (efeito da malha de pressão), não da tag com defeito. Em 03, 23 e 27, vem do perfil global (tags sem regime).
- **Não detectadas (13):** 01, 02, 06, 07, 08, 09, 12, 21, 22, 30, 31, 32 e 33.
- **Atualização 24/11 (tarefa 43, A3):** a **01** passa a ser detectada às +0 na TAG42 com o detector de estado (medido no replay; chave ainda desligada fora do replay). A **11** depende da injeção de sexta (27/11) para ser medida.
- **Nunca medidas (3):** 05, 11 e 25 (tag fora da IA).
- **Caminhos mais curtos (pequeno):** medir e aprovar o `ValorCongeladoDetector` (20, 25, 30, 33), regra do heartbeat TAG40 (30, 32), regra de faixa válida (23), monitorar TAG34–37 (08, 09, 25) e injetar 05 e 11 para medir.

## Limitações

- Simulador, não planta real; uma semente e uma rodada por preset.
- Os resultados são do replay offline com a `combr`. A IA real tem latência, cadência e entradas inválidas próprias (tarefas 6 e 25).
- As notas "previsão" e "[inferência]" não foram medidas. As conclusões sobre o placar dependem da regra P21 (N = 20, D = 3) e do mapa `placar_falhas_cp300.json`, que é curadoria manual.
