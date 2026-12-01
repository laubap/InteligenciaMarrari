# Plano B da demo (7/12)

Para usar na hora, se algo der errado. Base: [CHECKLIST_ENSAIO_3011.md](CHECKLIST_ENSAIO_3011.md), [DEMO_COBERTURA_22.md](DEMO_COBERTURA_22.md) e [tools/Subir-Demo.ps1](../tools/Subir-Demo.ps1).

**Regra geral:** um problema de cada vez. Se em 2 minutos não resolver, passe para a [alternativa sem dados ao vivo](#alternativa-sem-dados-ao-vivo) e siga a apresentação.

Janelas da demo (abertas pelo Subir-Demo): "Demo - Bridge", "Demo - IAApi (log)" e "Demo - IAFront". Deixe as três visíveis num segundo monitor.

## Problemas

### 1. O simulador ou o Bridge param (sem dados novos)

- **O que eu vejo:**
  - a lista de Anomalias continua dizendo "Atualizada às …", mas nenhuma linha nova aparece;
  - na janela "Demo - Bridge", erro ou janela fechada;
  - no log da API, falhas de lote ou timeouts do Bridge.
- **O que faço (< 2 min):**
  1. Testar o Bridge: `Invoke-WebRequest http://localhost:5001/valor-atual?tagName=PK2.TAG22 -UseBasicParsing`.
     - **200:** Bridge e simulador ok; o problema está em outro lugar (item 2).
     - **404:** o Bridge está no ar, mas sem valor nos últimos 2 min. **O simulador parou:** pedir ao operador para religá-lo.
     - **Sem resposta:** o Bridge caiu. Abrir o `iniciar-bridge.bat` (pasta IA MARRARI). A API continua no ar e volta a ler sozinha no próximo ciclo.
  2. Se não voltar em 2 min: alternativa sem dados ao vivo.
- **O que falo:** "Perdemos a conexão com o simulador, que faz o papel da planta. Enquanto ele volta, mostro o que a IA fez com os dados que já gravamos." Se a IA alarmar o contador de vida ou valores parados quando os dados voltarem: "isso é a IA percebendo que os dados pararam, que é uma das falhas que ela detecta (falha de comunicação, em 1 minuto)".

### 2. A IAApi não sobe ou cai

- **O que eu vejo:**
  - o Subir-Demo para com "A IAApi não subiu" ou "não respondeu";
  - ou, no meio da demo, o IAFront mostra erro ao carregar listas e a janela "Demo - IAApi (log)" para de andar.
- **O que faço (< 2 min):**
  1. Testar: `Invoke-WebRequest http://localhost:5145/api/regras-tags/PK2 -UseBasicParsing`. Sem resposta: a API caiu.
  2. Ler as últimas linhas do log (janela "Demo - IAApi (log)", ou `dados\logs\iaapi_<data>.log`). Duas causas comuns:
     - **`OptionsValidationException`:** uma chave de regra inválida derruba a subida;
     - **falta de memória:** lição da RC-12. Fechar programas pesados.
  3. Subir de novo, sem compilar e aproveitando o Bridge:
     - `.\tools\Parar-Demo.ps1`;
     - `.\tools\Subir-Demo.ps1 -SemBuild -ReusarBridge` (o mesmo `-Banco` do dia, se houver).
  4. Se a causa for a chave: `.\tools\Subir-Demo.ps1 -SemBuild -ReusarBridge -SemChavesRegras`. **A API sobe sem as regras novas**: só a média e o regime.
  5. Se não subir: alternativa sem dados ao vivo.
- **O que falo:** "O serviço da IA reiniciou. Ele volta lendo os dados de onde parou; enquanto isso, mostro um exemplo." Se subiu sem as regras: "estou mostrando a detecção estatística; as regras por cadastro ficam para o próximo trecho."

### 3. O IAFront não abre ou dá erro

- **O que eu vejo:**
  - o navegador não abre `http://127.0.0.1:5174/`, ou a página fica em branco;
  - a janela "Demo - IAFront" mostra erro do Vite.
- **O que faço (< 2 min):**
  1. Recarregar com **Ctrl+F5**.
  2. Se a página abre mas as listas dão erro, o problema é a API (item 2).
  3. Se o Vite caiu: fechar a janela "Demo - IAFront". Na pasta do IAFront, num PowerShell novo:
     `$env:IAAPI_URL='http://localhost:5145'; $env:VITE_CLIENTE_ID='PK2'; npm.cmd run dev`
     A porta 5174 precisa estar livre.
  4. Abrir o IAFront no **mesmo computador da IAApi** (a lista de Anomalias envia o período sem fuso horário).
- **O que falo:** "A tela vai recarregar." Se demorar, mostrar a mesma coisa pela alternativa sem dados ao vivo.

### 4. A falha injetada ao vivo não alarma no tempo esperado

- **Plano do dia:** injetar a falha em rampa escolhida no ensaio de 30/11 ([CHECKLIST_ENSAIO_3011.md](CHECKLIST_ENSAIO_3011.md), passo 8), a que alarmou de forma mais confiável: **03** (filtro de sucção, rampa de 30 min, **+9** no P2 e no P2b) ou **10** (desbalanceamento, rampa de 40 min, **+7** no P6). **Se ela não alarmar em ~15 min:** pedir ao operador para encerrá-la e injetar a **01** (+0). Não injetar a 01 por cima da falha em rampa.
- **Reserva:** uma falha que alarma em **+0 ou +1** na tabela da [DEMO_COBERTURA_22.md](DEMO_COBERTURA_22.md); a primeira opção é a 01:

  | Falha | Tempo esperado | Observação |
  |---|---|---|
  | 01 Parada inesperada | +0 | o estado da bomba vai para "Falha"; mensagem em português com o nome da bomba |
  | 27 Sensor saturado | +0 | pela faixa válida e pela média |
  | 26 Fio rompido | +0 | — |

  Evitar a **30** (comunicação interrompida): ela congela todos os valores e, para o público, parece o problema 1.
- **O que eu vejo:** passou o tempo da tabela **+ 3 min** e nada apareceu em Anomalias.
- **O que faço (< 2 min):**
  1. Conferir com o operador se a injeção entrou (gabarito: TAG73 = 1) e na bomba ou tag esperada. O simulador já trocou as bombas uma vez (preset 2b).
  2. Clicar em **Atualizar** na lista, que já atualiza sozinha a cada 30 s.
  3. Se ainda não houver alarme: mostrar o resultado medido da mesma falha (tabela da cobertura e resumo do replay, abaixo).
  4. Não injetar outra por cima: com duas falhas juntas, a leitura fica confusa.
- **O que falo:** "No simulador, a mesma falha nem sempre aparece igual: muda a bomba, o nível do reservatório, o ponto de operação. Nas medições anteriores, essa falha foi detectada em X minutos; está aqui o registro." Não dizer que foi detectada se não foi.

### 5. Aparece um alarme falso no meio da apresentação

- **Esperar que aconteça:** no ensaio ao vivo de 19/11 (antes das regras novas), foram **19,6 falsos por hora**, somando todas as tags. A medição nova é a do ensaio de 30/11 (anote o número): `____ por hora`.
- **O que eu vejo:** um episódio novo em Anomalias sem falha injetada (TAG73 = 0).
- **O que faço (< 2 min):**
  1. Abrir **Ver diagnóstico** e ler a mensagem.
     - **Regra cadastrada** (estado, faixa, contador, valor parado, balanço, relação): a mensagem vem em português, com a regra.
     - **Média estatística:** a mensagem é genérica.
  2. Não registrar feedback ao vivo sem ter combinado antes, porque grava no banco.
  3. Seguir o roteiro.
- **O que falo:**
  - antes (melhor que depois): "em operação normal, a IA ainda dá alguns avisos que não são falha; é uma das coisas que estamos reduzindo";
  - na hora: "esse aviso veio da parte estatística, não de uma regra; é o tipo que estamos reduzindo. As regras novas acrescentaram só 1 minuto de alarme falso em cerca de 29 horas de teste por tag, em 20 tags."

## Alternativa sem dados ao vivo

### O que já existe

| Recurso | Como usar | Limites |
|---|---|---|
| **Modos FAKE do IAFront** | Fechar a janela "Demo - IAFront" e subir o IAFront com as variáveis na janela (a porta 5174 precisa estar livre): `$env:IAAPI_URL='http://localhost:5145'; $env:VITE_CLIENTE_ID='PK2'; $env:VITE_ANOMALIAS_FAKE='1'; $env:VITE_REGRAS_TAGS_FAKE='1'; $env:VITE_TREINO_PERFIL_FAKE='1'; $env:VITE_RELACOES_TAGS_FAKE='1'; npm.cmd run dev` | **São dados de exemplo:** a tela mostra a faixa "Dados de exemplo" (tarefa do IAFront, em andamento); falar também em voz alta. O **sino** entra no mesmo modo falso, com `VITE_ANOMALIAS_FAKE` (IAFront `f05a9ca`): um aviso por episódio, inclusive os antigos, e o "Ver detalhes" abre o episódio. Exemplos de Anomalias: bomba em Falha (regra de estado, com ações), vazão fora da relação, anomalia antiga do perfil (8 h e 26 h, para o seletor de período) |
| **Replay offline (`Cp300OfflineReplay`)** | Reproduz um CSV gravado sem Bridge nem banco real e gera o placar por falha (README da ferramenta, §2 e §6) | **Não tem tela:** a saída é CSV e Markdown. Para a demo, mostrar os resultados já gravados; não rodar ao vivo |
| **Resultados já medidos** | Abrir os resumos (só leitura): [DEMO_COBERTURA_22.md](DEMO_COBERTURA_22.md) (24 falhas, tempos, falsos); `dados/27_2/preset2b/resumo.md` (troca de bombas: 01 detectada na outra bomba); `dados/27_2/estado/resumo.md` (01), `dados/27_2/balanco/resumo.md` (07), `dados/27_2/relacao/resumo.md` (21), `dados/27_2/contador/resumo.md` (30 e 32) | Texto técnico; serve para responder perguntas, não para o slide |

### O que falta preparar antes de 7/12

- [ ] **Gravação de tela de uma detecção real** (1–2 min): injeção da 01 ou da 27 no ensaio de 30/11 ou na operação acompanhada de 1/12, com a lista de Anomalias, o episódio aparecendo e o diagnóstico aberto, com a mensagem em português.
- [ ] **Prints** da mesma detecção (lista, diagnóstico e Regras desta tag) e da tela de cadastro → treino → relação, para colar nos slides se o vídeo não abrir.
- [ ] **Gravação do fluxo pela tela** (passo 7 do checklist): cadastrar → importar → treinar → relacionar → ver a IA vigiando.
- [ ] **Atalho para o modo FAKE:** um `.ps1` ou um texto salvo com o comando acima, testado uma vez, com o tempo medido (alvo: < 2 min).
- [ ] **Slide com a tabela da cobertura** e as frases de destaque, para usar mesmo sem nenhuma tela ao vivo.
- [ ] **Um gráfico de uma falha detectada** (valor da tag × minuto, com a hora da injeção e a do alarme), tirado de um replay já gravado. Hoje nenhuma ferramenta desenha isso; precisa ser feito à parte.
- [ ] **Ensaiar este plano B** no ensaio de 30/11: derrubar e subir a API (`-SemBuild -ReusarBridge`) e subir o modo FAKE, cronometrando cada um.
