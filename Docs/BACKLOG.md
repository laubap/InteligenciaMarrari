# Backlog: detecção univariada

Atualizado na sessão 2 (2026-11-11), depois do cruzamento com `Docs/CENARIOS_CP300.md` (ver `AUDITORIA_STATUS.md` §5).

Ordem: primeiro medição e diagnóstico, depois correções. **Nenhuma tarefa está aprovada**: implementar só com autorização explícita (`CLAUDE.md`). As tarefas 1 a 6 não alteram a decisão de anomalia.

> **Atualização 2026-11-13 (IA real no preset 3; `PROBLEMAS_ENCONTRADOS.md` P26 e P27):** a tarefa **6 (latência) passou a ser a prioridade 1**. Entraram as tarefas de robustez para a demo **17 a 20**, nenhuma implementada. **Atualização 2026-11-13 (inventário do PK2, tarefa 2 concluída):** a nova tarefa **25 (P31, entrada inválida sistemática) passa a ser PRIORIDADE 1, antes de qualquer novo teste da IA real**. Em 12/11, 38 de 50 decisões não chegaram aos detectores; sem corrigir isso, um teste da IA real não mede detecção. A tarefa 6 continua necessária e vem logo depois. Entraram também a 26 (P30, escala da nota) e a 27 (P32, retreino do perfil). Depois, a 28 (P30 no LiveMonitor, para a demo; só planejada). Para os próximos testes foi aprovado só subir a IAApi com a saída gravada em arquivo com data e hora (tarefa 6, "Execução aprovada"); `dotnet-stack` ainda não.

> **Atualização 2026-11-16:** entrou a tarefa **29** (conferência, só leitura, dos 30 achados da auditoria B3.23). A **fase A (segurança) tem prioridade alta e vem antes de qualquer demo para fora da equipe**. Não altera a prioridade 1 (tarefa 25) para os testes internos. **Mais tarde em 16/11:** fase A da 29 concluída (P33 a P40). Pela tarefa **30**, foram corrigidos P33 e parte de P39, e P34 foi mitigado para a demo (sem commit). ~~Ficou pendente conferir e regenerar a referência `rc0_*` do Compare-Replay depois da exportação~~ **feito em 16/11: resultado idêntico; referência das `rc0_*` regenerada; 0 diferenças em 12 execuções** (tarefa 30, "Pendências"). **Ainda em 16/11:** pela tarefa **31**, foram corrigidos P35 a P38, sem commit. No P35, o `clienteId` é opcional, e sem ele a resposta é `400` só quando a tag existe em mais de um cliente (opção (a)). **Ainda em 16/11:** a tarefa 6 ganhou as subtarefas **6.0 a 6.5** (janela de histórico incremental e cadência de 1 min, ligadas às tarefas 22 e 25). O PERF_DIAG da 6.0 foi aprovado, e o `Start-IAApiComLog.ps1` ganhou `-PerfDiag` (sem commit). De 6.1 a 6.5, nada está aprovado. **Ainda em 16/11:** a tarefa **22** (P28) foi feita nos passos 1 e 2, sem commit. Os serviços de valor atual e de tags recebem o `HttpClient` pela DI, com `Bridge:BaseUrl`; os testes são offline, com `FakeBridgeHandler`; suíte com 1079/1079 e replay com 0 diferenças. Isso destrava os testes offline do laço (19, passo 2; 18; 6.3). Falta o aceite (e), com o Bridge.

> **Atualização 2026-11-16 (tarefa 27 planejada):** plano em 8 passos (27.0 a 27.7), registrado na tarefa 27. Ele absorve a tarefa 8. A recomendação é ter período opcional e simulação por padrão no `treinar-perfil`, e o replay ganhar `--perfis <json>` para medir o perfil do banco contra o candidato antes de gravar. Por enquanto, só o perfil global. Só o 27.6 (gravar) muda a decisão. Nada aprovado.

> **Atualização 2026-11-16 (medição da etapa 0, `Docs/MEDICAO_ETAPA0.md`):** a 6.0 foi medida.
> - 91 % do tempo de cada tag são duas buscas de 24 h; ciclo do PK2 de ~131 s; ~3,5 min por tag; 0 entradas inválidas com o `HistoricoCausal`.
> - **Entraram as tarefas 34 (P42, LiveMonitor sobrecarregando o Bridge e o banco) e 35 (P43, banco local sem a migration RC-5), as duas com PRIORIDADE ALTA: antes da demo, e a 35 antes da RC-12.** Entrou também a 36 (P44, log sem horário e com o SQL do EF; antes da próxima sessão longa).
> - A proposta 6.x ganhou a **6.0b** (medir o reuso do histórico sozinho), uma regra de decisão no aceite da 6.1 (custo do trecho curto → 6.5) e condições de carga nas sessões; a 6.4 passou a depender da 35.
> - Nada implementado nem aprovado.

> **Atualização 2026-11-17 (tarefa 35, P43):** feitas a **35.0** (conferência) e a **35.1** (cópia de segurança com SHA-256 e `dotnet ef database update` só até a RC-5), com a IAApi parada e sem commit. Era a única migration pendente. Nenhum cliente tem regime cadastrado (`TagsRegimesOperacionaisIa` com 0 linhas; o PK7 também não), então nenhuma decisão muda. Os dados existentes continuam iguais (contagem e conteúdo por tabela). **Falta a 35.2**, na próxima sessão com a IAApi: 0 linhas `no such column`. A 6.4 e a RC-12 deixam de estar bloqueadas pelo banco.

> **Atualização 2026-11-17 (tarefa 37, Configuração pela interface; `Docs/PLANO_PRODUTO.md`):** levantamento só de leitura, sem compilar, rodar testes ou chamar a API.
> - **A área de Configuração fica no IAFront**, a interface do produto (`..\IAFront`, React/Vite/MUI, repositório próprio). O LiveMonitor continua só de leitura.
> - **Demo do fim do mês:** retreino do PK2 ao vivo pela tela (simular → prévia → gravar → voltar) e configuração do regime combinado pela tela.
> - A **tarefa 27 teve a ordem revista:** a 27.3 vira 27.3a/b/c (API, versões e "voltar", tela). Ela anda em paralelo com a 27.1 e a 27.2, e a 27.6 passa a ser feita ao vivo, depois de um ensaio (27.5).
> - **Achado [código]:** gravar uma linha de regime com `Ativo = true` muda a detecção mesmo com o regime combinado desligado (aplica só o componente 1, sem mapa). A API de regime tem de salvar inativo e recusar a ativação nesse caso.
> - Nada implementado nem aprovado.

> **Atualização 2026-11-17 (tarefa 37, decisões da responsável; `PLANO_PRODUTO.md` §8):**
> - (1) Configuração no IAFront, e o LiveMonitor continua só de leitura.
> - (2) Proxy no IAFront, sem mudar a API.
> - (3) Gravar usa exatamente o perfil simulado (`simulacaoId`, sem recalcular).
> - (4) Tabela de versões do perfil na demo, com backup antes da migration.
> - (5) Limites dos avisos **propostos** a partir do CSV do CP300 (`PLANO_PRODUTO.md` §3.2), **aguardando aprovação**.
> - (6) Regime na demo: configurar e simular pela tela; ativar só se a RC-12 passar num ensaio antes da demo. Continua aberta a questão da tarefa 6 como pré-requisito da RC-12.
> - Nada implementado.

> **Atualização 2026-11-17 (sessão 6.0b medida; `MEDICAO_ETAPA0.md` §10):** só leitura do log, do CSV e de uma cópia do banco, sem mudar código.
> - **Com o reuso do histórico:**
>   - ciclo do PK2 de 131 s para **61 s** (a estimativa era ~76 s);
>   - **2,2 min** por tag (era 3,5);
>   - idade p95 de **1,7 min** (meta < 2 min atingida pela primeira vez);
>   - 1 consulta por predição, 0 timeouts, 0 entradas inválidas.
> - **35.2 e 36 confirmadas em sessão real:**
>   - sem `MapaEstados`;
>   - log com horário, sem SQL do EF e com ~12 MB/h.
> - **Efeito na 6.x [inferência]:** o Bridge parece ter um custo fixo de ~4 s por requisição, qualquer que seja o tamanho. Então o trecho curto da 6.1 provavelmente cai no ramo "≥ ~3 s", e o caminho para 1 min passa pela 6.5 (ou pelo Bridge), não pela 6.2.
> - **A 6.3 sozinha não chega a 1 min:** o laço tem ~71 s de trabalho.
> - **Novo P45 (baixa):** o `Stop-IAApi.ps1` não encerrou o processo em 15 s; proposta 36.5.
> - Nada aprovado.

> **Atualização 2026-11-17 (segunda rodada de decisões da responsável; `PLANO_PRODUTO.md` §9):**
> - **Tarefa 37:** limites dos avisos do §3.2 **aprovados**, configuráveis por cliente (seção `TreinoPerfil`); validade da simulação de **15 min**; leitura do `Gravar = true` **confirmada** (com período, gravar exige `simulacaoId`); nomes de rotas, tabela (`PerfisVersoesIa`) e configuração escolhidos por Claude seguindo o padrão do projeto (`PLANO_PRODUTO.md` §9.2). Script de calibração trazido para `tools/CalibracaoAvisosTreino/`, com README (saída conferida idêntica).
> - **Tarefa 6:** na demo, fica o reuso do histórico como está (Development, `-ReusarHistorico`, ~2,2 min por tag). **6.1 a 6.3 pausadas** até investigar o custo fixo de ~4 s por requisição do Bridge.
> - **RC-12:** deixa de depender da 6.1–6.3. O pré-requisito da tarefa 6 passa a ser a **6.0b (feita)**, com o **`HistoricoCausal` ligado**.
> - **Atenção [inferência]:** com o regime combinado ligado, +18 requisições por ciclo no PK2 (3 por tag de bomba, em sequência [código]); com ~4 s cada, o intervalo por tag voltaria a ~3,5 min. O ensaio da RC-12 mede isso.
> - Nada implementado.

> **Atualização 2026-11-17 (confirmações da responsável):**
> - a **6.4 fica pausada** junto com a 6.1 e deixa de ser pré-requisito da RC-12 (confirmado);
> - `PLANO_REGIME_COMBINADO.md` §7.9 atualizado com os novos pré-requisitos da RC-12 (§7.9.1);
> - **nova tarefa 38** (preparação da RC-12): buscar o histórico de cada tag de regime uma vez por ciclo e por cliente e reaproveitar entre as tags que dependem dela. As 6 tags de bomba usam as mesmas TAG42, TAG43 e TAG46: 18 → 3 requisições por ciclo. Nada implementado.

> **Atualização 2026-11-17 (diagnóstico do Bridge; `PROBLEMAS_ENCONTRADOS.md` P46):** só leitura do fonte e do IL da DLL do Bridge (`..\PowerServerCurrentTagsPropGet`), sem executar nada.
> - **Causa provável do custo fixo de ~4 s [código do Bridge; peso de cada etapa não medido]:** a cada requisição, conexão WCF nova e autenticada ao PSi4, chamada de teste `GetInfo("Echo")` e download do catálogo completo de propriedades; thread única; conexões nunca fechadas (vazamento confirmado no código).
> - **Nova tarefa 39** (Bridge, fora deste repositório): 39.0 medir por etapa sem mudar o contrato; 39.1 fechar o canal; 39.2 cache do catálogo; 39.3 reaproveitar a conexão com o `ClientEx` da DLL; 39.4 opcionais; 39.5 endpoint aditivo de histórico em lote (a alternativa da 6.5); 39.6 achados fora do desempenho.
> - **Ligada à tarefa 6** (é a investigação que destrava a 6.1–6.3) e **à RC-12** (custo das 3 consultas de regime por tag de bomba; complementar à 38).
> - Nada aprovado nem implementado.

> **Atualização 2026-11-17 (decisão da responsável sobre a tarefa 39):**
> - **Tarefa 39 com PRIORIDADE ALTA: antes da demo.**
> - **Ordem:** 39.0 (medir por etapa, sem mudar o contrato) e 39.1 (fechar o canal no fim de cada requisição) primeiro; 39.2 a 39.5 depois, conforme a medição.
> - Nenhum passo aprovado: cada um continua exigindo aprovação explícita e sessão acompanhada (o Bridge fala com o PSi4).
> - Não muda os pré-requisitos da RC-12 (`PLANO_REGIME_COMBINADO.md` §7.9.1).
> - `PROBLEMAS_ENCONTRADOS.md`: P46 com prioridade alta; P45 incluído na tabela-resumo.

> **Atualização 2026-11-17 (39.0 e 39.1 feitas no Bridge; relatado pela responsável):**
> - **39.0, 30 requisições:** `create` de 2,3–5,4 s; `range` de 2–5 ms; `props` de ~180 ms. **O custo é a abertura da conexão (hipótese A do P46 confirmada).**
> - **39.1:** as conexões não acumulam mais.
> - **Próximo passo: 39.3** (reaproveitar a conexão com o `ClientEx`), aguardando aprovação.
> - **Tarefa 6:** com a 39.3, a 6.1 a 6.3 provavelmente deixam de ser necessárias. Continuam pausadas até a sessão de aceite da 39.3 na IAApi.

> **Atualização 2026-11-17, 14:12 (39.3 feita no Bridge; relatado pela responsável, log `[timing]` e `Get-NetTCPConnection` conferidos por ela):**
> - **Amostra** (a mesma na 39.0/39.1 e na 39.3): 30 requisições em sequência, sendo 20 `GET /historico` (PK2.TAG22, 2 h) e 10 `POST /valores-atuais` (PK2.TAG22 e PK2.TAG27).
> - **39.3:** `create` de 2,3–5,4 s → **0,1 ms**; `total` de ~4 s → **~200–230 ms** (`props` ~190–245 ms, `range` 2–10 ms); **1 conexão TCP** (porta 808), `reconexoes = 0`. Previsão confirmada: o que sobra é o `props`.
> - **Hipóteses E e H:** E (fila da thread única) fica como observação; só importa com pedidos em paralelo. H (`localhost`) sem indício: a soma das etapas bate com o total. Não medir agora.
> - **Pendentes da 39:** (a) reconexão depois de 20–30 min ociosa; (b) 39.2; (c) medir na IAApi o tempo de ciclo e o `Bridge.Transport`.
> - **Tarefa 6:** 6.1–6.3 **pausadas até o (c)**. Na 6.3, a cadência (60 s + duração do ciclo) ficou com prioridade baixa.

> **Atualização 2026-11-17 (pendentes (a) e (b) da 39 feitos no Bridge; relatado pela responsável, não conferido nesta análise):**
> - **(a) Reconexão: OK.** Depois de ~23 min sem pedidos, a conexão tinha caído. O primeiro pedido teve `reconexoes = 1`, `create` de 6,2 s, `total` de 6,6 s e `status = 200`. Causa provável [hipótese]: timeout de ociosidade do servidor (padrão WCF de ~10 min). Com a IAApi pedindo a cada minuto, não deve acontecer. Keep-alive anotado como ideia futura, não necessário agora.
> - **(b) 39.2 feita:** cache do catálogo por 10 min; recarga na falta limitada a 1 vez a cada 30 s; cache limpo na reconexão. Nas 30 requisições, 1 miss (`total` de 716 ms) e o resto hit, com `props` 0. `/historico` (2 h) em ~27–30 ms; `/valores-atuais` em ~6–8 ms.
> - **Resumo da 39:** de ~4 s para **~10–30 ms** por requisição (tempos do Bridge). **Falta só o pendente (c):** medir o ciclo na IAApi.

> **Atualização 2026-11-17 (pendente (c) da 39 medido na IAApi, sessão 6.0c; `MEDICAO_ETAPA0.md` §11) e decisões da responsável:**
> - **[log]** `Bridge.Transport` p50/p95 de 4.247/5.760 ms (6.0b) → **112/219 ms**; ciclo do PK2 de 60,8 s → **7,3 s** em média (1,6–16,8 s; 10 ciclos); intervalo por tag de 2,17 → **1,11 min**; idade p95 da leitura de 1,67 → **1,18 min**; 0 timeouts e 0 erros. Amostra curta (~10,5 min).
> - **Tarefa 39 concluída; P46 resolvido.**
> - **Tarefa 6:** 6.1, 6.2 e 6.3 **encerradas** como "não necessárias depois da tarefa 39" (texto mantido, só marcado). Cadência (espera de 60 s depois do ciclo, P11) vira nota de **prioridade baixa**. 6.4 e 6.5 sem mudança.
> - **Tarefa 38:** com ~0,12 s por busca, as 18 buscas do regime custam ~2 s por ciclo; **deixa de ser urgente**.
> - Picos de `Bridge.Decode`, `BehaviorBaseline` e `Finalization` (até 2–6 s em poucas predições): só observação na §11.4 do `MEDICAO_ETAPA0.md`, sem tarefa nova.

> **Atualização 2026-11-17 (tarefa 37, passo D2a feito; aprovado pela responsável):** `POST /api/tags/treinar-perfil` com `inicio`/`fim` **só simula** (nunca grava), com recorte `[inicio, fim)` e bloqueios de 7 dias e 720 pontos (`TreinoPerfilOptions`). Sem período, o comportamento é o de sempre. **[teste]** 20 testes novos; suíte completa **1323/1323**, que passa a ser a **nova base**. Não muda a detecção. A API não foi subida e o Bridge não foi chamado. O escopo do **D2b** ganhou 2 itens. Detalhe na tarefa 37, "D2a".

> **Atualização 2026-11-17 (tarefa 37, D2b dividido; D2b-1 feito, aprovado pela responsável):** o D2b foi dividido em **D2b-1** (escrita) e **D2b-2** (avisos, série, limites por cliente), na ordem **D2b-1 → D3 → D2b-2**. Os avisos "pontos usados abaixo dos recebidos" e "muitos outliers" viram **um só**, com o limite `OutliersMaximoPercentual = 10` que já existe. **Regra: `gravar: true` não é usado contra o banco real antes do D3 aplicado.** D2b-1: `simulacaoId` (15 min), gravação do candidato guardado, `409` (id vencido, desconhecido ou usado; perfil mudado) e Bridge sem pontos como `400` com detalhe. **[teste]** 37 testes novos; suíte **1360/1360**. A API não foi subida e o Bridge não foi chamado. **Escopo do D3 ampliado:** toda gravação de perfil (simulada, treino sem período e `retreinar-perfil`) guarda a versão anterior e passa pelo mesmo lock, o que fecha o risco residual do D2b-1. Detalhe na tarefa 37, "D2b", "D2b-1" e "D3".

> **Atualização 2026-11-17 (tarefa 37, D2b-2 feito; ~~sem commit, aguardando aprovação~~ commit `1a5a31d`):** a simulação do treino por período passa a devolver `avisos` e `informacoes` do `PLANO_PRODUTO.md` §3.2 (com o aviso único `pontos_removidos`) e a `serie` por minuto, e os limites valem por cliente (`TreinoPerfil:LimitesPorCliente`, campo a campo, inclusive os bloqueios do D2a). Quatro detalhes fora dos documentos foram decididos pela responsável antes de implementar. **[teste]** 47 testes novos; suíte **1459/1459**; `Compare-Replay.ps1` com **0 diferenças em 12 execuções**. Conferência com o `dados/cp300_09a13nov.csv` no período validado: números iguais aos do script de calibração e avisos iguais aos esperados no §3.2. Não muda a detecção. A API não foi subida, o Bridge não foi chamado e nenhum `dotnet ef` rodou. Detalhe na tarefa 37, "D2b-2".

> **Atualização 2026-11-18 (tarefa 37, D3c feito nas fases 0 a 6; executado pela responsável seguindo o `Docs/ROTEIRO_D3C.md`):**
> - Com a IAApi parada, foi feito o backup do `ia_config.db` com SHA-256 e o JSON Q3 do `PerfisIa` do PK2 (12 linhas). A T37 foi ensaiada numa cópia e depois aplicada no original.
> - **Resultado:** 33 → 34 migrations. Só entraram a tabela `PerfisVersoesIa` (0 linhas) e o seu índice; as outras 29 tabelas ficaram com conteúdo igual, inclusive `PerfisIa` (13 linhas). Não muda a detecção.
> - Os avisos "⚠️ Até o D3c" do D3a e do D3b deixaram de valer e foram retirados.
> - **Falta a fase 7:** conferir o log na próxima sessão com a API, com aprovação própria.
> - Detalhe na tarefa 37, "D3c".

> **Atualização 2026-11-18 (tarefa 27: plano da 27.1/27.2 aprovado; 27.1 feita, ~~sem commit~~ commit `1ca4a0a`):**
> - O replay ganhou `--perfis <json>` (formato Q3, substitui só o treino) e o subcomando `simular-perfis` (`SimularPerfilPorPeriodo` de produção sobre o CSV). Período candidato: 12/11 15:00 a 13/11 15:00. **Pendente:** confirmar quanto tempo de histórico o PSi4 guarda.
> - **[teste]** 31 testes novos; suíte **1490/1490**; `Compare-Replay.ps1` com 0 diferenças em 12, normal e com `-HistoricoCausal`; golden intacto. INV §4.3 reproduzida com o Q3.
> - Não muda a detecção. Detalhe na tarefa 27, "27.1 e 27.2" e "27.1".
> - **Ainda em 18/11 (ferramentas da 27.2, ~~sem commit~~ commits `883f0fe` e `50d5556`):** subcomando `placar-comparar` (regra da decisão 9 por tag, falsos por valor da TAG43) e `Medir-Perfis.ps1` (orquestra a medição, com manifesto; `-ArgsReplay` repassa opções ao replay). **[teste]** 20 testes novos; suíte **1510/1510**; `Compare-Replay.ps1` com 0 diferenças em 12, normal e com `-HistoricoCausal`; saídas do `placar` iguais byte a byte; `Medir-Perfis.Tests.ps1` 46 de 46. Detalhe na tarefa 27, "27.2 (ferramentas)".

> **Atualização 2026-11-18 (tarefa 27, 27.2 medida sem regime e com a `combr`; conclusões da responsável):**
> - **[replay]** O regime combinado reduz os falsos fora das falhas de **~1.830 para ~130** nas 4 janelas e sobe as detecções de **4 para 6 de 11**, com o perfil do banco ou com o candidato.
> - **Com regime, o retreino faz diferença em poucas tags.** Para a demo: **retreinar TAG29 e TAG27 (TAG31 opcional); não retreinar TAG22 e TAG23.**
> - **Pendências:** TAG23 com falsos de madrugada; TAG26 com 55 falsos; os 5 eventos não detectados (tarefa 33); tempo de histórico do PSi4.
> - **Metas da demo registradas na tarefa 37:** cobrir todos os presets (faltam 2, 4 e 5); regime combinado e `HistoricoCausal` ligados por padrão (RC-12), cadastrando os regimes do PK2 no banco; versão limpa da demo (tarefa 21).
> - Detalhe na tarefa 27, "27.2 — medição".

> **Atualização 2026-11-18 (RC-12: plano aprovado e sessão A feita, sem commit; decisões D1 a D8 da responsável):**
> - **Decisões:**
>   - D1: cadastro por subcomando C# (`cadastrar-regimes`), registrado como **carga única**; **a D5 passa a editar as mesmas linhas**;
>   - D2: `combr` completa (8 linhas: TAG27–32, TAG24 ← TAG46 e TAG26 ← TAG45);
>   - D3: `Ativo = 1`, gravado com a IAApi parada;
>   - D4: ligar só em Development, com os switches invertidos; Production fica para a versão limpa da demo (tarefa 21);
>   - D5: sem retreino (27.6) antes do ensaio;
>   - D6: tolerâncias da equivalência e limite de falsos propostos no plano;
>   - D7: preset 5 + equivalência API × replay como aceite da RC-12;
>   - D8: autorizados o Dump, a exportação do CSV depois do ensaio e o LiveMonitor fechado.
> - **Feito:**
>   - `cadastrar-regimes` no `tools/Cp300OfflineReplay` (README §2.6);
>   - `appsettings.Development.json` com `HistoricoCausal`, `RegimeCombinado` e a lista TAG60–TAG81 do PK2;
>   - `Start-IAApiComLog.ps1`: sem switch, vale o appsettings do ambiente.
> - **[teste]**
>   - 32 testes novos; suíte **1542/1542**;
>   - `Compare-Replay.ps1` com 0 diferenças em 12, normal e com `-HistoricoCausal`;
>   - uma execução real da 27.2 com a `combr` (preset 6, banco) refeita igual byte a byte;
>   - `Start-IAApiComLog.Tests.ps1` 78/78; `Medir-Perfis.Tests.ps1` 46/46.
> - **Ensaio do cadastro numa cópia do `ia_config.db`** (o original não foi aberto: SHA-256 igual antes e depois):
>   - 8 configurações e 12 componentes gravados e conferidos; segunda carga recusada;
>   - só as duas tabelas de regime mudaram;
>   - `--desativar` e `--remover` voltaram a cópia ao estado inicial.
> - **Achados [confirmado na cópia e no código]:**
>   - **nomes:** no banco e no Bridge as tags do PK2 são `PK2.TAGnn`. O subcomando grava os componentes como `PK2.TAG42`/`PK2.TAG43`/`PK2.TAG45`/`PK2.TAG46`, com os mesmos argumentos da `combr`. A chave de regime na API sai `PK2.TAG42=2|PK2.TAG43=0|PK2.TAG46=450`, e no replay `TAG42=2|…`; a comparação tira o prefixo;
>   - **lista de proibidas:** o `IsForbidden` compara o nome inteiro, por isso ela tem as duas grafias (`PK2.TAGnn` e `TAGnn`);
>   - **rollback:** desligar a chave **não** é rollback com as linhas ativas (as bombas ficam só com o componente 1, e TAG24/TAG26 continuam com regime). O rollback é `--desativar`;
>   - **Dump:** a chave do Intelligence Lab **não está configurada** (nem no appsettings nem em variável de ambiente). A sessão B a configura só para a sessão (`Docs/ROTEIRO_RC12.md`, fase 7).
> - **Próximo:** sessão B (`Docs/ROTEIRO_RC12.md`), com aprovação no dia.
>   - **Ordem de 19/11:** sessão B → preset 5 de manhã → preset 4 depois (o preset 4 não marca a TAG73 e contaminaria as 24 h do regime).
>   - **Preset 2 de 18/11** (~14:53–22:25) nas 24 h antes do preset 5: contar e registrar os minutos com TAG73 = 1. A sessão C usa `--permitir-falha-no-treino` no replay com regime.
>   - **Inferência:** os falsos do preset 5 tendem a sair otimistas (classes "B-01 ligada" com desvio mais largo).

> **Atualização 2026-11-23 (RC-12: sessão C sobre o ensaio de 19/11 no preset 5; decisões da responsável; `PLANO_REGIME_COMBINADO.md` §8):** todos os falsos foram **medidos com o preset 2 nas 24 h**. Validação no simulador, não em planta.
> - **RC-12 aceita com ressalvas; o regime continua ligado por padrão** (Development).
> - **Ensaio [log]:** `$T0` = 19/11 13:12, cortado às 17:00. **A API parou de avaliar às 16:37:44**: o Bridge travou (timeouts de 60 s), caiu às 16:50:40 e recusou conexão até o fim do log (17:13). A API foi parada à força às ~17:15 (P45).
> - **Fase 10:** TAG73 = 1 em **235 min** nas 24 h antes do `$T0` (igual no replay); `SHA256SUMS.txt`, log e `config.json` em `dados/rc12_20261119/`. **Pendente:** exportar as anomalias da API.
> - **Critérios:**
>   - (2) ciclo médio de **14,4 s** (❌ > 10 s; 7,0 s às 12h e 24,2 s às 16h), idade p95 de 1,09 min (✅), intervalo por tag de 1,25 min (✅), **20** buscas de regime por ciclo (18 das bombas + TAG24 + TAG26);
>   - (3) Dump com **1.976 de 1.976** predições (✅);
>   - (4) TAG27–32 com regime e chave em **99 de 99** leituras na janela estável 1; TAG24/TAG26 com chave nula (✅); fallbacks só nos transitórios, com causa;
>   - (5) **45 falsos em 138 min = 19,6/h**, 26,9 % dos 167 sem regime (❌ nos dois limites). **TAG23 (sem regime) responde por 17 dos 45.** Janela estável 2 cortada em 18 min;
>   - (6) origem e chave iguais em **97,93 %** (❌), decisão em **99,19 %** (✅), \|Δnota\| ≤ 1 em **97,77 %** (✅). 72 de 74 divergências caem no minuto da troca de estado.
> - **Achado [código + dados]:** no minuto em que um componente do regime muda, a API usa o estado anterior (o Bridge devolve `[inicio, fim)`), e o replay usa o novo. Isso gerou 6 dos 47 falsos da API na janela estável 1. **Nova tarefa 41 (prioridade alta):** corrigir do lado da API; só planejar depois.
> - **Lentidão à tarde [log + eventos do Windows]:** buscas ao Bridge de 130 para 318 ms e etapas internas da IAApi 2 a 3 vezes mais lentas, com "pouca memória virtual" às 14:59, 15:26 e 16:00 (PC com 7,7 GB). Hipótese: falta de memória, com contribuição do Dump.
> - **Preset 2 (18/11) [replay]:** com só 221–673 min de histórico, banco × candidato: sem regime 4/3 de 7 eventos e 295/283 falsos; com a `combr`, 3/2 e 98/87. TAG27 recusada nos dois modos.
> - **Decisões:** retreino na demo **só da TAG29**; pendências: TAG23 sem regime, preset 2 com 24 h de histórico, exportar as anomalias, Dump que reescreve o JSON inteiro; lições para a demo: PC com pouca RAM, Bridge e API em janelas próprias fora do VS Code, sem o Dump, fechar programas pesados.
> - Detalhe na linha RC-12 e no `PLANO_REGIME_COMBINADO.md` §8. Roteiro corrigido: a fase 3 compara só as linhas do Q3.

**O que mudou nesta sessão**
- A antiga tarefa 1 (recuperar a tabela de cenários) foi **concluída**: `CENARIOS_CP300.md`. O que falta virou a nova tarefa 1 (exportar o histórico).
- O inventário do banco (antiga 5) **subiu para 2**: é a forma mais barata de confirmar três achados (rótulo como `TagRegime`, `TipoRepresentacao` e perfil colapsado em zero).
- O replay (antiga 2) passa a usar **dados reais do PSi4** em vez de séries sintéticas e precisa corrigir três diferenças do replay atual em relação ao PK2.
- Entram três correções candidatas (8, 9, 10), todas dependentes das evidências do replay.

---

### 1. Exportar o histórico dos testes CP300 (PSi4 → CSV)
- **Objetivo:** CSV com timestamp, tag e valor de TAG22–TAG51 (medições e estados) e TAG60–TAG81 (rótulos), para os intervalos dos presets 5, 3, 1, 2, 6 e 4, junto com a hora de início de cada preset, `HINI` e `SEED`.
- **Caminho recomendado:** `GET {Bridge}/historico?tagName=…&inicio=…&fim=…`, o mesmo usado por `BridgeHistoricoService.BuscarHistoricoPorPeriodo`. Ele entrega os valores **na mesma escala e com o mesmo timestamp que a IA recebe**. Executado pela equipe com autorização. Ver o plano na conversa da sessão 2.
- **Risco:** baixo (só leitura), mas é acesso a serviço industrial e exige autorização. Os dados são industriais e devem ser tratados como sensíveis.
- **Esforço:** P
- **Aceite:** um arquivo por preset; 1 linha/min/tag; TAG73 presente; fuso horário documentado.

### 2. Inventário do banco PK2 (somente leitura) — ✅ **CONCLUÍDA (2026-11-13)**
- **Resultado:** `Docs/INVENTARIO_PK2.md`, feito numa cópia autorizada do `ia_config.db` (com `-wal`), com a IAApi parada.
  - **Descartados:** rótulo ativo ou usado como `TagRegime` (só TAG22–33 ativas; nenhum regime cadastrado) e tipo explícito (`TagsContextoIa` vazia).
  - **Confirmados:** perfil colapsado (TAG28 e TAG32) e treino curto (30/10, ~3 h).
  - **Ausentes no PK2:** comportamento aprendido e modelo IF.
  - **Explicado** o "2,1 × 20–35": escala, entrada inválida e perfil. O replay com o perfil real reproduziu as 50 decisões.
  - Viraram os itens **25** (P31), **26** (P30) e **27** (P32).
- **Objetivo:** listar por tag: `IaAtiva`; `TagContextoIa.TipoRepresentacao`; `TagsRegimesOperacionaisIa` (`TagRegime`, ativo); `TagPerfilIa` (data do treino, média, desvio, deadband, total usado, outliers removidos, % zeros); existência de modelo IF.
- **Confirma ou descarta:** rótulo ativo ou usado como `TagRegime` (vazamento do gabarito); tipo explícito que bloqueie detectores; perfil colapsado (média 0 / desvio 0) nas tags de bomba; perfil treinado com ~2 h de dados.
- **Caminho:** GETs já existentes (`GET /api/tags`, contexto, perfis) ou cópia autorizada do `ia_config.db`.
- **Risco:** médio (acesso a banco/ambiente real; precisa de autorização). **Esforço:** P
- **Aceite:** tabela por tag com marcação "suspeito" e motivo.

### 3. Reprodução offline dos cenários CP300 com dados reais (antiga tarefa 2)
- **Objetivo:** rodar o pipeline de detecção sobre o CSV da tarefa 1 e gerar, por cenário e por tag, a nota de cada detector, o peso, a nota final, a classificação, o deadband e um resumo de acertos, faltas, alarmes falsos e atraso, usando TAG73 e os slots (TAG61–72) como gabarito.
- **Precisa corrigir em relação ao replay atual:** não forçar `TipoRepresentacao = "continuous"`; usar os pesos e limiares do `appsettings.json`; várias tags por execução; IF desligado por padrão (como no PK2), com opção de ligar.
- **Arquivos:** nova ferramenta em `tools/` e testes em `IAApi.Tests/`. Não toca no runtime.
- **Risco:** baixo (offline). Não reproduz a latência real (L1–L7 do mapa).
- **Esforço:** M
- **Aceite:** teste automatizado com CSV sintético pequeno passando; relatório gerado para pelo menos o preset 3 real.
- **Dividida em partes (aprovado em 2026-11-11):**
  - **Parte A, implementada em 2026-11-11.**
    - Exportação: `tools/Cp300Export/Export-Cp300Historico.ps1`. **Ainda não foi executado.**
    - Replay: `tools/Cp300OfflineReplay/`, com o treino "como em produção" (24 h antes de T) e o `PredictionService` real minuto a minuto, sobre SQLite em memória.
    - Pesos e limiares do `appsettings.json`, classificação real do tipo e IF desligado. Saída por leitura e detector, com coluna `conferencia`.
    - Testes: `IAApi.Tests/Cp300Replay/Cp300OfflineReplayTests.cs` cobre degrau, bomba reserva em 0 e valor congelado (7 testes; suíte completa com 790 aprovados).
    - Limitações em `tools/Cp300OfflineReplay/README.md`: sem regime/comportamento, multivariado, canário ou latência.
    - **Falta:** rodar a exportação real e o replay do preset 3.
  - **Parte B, pendente:** gabarito com TAG73 e slots, e resumo de acertos, faltas, alarmes falsos e atraso, por evento e minuto a minuto.
  - **Parte C, pendente:** modo de treino limpo (período escolhido, validando TAG73 = 0), para comparar com o treino "como em produção".

### 4. Relatório "por que não detectou" a partir do PERF_DIAG existente
- Sem mudança. Ferramenta offline que resume, por tag, os logs PERF_DIAG já capturados. **Esforço:** M. **Risco:** baixo.

### 5. Gravar o timestamp original da leitura no registro de detecção
- Sem mudança. Campo opcional `DataHoraLeitura` em `AnomaliaDetectada`, com migration. **Risco:** médio. **Esforço:** M.
- Enquanto não existir, o export das decisões reais (tarefa 16) usa a hora do processamento como `data_hora` (P18).

### 6. Medir a duração do ciclo e a cadência real por tag no ambiente de teste — **PRIORIDADE 2 (era 1; logo depois da 25 desde 2026-11-13)**
- **Subtarefas 6.0 a 6.5 (registradas em 2026-11-16):** avaliar cada tag a cada minuto sem buscar 24 h por tag a cada ciclo. Ficam no fim desta tarefa, ligadas às tarefas 22 e 25 (e, desde a medição, 34 e 35). A 6.0 foi medida em 16/11 e a **6.0b em 17/11** (`MEDICAO_ETAPA0.md` §10). As de 6.1 a 6.5 não estão aprovadas. **[17/11, depois da 6.0c] 6.1, 6.2 e 6.3 ENCERRADAS: não necessárias depois da tarefa 39** (decisão da responsável; `MEDICAO_ETAPA0.md` §11). 6.4 e 6.5 sem mudança.
- Sem mudança. `IAAPI_PERF_DIAGNOSTICS` numa sessão autorizada. **Risco:** médio. **Esforço:** P.
- **[17/11] Decisão da responsável (segunda rodada; `PLANO_PRODUTO.md` §9.1):**
  - **para a demo, fica o reuso do histórico como está** (6.0b: Development com `-HistoricoCausal -ReusarHistorico`; ~2,2 min por tag, idade p95 de ~1,7 min). O reuso só liga em Development, então a demo e o ensaio sobem em Development;
  - **6.1, 6.2 e 6.3 pausadas** até investigarmos o custo fixo de ~4 s por requisição do Bridge (6.0b; `MEDICAO_ETAPA0.md` §10.10). ~~A investigação ainda não tem plano nem aprovação~~ **[17/11, mais tarde]** diagnóstico só de leitura do Bridge registrado como **P46**; plano na **tarefa 39** (medir por etapa e corrigir no Bridge sem mudar o contrato), nada aprovado;
  - **a RC-12 deixa de depender da 6.1–6.3:** da tarefa 6, o pré-requisito passa a ser só a **6.0b (feita)**, com o `HistoricoCausal` ligado;
  - **[17/11, depois da 39.0 e da 39.1; responsável] Com a 39.3, a 6.1 a 6.3 provavelmente deixam de ser necessárias.** A 39.0 mostrou que os ~4 s por requisição são a abertura da conexão no Bridge (`create` de 2,3–5,4 s; `range` de 2–5 ms; `props` de ~180 ms; relatado, P46). Com a conexão reaproveitada, a busca de 24 h cairia para ~0,2 s [inferência, não medido], e o ciclo do PK2 com o reuso (6.0b) ficaria em poucos segundos, sem janela incremental.
    - **[17/11, 14:12] 39.3 feita no Bridge** (relatado; P46): `create` de 0,1 ms e `total` de ~200–230 ms por requisição (2 h de histórico; mesmas 30 requisições em sequência). Ainda não medido na IAApi.
    - **[17/11, depois] Reconexão (a) OK e 39.2 feita** (relatado; P46): ~10–30 ms por requisição no Bridge. Ainda não medido na IAApi.
    - ~~**[17/11, decisão da responsável] Continuam pausadas**, não canceladas, **até o pendente (c) da tarefa 39**: medir na IAApi (PERF_DIAG, condições da 6.0b) `Bridge.Transport` p50/p95, ciclo do PK2, intervalo por tag e idade p95 da leitura.~~ **[17/11, sessão 6.0c; `MEDICAO_ETAPA0.md` §11] Pendente (c) medido [log]:** `Bridge.Transport` p50/p95 de **112/219 ms**; ciclo do PK2 de **7,3 s** em média (1,6–16,8 s); intervalo por tag de **1,11 min**; idade p95 de **1,18 min**.
    - **✅ [17/11, decisão da responsável] 6.1, 6.2 e 6.3 ENCERRADAS: não necessárias depois da tarefa 39.** O texto das subtarefas fica abaixo, só marcado.
    - **Cadência [código, P11] — nota de PRIORIDADE BAIXA:** o laço espera 60 s **depois** do ciclo (`Task.Delay`), então o intervalo por tag fica em ~60 s + duração do ciclo. **Medido na 6.0c: ~1,11 min por tag** (ciclo de ~8 s no laço). Não é tarefa; só volta se a diferença para 1 min exato importar.
    - A 6.4 e a 6.5: ~~seguem a mesma lógica: provavelmente desnecessárias, a decidir depois do pendente (c) da 39.~~ **[17/11] sem mudança** (decisão da responsável).
  - **✅ confirmado pela responsável (17/11):** a 6.4 ("antes da RC-12") também deixa de ser pré-requisito e fica pausada com a 6.1, cuja lógica ela reaproveita. A redução das consultas do regime dentro do ciclo foi para a **tarefa 38**.
- ~~**Bloqueia a RC-12**~~ **[17/11: substituído pela decisão acima]** (decisão de 2026-11-16, `PLANO_REGIME_COMBINADO.md` §7.9): a ativação do regime combinado no PK2 só vem depois desta tarefa e da 27. Com o regime ligado, o provider faz 3 consultas de histórico por tag de bomba (18 por ciclo nas 6 tags, contra 6 hoje), e esse custo não foi medido no replay (RC-11, §7.7).
- **Por que subiu (P26, confirmado em log, IA real no preset 3, 12/11 14:21–15:09):**
  - Cada tag do PK2 foi avaliada só 3 a 5 vezes em ~48 min, cerca de 1 vez a cada ~10 min, contra 1 leitura por minuto do simulador.
  - O ciclo do PK2 se repetiu a cada 5 a 18 min. Com o Bridge livre, uma tag levou 2–10 s; sob carga, 60–110 s.
  - 9 consultas de histórico estouraram o timeout de 60 s e ficaram **sem decisão**. Às 15:13, a consulta em lote também estourou.
  - Depois disso, o monitor ficou ~11 h sem gravar nem logar nada (P27).
  - Sem esta medição, o placar da IA real mede uma amostra de ~1 em cada 10 minutos, não a detecção.
- **O que medir:** duração do ciclo; tempo por tag e por etapa (valor atual, histórico de 24 h, regime, multivariado em *shadow*, pós-decisão); idade da leitura na decisão; número de timeouts por ciclo.
- **Execução aprovada (2026-11-13), sem mudança de código:** subir a IAApi com a saída gravada em `dados/logs/iaapi_<data>.log`, com data e hora, sem depender da janela do console (P27, "Como confirmar", passos a, b, d). O PERF_DIAG continua precisando de aprovação própria; `dotnet-stack` ainda não foi aprovado.
- **Aceite:** tabela por ciclo (início, duração, tags avaliadas, timeouts) e por tag (tempo médio e máximo por etapa) num teste de pelo menos 2 h com o simulador rodando.
- **Observação (2026-11-11, exportação CP300 com o simulador rodando, relatado pela equipe):** o `GET /historico` do Bridge deu **timeout em muitos pedaços de 6 h** (timeout padrão do script na época: 60 s). Resultado: TAG24 e TAG27 com 357 de ~1552 leituras, TAG73 com 0. A IAApi consulta o mesmo endpoint a cada leitura (24 h, `BridgeHistoricoService`), então a lentidão do Bridge sob carga é candidata a fator de latência/falha na detecção [a validar]. Os tempos por pedaço das próximas exportações ficam em `<saída>.pedacos.csv`.

#### 6.x Avaliar cada tag a cada minuto sem buscar 24 h de histórico por tag a cada ciclo (registrado em 2026-11-16)

**Objetivo:** cada tag avaliada uma vez por minuto com a leitura recente. Para isso, guardar uma janela de 24 h por cliente e tag e completá-la só com o trecho novo do Bridge, sem mudar `IHistoricoService`, o `BridgeHistoricoService`, os detectores nem o contrato HTTP. **Ligações:** tarefa **25** (o recorte causal `HistoricoCausal` é pré-requisito de 6.0 a 6.3) e tarefa **22** (sem ela, o laço do monitor não é testável offline, o que bloqueia o teste offline da 6.3). Também: 20 (alerta de ciclo lento), RC-12 (`PLANO_REGIME_COMBINADO.md` §7.9) e P10, P11, P18, P26 e P31. **[16/11]** E ainda a tarefa **34** (P42: sem ela, as sessões de medição só valem com o LiveMonitor fechado) e a **35** (P43: pré-requisito da 6.4).

**Aprovado em 2026-11-16 pela responsável:**
- registro destas subtarefas;
- PERF_DIAG para a etapa **6.0**;
- parâmetro `-PerfDiag` no `tools/Start-IAApiComLog.ps1` (**feito**, ver 6.0);
- valores de projeto: **sobreposição de 10 min, recarga completa a cada 60 min, cadência de 1 min**;
- metas da tabela da 6.0, **a revisar depois da medição**.

**Não aprovado:** a sessão da 6.0b e a implementação de 6.1 a 6.5. Cada uma exige aprovação própria.

**Onde está o tempo hoje** (números já registrados, sem medição nova):
- **Confirmado no código:**
  - o laço espera 1 min **depois** de cada ciclo (`MonitoramentoTagsService.cs:167`), então o intervalo é sempre maior que 1 min;
  - por tag, cada ciclo faz 1 `GET /historico?horas=24` na preparação e outro na tendência (`TendenciaValorService.cs:50`; o `PredictionHistoryReuse` só evita esse segundo em Development, com a variável);
  - com regime, mais 1 consulta por tag, ou 3 com o combinado;
  - o PK2 faz cerca de 24 consultas de 24 h por ciclo, síncronas, com timeout de 60 s.
- **Confirmado em log ou dados:**
  - pedaço de 2 h: 1–5 s com o Bridge livre e ~35 s sob carga (P10);
  - 2–10 s por tag com o Bridge livre e 60–110 s sob carga; ciclo do PK2 a cada 5–18 min;
  - 9 timeouts em 48 min (P26);
  - idade da leitura de 0,2–17,2 min (P18);
  - 38 de 50 decisões com entrada inválida; ≈ 2 % dos minutos-tag avaliados (P31).
- ~~**Hipótese:** que a consulta de 24 h é a maior parte do tempo de cada tag. A 6.0 mede isso.~~ **Confirmado em log (6.0, 16/11), com correção:** são **duas** buscas de 24 h por tag (preparação 47 % + tendência 45 % = **91 %** de 10,5 s). Os detectores custam ~4 ms; o resto, ~0,9 s por tag (`MEDICAO_ETAPA0.md` §3).

**Por que algo novo (regra do `CLAUDE.md`):**
- Nada no código guarda estado entre ciclos. O `PredictionRawHistorySnapshot` é, de propósito, local a uma predição (`Docs/prediction-history-reuse-experiment.md`; auditoria de concorrência).
- A 6.1 cria um **decorador** de `IHistoricoService`, paralelo e removível pela chave. O `BridgeHistoricoService` continua sendo a única fonte.
- **Plano de remoção:**
  - se a 6.2 for adotada e o Bridge ganhar uma consulta de histórico em lote ou incremental, o decorador é revisto ou removido;
  - se a 6.2 for rejeitada, o decorador sai, junto com a chave.
- **O que se reaproveita, sem duplicar:**
  - o lote de `/valores-atuais` (leitura recente);
  - `BuscarHistoricoPorPeriodo` (trecho novo, com o mesmo filtro, deduplicação e ordem);
  - `HistoricoCausal` (único ponto de recorte na hora da leitura);
  - `PredictionHistoryReuse` (tira a segunda consulta, a da tendência);
  - PERF_DIAG (`HistoricalRequests`, `Preparation.History`, `Monitoring.Reading.ReadingAgeAtStartMs`);
  - `HistoricoCausalOptions` (modelo da classe de opções).
- **Descartados:**
  - reduzir `Bridge:HorasHistorico` (muda MAD, EWMA e o regime, logo a decisão);
  - paralelizar o `foreach` (auditoria de concorrência, R01);
  - endpoint de histórico em lote no Bridge (exige mudar o Bridge; fica como evolução da 6.5).

##### 6.0 Medir sem mudar nada (etapa 0) — ✅ **MEDIDA (sessão de 16/11, 15:19–16:46, preset 1); análise em `Docs/MEDICAO_ETAPA0.md`**
- **Resultado (16/11, só leitura do log e do CSV; nenhum código mudou):**
  - **Ciclo do PK2:** 131 s em média (94–162 s) antes do LiveMonitor; 306 s e ≥ 697 s com ele. Um ciclo começa a cada ~3,5 min (171–238 s).
  - **Cadência por tag:** 3,47 min em média (p95 de 3,91; máx. de 4,14) antes do LiveMonitor; 3,8 / 4,1 / 16,2 min na sessão inteira. **14,6 avaliações por tag por hora; 24,3 % dos minutos-tag** (era ≈ 2 % em 12/11).
  - **Tempo por predição (PK2, 10,5 s):** **91 % em duas buscas de 24 h** (preparação 47 %, tendência 45 %); detectores 0,04 %; finalização 3,3 %; baseline comportamental 2,2 %. **Hipótese confirmada, com correção:** são duas buscas por tag (o `PredictionHistoryReuse` estava desligado).
  - **Idade da leitura** (calculada pela `ReadingOriginal`, UTC−3): p95 de 3,0 min no início e 3,2 min na decisão; máx. de 12,0 min (3,5 min sem o LiveMonitor).
  - **`HistoricoCausal`:** 0 entradas inválidas; 270 de 270 recortadas, 0 acima da tolerância; nota 0 em 2 de 269 (0,7 %), ambas válidas, contra 76 % em 12/11. Sem o recorte, 67 % seriam inválidas.
  - **Erros:** 0 timeouts no monitor; 1 falha (TAG27, HTTP 500 do Bridge); o monitor não parou (P27 não se repetiu).
  - **Achados novos, registrados como P42, P43 e P44 / tarefas 34, 35 e 36 (16/11; nada aprovado):**
    - o **LiveMonitor**, a partir de 16:27, fez até 12 buscas de 24 h simultâneas ao Bridge (o proxy aborta em 12 s, mas a busca continua) e ~958 mil consultas ao SQLite (`GET /api/anomalias` com N+1, a cada 2 s). Isso deixou o monitor 4–5× mais lento e causou os 4 timeouts da sessão;
    - o banco local está **sem a migration RC-5** (`no such column: MapaEstados` em toda predição; o regime cai no global);
    - o log saiu **sem data e hora** e com 702 MB (SQL do EF em Information).
  - **Metas:** atingidas as de timeouts no monitor e de entrada inválida/nota 0; **não atingidas** cadência, cobertura, ciclo ≤ 60 s e idade p95 < 2 min.
  - **Efeito na 6.1–6.3** (`MEDICAO_ETAPA0.md` §9; **incorporado em 16/11**): manter a janela incremental, com quatro ajustes:
    1. medir antes o `PredictionHistoryReuse` sozinho (nova **6.0b**);
    2. medir o custo do trecho curto no aceite da 6.1, com regra de decisão para a 6.5;
    3. controlar a carga do LiveMonitor nas sessões (condição na 6.0b, 6.1 e 6.2; tarefa 34);
    4. aplicar a RC-5 antes da 6.4 e da RC-12 (tarefa 35).
- **Como subir:** `.\tools\Start-IAApiComLog.ps1 -HistoricoCausal -PerfDiag`, com o simulador rodando, em Development, com as mesmas tags (PK2 12 e PK7 1), por pelo menos 2 h. O `HistoricoCausal` fica ligado porque, sem ele, o P31 confunde a medida.
- **Feito em 16/11 (sem commit):** parâmetro `-PerfDiag` no `tools/Start-IAApiComLog.ps1`.
  - Define `IAAPI_PERF_DIAGNOSTICS=1` só com o switch; sem ele, define `0`.
  - Recusa subir com `-PerfDiag` fora de `Development`, antes de criar qualquer arquivo.
  - Grava `PerfDiag` no `config.json`.
  - README em `tools/README.md`.
  - **Validação:** sintaxe sem erros; `tools/Start-IAApiComLog.Tests.ps1` **25 de 25**; `-PerfDiag -Ambiente Production` recusado sem criar arquivos.
  - **Rollback:** reverter o script e o README.
- **Medir:**
  - duração do ciclo;
  - tempo por tag e por etapa (`Preparation.History`, `Bridge.Transport`, tendência, regime, multivariado em *shadow*);
  - `HistoricalRequests` por predição;
  - idade da leitura (`ReadingAgeAtStartMs`);
  - timeouts;
  - nota 0 e entradas inválidas;
  - avaliações por tag por hora (`Export-AnomaliasIaReal.ps1`).
- **Metas aprovadas (a revisar depois desta medição), válidas para 6.2 e 6.3:**

  | Métrica | Fonte | Meta |
  |---|---|---|
  | Avaliações por tag por hora; minutos-tag avaliados ÷ possíveis | `Export-AnomaliasIaReal.ps1` | ≈ 60/h; ≥ 90 % |
  | Duração do ciclo e tiques pulados | log "Predições cliente …" e Warning da 6.3 | ≤ 60 s |
  | Idade da leitura (p50/p95/máx) | `Monitoring.Reading.ReadingAgeAtStartMs` | p95 < 2 min |
  | Tempo do histórico e consultas por predição | `Preparation.History`, `Bridge.Transport`, `HistoricalRequests` | queda medida |
  | Timeouts por hora | Event Viewer e log | 0 |
  | Nota 0 e entrada inválida | export e "HISTÓRICO RECORTADO" | ≈ 0 |
  | Diferença entre janela incremental e busca completa (6.1) | modo Comparar | só na borda da janela |

- **Aceite:** a tabela por ciclo e por tag da tarefa 6, mais a divisão do tempo entre as etapas. Esse resultado confirma ou descarta a hipótese de que o histórico de 24 h domina o tempo.
- **Risco:** médio (sessão com o simulador e o Bridge). A decisão não muda.

##### 6.0b Medir o reuso do histórico sozinho, sem código novo — ✅ **MEDIDA (sessão de 17/11, 11:44–13:01, operação normal, LiveMonitor fechado); análise em `Docs/MEDICAO_ETAPA0.md` §10**
- **Resultado (17/11, só leitura do log, do CSV e de uma cópia do `ia_config.db`; nenhum código mudou):**
  - **Fontes:**
    - log `dados/logs/iaapi_20261117_114435.log`;
    - decisões tiradas da cópia `dados/sessao_6_0b/ia_config_copia_20261117_6_0b.db*` (com `-wal` e `-shm`, SHA-256 conferido, IAApi parada conferida, consultas em `mode=ro`): 448 decisões (PK2 413, PK7 35);
    - o `dados/ia_real_6_0b.csv` **foi gerado** (412 linhas) e bate com o banco; falta só a última decisão (13:01:34), gravada depois do export.
  - **Contra a 6.0 antes do LiveMonitor:**

    | Medida | 6.0 | 6.0b |
    |---|---|---|
    | Ciclo do PK2 | 131 s | **60,8 s** (p50 de 61,8; 37–70) |
    | Início de ciclo a cada | ~3,5 min | **~2,2 min** (130,5 s) |
    | Intervalo por tag (média, p95, máx.) | 3,47 / 3,91 / 4,14 min | **2,17 / 2,30 / 2,38 min** |
    | Avaliações por tag por hora | 17,3/h | **27,8/h** |
    | Minutos-tag avaliados | ≈ 29 % | **46,3 %** |
    | Tempo por predição | 10,5 s | **4,7 s** |
    | Consultas de histórico por predição | 2 | **1** em 448 de 448 (`HistorySource=ReusedPredictionRaw`) |
    | Idade da leitura p95 (início / decisão) | 2,7 / 2,8 min | **1,67 / 1,73 min** |
    | Timeouts, falhas de tag, entradas inválidas | 0 / 0 / 0 | **0 / 0 / 0**; nota 0 em 3 de 413, todas avaliações válidas |

  - **Tempo por etapa:**
    - o histórico de 24 h da preparação é agora **97,6 %** da predição (4,6 s);
    - a parte fora do Bridge caiu de ~0,9 s para **~0,1 s**: finalização de 347 para 37 ms, baseline comportamental de 231 para 27 ms, regime de 51 para 0,3 ms;
    - **[inferência]** essa queda veio junto com a 35.1 e a 36.2, sem isolar.
  - **Aceite:** ✅ `HistoricalRequests = 1` em todas as predições, sem `Bridge.Transport` sob `ValueTrend.History`; ✅ queda medida; ✅ entradas inválidas em 0.
  - **Estimativa de ~76 s por ciclo:** superada (60,8 s). Sozinho, o reuso não chega a 1 min, como previsto.
  - **Efeito na 6.1 a 6.5 [inferência; `MEDICAO_ETAPA0.md` §10.10–10.11]:**
    - **Custo fixo de ~4 s por requisição no Bridge:** lote de 1 ou 12 tags com p50 de 4,1 s; histórico de 24 h com p50 de 4,26 s; pedaços de 2 h e de ≤ 60 pontos do export CP300 com p50 de 4,35 e 4,18 s.
    - Com isso, o trecho curto da 6.1 provavelmente fica **≥ ~3 s** (ramo da 6.5), e a 6.2 sozinha ganharia pouco.
    - **A 6.3 sozinha não chega a 1 min**, porque o trabalho do laço é de ~71 s:
      - como está escrita (espera o próximo tique), daria ~2,0 min por tag;
      - com o tique atrasado disparando na hora, ~1,2 min por tag, com ~1,8× mais carga no Bridge, não medida.
    - Proposta (não aprovada):
      - 6.1 só em modo Comparar, para confirmar o custo do trecho curto e servir de base à 6.5;
      - não fazer a sessão da 6.2 enquanto o p95 do trecho não ficar ≤ ~2,5 s;
      - para a demo, a responsável decide entre o reuso sozinho (2,2 min por tag) e a variante "sem espera quando atrasado" (~1,2 min, que exige aprovação e uma sessão). **[17/11] Decidido: o reuso sozinho.** 6.1–6.3 pausadas.
    - **Atenção:** o reuso só liga em Development.
  - **Fora do escopo:** 52 anomalias do PK2, concentradas na troca de bombas depois de 12:25 (P32, tarefas 9 e 27), não avaliadas contra o gabarito. Também 52 HTTP 400 do LM Studio, uma por anomalia, com fallback.
  - **Parada:** o `Stop-IAApi.ps1` não encerrou o processo em 15 s (**P45**, proposta 36.5). A decisão da TAG27 em andamento se perdeu.
- **Plano original (16/11):**
- **Por quê:** metade do tempo de cada tag é a **segunda** busca de 24 h, a da tendência pós-decisão (`MEDICAO_ETAPA0.md` §3). O `PredictionHistoryReuse` já existe e a elimina. Medir isso antes da 6.1 separa os dois ganhos e mostra quanto falta para 1 min.
- **Como:**
  - sessão igual à da 6.0 (`-HistoricoCausal -PerfDiag`, Development, PK2 com 12 tags e PK7 com 1, simulador rodando, pelo menos 1 h), com `IAAPI_EXPERIMENT_REUSE_PREDICTION_HISTORY=1` no ambiente do processo;
  - **atualizado em 17/11 (tarefa 36.2):** o `Start-IAApiComLog.ps1` agora tem o **`-ReusarHistorico`**, que liga a variável e a grava no `config.json`. Comando da sessão: `.\tools\Start-IAApiComLog.ps1 -HistoricoCausal -PerfDiag -ReusarHistorico`. Definir a variável na janela **não funciona mais** (o script a sobrescreve com `0`);
  - o experimento só vale em Development (trava do próprio experimento).
- **Condições da sessão:**
  - LiveMonitor fechado, ou tarefa 34 feita, com o estado registrado no relatório (P42);
  - export só no fim;
  - PERF_DIAG ligado (sem a 36, é a única linha do tempo).
- **O que muda:** a tendência passa a usar o histórico já buscado na preparação, sem segunda consulta.
  - **A decisão de anomalia não muda.**
  - A tendência e a mensagem podem diferir quando a segunda consulta traria um ponto a mais (`Docs/prediction-history-reuse-experiment.md`, "Contratos e diferenças observáveis").
- **Esperado [inferência]:**
  - `HistoricalRequests` de 2 → 1;
  - ~10,5 s → **~5,9 s** por tag;
  - ciclo do PK2 de ~131 s → **~76 s**;
  - intervalo por tag de ~3,5 → ~2,6 min.
  - **Sozinho, não chega a 1 min.**
- **Aceite:**
  - `HistoricalRequests = 1` em todas as predições, sem `Bridge.Transport` sob `ValueTrend.History`;
  - queda do ciclo e do intervalo por tag medida contra a 6.0 (fase antes do LiveMonitor);
  - entradas inválidas continuam em 0.
- **Rollback:** tirar a variável e reiniciar.
- **Risco:** baixo (experimento já coberto por testes; a decisão não muda). **Esforço:** P (só a sessão).

##### 6.1 Janela incremental em modo Comparar — **✅ ENCERRADA (17/11): não necessária depois da tarefa 39** (decisão da responsável; `MEDICAO_ETAPA0.md` §11). ~~não aprovada; ⏸️ PAUSADA (17/11) até investigar o custo fixo de ~4 s por requisição do Bridge~~
- **Decorador de `IHistoricoService`** (novo arquivo em `Services/`), registrado em `BridgeServiceCollectionExtensions.cs` só com a chave. Sem a chave, a DI fica idêntica à atual.
- **Chave:** `Bridge:HistoricoIncremental:Modo = Desligado | Comparar | Usar`. Padrão `Desligado`; a chave fica fora do `appsettings`.
- **Valores aprovados:**
  - `SobreposicaoMinutos = 10`;
  - `RecargaCompletaMinutos = 60`;
  - intervalo mínimo entre trechos novos da mesma chave, para que a chamada da tendência não dispare outro trecho (valor a definir, sugestão de 30 s). **[16/11]** Só é necessário se a 6.2 rodar **sem** o reuso. Com o `PredictionHistoryReuse` (6.0b), a tendência não chama o histórico, e este intervalo pode sair.
- **Funcionamento:**
  - primeira chamada de uma tag: as 24 h completas, como hoje;
  - chamadas seguintes: `BuscarHistoricoPorPeriodo` a partir do último ponto menos a sobreposição;
  - junção: um ponto por `DataHora`, o mais recente vence, ordem por data; descarta o que passou da janela;
  - retorno: sempre uma cópia;
  - recarga completa: periódica, quando o trecho falha ou quando aparece um buraco.
- **Escopo:** só o `BuscarHistorico` chamado pelo laço do monitor, marcado com `AsyncLocal` (o mesmo padrão do `PerformanceDiagnostics`). Treino, controllers e `POST /api/anomalias/tag` vão direto ao Bridge. Por ser registrado como o próprio `IHistoricoService`, o decorador preserva a identidade da fonte que o `PredictionHistoryReuse` exige.
- **Modo Comparar:**
  - devolve a busca completa, como hoje, e monta a janela incremental ao lado;
  - registra as diferenças (pontos a mais, a menos e com valor diferente; borda);
  - a decisão não muda; o Bridge recebe uma consulta pequena a mais por tag.
- **Isolamento por cliente:**
  - chave do cache = (cliente, tag, horas, URL do Bridge);
  - nada compartilhado entre clientes, mesmo com nome de tag igual: o `/historico` do Bridge não recebe cliente;
  - logs sempre com o cliente.
- **Concorrência:** o decorador é singleton, com trava por chave.
- **Memória:** estimativa de ~60 KB por tag, menos de 1 MB para 13 tags. Teto de entradas e descarte das tags inativas.
- **A confirmar:**
  - ~~se o `/historico` devolve 1 ponto por minuto ou só as mudanças de valor~~ **respondido em 16/11:** 1 ponto por minuto (1.436–1.439 em 24 h; `MEDICAO_ETAPA0.md` §3.1);
  - trecho vazio: hoje o `BuscarHistoricoPorPeriodo` lança exceção; o decorador deve tratar como "sem novidade" sem engolir erro HTTP;
  - fim do trecho calculado pelo último ponto mais uma margem, sem supor fuso.
- **Testes offline** (com os dublês existentes `RecordingHistory`, `StubHistory` e `FixedHistory`):
  - primeira chamada completa e chamadas seguintes com trecho novo; junção, sobreposição com correção, corte da janela;
  - trecho vazio, falha com recarga completa, buraco;
  - mesma tag em dois clientes; duas chamadas ao mesmo tempo;
  - chave desligada: mesmo número de chamadas que hoje; fora do monitor: repassa direto ao Bridge;
  - **equivalência com fonte em movimento** (relógio simulado, 1 ponto por minuto): diferença zero ou só na borda;
  - replay: opção `--historico-incremental`; `Compare-Replay.ps1` com **0 diferenças em 12 execuções**;
  - regressão: `PredictionHistoryReuseTests`, `PerformanceDiagnosticsTests`, `PredictionServiceObservabilityEquivalenceTests`, `HistoricoCausalTests` e a suíte completa.
- **Aceite na sessão:** só diferenças na borda; **custo do trecho curto medido** (`Bridge.Transport` do trecho, p50 e p95 por tag, com a mesma carga da 6.0).
- **Regra de decisão [16/11]:** para um ciclo de 1 min, sobram ≈ 3 s por tag para o histórico (`MEDICAO_ETAPA0.md` §8).
  - Se o p95 do trecho ficar **≤ ~2 s**, seguir para 6.2 e 6.3.
  - Se ficar **≥ ~3 s**, a 6.2 sozinha não chega a 1 min, e a **6.5** passa a ser necessária antes da 6.3 (ou um endpoint em lote no Bridge). Um custo assim indicaria custo fixo por requisição no Bridge: o lote de 1 tag do PK7 nunca ficou abaixo de 4,1 s.
  - Entre 2 e 3 s, decidir com os números.
  - **[17/11, depois da 6.0b; `MEDICAO_ETAPA0.md` §10.10] Orçamento refeito com o reuso:**
    - sobram ~3,7 s por tag para o histórico num laço de 60 s, ou ~2,9 s com a folga de ≤ 50 s da 6.3, já que a parte fora do Bridge caiu para 0,1 s. O limite inferior pode subir para **~2,5 s**, e o superior (~3 s) se mantém.
    - **Indício forte de custo fixo de ~4 s por requisição no Bridge**, qualquer que seja o tamanho: lotes de 1 e 12 tags, 24 h de histórico e pedaços de 2 h ou ≤ 60 pontos, todos com p50 de 4,1–4,4 s. Pela regra, isso põe o trecho curto no ramo da **6.5**.
    - A 6.1 em modo Comparar continua útil, para confirmar o custo na IAApi e servir de base da 6.5. **A sessão da 6.2 só faz sentido se o p95 do trecho ficar ≤ ~2,5 s.** Nada aprovado.
- **Condições da sessão [16/11]:** LiveMonitor fechado ou tarefa 34 feita, com o estado registrado; export só no fim (P42).
- **Rollback:** `Modo = Desligado` (ou sem a chave) e reiniciar.
- **Risco:** baixo (a decisão não muda). **Esforço:** M.

##### 6.2 Janela incremental em modo Usar, com o `PredictionHistoryReuse` — **✅ ENCERRADA (17/11): não necessária depois da tarefa 39** (decisão da responsável). ~~⏸️ PAUSADA (17/11); não aprovada; depende de 6.0, 6.0b e 6.1, e da tarefa 34 (ou do LiveMonitor fechado)~~
- **O que muda:** `Modo = Usar`. Na sessão, o `IAAPI_EXPERIMENT_REUSE_PREDICTION_HISTORY=1` vem do ambiente; o reuso não está no `-PerfDiag`, e levá-lo para configuração fora de Development exige aprovação própria.
- **Impacto na detecção:** o que chega aos detectores pode diferir na borda da janela e nas correções tardias fora da sobreposição (até a recarga de 60 min).
- **Sessão:** alternar desligado → ligado → desligado, 1 h cada, com `HistoricoCausal` e PERF_DIAG ligados nas três fases. Metas da tabela da 6.0. **[16/11]** O LiveMonitor fica **no mesmo estado nas três fases**, de preferência fechado (P42: sozinho, ele multiplicou o tempo do monitor por 4–5). O export fica para o fim. A linha de base da fase "desligado" pode reaproveitar a 6.0b, se as condições forem as mesmas.
- **Rollback:** a chave.
- **Risco:** médio.

##### 6.3 Cadência fixa de 1 minuto no laço — **✅ ENCERRADA (17/11): não necessária depois da tarefa 39** (decisão da responsável). ~~⏸️ PAUSADA (17/11); não aprovada; o teste offline dependia da tarefa 22 (feita em 16/11, passos 1 e 2)~~
- **[17/11, depois da 39.3; PRIORIDADE BAIXA] Observação sobre a cadência [código, P11]:** hoje o laço espera 60 s **depois** de cada ciclo (`Task.Delay`), então o intervalo por tag é ~60 s + a duração do ciclo. Com a 39.3, o ciclo deve ficar curto, e a diferença para 1 min exato deve ficar em poucos segundos [inferência]. ~~A 6.3 só vale se essa diferença importar; continua pausada até o pendente (c) da tarefa 39 (medir o ciclo na IAApi).~~ **[17/11, 6.0c] Confirmado [log]: ~1,11 min por tag** (laço de ~8 s + 60 s). Fica só como **nota de prioridade baixa** (ver a decisão no início da tarefa 6).
- **[16/11] Quando:** só depois que a 6.2 (ou a 6.5) medir ciclo ≤ ~50 s. Com o ciclo de hoje (131 s no PK2), a cadência fixa só pularia tiques.
- **[17/11, depois da 6.0b; `MEDICAO_ETAPA0.md` §10.11] Com o reuso, a 6.3 sozinha não chega a 1 min.** O trabalho do laço é de ~71 s (PK2 61 s + PK7 10 s), maior que 60 s.
  - Como está escrita ("pula o tique", esperando o próximo), daria ~2,0 min por tag, com Warning em todo ciclo.
  - Se o tique atrasado disparar na hora (padrão do `PeriodicTimer`), os ciclos emendam: **~1,2 min por tag** (~51/h; ~85 %), com **~1,8× mais requisições ao Bridge** (não medido; P42).
  - Para a demo, essa variante é uma decisão da responsável e exigiria aprovação e uma sessão. Para a meta de 1 min, continua faltando tirar a requisição por tag (6.5) ou o custo fixo do Bridge.
- **O que muda:** `PeriodicTimer` de 1 min (valor aprovado) no lugar do `Task.Delay` depois do ciclo. Um ciclo que passa do minuto **pula o tique**, sem acumular, e registra Warning (junta com a tarefa 20).
- **Chave:** `Monitoramento:CadenciaFixa` (padrão `false`).
- **Arquivos:** `MonitoramentoTagsService.cs`.
- **Teste offline:** Bridge falso lento, para forçar o tique pulado. Isso só é possível depois da tarefa 22 (P28). **16/11:** a 22 foi feita. O `FakeBridgeHandler` entra pela DI (ver tarefa 22, "Destrava").
- **Rollback:** a chave.
- **Risco:** médio. Muda a cadência, não a lógica da decisão.

##### 6.4 Janela incremental para o histórico das tags de regime — **não aprovada; ~~antes da RC-12~~ [17/11, ✅ confirmado] não é mais pré-requisito da RC-12; ⏸️ pausada com a 6.1; depende da tarefa 35 (P43)**
- **[16/11] Pré-requisito:** banco local com a migration RC-5 (tarefa 35). Sem ela, a consulta da configuração de regime falha antes de qualquer busca de histórico do regime, e a medição em modo Comparar sairia vazia. **[17/11] Atendido pela 35.1** (RC-5 aplicada no banco local); falta confirmar na 35.2 que o erro sumiu do log.
- **O que muda:** a mesma lógica da 6.1 para os `BuscarHistoricoPorPeriodo` do `OperationalRegimeBaselineProvider`, chaveada por (cliente, tag de regime). Começa em modo Comparar.
- **Por que antes da RC-12:** com o regime combinado ligado, seriam 18 consultas por ciclo só nas tags de bomba. **[17/11]** Pela decisão da segunda rodada, a RC-12 vai sem ela; o custo dessas 18 consultas é medido no ensaio da RC-12 (`PLANO_PRODUTO.md` §9.3). Para reduzi-las a 3 dentro do ciclo, sem esperar a 6.4: **tarefa 38**.
- **Chave:** `Bridge:HistoricoIncremental:IncluirRegime`.
- **Aceite:** replay com o regime combinado com 0 diferenças.

##### 6.5 (Futuro) Completar a janela com a leitura do lote — **não aprovada; passa a ser necessária se o trecho curto da 6.1 custar ≥ ~3 s por tag**
- **O que muda:** acrescentar à janela o valor do `/valores-atuais` de cada ciclo, reduzindo ou eliminando a consulta por tag.
- **Condições:** ~~só vale se o ciclo ficar em 1 min (6.3)~~ **[16/11]** entra pela regra de decisão da 6.1, quando o trecho curto não cabe em ~3 s por tag. Em qualquer caso, só vale se o valor do lote for igual ao do histórico no mesmo minuto, o que precisa ser medido em modo Comparar. Na 6.0, o lote do PK2 (12 tags) levou 5,6 s na mediana, isto é, uma requisição para todas as tags.
- **Alternativa:** endpoint de histórico incremental em lote no Bridge (fora deste repositório). **[17/11]** Detalhado na **tarefa 39.5** (P46).
- **Chave:** própria.

### 7. (Correção) Ajustar a agregação do ensemble ou os pesos
- Sem mudança, mas agora depende da tarefa **3**. Lembrete: sem IF, Z+MAD+EWMA saturados já chegam exatamente a 60. **Risco:** alto. **Esforço:** G.
- **[2026-11-16]** Para congelamento e ruído, a tarefa **33** propõe evitar a diluição **sem mexer nos pesos**. Os dois detectores ficam como evidência independente, fora da média, combinada por "OU". Um detector a mais na média nunca chegaria a 60 sozinho (máx. 57,1 com peso 1) e diluiria as detecções atuais.

### 8. (Correção, nova) Treino do perfil por período
- **Objetivo:** permitir que `POST /api/tags/treinar-perfil` aceite `inicio`/`fim` opcionais ou use as `JanelasTreinamentoTagsIa`, como o IF já faz (`DadosTreinamentoTagService`). Assim dá para treinar com o preset 5 (validando TAG73 = 0).
- **Arquivos:** `Services/PerfilTagService.cs`, `Controllers/PerfilTagController.cs` (campo opcional, contrato compatível).
- **Risco:** médio. Não muda a lógica de decisão, mas o baseline resultante muda a detecção. Treinar ou promover exige aprovação.
- **Esforço:** P
- **Aceite:** sem parâmetros, comportamento idêntico ao atual (teste); com período, usa só aquele intervalo.
- **[2026-11-16] Absorvida pela tarefa 27, passo 27.3**: `inicio`/`fim` opcionais, recorte `[inicio, fim)` e simulação por padrão (só grava com `Gravar = true`). Escolhida a opção do endpoint, e não as `JanelasTreinamentoTagsIa`. Motivos na tarefa 27, Q1.
- **[2026-11-17] Período e simulação feitos (tarefa 37, D2a).** Gravar com período fica para o D2b, só com `simulacaoId`.

### 9. (Correção, nova) Tags de bomba reserva e perfil colapsado em zero
- **Opções a avaliar no replay (tarefa 3) antes de escolher:** (a) usar o **regime operacional já existente**, com a tag de estado da bomba (ex.: TAG44, que é medição de estado, **não** rótulo) como `TagRegime`: só configuração; (b) proteger o cálculo IQR para séries com maioria de zeros.
- **Risco:** médio a alto (altera baseline e decisão). **Esforço:** P (a) / M (b).
- **Aceite:** no replay do preset 5, alarmes falsos no rodízio e na partida da auxiliar reduzidos, sem perder as falhas 26/27.

### 10. (Correção, nova) Detecção de valor congelado e falha de comunicação
- **Objetivo:** hoje nenhum detector reage a valor parado (falhas 20, 30, 32, 33). Avaliar um detector de "sem variação além do normal" e/ou o uso do heartbeat (TAG40).
- **Risco:** alto (novo detector muda a decisão e o volume de alarmes). **Esforço:** M–G.
- **Aceite:** definido depois da tarefa 3.
- **[2026-11-16] Proposta detalhada na tarefa 33** (33.C valor congelado; 33.R ruído excessivo), com reaproveitamento do `FrozenSensorEvidenceCalculator` existente. Ele hoje só serve ao canário PK7 e não dispararia na TAG24, que o resolver classifica como `Unknown`. O heartbeat (TAG40) e o "sem dados" (tarefa 18) ficam fora da 33.

---

*Itens 11–13 acrescentados em 2026-11-12, depois do teste do baseline por regime no replay (`RESULTADO_PRESET1.md` §4). O replay ganhou a opção `--regime TAGx=TAGy`, que já recusa TAG60–TAG81 (só na ferramenta).*

### 11. (Proteção) Bloquear no código rótulos TAG60–TAG81 como tag de regime
- **Problema:** `OperationalRegimeBaselineProvider.Resolve` aceita qualquer `TagRegime` cadastrada. Um rótulo do simulador (por exemplo, TAG73) escolheria o baseline da medição pelo gabarito, vazando a resposta para a decisão (`AUDITORIA_STATUS.md` §5a). Hoje a proteção é só de procedimento.
- **Proposta:**
  - recusar no provedor (resultado "não aplicado", com motivo claro) toda `TagRegime` que seja rótulo, com a mesma regra do `Cp300Replay.IsLabelTag`;
  - de preferência, validar também no cadastro, se ele vier a existir.
  - A regra precisa ser **por cliente**: TAG60–TAG81 só são rótulos no CP300/PK2. Ela pode ser configurável (lista de tags proibidas por cliente) para não bloquear tags legítimas de outros clientes.
- **Arquivos:** `Services/AnomalyDetection/OperationalRegimeBaselineProvider.cs` e a configuração por cliente; testes em `IAApi.Tests/Services/AnomalyDetection/OperationalRegimeBaselineProviderTests.cs`.
- **Risco:** baixo. Só impede uma configuração inválida; se não houver rótulo cadastrado, o comportamento não muda.
- **Esforço:** P
- **Aceite:**
  - com `TagRegime = TAG73` no PK2, o provedor não aplica e registra o motivo;
  - com uma tag de estado válida, o resultado é idêntico ao atual.

### 12. (Correção) Regime combinado para as bombas (B-01 sozinha × em paralelo × set-point)
- **Problema (confirmado no replay, §4):** uma só tag de regime não separa os casos.
  - Com TAG42, "B-01 operando" mistura a bomba sozinha (TAG27 ~240) e em paralelo com a B-02 (~179). O IQR dentro do regime corta a operação sozinha.
  - Resultado: TAG27/29/31 alarmam **toda vez que a B-02 desliga** (52–56 minutos por tag no preset 1, contra 3–15 sem regime).
  - Na madrugada sobram alarmes com a bomba **sozinha e com o set-point noturno** (TAG31: 60 min; TAG32: 10 min logo após o rodízio).
  - O índice único (`ClienteId`, `TagName`) só permite **uma** `TagRegime` por tag.
- **Opções a avaliar no replay antes de escolher:**
  - (a) aceitar duas ou mais tags de regime, com o estado definido pela combinação dos valores;
  - (b) usar como tag de regime uma tag que já combine os estados (TAG41, estado da estação, separa "1 bomba" de "2 bombas", mas não diz qual bomba nem o set-point);
  - (c) uma tag derivada calculada pela IAApi.
- **Arquivos:** `Models/TagRegimeOperationalIa.cs` (migração), `OperationalRegimeHistoryResolver`, `OperationalRegimeBaselineProvider`, testes e a opção `--regime` do replay.
- **Risco:** médio a alto. Muda o esquema e o baseline; com mais combinações, cada estado tem menos amostras e cai mais vezes no perfil global.
- **Esforço:** M
- **Aceite:** no replay do preset 1 e da madrugada, TAG27/29/31 sem alarmes na operação sozinha normal, mantendo os ganhos da B-02, da TAG24 e da TAG26. Rodar também nos presets 3, 5 e 6.
- **Observação:** mesmo com o regime certo, a obstrução do preset 1 ficou dentro do normal da B-01 sozinha na estimativa (`RESULTADO_PRESET1.md` §3.3). Este item reduz os alarmes falsos, mas **não promete** detectar essa falha.
- **Atualização (2026-11-12):** a etapa 0 (`PLANO_REGIME_COMBINADO.md` §5) escolheu a opção (a) com 3 componentes (própria bomba, outra bomba e TAG46). A implementação foi quebrada nas tarefas **RC-0 a RC-12**, no fim deste backlog.

### 13. (Análise) Erro de controle TAG24 − TAG46 como alternativa ao regime da pressão
- **Motivação:** TAG24 (pressão de recalque) e TAG46 (set-point em uso) têm a mesma unidade (bar × 100). A diferença entre as duas fica centrada em ~0 em qualquer set-point, sem transições nem formação de regime.
  - O regime por TAG46 eliminou os 300 alarmes noturnos (§4).
  - Mas, sem uma noite anterior nas 24 h, cai no perfil global nos primeiros 30 min; o mesmo acontece com qualquer set-point novo.
- **Primeiro passo (offline, sem mudar o runtime):** calcular a série TAG24 − TAG46 no CSV e verificar:
  - a distribuição de dia e de noite;
  - o comportamento nas trocas de set-point;
  - se as falhas que afetam a pressão (presets 3, 5 e 6) ficam mais visíveis do que na TAG24 pura.
- **Se valer a pena:** decidir entre uma tag derivada no Bridge/CLP ou um suporte a "tag de referência" na IAApi. Esta segunda opção é mudança de código e exige aprovação.
- **Risco:** baixo na análise; médio a alto se virar mudança de runtime.
- **Esforço:** P (análise) / M (implementação)
- **Aceite da análise:** tabela com média, desvio e alarmes estimados para TAG24 pura, TAG24 com regime TAG46 e TAG24 − TAG46, na madrugada e no preset 1.

---

*Itens 14 e 15 acrescentados em 2026-11-12, como itens futuros saídos da RC-1 (`PLANO_REGIME_COMBINADO.md` §5.6.1 e §5.6.2). Não bloqueiam o regime combinado.*

### 14. (Futuro, correção) Sensibilidade dos detectores dentro do regime (antiga opção (b) da RC-1)
- **Problema (confirmado no replay e no código, §5.6.1):**
  - Com o baseline do regime, a TAG29 no preset 6 confirma às 15:37 em vez de 15:34.
  - A Persistência só conta se o valor atual estiver "fora" pelo mesmo critério do MAD (z modificado ≥ 3,5 sobre mediana e MAD do histórico). Com o regime, esse limite sobe de 232 para 285–293, e ela fica em 0 até 15:39.
  - Há também uma diferença de fontes de escala: Z-Score e EWMA usam média e desvio **depois** da limpeza IQR; Mediana e MAD e Persistência usam o histórico do regime **antes** dela (escala 27 × 35).
- **A avaliar no replay, antes de propor mudança:**
  - critério próprio para a Persistência (por exemplo, "fora" relativo ao deadband ou a um limiar menor que o do MAD);
  - mesma fonte de escala para todos os detectores;
  - relação com o item 7 (agregação e pesos do ensemble).
- **Risco:** alto. Muda a decisão de anomalia e pode aumentar alarmes falsos. Mudar limiar, peso ou gate exige aprovação.
- **Esforço:** M–G
- **Aceite (a detalhar):** TAG29 confirmada até 15:34 no preset 6 com o regime combinado, **sem** perder os ganhos de §5.3 (alarmes totais, falsos fora da falha e failover).

### 15. (Futuro, análise) Heterogeneidade do regime "B-01 sozinha"
- **Observação [hipótese] (§5.6.1):** no regime 1 (B-01 sozinha), a TAG29 tem mediana ~197 em 11/11 12:55–14:25 e ~152 no resto das 24 h. Pode faltar uma dimensão no regime (demanda, posição de válvula ou outra variável de processo).
- **Primeiro passo (offline, sem mudar o runtime):** no CSV, cruzar a TAG29 dentro do regime 1 com as variáveis de processo candidatas (exceto TAG60–TAG81) e ver se alguma explica os dois patamares. Repetir no CSV de 48 h da RC-0.
- **Se explicar:** avaliar um 4º componente na Opção A (o desenho já suporta N componentes), com teste no replay como na etapa 0.
- **Risco:** baixo na análise; médio se virar configuração nova.
- **Esforço:** P (análise)
- **Aceite da análise:** tabela de mediana e MAD por patamar e pela variável candidata, com a conclusão marcada como confirmada ou descartada.

### 16. (Medição) Placar das decisões reais da IAApi local
- **Implementado em 2026-11-12, ainda não executado:** `tools/Cp300Export/Export-AnomaliasIaReal.ps1`. Lê `GET /api/anomalias` (o mesmo endpoint do LiveMonitor), filtra por cliente (padrão PK2) e período (`-Inicio`/`-Fim`), e grava em `dados/` um CSV que o `placar` lê (`data_hora`, `tag`, `decisao_final`, `valor`, `nota_final`, `erro` vazio, `data_processamento`, `base_data_hora`, `id`, `tipo_tag`, `criticidade`, `classificacao_risco`). Só leitura; por padrão recusa URL fora do loopback.
- **Limitação (P18):** `data_hora` é o minuto do **processamento** (`DataDeteccao = DateTime.Now`), não o da leitura; a hora original fica em `data_processamento`. O atraso do placar inclui a latência. `-DefasagemMinutos` só com defasagem medida (tarefa 6); a correção de fundo é a tarefa 5.
- **Validação feita:** sintaxe (parser do Windows PowerShell 5.1, 0 erros). **2026-11-13:** corrigido um erro no 5.1 (`Contains` em `Dictionary[string,object]` → `ContainsKey`) e executado contra a IAApi local para o preset 3 (12/11 14:00 → 13/11 02:05): 2.911 registros recebidos, 50 do PK2 no período (14:21–15:09), 0 anomalias. O resultado expôs P26 e P27.
- **Próximo passo (com autorização, IAApi local ligada a um teste do simulador):** exportar um preset e rodar o placar; comparar com o replay do mesmo preset. Só faz sentido depois da tarefa 6 e das tarefas 17 a 20: com a cadência atual, o placar mede ~1 minuto em cada 10.
- **Risco:** baixo (GET local). O endpoint devolve todos os clientes sem paginação; o filtro é feito no script antes de gravar. **Esforço:** P

---

*Itens 17–20 acrescentados em 2026-11-13: robustez do monitor para a demo, saídos de P26 e P27 (`PROBLEMAS_ENCONTRADOS.md`). Nenhum está aprovado. **Regra comum:** nenhum deles pode mudar a decisão de anomalia, os pesos, os limiares ou os contratos HTTP existentes; endpoints e campos novos só aditivos. Ordem sugerida: 19 → 20 → 18 → 17. O 19 e o 20 tornam visível um monitor parado ou lento; o 17 só ataca uma das hipóteses do P27.*

### 17. (Robustez) Trocar `Console.WriteLine` por `ILogger` no caminho do monitor
- **Problema (P27, hipótese 1):** `BridgeHistoricoService` escreve no console de forma síncrona, na thread do monitor (21 chamadas; bloco de 8 linhas por consulta). Essas linhas não têm data e hora, não têm nível e não podem ser filtradas. Se a janela do console parar de consumir a saída, a thread trava sem exceção.
- **Achado no levantamento:** não é só esse arquivo. No caminho de cada leitura há ~140 `Console.WriteLine` (`PredictionDetectionPreparationService` 25, `PredictionFinalizationService` 14, `EnsembleDetectionService` 10, `PredictionMultivariateDecisionService` 7, `IsolationForestDetector` 3, além de `HistoricoLimpezaService`, `PerfilTagService` e outros). Trocar só o `BridgeHistoricoService` **não elimina** o risco.
- **Limite importante:** o `ILogger` de console também espera quando a fila enche. A proteção real contra janela bloqueada é rodar com a saída em arquivo (execução aprovada na tarefa 6). Esta tarefa dá data e hora, nível e filtro, e reduz o volume de saída.
- **Proposta:**
  - **Etapa 1:** `BridgeHistoricoService` com `ILogger<BridgeHistoricoService>` injetado. O bloco "BUSCANDO HISTÓRICO" vira uma linha `Debug` com cliente, tag e horas. "Histórico recebido/convertido" vira `Debug`. "AVISO: prefixo" vira `Warning`.
  - **Etapa 2 (opcional):** os demais serviços do caminho da leitura, um por vez.
- **Arquivos:** `Services/BridgeHistoricoService.cs` (construtor, DI em `Services/DependencyInjection/IAApiApplicationServiceCollectionExtensions.cs`); testes que instanciam o serviço.
- **Risco:** baixo. Não toca na decisão. Mudar a assinatura do construtor exige ajustar os testes e ferramentas que criam o serviço.
- **Esforço:** P (etapa 1) / M (etapa 2)
- **Aceite:** replay (RC-2) com 0 diferenças nas decisões; nenhum `Console.Write` em `BridgeHistoricoService`; com nível `Information`, o log por consulta de histórico cai de 8 linhas para 0.

### 18. (Robustez) Leitura com timeout ou falha deve virar registro visível ("sem dados")
- **Problema (P26):** quando o Bridge estoura o timeout (por tag ou no lote), a leitura **some**. Não há decisão gravada, o LiveMonitor não mostra nada e o placar não sabe que o minuto não foi avaliado. Em 48 min do preset 3, 9 tentativas sumiram assim, e o lote das 15:13 levou as 12 tags juntas. Hoje a falha só aparece como Warning no Event Viewer.
- **Proposta:**
  - Gravar um registro de **monitoramento** (não de decisão) por tag que falhou, com cliente, tag, hora, tipo (`TimeoutBridgeHistorico`, `TimeoutBridgeLote`, `ValorNaoEncontrado`, `Erro`), duração e mensagem curta.
  - **Não** gravar em `AnomaliaDetectada` como `EhAnomalia = false`, porque contaria como "sem anomalia" no placar, no dashboard e no feedback. O destino preferido é uma tabela nova (migration) ou um buffer em memória exposto pela tarefa 19. A decisão entre os dois fica para a aprovação.
  - O LiveMonitor mostra a lacuna como "sem dados" na linha do tempo da tag.
  - Export e placar (tarefa 16) passam a contar minutos "sem dados" separados de "sem anomalia".
- **Arquivos:** `Services/MonitoramentoTagsService.cs` (blocos `catch` por lote e por tag); nova entidade e migration, ou serviço em memória; endpoint aditivo; `tools/IAApi.LiveMonitor/` (proxy e tela); `tools/Cp300Export/Export-AnomaliasIaReal.ps1`.
- **Risco:** médio. Com tabela nova: migration e volume, porque com o Bridge fora são 13 registros por ciclo. Precisa de retenção ou agregação. Não muda a decisão.
- **Esforço:** M
- **Aceite:** com o Bridge simulado fora em teste automatizado, cada tag do lote gera um registro "sem dados" e nenhum registro em `AnomaliaDetectada`; o LiveMonitor exibe a lacuna; `GET /api/anomalias` fica idêntico.

### 19. (Robustez) "Sinal de vida" do monitor: endpoint e LiveMonitor
- **Problema (P27):** o monitor ficou ~11 h parado sem nenhum sinal, com a API respondendo. Hoje não existe forma de perguntar à IAApi se o monitor está rodando nem quando foi o último ciclo.
- **Situação:** proposta detalhada em 2026-11-13 (abaixo). **Não aprovada; nada implementado.** Cada passo exige aprovação própria.

#### 19.1 O que já existe (levantamento de 2026-11-13, regra "reaproveitar antes de criar")

Tudo nesta tabela foi **confirmado no código**. Os efeitos em teste real estão marcados como inferência.

| Mecanismo | O que já entrega | Por que não carrega o sinal de vida sozinho | O que se reaproveita |
|---|---|---|---|
| LiveMonitor, painel "Saúde do monitoramento agora" (`src/App.tsx`, card "2 · Análise operacional mais recente"), alimentado por `GET /api/anomalias` | Hora da última decisão das tags selecionadas. Fica vermelho acima de `staleMs` (padrão de 180 s, `MONITOR_STALE_MS`). | Não separa monitor parado, ciclo lento, timeout do Bridge e tags sem `IaAtiva`. Não mostra a etapa. Não vê leituras que falharam (P26: só aparecem no Event Viewer). Inferência: teria ficado vermelho no P27, mas só com a tela aberta e sem dizer o motivo. | **O lugar na tela:** o indicador novo entra nesse painel. Não se cria tela nova. O card 2 continua como plano B. |
| `GET /api/anomaly-runtime/metrics` (`RuntimeDecisionMetricsController`; `AnomalyRuntimeMetrics:Enabled = true` no `appsettings.json`) | `TotalDecisions` e `LastDecisionAtUtc` em memória. Atualizados a cada decisão em `PredictionRuntimeDecisionService.Resolve`. | É global: soma todos os clientes e também as chamadas manuais a `POST /api/anomalias/tag`. Marca a hora da resolução, antes de gravar. Não tem ciclo, etapa nem falhas. Liga-se a uma chave do rollout multivariado. | **Já serve hoje, sem código** (passo 0). É também o **modelo de implementação**: singleton com `Interlocked` e um `record` de snapshot. |
| PERF_DIAG (`Services/Diagnostics/PerformanceDiagnostics.cs`) | Tempo por etapa (`Bridge.*`, `Prediction.*`, `Decision.*`) e `Monitoring.Reading` por tag, com idade da leitura. | Só escreve no log. Só liga com `Development` + `IAAPI_PERF_DIAGNOSTICS=1`. Escreve pelo `ILogger`, o mesmo console suspeito na hipótese 1 do P27. Não guarda estado que se possa consultar. | Os **nomes das etapas** (passo 5, opcional) e o padrão "nunca lançar exceção" (`catch { }` com comentário). |
| Diagnóstico do Intelligence Lab (`BoundedDiagnosticBuffer`, `IntelligenceLabHealthMetrics`, `GET /api/intelligence-lab/health` e `/diagnostics`) | Diagnóstico **por leitura**, capturado dentro de `PredictionService`, e contadores de captura. | Vem desligado (`IntelligenceLab:Enabled = false`). Exige `Development`, loopback, chave com 32 caracteres ou mais e metadados de versão. Não vê o laço, o lote nem as falhas antes de `Detectar`. Pôr o sinal de vida aí o deixaria preso ao modo laboratório. | O padrão do controller (`Cache-Control: no-store`) e o estilo de teste de controller sem servidor (`IntelligenceLabDiagnosticsEndpointTests`). |
| `MonitoramentoTagsService.ExecuteAsync` | Já mede o tempo do lote (`tempoColeta`) e o de cada tag (`tempoTag`), o status da tag (`Concluída`, `Falha`, `Cancelada`) e conta as `analisadas`. Tudo isso só vai para o log. | Os dados se perdem no log e não podem ser consultados. | **Os pontos de atualização:** o status é preenchido nesses mesmos lugares, com os valores já calculados. |
| Patches soltos na raiz (`*.patch`) | Os 5 estão inteiramente incorporados ao código desde `c5f575d`: `bridge_em_lote` e `tempo_por_tag` com acréscimos do `PERF_DIAG`; `clareza_cenario1` só parecia divergir porque o `sessoes_de_teste` foi aplicado por cima (ver 21.1). Movidos para fora do repositório em 16/11. | Nenhum guarda estado do ciclo; nada a reaproveitar além do que já está no código. | — |

**Conclusão:** nenhum mecanismo atual guarda **ciclo, etapa atual e contagens por cliente** num lugar que se possa consultar. O serviço de status é novo, mas reaproveita o modelo do `RuntimeDecisionMetrics`, os pontos de medição que o laço já tem e o painel de saúde do LiveMonitor.

**Por que um controller próprio e não uma rota no `RuntimeDecisionMetricsController`:** aquele controller pertence ao rollout multivariado e só responde com `AnomalyRuntimeMetrics:Enabled`. Isso amarraria o sinal de vida a uma chave de outra finalidade. Nada fica em paralelo: o card 2 do LiveMonitor e o `/api/anomaly-runtime/metrics` continuam com a mesma função de hoje.

#### 19.2 Passos (pequenos e reversíveis; nenhum muda a decisão)

**Passo 0 — Sem código, já possível na sessão de teste autorizada (tarefa 6).**
- Vigiar `GET /api/anomaly-runtime/metrics` a cada 5 min, junto com a última `DataDeteccao` de `/api/anomalias` (P27, "Como confirmar", passo b).
- Se `TotalDecisions` parar de subir enquanto a API responde, o laço parou. Registrar a hora e seguir o passo c do P27.
- Limite: o contador é global. Uma chamada manual a `POST /api/anomalias/tag` também o faz subir.

**Passo 1 — Serviço de status em memória, sem ligação com o laço.** Esforço: P. Risco: nenhum, porque nada existente muda.
- Novo `Services/Monitoring/MonitoramentoStatusService.cs`, ao lado do `MonitoramentoTagsBatchPlanner`.
  - Singleton com `TimeProvider`, que é nativo do .NET (sem pacote novo).
  - Usa lock curto. Não faz I/O nem log, e nenhum método lança exceção (corpo em `try/catch` vazio, como no PERF_DIAG).
  - Métodos: `IniciarCiclo`, `IniciarEtapa(etapa, clienteId?, tag?)`, `RegistrarTagsAtivas(porCliente)`, `RegistrarResultadoTag(clienteId, tag, status, duracaoMs, ehTimeout)`, `RegistrarFalhaLote(clienteId, qtdTags, ehTimeout)`, `RegistrarErroGeral(tipoExcecao)`, `ConcluirCiclo` e `Snapshot()`.
- Etapas: `Iniciando`, `ConsultandoTagsAtivas`, `ConsultandoLote`, `AvaliandoTag`, `Aguardando` e `Encerrado`.
- Contrato `MonitoramentoStatusSnapshot` (record, só aditivo):
  - `GeradoEmUtc` e `ServicoIniciadoEmUtc`;
  - `CicloAtual { Numero, IniciadoEmUtc }`;
  - `UltimoCicloConcluido { Numero, IniciadoEmUtc, ConcluidoEmUtc, DuracaoMs }`;
  - `ProximoCicloPrevistoEmUtc`;
  - `EtapaAtual { Etapa, ClienteId, TagName, DesdeUtc }`;
  - `Clientes[] { ClienteId, TagsAtivas, AvaliadasUltimoCiclo, FalhasUltimoCiclo, TimeoutsUltimoCiclo, LoteFalhouUltimoCiclo, UltimaAvaliacaoConcluidaUtc }`;
  - `UltimoErro { QuandoUtc, Origem (Lote | Tag | Geral), TipoExcecao, ClienteId, TagName }`.
- **Sem a mensagem da exceção.** Ela pode trazer URL ou host do Bridge. Basta o tipo e a origem.
- **Regra de timeout:** `TaskCanceledException` ou `TimeoutException` sem cancelamento do host. É a mesma distinção que o laço já faz com `stoppingToken`.
- **Testes** (`IAApi.Tests/Monitoring/MonitoramentoStatusServiceTests.cs`, offline, com um `TimeProvider` falso de poucas linhas escrito no próprio teste):
  - ciclo completo (números, duração e contagens);
  - tag com timeout (conta como falha e como timeout);
  - lote com timeout (todas as tags do cliente ficam não avaliadas e `LoteFalhouUltimoCiclo = true`);
  - sem novas chamadas, a etapa e o `DesdeUtc` ficam parados enquanto o relógio avança (simula o laço travado);
  - o snapshot é uma cópia (não muda depois de gerado);
  - argumentos nulos ou vazios não lançam exceção;
  - chamadas de várias threads não corrompem as contagens.

**Passo 2 — Ligar o serviço no laço.** Esforço: P. Risco: baixo.
- `MonitoramentoTagsService` recebe `MonitoramentoStatusService? status = null` no construtor. É o mesmo padrão do `PerformanceDiagnostics? = null`, então o construtor atual continua válido.
- Só se acrescentam chamadas, nos pontos que já existem:
  - começo do `while` → `IniciarCiclo`;
  - antes do `ToListAsync` → etapa `ConsultandoTagsAtivas`; depois → `RegistrarTagsAtivas`;
  - antes de `BuscarValoresAtuais` → etapa `ConsultandoLote`;
  - `catch` do lote → `RegistrarFalhaLote`;
  - antes de `DetectarComValorAtual` → etapa `AvaliandoTag`;
  - `finally` da tag → `RegistrarResultadoTag`, com o `status` e o `tempoTag` já calculados;
  - fim dos lotes → `ConcluirCiclo`;
  - `catch` geral → `RegistrarErroGeral`;
  - antes do `Task.Delay` → etapa `Aguardando`, com o próximo ciclo previsto (agora + 1 min);
  - saída do laço → etapa `Encerrado`.
- `UltimaAvaliacaoConcluidaUtc` corresponde ao status `Concluída`. Pelo código, isso significa que `Detectar` gravou a decisão (P27: toda leitura que chega a `Detectar` grava ou lança). `PredictionService` não muda.
- DI em `Services/DependencyInjection/IAApiApplicationServiceCollectionExtensions.cs`, ao lado do `AddHostedService<MonitoramentoTagsService>()`: `AddSingleton<MonitoramentoStatusService>()` e `TryAddSingleton(TimeProvider.System)`.
- **Testes:**
  - teste do laço com SQLite em memória **sem nenhuma tag ativa**: o ciclo é concluído, `Aguardando` aparece e, ao cancelar, `Encerrado`;
  - o mesmo teste com um contexto que falha: `UltimoErro.Origem = Geral`;
  - replay RC-2 com 0 diferenças. O replay chama `Detectar` direto, sem passar pelo laço (confirmado no código). Isso só confirma que o caminho da decisão não mudou.
- **Limite de teste (confirmado no código em 13/11; superado pela tarefa 22 em 16/11):** `BridgeValorAtualService` cria o próprio `HttpClient`, aponta fixo para `http://localhost:5001` e não tem interface nem métodos virtuais.
  - Um teste automático do laço **com tags** chamaria o Bridge real, se estivesse ligado. Isso viola o isolamento do `CLAUDE.md`.
  - Os caminhos de lote e de tag ficam cobertos pelos testes do passo 1 e pela conferência do passo 5.
  - O ponto de substituição no Bridge é a **tarefa 22** (P28), **feita em 16/11 (passos 1 e 2)**. O laço já pode ser testado com tags e com o `FakeBridgeHandler` pela DI. Sem ela, a alternativa seria trocar o `_httpClient` por reflexão, como os testes do histórico já fazem. Não é recomendada: o contorno é frágil.

**Passo 3 — Endpoint de leitura.** Esforço: P. Risco: baixo.
- Novo `Controllers/MonitoramentoStatusController.cs`: `GET /api/monitoramento/status?clienteId=` com `Cache-Control: no-store`. Rota nova; nenhum contrato existente muda.
- O controller calcula, **na hora da consulta**, `SegundosDesdeUltimoCicloConcluido` e `SegundosNaEtapaAtual`. Esse cálculo não depende da thread do laço, que pode estar travada. É a base do verificador independente da tarefa 20.
- **Isolamento:** com `clienteId`, devolve só aquele cliente. Na etapa atual e no último erro, nome de tag de outro cliente vira `"(outro cliente)"`.
  - Não expõe nada além do que `/api/anomalias` e `/api/tags` já expõem (que hoje não têm filtro): nada de valores, mensagens ou URLs.
  - Sem o serviço registrado, responde 404, como os endpoints do Intelligence Lab.
- **Testes** (`IAApi.Tests/Monitoring/MonitoramentoStatusControllerTests.cs`, no estilo de `RuntimeDecisionMetricsControllerTests`):
  - filtro por cliente;
  - mascaramento da tag de outro cliente;
  - cálculo das idades com o relógio falso;
  - cabeçalho `no-store`;
  - 404 sem o serviço.

**Passo 4 — LiveMonitor.** Esforço: P–M. Risco: baixo (ferramenta local, só leitura).
- **Proxy** (`server/proxy.ts`): `case '/monitor-api/monitor-status'` → `/api/monitoramento/status?clienteId=<client>`. Rota sem chave, como `decisions`. Entra na lista fechada que já existe.
- **Código:** `src/api.ts` (`monitorStatus`), `src/types.ts` (`MonitorStatus`) e `src/useMonitor.ts` (um polling próprio, no mesmo intervalo das decisões, com o erro guardado à parte).
- **Classificação** em `src/domain.ts`, função pura `monitorHealth(status, now, staleMs)`. Usa o `staleMs` que o monitor já tem (180 s), sem número novo. O limite definitivo é decisão da tarefa 20.

  | Estado | Regra |
  |---|---|
  | **ATIVO** (verde) | Último ciclo concluído há até `staleMs`. |
  | **LENTO** (amarelo) | Sem ciclo concluído há mais de `staleMs`, mas a etapa atual começou há até `staleMs` (o laço está andando, como nos ciclos de 8–15 min do P26). |
  | **PARADO** (vermelho) | A etapa atual não muda há mais de `staleMs`, ou está `Encerrado`. |
  | **SEM STATUS** (cinza) | A rota respondeu 404 (IAApi sem o passo 3) ou deu erro. O card 2 atual continua valendo. |

- **Como aparece na tela:**
  - **Barra do topo:** ao lado de "IAApi conectada", um segundo indicador: "Monitor da IA: ATIVO / LENTO / PARADO / sem status". Isso separa "a API responde" de "o laço roda", que é a confusão do P27.
  - **Painel "Saúde do monitoramento agora":** um card novo, "0 · Ciclo do monitor da IA", antes dos quatro atuais. Exemplo:
    - linha principal: estado e "último ciclo concluído há 2 min 10 s · durou 1 min 40 s";
    - detalhe: "12/12 tags avaliadas · 0 falhas · 0 timeouts";
    - etapa: "Agora: avaliando PK2.TAG28 há 45 s".
    - Com lote em timeout: "Lote do Bridge falhou (timeout) no último ciclo".
  - **Aviso amarelo** já existente (`readiness-warning`): passa a aparecer também com LENTO ou PARADO. No PARADO, o texto diz a etapa e desde quando, por exemplo "parado em 'avaliando PK2.TAG33' desde 15:09:13". É isso que mostra **onde** travou, sem `dotnet-stack`.
  - O texto fixo do aviso "A IA tem seu próprio ritmo" ganha a duração real do último ciclo, quando houver.
- **Testes** (vitest, offline; `fetch` é substituído por `vi.fn` como já se faz):
  - `tests/proxy.test.ts`: rota nova, cliente passado adiante e nenhum cabeçalho de chave;
  - `tests/domain.test.ts`: os quatro estados de `monitorHealth`, incluindo os limites exatos de `staleMs` e relógio adiantado ou atrasado (a mesma tolerância de −5 s já usada).

**Passo 5 — Conferência no ambiente de teste e etapa fina (opcional).** Exige aprovação própria, porque roda a IAApi ligada ao Bridge e ao simulador.
- **a.** Num teste do simulador de pelo menos 2 h (o mesmo da tarefa 6), comparar o card novo com o log gravado em arquivo. A duração dos ciclos, as tags avaliadas e os timeouts devem bater com as linhas `Bridge lote…` e `Predição finalizada…`.
- **b. Opcional:** levar a "etapa atual" para dentro da tag (`Bridge.HttpBuffered`, `Prediction.Preparation`, `Decision.Ensemble`…), reaproveitando as chamadas `PerformanceDiagnostics.Measure` que já delimitam essas etapas.
  - Para isso, `Measure` precisaria avisar o status mesmo com o PERF_DIAG desligado, o que muda o caminho rápido de hoje (`if (!Enabled) return operation()`).
  - Fica para depois do passo 4 e só se a etapa da tag não bastar para achar o travamento.

#### 19.3 Resumo de arquivos, risco e aceite
- **Arquivos novos:**
  - `Services/Monitoring/MonitoramentoStatusService.cs` (com o record do snapshot);
  - `Controllers/MonitoramentoStatusController.cs`;
  - `IAApi.Tests/Monitoring/MonitoramentoStatusServiceTests.cs` e `MonitoramentoStatusControllerTests.cs`.
- **Arquivos alterados:**
  - `Services/MonitoramentoTagsService.cs` (só chamadas acrescentadas);
  - `Services/DependencyInjection/IAApiApplicationServiceCollectionExtensions.cs`;
  - LiveMonitor: `tools/IAApi.LiveMonitor/server/proxy.ts`, `src/api.ts`, `src/types.ts`, `src/useMonitor.ts`, `src/domain.ts`, `src/App.tsx`, `src/style.css`, `tests/proxy.test.ts` e `tests/domain.test.ts`.
- **Não muda:** `PredictionService`, detectores, pesos, limiares, `AnomaliaDetectada`, `GET /api/anomalias`, `/api/anomaly-runtime/*`, `/api/intelligence-lab/*`, `appsettings.json`. Não há migration nem pacote novo.
- **Risco:** baixo. O ponto sensível é o passo 2: uma chamada ao status que lançasse exceção desviaria o laço. Por isso o serviço é "nunca lança", e isso é testado no passo 1.
- **Rollback:**
  - passo 4: reverter o commit do LiveMonitor. O card 2 continua funcionando sozinho;
  - passos 2 e 3: reverter o commit, ou só tirar o registro na DI. O laço aceita `status = null`;
  - passo 1: apagar o arquivo.
- **Aceite:**
  - **(a)** `dotnet test` (filtro `Monitoramento` e a suíte completa) e `npm test` no LiveMonitor, ambos verdes e offline. Antes de rodar, conferir o isolamento, como pede o `CLAUDE.md`.
  - **(b)** Com o relógio falso e sem chamadas novas, a etapa e o `DesdeUtc` ficam parados, e `monitorHealth` devolve PARADO depois de `staleMs`.
  - **(c)** Replay RC-2 com 0 diferenças.
  - **(d)** Na conferência do passo 5a, o card bate com o log por ciclo.
  - Sem (d), não afirmar que o indicador funciona no teste real.
- **Relação com outras tarefas:**
  - O cálculo de idade do passo 3 é o "verificador independente do laço" da **tarefa 20**. Ela só acrescenta o limite configurável e o Warning.
  - A **tarefa 18** pode usar as contagens de falha e timeout deste status como o "buffer em memória" que ela cita. A decisão entre buffer e tabela continua na 18.
- **Esforço total:** M (passos 1–4).

### 20. (Robustez) Alerta quando o ciclo passa de X minutos
- **Problema (P26, P27):** um ciclo de 15 min e um monitor parado por 11 h passaram despercebidos.
- **Proposta:**
  - Limite configurável `Monitoramento:AlertaCicloMinutos` (valor de X a definir; sugestão para a demo: 5 min, já que os dados são de 1/min).
  - **Ciclo lento:** o próprio laço registra Warning ao fechar um ciclo acima de X.
  - **Monitor parado:** um verificador **independente do laço** (timer próprio ou cálculo na leitura do status da tarefa 19) marca alerta quando não há ciclo concluído há mais de X. Esse alerta não pode depender da thread que travou.
  - O alerta aparece no LiveMonitor (indicador da tarefa 19) e no Event Viewer.
  - Opcional: notificação pelo mecanismo de notificações existente, com aprovação, para não poluir as notificações de anomalia.
- **Arquivos:** os da tarefa 19, mais a configuração (`appsettings.json`, chave nova com padrão seguro).
- **Risco:** baixo. Só alerta, sem efeito na decisão. Definir X é decisão operacional e exige aprovação.
- **Esforço:** P (depois da tarefa 19)
- **Aceite:** com ciclo artificialmente lento, Warning e indicador amarelo; com o laço travado, alerta vermelho em até X + 1 min, sem depender do laço.

---

*Item 21 acrescentado em 2026-11-13, a partir da regra do `CLAUDE.md` "procurar o que já existe antes de criar". Não aprovado; nada implementado.*

### 21. (Consolidação) Inventário das ferramentas e dos mecanismos de diagnóstico
- **Problema:** as ferramentas de `tools/` e os mecanismos de diagnóstico cresceram em paralelo, cada um para uma etapa do trabalho. Algumas funções parecem se repetir. Exemplos, todos **hipóteses a conferir**: dois replays (Intelligence Lab × CP300); várias formas de comparar saídas (Comparer, Evaluator, `Compare-Replay.ps1`); vários caminhos de diagnóstico (`PERF_DIAG`, diagnóstico do Intelligence Lab, `Dump-Diagnostics.ps1`). Sem um inventário, cada tarefa nova tende a criar mais uma ferramenta em vez de estender uma existente.
- **Escopo do inventário:**
  - **Ferramentas em `tools/`:** `IntelligenceLabReplay`, `IntelligenceLabEvaluator`, `IntelligenceLabComparer`, `IntelligenceLabScenarioGenerator`, `Cp300OfflineReplay` (inclui `Compare-Replay.ps1` e o placar), `Cp300Export` (`Export-Cp300Historico.ps1`, `Export-AnomaliasIaReal.ps1`) e `IntelligenceLabDump` (`Dump-Diagnostics.ps1`). Também estão em `tools/` e entram no inventário, mesmo fora da lista original: `IAApi.Benchmarks` e `IAApi.LiveMonitor`.
  - **Mecanismos de diagnóstico no runtime:** `PERF_DIAG` (`Services/Diagnostics/PerformanceDiagnostics.cs`) e o diagnóstico do Intelligence Lab (`src/IAApi.Engine/Observability/`, por exemplo `DiagnosticContracts.cs` e `ReadingAcquisitionDiagnostic.cs`, e os endpoints e exportadores que o expõem, como `ReplayDiagnosticJsonlExporter`).
- **Para cada item, levantar** (confirmado no código, sem executar nada conectado):
  - finalidade e em que etapa foi criado (documento ou commit de origem);
  - entrada, saída e como se executa;
  - dependências externas: acessa Bridge, PSi4, banco real ou API em execução? Pode rodar offline?
  - quem usa: testes (`IAApi.Tests.csproj` referencia vários desses projetos), scripts, documentos, tarefas abertas (por exemplo, a RC-2 a RC-11 dependem do `Cp300OfflineReplay` e do `Compare-Replay.ps1`; a RC-12 depende do `Dump-Diagnostics.ps1`);
  - sobreposição com outros itens da lista;
  - situação: em uso, parado ou quebrado (só pelo código e pelos testes existentes).
- **Proposta por item:** **manter**, **unir com outro** (dizer qual e o que sobra), **adaptar** (o que mudar) ou **remover**, sempre com o motivo. Quando a proposta for unir ou remover, incluir também:
  - o que precisa migrar antes (testes, documentos, tarefas abertas);
  - o risco;
  - o rollback (a remoção é por commit, reversível).
- **Entrega:** uma tabela neste item ou num documento próprio em `Docs/`, a decidir na aprovação. **Nenhuma ferramenta é unida, alterada ou removida nesta tarefa:** cada mudança vira tarefa própria, com aprovação.
- **Restrições:**
  - nada que mude a decisão de anomalia;
  - o `Cp300OfflineReplay` e o `Compare-Replay.ps1` ficam intactos até a RC-11, porque são a referência da regressão byte a byte (RC-2);
  - contratos HTTP e o formato dos diagnósticos já consumidos (LiveMonitor, `Dump-Diagnostics.ps1`) só mudam de forma aditiva.
- **Risco:** baixo (só leitura e documento). **Esforço:** M.
- **Aceite:** todos os itens do escopo estão na tabela, com finalidade, dependências, usos, sobreposições e proposta com motivo, e com cada afirmação marcada como confirmada no código ou hipótese. Nenhum arquivo de código ou de ferramenta foi alterado.

#### 21.1 Os 5 `.patch` soltos na raiz (P23) — ✅ **resolvido (2026-11-16)**
- **Decisão da responsável (16/11):** **mover sem apagar**. Os 5 arquivos estão em `C:\Users\Laura Marrari\Documents\IA MARRARI\arquivo_patches_2026-11\`, fora do repositório. O SHA-256 de cada arquivo é o mesmo antes e depois, e a raiz não tem mais arquivos não rastreados. P23 marcado como resolvido.
- A análise que fundamentou a decisão segue abaixo.
- **Método** (só leitura; nenhum patch aplicado no repositório):
  - `git apply --check` (aplicar) e `git apply -R --check --ignore-whitespace` (desfazer) contra o HEAD `05c64c3`;
  - para os patches empilhados, desfazer em ordem numa cópia no scratchpad, fora do repositório;
  - busca dos símbolos, textos e testes de cada patch no código atual.
- **Resultado:** os 5 estão **inteiramente incorporados**. Todo o conteúdo entrou no commit `c5f575d` (11/11, "checkpoint IAApi before CP300 detection fixes"). Nenhum aplica mais, e nenhum traz algo que falte no código.

  | Patch (data do arquivo) | O que faz | Incorporado? | Evidência (confirmado no código) | Recomendação |
  |---|---|---|---|---|
  | `IAApi_monitoramento_bridge_em_lote` (05/11) | Coleta no Bridge **em lote por cliente** (`MonitoramentoTagsBatchPlanner.CriarLotes` + `BridgeValorAtualService.BuscarValoresAtuais`), `DetectarComValorAtual`, tempo de coleta e de predição por lote no log, cancelamento limpo | **Total**, com acréscimos posteriores | Planner e testes já existem (`already exists`); `MonitoramentoTagsService.cs:45-88,148-153`. O reverso só falha porque o `PERF_DIAG` (`using IAApi.Services.Diagnostics`, `MonitoringReading`) foi intercalado depois | **Descartar** |
  | `IAApi_tempo_por_tag` (05/11) | Por cima do anterior: log "Predição iniciada/finalizada" por tag, com status (`Concluída`/`Falha`/`Cancelada`) e duração | **Total**, com acréscimos | `MonitoramentoTagsService.cs:97-104,120-144`; o `finally` hoje também alimenta o `PERF_DIAG` | **Descartar** |
  | `IAApi_observabilidade_temporal` (04/11) | Diagnóstico do Intelligence Lab guarda o horário industrial **sem inventar UTC**: `ReadingTimestampOriginal`, `ReadingTimestampKind`, `ReadingTimestampUtc` anulável; resumo do endpoint com esses campos; 5 testes | **Total** | `DiagnosticContracts.cs:843-866`; `IntelligenceLabDiagnosticsController.cs:80-81,202-203`; os 4 testes nomeados estão em `IAApi.Tests/IntelligenceLab/`. O reverso só falha no contexto de `DiagnosticContractsTests.cs`, que tem os mesmos testes. Teste aprovado só em log histórico (`TestResults/*.trx` de 05/11); **não executado nesta análise** | **Descartar** |
  | `IAApi_LiveMonitor_clareza_cenario1` (05/11) | LiveMonitor: painel "O que está funcionando agora?" (API × análise recente × histórico × decisões recentes), contagens só de decisões **recentes**, idade (`ageLabel`) da leitura e da análise no cartão, aviso "decisão pode ser antiga", `readingAtBasis` (fuso configurado × UTC conhecido), botão "Exportar decisões (CSV)" | **Total** (corrige a nota da tarefa 28, que dizia "parcial") | Desfazendo primeiro o `sessoes_de_teste` (aplicado por cima), o reverso deste passa **limpo** na cópia. Todos os símbolos estão em `App.tsx`, `TagCard.tsx`, `domain.ts`, `types.ts`, `style.css` e `tests/domain.test.ts` | **Descartar** |
  | `IAApi_LiveMonitor_sessoes_de_teste` (05/11) | LiveMonitor: "sessões de teste" (intervalo nomeado que filtra as decisões; não dispara nada no CLP), `src/testRuns.ts` + 5 testes | **Total** | `git apply -R --check` passa limpo no HEAD; `testRuns.ts` e `tests/testRuns.test.ts` versionados desde `c5f575d` | **Descartar** |

- **Por que descartar e não guardar nem refazer:**
  - nenhum tem conteúdo pendente, então não há o que refazer como tarefa;
  - o histórico do git (`c5f575d`) já guarda tudo. Manter os `.patch` seria uma cópia paralela e desatualizada do código, contra a regra do `CLAUDE.md`. Ela já induziu erro: as notas da tarefa 19.1 e da 28 diziam que o `clareza_cenario1` "diverge" ou foi "parcialmente incorporado".
- **Tarefa 28:** pode ser implementada direto sobre o código atual, **sem conflito**. A exportação CSV que ela move para `domain.ts` (`App.tsx`, `exportDecisions`) é justamente a que veio do `clareza_cenario1`. Nenhum dos patches mexe na escala da nota.
- **Ação executada:**
  - movidos para fora do repositório (nada apagado);
  - P23 atualizado em `PROBLEMAS_ENCONTRADOS.md`;
  - linha "Patches soltos" da tabela 19.1 corrigida.
  - **Rollback:** nenhum código mudou. Os arquivos estão na pasta acima, e o conteúdo também está em `c5f575d`.

#### 21.2 Os 3 `Docs/B3.23_*` removidos — ✅ **decidido (2026-11-16)**
- **Decisão da responsável:** **não restaurar**. A remoção em `15f1ca9` fica como está. O registro de achados será conferido na **tarefa 29**, que é só de leitura e começa pela segurança.
- A análise que fundamentou a decisão segue abaixo.
- **Situação no git** (confirmado): a remoção **já está commitada** em `15f1ca9` (12/11). Ela entrou junto com "Replay: opção --regime…", sem justificativa no commit. O `git status` atual não mostra os arquivos como apagados, então **não há `git rm` a fazer**.
- **O que eram** (versão `15f1ca9^`), todos da fase B3.23 (set/2026, base de 147 testes):
  - `B3.23_CONTEXT_AND_GUARDRAILS.md` (627 linhas): contexto e regras para a auditoria. Avisa que `Benchmark/` contém runtime real, define a auditoria como só leitura e as regras de evidência.
  - `B3.23_CODEX_AUDIT_PROMPT.md` (763 linhas): o prompt dado ao Codex para essa auditoria.
  - `B3.23_CODEX_AUDIT_RESULT.md` (995 linhas): o relatório da auditoria, com mapa do fluxo, dependências Benchmark ↔ runtime, multi-cliente, configuração, LLM, segurança e dependências, o **registro de 30 achados (B323-01 a B323-30)** e o plano B3.24.
- **Ainda é útil?**
  - CONTEXT e PROMPT: **não**. São instruções a outro agente para uma fase encerrada, e o `CLAUDE.md` e o `IAAPI_HANDOFF_CLAUDE.md` substituem essas regras.
  - RESULT: **em parte**. O retrato do código é de setembro, e parte dos achados já foi resolvida ou absorvida (histórico a validar). Mas o registro de achados tem itens que **não aparecem em nenhum documento atual**. Conferido por amostra no código de hoje:
    - **B323-07** (campos de deadband perdidos após gap crítico): **corrigido**. `CreateContiguousRuntimeInput` copia os 3 campos, e há teste em `RuntimeFunctionalDecisionContextProviderTests.cs`.
    - **B323-08** (envelope do Increasing Noise calculado e não usado na supressão do ROC): **ainda presente**. Em `RegimeEvidenceAdapter.cs:186-200`, `currentWithinIncreasingNoiseEnvelope` só vai para o diagnóstico (linha 737). Isso afeta a detecção, prioridade 2 do `CLAUDE.md`. Não está provado que tenha relação com as falhas do CP300.
    - **B323-01** (`POST /api/dev/reset` sem autenticação): o endpoint continua em `DevController.cs:14`, e `MapControllers` não está condicionado ao ambiente (`Program.cs:44`). Se isso é proteção suficiente fica **a validar**.
    - Sem registro atual também: B323-02 a B323-06 (multi-cliente e autenticação), B323-17 (vazamento pelo LLM e stack trace) e B323-23 (dependências com alertas). B323-09, B323-21 e B323-29 têm correspondência nas tarefas 5, 22 e 6/19.
- **Recomendação:**
  - **manter a remoção** (não restaurar os 3 arquivos em `Docs/`): restaurar devolveria uma auditoria antiga em paralelo à documentação atual, contra a regra do `CLAUDE.md`;
  - **aproveitar o registro de achados**: abrir uma tarefa de triagem que confira cada B323-xx no código atual, marque o que foi resolvido e mande os vivos para o BACKLOG ou para o `PROBLEMAS_ENCONTRADOS.md`, citando a fonte por `git show 15f1ca9^:Docs/B3.23_CODEX_AUDIT_RESULT.md`. Prioridade: B323-08 (detecção) e B323-01/02 (segurança). A tarefa só lê e documenta; cada correção exige aprovação própria.
  - **Rollback:** nada muda no repositório. Se a responsável preferir restaurar, basta `git checkout 15f1ca9^ -- Docs/B3.23_*.md`.

---

*Item 22 acrescentado em 2026-11-13, a partir do P28 (levantamento da tarefa 19). Passos 1 e 2 feitos em 2026-11-16, a pedido da responsável, sem commit; passo 3 não aprovado.*

### 22. (Robustez/testes) Endereço do Bridge pela configuração e `HttpClient` substituível nos serviços do Bridge — ✅ **PASSOS 1 E 2 CONCLUÍDOS (2026-11-16)**; passo 3 não feito; aceite (e) ✅ conferido em 16/11
- **Resultado (16/11):**
  - **Conferência antes de mudar** (sem expor o valor): `Bridge:BaseUrl` só está definida no `appsettings.json` e é **igual** a `http://localhost:5001`, também sem `/` no fim. Não aparece no `appsettings.Development.json` nem no `Properties/launchSettings.json`, e a variável `Bridge__BaseUrl` não está definida nesta máquina (processo, usuário e máquina). Com a configuração atual, as URLs não mudam.
  - **Produção:**
    - `Services/DependencyInjection/BridgeServiceCollectionExtensions.cs`: `AddHttpClient<BridgeTagsService>` e `AddHttpClient<BridgeValorAtualService>` no lugar dos `AddScoped`, com a mesma assinatura de `AddBridgeServices`. `BaseAddress` vem de `ObterBaseAddress(IConfiguration)`: `Bridge:BaseUrl` normalizada com `/` no fim; chave ausente ou vazia usa `BaseUrlPadrao`; endereço que não seja http(s) absoluto gera `InvalidOperationException`, sem o valor na mensagem. Timeouts `TimeoutValorAtual` = 60 s e `TimeoutTags` = 100 s.
    - **`RemoveAllLoggers()` nos dois clientes** (decisão desta implementação, não estava na proposta): com `LogLevel:Default = Information`, o `IHttpClientFactory` gravaria 4 linhas por requisição no log do monitor. Sem elas, o log fica igual ao de antes.
    - `BridgeValorAtualService` e `BridgeTagsService`: construtor com `HttpClient` e caminhos relativos `valores-atuais` e `tags?cliente={clienteId}`, com a mesma codificação. Corpo, conversão e tratamento de erro não mudaram.
    - `BridgeHistoricoService.ObterBaseUrl`: o literal virou `BridgeServiceCollectionExtensions.BaseUrlPadrao`, com o mesmo valor, para cumprir o aceite (d). Nada mais mudou no histórico.
    - **Vida útil:** `Transient`. Os consumidores (`CurrentValuePredictionService`, `AnaliseRelacionadasService`, `ProcessoInteligenciaService`, `EquipamentoInteligenciaService`, controllers e o escopo do `MonitoramentoTagsService`) são `Scoped` ou resolvidos dentro de escopo (confirmado no código).
  - **Testes:**
    - **Handler comum** `IAApi.Tests/Bridge/FakeBridgeHandler.cs` (conta e registra as chamadas, com `Json(...)` e `FailIfCalled()`). Ele substitui os dois `BridgeHandler` privados de `PerformanceDiagnosticsTests` e `PredictionHistoryReuseTests`, que viraram fábricas com as mesmas asserções e respostas. A reflexão no `_httpClient` do histórico continua, porque é o passo 3.
    - **`IAApi.Tests/Bridge/BridgeServicesTests.cs` (29 testes):**
      - URL final com e sem `/` no fim, com caminho, sem a chave e com a chave vazia;
      - URL igual à do endereço fixo antigo, inclusive para `clienteId` com espaço, `&`, acento, `/` e `%`;
      - corpo e `Content-Type` do `POST`, conversão da resposta (número, texto, `NaN`, vazio, `null`, inválido, ausente) e erro HTTP;
      - `BaseAddress` e `Timeout` pelo `IHttpClientFactory`, vida útil (`Transient`/`Singleton`) e endereço inválido;
      - nenhum log do factory, com um cliente de controle que prova que a captura funciona.
    - `IntelligenceLabBehaviorBaselineEndToEndTests`: `BridgeValorAtualService` com `FakeBridgeHandler.FailIfCalled()` e `Calls = 0` conferido depois de cada detecção.
    - **Mutações** (temporárias, com o arquivo restaurado e conferido por `cmp`): sem `RemoveAllLoggers`, 1 teste falha; sem a `/` no fim, 3 falham; com o endereço fixo de volta, 9 falham.
  - **Aceite:**
    - **(a)** ✅ 29/29 novos, offline, e relacionados 124/124 (Bridge, PERF_DIAG, reaproveitamento do histórico, E2E do IntelligenceLab, `HistoricoCausal`, `Monitoring`);
    - **(b)** ✅ suíte completa **1079/1079**. O isolamento foi conferido antes: bancos só temporários ou em memória, e nenhum teste com endereço do Bridge real;
    - **(c)** ✅ `Compare-Replay.ps1`: **0 diferenças em 12 execuções**, sem e com `-HistoricoCausal` (`dados/rc2_rodadas/20261116_144938` e `20261116_145514`);
    - **(d)** ✅ `localhost:5001` aparece em um único lugar do código de produção (`BaseUrlPadrao`);
    - **(e)** ✅ **conferido na sessão de 16/11 (15:19–16:46; `Docs/MEDICAO_ETAPA0.md` §7):**
      - 21 lotes do PK2 com 12 tags e 21 do PK7 com 1 tag, 0 falhas; todas as predições receberam leitura;
      - mediana de 5,6 s (PK2) e 4,4 s (PK7), na ordem da referência de 05/11 (29,4 s e 4,5 s); os máximos de 35 s e 23 s ocorreram sob a carga do LiveMonitor;
      - nenhuma linha de log do `IHttpClientFactory` para os clientes do Bridge.
  - **Destrava:** o teste offline do laço do monitor com tags (tarefa 19, passo 2), o aceite da tarefa 18 e o teste offline da 6.3. Basta `services.AddHttpClient(nameof(BridgeValorAtualService)).ConfigurePrimaryHttpMessageHandler(...)` com o `FakeBridgeHandler`, como em `BridgeServicesTests`.
  - **Rollback:** reverter os 4 arquivos de produção e os 3 de teste, e apagar `IAApi.Tests/Bridge/`. Não há configuração nova nem migration.
- **Problema (P28, confirmado no código):**
  - `BridgeValorAtualService` e `BridgeTagsService` têm `http://localhost:5001` fixo no código e criam o próprio `HttpClient`. Só o `BridgeHistoricoService` lê `Bridge:BaseUrl`.
  - Mudar a chave muda só o histórico, sem aviso.
  - Os testes não têm como substituir o transporte, a não ser por reflexão em campo privado. Isso bloqueia testes offline do laço do monitor com tags (tarefa 19, passo 2) e o aceite da tarefa 18.
- **O que se reaproveita** (confirmado no código; não se cria configuração nova):
  - **A chave `Bridge:BaseUrl`**, que já existe no `appsettings.json` e já é lida por `BridgeHistoricoService.ObterBaseUrl`, com o mesmo padrão `http://localhost:5001`. O valor configurado hoje é **igual** ao endereço fixo, conferido sem expor o valor. Com a configuração atual, as URLs não mudam.
  - **O padrão de cliente tipado:** `AddHttpClient<ILlmProvider, LmStudioLlmProvider>` em `DependencyInjection/Llm/LlmServiceCollectionExtensions.cs` já define `BaseAddress` e `Timeout` pela configuração. O `AddHttpClient` já compila no projeto, então não há pacote novo.
  - **O registro atual:** `Services/DependencyInjection/BridgeServiceCollectionExtensions.cs` (`AddBridgeServices`), sem mudar a assinatura. A configuração é lida pelo `IServiceProvider` dentro do registro, como faz o LLM.
  - **O handler falso dos testes** (`BridgeHandler` em `IAApi.Tests/PerformanceDiagnosticsTests.cs`, com `http://bridge.test`): reaproveitar ou mover para um auxiliar de teste comum, em vez de escrever outro.
- **Proposta em passos** (cada um com aprovação própria; nenhum muda a decisão):
  - **Passo 1. `BridgeValorAtualService` e `BridgeTagsService` como clientes tipados.**
    - Em `AddBridgeServices`, trocar `AddScoped<BridgeValorAtualService>()` e `AddScoped<BridgeTagsService>()` por `AddHttpClient<…>`.
    - `BaseAddress` vem de `Bridge:BaseUrl`, com o mesmo padrão `http://localhost:5001`, normalizado com uma `/` no fim. Sem essa barra, um endereço com caminho perderia o último trecho ao juntar com o caminho relativo.
    - **Timeouts iguais aos de hoje:** 60 s no valor atual. Nos tags, os 100 s do padrão do .NET, escritos explicitamente para documentar.
    - Os construtores passam a receber `HttpClient`. As chamadas usam caminhos relativos: `valores-atuais` e `tags?cliente=…`, com o mesmo `clienteId` de hoje, sem mudar a codificação.
    - **Vida útil:** de `Scoped` passa a `Transient`, que é o padrão do cliente tipado. Os dois serviços não guardam estado além do `HttpClient` (confirmado no código), então a troca não muda o comportamento. Ela também elimina o `HttpClient` novo e não descartado a cada escopo (P28, hipótese de esgotar conexões).
    - **Fora do escopo:** chave nova de timeout. Mudar o timeout é decisão operacional.
  - **Passo 2. Testes e ajuste dos usos diretos.**
    - Novo `IAApi.Tests/Bridge/BridgeServicesTests.cs`, com handler falso e sem rede:
      - URL final igual a `{BaseUrl}/valores-atuais` e `{BaseUrl}/tags?cliente=…`, com e sem barra no fim e com caminho no `BaseUrl`;
      - corpo JSON do `POST` idêntico ao atual;
      - a conversão da resposta não muda;
      - registro na DI: resolver pelo `ServiceCollection` com configuração em memória e conferir o `Timeout` e o `BaseAddress` do cliente nomeado (`IHttpClientFactory.CreateClient(nameof(…))`);
      - sem `Bridge:BaseUrl`, cai em `http://localhost:5001`, só verificando a URL montada pelo handler falso, sem conexão.
    - **Ajuste** em `IAApi.Tests/IntelligenceLab/IntelligenceLabBehaviorBaselineEndToEndTests.cs:1105`: passar um `HttpClient` com handler que **falha o teste se for chamado**. A garantia que hoje só está no comentário passa a ser verificada.
    - `tools/Cp300OfflineReplay` (`null!`) não muda.
  - **Passo 3 (opcional). `BridgeHistoricoService` no mesmo padrão.**
    - Receber `HttpClient` pelo construtor, mantendo o `IConfiguration` para `Bridge:HorasHistorico`.
    - Isso apaga o `ObterBaseUrl` duplicado. Os testes de `PerformanceDiagnosticsTests` e `PredictionHistoryReuseTests` deixam de usar reflexão.
    - **Cuidado:** o serviço é `Singleton`, registrado como `IHistoricoService`. Um cliente tipado dentro de um singleton fica preso para sempre. Usar `IHttpClientFactory` ou manter um único `HttpClient` criado no registro.
    - Fica separado porque mexe no histórico de toda leitura e nos testes do PERF_DIAG e do reaproveitamento do histórico.
- **Arquivos:** `Services/BridgeValorAtualService.cs`; `Services/BridgeTagsService.cs`; `Services/DependencyInjection/BridgeServiceCollectionExtensions.cs`; `IAApi.Tests/Bridge/BridgeServicesTests.cs` (novo); `IAApi.Tests/IntelligenceLab/IntelligenceLabBehaviorBaselineEndToEndTests.cs`. No passo 3, também `Services/BridgeHistoricoService.cs`, `IAApi.Tests/PerformanceDiagnosticsTests.cs` e `IAApi.Tests/PredictionHistoryReuseTests.cs`.
- **Não muda:**
  - URLs, corpo, timeouts e tratamento de erro com a configuração atual;
  - decisão de anomalia, contratos HTTP da IAApi e `appsettings.json` (a chave já existe).
- **Risco:** baixo a médio. É o caminho de aquisição de toda leitura do monitor, mas só a forma de obter o cliente e a URL. O comportamento muda apenas onde `Bridge:BaseUrl` for diferente de `http://localhost:5001`: aí o valor atual e os tags passam a seguir a chave, como o histórico já faz.
  - Antes de implementar, conferir sem expor valores se alguma máquina de teste define a chave diferente, por `appsettings.*.json` ou pela variável de ambiente `Bridge__BaseUrl`.
  - Hoje o `appsettings.Development.json` não define a chave.
- **Rollback:** reverter o commit. Não há migration nem configuração nova.
- **Esforço:** P (passos 1 e 2) / P (passo 3).
- **Aceite:**
  - **(a)** Testes novos verdes, offline, sem nenhuma conexão real. O handler falso conta as chamadas.
  - **(b)** Suíte completa de `dotnet test` verde. Antes de rodar, conferir o isolamento, como pede o `CLAUDE.md`.
  - **(c)** Replay RC-2 com 0 diferenças. Só como sanidade: o replay não usa estes serviços (confirmado no código).
  - **(d)** `localhost:5001` aparece no código de produção em um único lugar, o valor padrão da configuração.
  - **(e)** Na próxima sessão autorizada com o Bridge, as linhas `Bridge lote…` do log mostram tempos e contagens normais. Sem essa conferência, não afirmar que o comportamento no ambiente de teste ficou igual.
- **Ordem:** antes do passo 2 da tarefa 19 e dos testes das tarefas 18 e 20. Não depende de nenhuma outra tarefa.

### 23. (Ferramenta) Código de saída do `Compare-Replay.ps1` nos erros de uso — ✅ **CONCLUÍDA (2026-11-13)**
- **Resultado:** função `ErroDeUso` no script (`Write-Error … -ErrorAction Continue` seguido de `exit 2`), usada nos **seis** caminhos de erro de uso. Os quatro listados abaixo e mais um: `-Gerar` com `-HistoricoCausal`, que tinha o mesmo problema. A entrada ausente conta em dois lugares, no `-Gerar` e na comparação. Só o script mudou.
  - **Testado** com `-SemBuild` e cópias do manifesto no scratchpad. `dados/rc2_referencia/` não foi tocado. A entrada alterada foi simulada com `entrada_sha256` trocado na cópia. Comparação: entrada ausente, entrada alterada e manifesto ausente. `-Gerar`: manifesto existente, `-HistoricoCausal` e entrada ausente. Os seis davam código **1** no script do `HEAD` e agora dão **2**, com a mesma mensagem. Nenhum rodou o replay.
  - **Comparação normal:** `Compare-Replay.ps1 -Configuracao Release`, **0 diferenças em 12 execuções**, código **0** (`dados/rc2_rodadas/t23_codigo_saida`).
- **Problema** (confirmado em execução na RC-0, 2026-11-13; causa confirmada no código):
  - Com a entrada alterada (SHA-256 diferente do manifesto), o script para antes de rodar qualquer execução, como deve. Mas sai com código **1**, e não com o **2** documentado no cabeçalho ("2 = uso incorreto").
  - **Causa:** `$ErrorActionPreference = 'Stop'` faz o `Write-Error` encerrar o script antes do `exit 2`.
  - Vale para todos os `Write-Error …; exit 2`: manifesto já existente sem `-Sobrescrever`, manifesto ausente, entrada ausente e entrada alterada.
  - O problema já existia antes da mudança da RC-0.
- **Impacto:** quem chama o script não distingue "há diferenças" (1) de "a comparação não vale" (2). O resultado da comparação não muda (0 = 0 diferenças).
- **Proposta:** nesses pontos, escrever a mensagem sem encerrar o script e depois chamar `exit 2`. Por exemplo, `Write-Error … -ErrorAction Continue` ou `[Console]::Error.WriteLine(…)`. Só o script muda; nenhum código de runtime.
- **Risco:** baixo (ferramenta offline). **Esforço:** P
- **Aceite:**
  - os quatro caminhos de erro de uso saem com código 2;
  - os testes usam cópias do manifesto no scratchpad, sem tocar em `dados/rc2_referencia/`;
  - a comparação normal continua com 0 diferenças e código 0.
- **Ordem:** independente. Pode entrar junto com qualquer tarefa de código que já rode a RC-2.

### 24. (Futuro, correção) Fallback do regime por poucos pontos: resolver com a referência estável
- **Problema** (confirmado no replay, RC-0; `PLANO_REGIME_COMBINADO.md` §5.7.3):
  - Com o baseline por regime em 24 h móveis, uma classe rara cai no perfil global quando tem menos de `MinimoAmostrasPorRegime` (30) pontos na janela.
  - Na RC-0, mesmo com a noite anterior no histórico, a classe "B-01 parada + 380" teve só 27–29 pontos às 00:43–00:45 de 11/11, porque as bombas se alternam entre as noites. Resultado: 9 minutos-tag de alarme da B-01 com `origem_baseline = Global`.
  - É o P08 e o risco 4 de `PROPOSTA_BASELINE_ESTAVEL.md` §3 ("estados ausentes na janela"). Quanto mais componentes o regime tem (item 12), mais classes raras aparecem.
  - **RC-11 (16/11, Opção A real, 3 componentes; `PLANO_REGIME_COMBINADO.md` §7.5):** em 5 cenários, foram **174 minutos-tag em `Global` nas bombas, 72 com alarme**, todos com a classe abaixo de 30 pontos.
    - Madrugada de 11/11: 18 minutos-tag (9 com alarme, B-01).
    - 13/11 00:47–01:12, depois do rodízio de 00:47: 156 minutos-tag (63 com alarme, B-02). A classe "B-02 parada + 380" foi de 14 a 29 pontos.
    - Sem o set-point (2 componentes), os fallbacks somem, mas a classe "sozinha" mistura dia e noite e alarma mais (§7.6).
    - **Sugestão para o aceite (a aprovar):** incluir também a madrugada de 13/11 (replay das 18 h normais de 12/11) sem `Global` nas bombas.
- **Solução futura:** a referência estável de `PROPOSTA_BASELINE_ESTAVEL.md` §4.
  - **Peça A:** treino por período, com perfil e contagem de pontos por regime.
  - **Peça B:** ordem de seleção: perfil treinado do regime atual → perfil global treinado → regime móvel.
  - Uma referência treinada num período que contenha as duas alternâncias noturnas não depende do que sobrou na janela de 24 h.
  - A chave do regime combinado (RC-4, `TAG42=2|TAG43=0|TAG46=380`) já foi pensada como a chave desses perfis (PROP §4-A; `PLANO_REGIME_COMBINADO.md` §4).
- **O que não fazer agora:** baixar `MinimoAmostrasPorRegime` ou alongar a janela. As duas mudam o baseline, exigem aprovação e não estão propostas.
- **Relação:**
  - depende das fases F1–F3 da proposta e do item 8 (treino por período);
  - o risco da proposta (§6) vale aqui também: se o período de treino não tiver todos os estados, a referência gera falso alarme. Por isso, exigir o relatório de pontos por regime no treino.
- **Primeiro passo, quando for priorizado** (offline; depende do modo experimental F0 do replay, que ainda não existe):
  - treinar a referência por regime num período com as duas alternâncias noturnas (CSV de 09–13/11);
  - medir a madrugada de 11/11: se os 9 fallbacks somem e quantos alarmes a B-01 tem.
- **Risco:** médio a alto, porque muda o baseline (fase F3). **Esforço:** G para a proposta inteira; P para o primeiro passo.
- **Aceite (a detalhar):** madrugada de 11/11 com `combs` sem `origem_baseline = Global` nas tags das bombas, sem piorar o preset 1 nem o preset 6.
- **07/12/2026, ao vivo:** depois da troca de set-point 4,5 → 3,8 bar às 13:47 (operação normal), TAG24 e TAG27–32 caíram no perfil global de 13:47 a 14:16 (30 min, até juntar 30 amostras do estado novo nas 24 h). O replay da tarde reproduz a queda nos dois modos do Bridge (`incl` e `excl_f`): não é a 41.B. O perfil global da TAG24 só conhece 4,5 bar, porque o IQR do treino D2 tirou 300 dos pontos em 380.
- **Passo 0 — ✅ implementado em 07/12/2026 (sem commit; só observa, não muda a decisão):**
  - a linha `BASELINE POR REGIME NAO APLICADO Cliente=… Tag=… Regime=… [Chave=…] Amostras=… Alinhadas=… Usado=perfil global Seguidas=… NaoAplicadas=… Aplicadas=… Motivo="…"`, só para tag com regime ativo (sem regime ou com regime desativado: nada);
  - os contadores em memória por cliente e tag (`RegimeBaselineContadores`, singleton): aplicadas, não aplicadas, falhas, quedas seguidas, última queda e motivo;
  - código: `PredictionDetectionPreparationService.cs` (parâmetro opcional no fim do construtor), `RegimeBaselineContadores.cs` (novo), constantes dos motivos em `OperationalRegimeBaselineResolution` (`OperationalRegimeBaselineService.cs`), registro em `IAApiApplicationServiceCollectionExtensions.cs`;
  - testes: 5 em `OperationalRegimeBaselineProviderTests` (motivos do provider iguais às constantes; contadores; preparação igual com e sem contador, com regime aplicado, não aplicado e sem regime) e 1 de DI em `DetalheTecnicoTests`;
  - **resultado (07/12):** suíte completa **2582/2582**; `Compare-Replay.ps1` (Debug): **0 diferenças em 12 execuções** (`dados/rc2_rodadas/20261207_153258`). A DLL Release do replay (11:23, usada pelo `fds_0412`) não foi recompilada;
  - **pendente, depois do `fds_0412`** (arquivos congelados pelo pré-registro): mover o registro para `AddOperationalRegimeServices`; o provider usar as constantes; o replay imprimir o `Resumo` no fim (hoje o console da avaliação vai para `TextWriter.Null`); expor os contadores na tela (junto com o `/status` das relações ou endpoint próprio, a decidir).
- **Próximos passos, a decidir pela responsável depois da medição de 08/12:** (a) treino por estado com IQR por estado + c1 (perfil treinado do estado como reserva quando as 24 h não bastam), com c3 (não alarmar pelas médias e mostrar "estado sem referência") como último recurso; desenho feito em 07/12, sem código: `PROPOSTA_BASELINE_ESTAVEL.md` §8 (ordem de seleção, treino por estado, fases, medição, decisões D1–D7). c2 (perfil treinado como referência principal) só depois da demo.
- **(b) na API — feito em 07/12 na branch `feat/treino-por-estado` (worktree `IAApi_treino`), SEM merge antes da medição de 08/12:** a simulação do treino por período devolve `estadosRegime` (minutos, faixa p5/mediana/p95, pontos que o IQR tiraria no estado, aviso `estado_poucas_amostras` e `estado_ausente`), com as mesmas regras de estado da detecção (`OperationalRegimeHistoryResolver.ClassificarPontos`, método novo; os `Resolve` não mudam). Só informa: candidato, carimbo, gravação e decisão iguais (testes). Contrato: `CONTRATO_TELAS_DEMO.md` §E. Nenhum arquivo congelado do `fds_0412` foi tocado. Falta: a tela no IAFront.

### 25. (Correção) Entrada inválida sistemática no monitor (P31) — **PRIORIDADE 1: antes de qualquer novo teste da IA real**
- **Problema** (confirmado no código; reproduzido offline 50 de 50; `INVENTARIO_PK2.md` §4.2b e §4.3):
  - `MonitoramentoTagsService` busca os valores atuais **em lote** no início do ciclo, e cada tag busca as 24 h de histórico só na sua vez.
  - Se o histórico já tem um ponto posterior à leitura, `DetectionInputValidator` recusa a entrada (leitura anterior ao último ponto). A IA grava **nota 0 e "sem anomalia"**, sem aviso (P19).
  - Em 12/11, **38 de 50** decisões foram assim. Somado ao P26, só ≈ 2 % dos minutos-tag foram avaliados.
  - Desde 05/11, 67–91 % das decisões do PK2 têm nota 0 [hipótese: mesmo mecanismo].
- **Por que é prioridade 1:**
  - enquanto isso acontecer, nenhum teste da IA real mede detecção nem alarme falso;
  - o LiveMonitor e o placar mostram essas leituras como "normal";
  - quanto mais lento o ciclo (tarefa 6), pior.
- **Opções a avaliar** (proposta antes de implementar: evidências, arquivos, impacto, riscos, aceite, rollback):
  - **(a) Só observabilidade, não muda a decisão:** contar e expor por ciclo as entradas inválidas (log estruturado, PERF_DIAG ou LiveMonitor) e marcar a decisão como "não avaliada". Primeiro passo recomendado, porque dá a medida.
  - **(b) Buscar o valor atual por tag, logo antes da predição.** Reduz a idade da leitura (P18), mas aumenta as chamadas ao Bridge (P10).
  - **(c) Recortar o histórico até a hora da leitura**, como o replay faz. Mantém o lote e corresponde ao que o replay já valida. Muda o que chega aos detectores.
  - (b) e (c) mudam o que os detectores recebem e exigem aprovação explícita. Não relaxar a validação (proteção contra vazamento temporal).
- **Arquivos prováveis:** `Services/MonitoramentoTagsService.cs`, `Services/CurrentValuePredictionService.cs`, `Services/AnomalyDetection/Orchestration/PredictionDetectionPreparationService.cs`, `Services/AnomalyDetection/DetectionInputValidator.cs` (só leitura), testes em `IAApi.Tests/`.
- **Antes de mexer:** checar com a tarefa 21 se já existe contador de entrada inválida reaproveitável (`EntradaInvalida` no detalhamento do replay; `PerformanceDiagnostics`).
- **Risco:** médio para (a), alto para (b) e (c). **Esforço:** P para (a), M para (b) e (c).
- **Aceite:**
  - teste offline que simule lote + histórico mais novo e mostre a entrada inválida contada ou evitada;
  - `Compare-Replay.ps1` com 0 diferenças (o replay não passa por esse caminho);
  - num teste autorizado com o simulador, fração de entradas inválidas ≈ 0 (ou medida e visível, na opção (a)).
- **Rollback:** reverter o commit; na opção (a), nada muda na decisão.
- **Status (13/11): opção (c) implementada atrás da chave `AnomalyDetection:HistoricoCausal`, DESLIGADA por padrão; não commitada.** Detalhes no P31.
  - Decisões aprovadas:
    - recorte com `<`, que exclui o ponto do próprio minuto;
    - tolerância de 30 min;
    - opção `--historico-causal` no replay.
  - Arquivos:
    - `Services/AnomalyDetection/HistoricoCausalOptions.cs` (novo; segue o padrão de `RegimeCombinadoOptions`, porque nenhuma opção existente servia);
    - `PredictionDetectionPreparationService.cs` (`RecortarAteLeitura`);
    - `AnomalyDetectionServiceCollectionExtensions.cs`;
    - replay (`Cp300Replay.cs`, `Program.cs`, `Compare-Replay.ps1`, README);
    - testes (`HistoricoCausalTests.cs`; golden com a chave desligada e ligada).
  - **Aceite offline atingido (13/11):**
    - `HistoricoCausalTests` 18/18 e golden 2/2; 284 testes relacionados;
    - `Compare-Replay.ps1`: **0 diferenças em 12 execuções**, tanto sem `-HistoricoCausal` quanto com ele;
    - suíte completa: **967 aprovados, 0 falhas**.
  - **Pendente:**
    - [x] ligar a chave numa sessão autorizada com o simulador e medir a fração de entradas inválidas e de notas 0 no PK2 (esperado ≈ 0). **Feito em 16/11 (6.0, `Docs/MEDICAO_ETAPA0.md` §5): 0 inválidas; nota 0 em 2 de 269 (0,7 %), ambas válidas;**
    - [ ] opção (a): tornar visível a entrada inválida que restar (acima da tolerância);
    - [ ] avaliar os alarmes com a B-02 ligada antes de confiar neles (P32, tarefa 27).

### 26. (Ferramenta/documentação) Escala da nota nas análises da IA real (P30)
- **Problema** (confirmado no código e nos dados; `INVENTARIO_PK2.md` §4.2a):
  - `AnomaliaDetectada.Score`, e `score` em `GET /api/anomalias`, é a nota do ensemble **÷ 20** (`EnsembleDetectionService.cs:406-410`).
  - `Export-AnomaliasIaReal.ps1` grava esse valor como `nota_final`, a mesma coluna em que o replay grava a nota 0–100.
  - A RES3 §2.4b comparou as duas escalas.
- **Proposta:**
  - a exportação grava também `nota_0_100 = score × 20` e documenta a escala no README §1.1;
  - corrigir a tabela da RES3 §2.4b;
  - verificar como o LiveMonitor exibe o `Score`.
  - **Não mudar** o contrato HTTP nem o valor gravado.
- **Situação (2026-11-13):** **parcialmente concluída** (detalhe em `PROBLEMAS_ENCONTRADOS.md` P30, "Feito em 13/11").
  - [x] `Export-AnomaliasIaReal.ps1` grava `nota_0_100` (`score × 20`, no fim da linha; `nota_final` continua 0–5). Escala de cada coluna no cabeçalho do script e no README §1.1. Sintaxe validada no PowerShell 5.1 e teste offline com JSON sintético.
  - [x] `dados/ia_real_preset3.csv` com `nota_0_100`, **calculada do próprio `nota_final`** (não havia JSON da API guardado; a API não foi chamada). Aceite: 50 de 50 iguais a `nota_real_x20` (dif. máx. 0,004); 13 colunas originais idênticas, então o placar não muda.
  - [x] RES3 §2.4b refeita na escala 0–100 (e o item 8 do resumo).
  - [x] Verificar o LiveMonitor (leitura do código): mostra o `score` persistido cru (0–5) e, na fonte de diagnóstico, o `normalizedScore` (0–100) ao lado do threshold. Não verificado na tela.
  - [ ] Corrigir a exibição no LiveMonitor: virou a **tarefa 28**. **Exige aprovação**.
  - [ ] Opcional: a exportação poder gravar a resposta JSON bruta (e reler dela), para regenerar o CSV sem chamar a API. Não implementado.
- **Arquivos:** `tools/Cp300Export/Export-AnomaliasIaReal.ps1`, `tools/Cp300OfflineReplay/README.md`, `Docs/RESULTADO_PRESET3.md`.
- **Risco:** baixo (não toca no runtime). **Esforço:** P.
- **Aceite:** export das 50 decisões de 12/11 com `nota_0_100` igual a `nota_real_x20` de `dados/inventario_pk2/perfil_real_50_decisoes_12nov.csv`; placar inalterado.

### 27. (Correção, configuração) Retreinar o perfil do PK2 com período limpo (P32)
- **Problema** (confirmado nos dados; `INVENTARIO_PK2.md` §2):
  - o `PerfisIa` do PK2 é de **30/10**, com 161–232 pontos (~3 h) e nunca foi retreinado;
  - foi treinado com a B-02 parada: TAG28 (0,35 ± 0,72, deadband 2) e TAG32 (0,03 ± 0,17, deadband 0,04) estão colapsadas;
  - TAG25 e TAG26 têm desvio inflado (mistura de estados), e a TAG24 tem desvio 12× o do treino limpo;
  - com a B-02 ligada, o alarme falso é provável [hipótese].
- **Proposta:**
  - escolher um período limpo e longo (TAG73 = 0; pelo menos um dia inteiro com noite, rodízio e B-02 ligada e parada);
  - medir antes no replay: perfil do banco × perfil novo, com `--treino-inicio/--treino-fim`;
  - só então retreinar em produção.
  - O endpoint atual treina só as últimas 24 h (P13). Para escolher o período em produção, depende do item **8**; sem ele, só dá para chamar o treino logo após 24 h limpas.
- **Atenção:** P01 continua valendo. O IQR corta a noite da TAG24 mesmo com treino limpo, e o retreino sozinho não resolve a reserva parada (P02); ver itens 9 e 12.
- **Antes de executar:** guardar cópia das linhas atuais de `PerfisIa` do PK2 (rollback = restaurar os valores).
- **Risco:** alto (treinar altera a detecção; exige aprovação explícita). **Esforço:** P a M.
- **Aceite:**
  - replay do período de 12–13/11 com o perfil candidato sem piorar alarmes falsos nem a detecção nos presets 1 e 6;
  - relatório de pontos por regime no treino;
  - aprovação da responsável antes do retreino real.
- **Depende de:** 25 (para medir o efeito na IA real) e 8.
- **Bloqueia a RC-12** (decisão de 2026-11-16, `PLANO_REGIME_COMBINADO.md` §7.9): a ativação do regime combinado no PK2 só vem depois desta tarefa e da 6 (**[17/11] da 6, só a 6.0b, já feita**; a 27 continua: 27.6 antes do ensaio). Quando a classe do regime tem menos de 30 pontos na janela de 24 h, a tag cai no perfil global. Isso aconteceu em 174 minutos-tag das bombas no replay da RC-11 (§7.5), e o perfil global hoje é o de 30/10, com a B-02 colapsada.

#### 27 — Plano detalhado (2026-11-16; só planejado, **nada aprovado nem implementado**)
*Feito só com leitura, com a IAApi em sessão de medição: nada compilado, nenhum teste ou replay rodado, a API não foi chamada.*

**Fatos do código que o plano usa** (confirmados no código):
- `PerfilTagService.TreinarPerfil` (`Services/PerfilTagService.cs:34-204`):
  - busca `BuscarHistorico`, isto é, as últimas `Bridge:HorasHistorico` horas;
  - calcula com o `TagProfileStatisticsCalculator` e **grava na hora** (`SaveChanges`). **Não tem modo de simulação.**
  - `treinar-perfil` e `retreinar-perfil` (`Controllers/PerfilTagController.cs:22-52`, `143-171`) chamam o mesmo método, e o corpo só tem `ClienteId` e `TagName`.
- `IHistoricoService.BuscarHistoricoPorPeriodo` já existe:
  - no Bridge (`BridgeHistoricoService.cs:95-193`), chama `/historico?inicio&fim`, o mesmo caminho da exportação do CSV;
  - filtra com `>= inicio` e `<= fim` (**fim inclusivo**) e dá erro quando não há pontos;
  - é usado pelo IF (`DadosTreinamentoTagService`) e pelo provider de regime.
- O replay treina por período com o mesmo `PerfilTagService`, sobre uma fonte fixa `[A, B)` (`FixedWindowHistorySource`, `tools/Cp300OfflineReplay/Cp300Replay.cs:1303`). Ali o **fim é exclusivo**.
- O `PerfisIa` tem índice único `(ClienteId, TagName)` (`AppDbContextModelSnapshot.cs:1222`):
  - uma linha por tag, sobrescrita a cada retreino;
  - não guarda o período usado;
  - `DataTreinamento = DateTime.Now`.
- A predição lê o perfil do banco a cada leitura (`PredictionContextLoader.BuscarPerfil`), sem cache. O perfil novo vale a partir da leitura seguinte, tag a tag.
- A detecção usa só 4 campos do perfil: `Media`, `DesvioPadrao`, `VariacaoMinimaRelevante` e `ConfiancaDeadband` (`PredictionDetectionPreparationService.cs:116-125`). Os demais são lidos por telas e serviços auxiliares (`EquipamentoInteligenciaService`, `ProcessoInteligenciaService`, `TagTendenciaController`, `AnaliseRelacionadasService`).
- `GET /api/tags/perfis` **não devolve** `VariacaoMinimaRelevante`, `ConfiancaDeadband`, `DeadbandSugerido` nem a justificativa. **Por isso não serve de backup.**
- `POST /api/dev/reset` apaga todos os `PerfisIa`. Pelo P33, só responde em Development e na própria máquina. É mais um motivo para manter o backup.
- **O período do exemplo (12/11 15:00 a 13/11 15:00) já é o treino limpo da RES3 §4.3** (confirmado no replay):
  - TAG73 = 0 em todo o período, segundo a trava;
  - 1.437 min por tag;
  - uma noite inteira (TAG46 = 380 em 299 min) e todos os estados das bombas;
  - o IQR remove 302 pontos da TAG24 (a madrugada inteira, P01);
  - os perfis candidatos já estão impressos em `dados/p3b_sem.stdout` (linhas `Perfil TAGnn`).

**Q1. Como retreinar com um período escolhido: parâmetro opcional no endpoint, com simulação (é a tarefa 8)**

| Opção | O que reaproveita | Contra |
|---|---|---|
| **(a) Recomendada.** `inicio`/`fim` opcionais em `treinar-perfil`, com simulação | `BuscarHistoricoPorPeriodo`, `TagProfileStatisticsCalculator`, `AtualizarPerfil`; mesmo endpoint de hoje. Serve para qualquer cliente. **É a tarefa 8**, que esta absorve | Muda o código do runtime. A mudança é pequena e fora do caminho da decisão |
| (b) `JanelasTreinamentoTagsIa` + `DadosTreinamentoTagService`, como o IF | Tabela e CRUD (cadastro, consulta, alteração e exclusão) já existem | 12 linhas de configuração no banco. A mesma janela passaria a valer para o IF. Sem janela, volta em silêncio para as 24 h (`UsouFallbackHistoricoRecente`). O período fica escondido na configuração |
| (c) O replay grava o perfil direto no `ia_config.db`, a partir do CSV | Zero mudança no runtime; o perfil gravado é idêntico ao validado | Grava no banco real por fora da API, com a API parada. Depende de CSV exportado e não serve para planta real. A ferramenta passaria a conhecer o banco de produção |

- (c) fica só como plano B, se o Bridge não devolver mais o histórico de 12/11.
- **Desenho de (a):**
  - `TreinarPerfilRequest` ganha os campos opcionais `Inicio`, `Fim` e `Gravar`.
    - **Sem `Inicio`/`Fim`**: o mesmo código e a mesma resposta de hoje; `Gravar` é ignorado.
  - **Com período: simula por padrão.** O endpoint calcula e devolve o perfil, sem `SaveChanges`, e só grava com `Gravar = true`. O caminho novo é seguro por padrão e o antigo não muda.
  - O recorte é `[inicio, fim)`, como no replay: filtrar `< fim` depois de `BuscarHistoricoPorPeriodo`. **Não mudar o método compartilhado**: o regime e o IF dependem do fim inclusivo.
  - Validações, com valores a aprovar (**[17/11] aprovados**, configuráveis por cliente na seção `TreinoPerfil`; `PLANO_PRODUTO.md` §9.2):
    - `fim > inicio` e `fim <= agora`;
    - duração máxima, por exemplo 7 dias, por causa da carga no Bridge (P10);
    - mínimo de pontos, por exemplo ≥ 720, para não repetir o treino de ~3 h de 30/10.
  - A resposta traz:
    - o período e os pontos recebidos, usados e removidos como outliers;
    - **todos** os campos do perfil, inclusive os 4 da detecção;
    - `gravado` (sim ou não);
    - **o perfil anterior completo**, o que torna cada retreino auto-documentado.
  - No `PerfilTagService`, criar um método novo (por exemplo, `TreinarPerfilPorPeriodo(clienteId, tag, inicio, fim, gravar)`) que reaproveita o calculador e o `AtualizarPerfil`. **Não refatorar** o `TreinarPerfil` atual.
  - **Sem trava de TAG73 no runtime:** a TAG73 é o gabarito do simulador e só existe no PK2. A regra é a das tarefas 11 e 12: um rótulo nunca entra no runtime. A limpeza do período é conferida pela trava do replay no CSV do mesmo período, antes de pedir a gravação.
  - **Sem migração agora:** o período não fica no `PerfisIa`; fica na resposta e no registro da execução. Guardar período e versão é trabalho da F1.
- **Chave:** a mudança não precisa de chave de configuração, porque sem os campos novos nada muda. O que muda o comportamento é **gravar** (passo 27.6). Isso já é protegido por `Gravar = true`, pela aprovação e pelo backup.
  - Uma chave de verdade, que trocasse entre o perfil antigo e o novo sem reescrever a linha, exigiria guardar versões de perfil e escolher entre elas na `PredictionContextLoader`. Isso é a F1+F3; fica fora desta tarefa.

**Q2. Validar antes de gravar**
- **Perfil candidato × perfil do banco, campo a campo, por tag** (offline):
  - candidato: `--treino-inicio 2026-11-12T15:00 --treino-fim 2026-11-13T15:00`, já em `p3b_sem.stdout`;
  - banco: a cópia de 13/11 (`dados/inventario_pk2/`);
  - colunas: média, desvio, deadband, confiança, pontos usados, outliers e % de zeros.
- **Replay com o perfil fixo:** opção nova `--perfis <json>` no replay (passo 27.1). Ela substitui o treino pelos perfis do arquivo e não combina com `--treino-*`.
  - Reaproveita o rascunho do inventário (`dados/inventario_pk2/perfil_real_harness_Program.cs.txt`, entrada `perfil_real_entrada.json`), que hoje vive fora do repositório.
  - O mesmo JSON serve de backup (Q3).
- **Execuções** (sem regime, como o PK2 hoje, e com `--historico-causal`, o estado esperado depois da tarefa 25): banco × candidato, nas mesmas janelas.
  - **Fora da amostra** (os perfis nunca são avaliados no período em que foram treinados):
    - presets 1 e 6 e a madrugada de 11/11 (as `e0_*`);
    - preset 3 de 13/11, das 15:00 às 22:59.
    - Em 11/11, o candidato foi treinado com dados *posteriores*. Isso serve para comparar perfis fixos, não para medir o treino em produção.
  - Placar (`placar`, mapa atual): detecções, atraso e **falsos fora das falhas por tag**. Separar os falsos das tags da B-02 (TAG28/30/32) pelo estado da B-02 (ligada ou parada), para testar a hipótese do P32.
  - **Atenção a dois efeitos [hipóteses a medir]:**
    - **TAG24 à noite:** o candidato tira a madrugada pelo IQR (P01). Sem regime, a TAG24 pode alarmar a noite inteira (set-point 380 contra a média diurna). O replay da madrugada decide.
    - **B-02:** um perfil global misturado troca o "alarma com a B-02 ligada" (perfil de 30/10) por "alarma com a B-02 parada" (P02: 7 alarmes no trecho de 12/11). Sem regime, o candidato já deu 211 falsos (7,1 %) em 13/11 15:00–22:59 (RES3 §4.4). Falta medir o perfil do banco no mesmo trecho.
  - **A decisão é por tag:** o endpoint treina uma tag por vez, então é possível retreinar só onde o candidato é melhor (alvo principal: TAG28 e TAG32) e manter as outras.
- **Simulação em produção** (passo 27.5, sessão autorizada com o Bridge):
  - chamar `treinar-perfil` com período e **sem** `Gravar`, para as tags escolhidas;
  - aceite: os pontos recebidos batem com o CSV do mesmo período (1.437 por tag) e a média, o desvio e o deadband batem com `p3b_sem.stdout` (diferença só de arredondamento);
  - se não bater (fuso, buracos, escala), **parar**.
  - Isso prova que o perfil que será gravado é o mesmo validado no replay.

**Q3. Backup e rollback**
- **Backup completo, imediatamente antes de gravar** (passo 27.5, com aprovação de acesso ao banco):
  - cópia do `ia_config.db` com `-wal` e `-shm`, feita com a API parada, como no inventário;
  - a partir da cópia, um JSON com as **linhas inteiras** do `PerfisIa` do PK2 (todas as colunas, inclusive `Id` e `DataTreinamento`), com SHA-256.
  - A cópia de 13/11 serve para a medição offline, mas não para o backup: só vale se ninguém retreinou depois, e isso precisa ser conferido na hora.
  - A resposta do endpoint traz o perfil anterior (Q1). É uma segunda cópia, **não substitui** o backup.
- **Rollback:**
  - um script, gerado do JSON de backup, com `UPDATE PerfisIa SET <todas as colunas> WHERE ClienteId='PK2' AND TagName=…`, só nas tags retreinadas, executado **com a API parada**;
  - **nunca restaurar o arquivo `.db` inteiro**: isso apagaria as anomalias e configurações gravadas depois;
  - conferir os 4 campos da detecção na cópia restaurada (a listagem `GET /perfis` não mostra todos);
  - o código (27.3) volta com a reversão do commit e não afeta os dados.
- **Critério para voltar atrás (a aprovar):** na sessão de observação (27.7), mais falsos por tag-hora que o replay previu, ou alarme contínuo da TAG24 à noite.
- O `dados/` é ignorado pelo git: guardar o backup também fora da máquina de testes.

**Q4. Relação com a referência estável (F1 da `PROPOSTA_BASELINE_ESTAVEL.md`): agora, só o perfil global**
- **Motivos para não fazer por regime agora:**
  - o runtime não tem quem use um perfil treinado por regime: o provider recalcula das 24 h móveis, e a seleção da referência treinada é a F3, que não existe;
  - perfis por regime agora exigiriam migração e versão e ficariam gravados sem uso.
- **Motivos para fazer o global agora:**
  - no PK2 não há regime: o global é **toda** a referência do Z e do EWMA;
  - depois da RC-12, ele é o fallback (174 minutos-tag das bombas na RC-11), e o colapsado de 30/10 é o pior fallback possível com a B-02 ligada.
- **Ficar compatível com a F1:**
  - o método por período desta tarefa **é a parte global da peça A** da proposta;
  - a F1 acrescenta, com o mesmo método e o mesmo período, o perfil por chave de regime numa tabela aditiva;
  - o período escolhido já cobre todos os estados (RES3 §4.3; contagem por chave do `combr` na trava do treino).
  - O "relatório de pontos por regime no treino" exigido no aceite sai do replay (`--regime-combinado`), não do endpoint.
- **Decisão a tomar depois de 27.2:** se, sem regime, **nenhum** dos dois perfis globais for aceitável nas tags da B-02, o retreino delas deve **acompanhar a RC-12**, porque ali o global é só fallback. Nesse caso, não deve vir antes dela.

**Passos (cada um pequeno, reversível e com aprovação própria)**

> **[2026-11-17] Ordem revista. A tabela abaixo foi substituída pela "Ordem revista (17/11)" logo depois dela.** Motivo: na demo do fim do mês, o retreino do PK2 será feito ao vivo pela tela do IAFront, e a 27.3 passa a fazer parte dessa tela (tarefa 37, `Docs/PLANO_PRODUTO.md` §3).

| Passo | O que | Muda a decisão? | Aceite |
|---|---|---|---|
| 27.0 | Este plano (só documentação) | Não | Feito em 16/11 |
| 27.1 | Replay: `--perfis <json>` (traz o rascunho do inventário para o repositório). Só ferramenta | Não. **Sem a opção, a saída é idêntica, byte a byte** | `Compare-Replay.ps1` com 0 diferenças; golden intacto; com o JSON do banco, reproduzir a INV §4.3 (média 32,2, máx. 53,0, 0 alarmes nas 50 leituras) |
| 27.2 | Medição offline: perfil do banco × candidato (Q2) | Não | Tabela por tag + placar nas janelas fora da amostra; **decisão da responsável: quais tags retreinar** |
| 27.3 | Código: período e simulação no endpoint (Q1). Absorve a tarefa 8 | Não: sem os campos novos, igual a hoje; com período, só simula por padrão | Testes offline com `IHistoricoService` falso: sem período, chamada e resposta iguais; com período, só `[inicio, fim)`, sem gravar se `Gravar` não vier, gravando com `Gravar = true` e devolvendo o perfil anterior; validações. Suíte completa e `Compare-Replay.ps1` com 0 diferenças |
| 27.4 | (Opcional) O replay por período passa a chamar o mesmo método novo, para o replay e a produção usarem o mesmo código | Não | `Compare-Replay.ps1` e golden com 0 diferenças |
| 27.5 | Sessão autorizada: backup (Q3) e simulação no Bridge | Não | Pontos e estatísticas iguais ao candidato offline; backup com SHA-256 |
| 27.6 | **Gravar** (`Gravar = true`) só nas tags aprovadas; anotar a hora de cada uma | **Sim** | Aprovação explícita; `PerfisIa` conferido; hora registrada (num ciclo do monitor podem conviver perfis antigos e novos por alguns minutos) |
| 27.7 | Observação com o simulador, com a chave `HistoricoCausal` ligada (tarefa 25) | — | Falsos e notas compatíveis com o replay do 27.2; senão, rollback (Q3) |

**Ordem revista (2026-11-17; só planejada, nada aprovado).** Detalhe em `Docs/PLANO_PRODUTO.md` §3.

| Passo | O que | Muda a decisão? | Depende de | Aceite |
|---|---|---|---|---|
| 27.0 | Plano | Não | — | Feito em 16/11 |
| 27.1 | Replay `--perfis <json>` (igual à tabela anterior) | Não | — | Igual à tabela anterior |
| 27.2 | Medição offline banco × candidato. **Decide quais tags e qual período serão escolhidos ao vivo na demo** | Não | 27.1 | Igual à tabela anterior |
| 27.3a | API: Q1 (período, `[inicio, fim)`, simulação por padrão, validações) + resposta com o perfil atual **e** o candidato completos, a série do período para o gráfico, **avisos sobre o período** (PLANO_PRODUTO §3.2; ~~limites propostos, a aprovar~~ **aprovados em 17/11**, seção `TreinoPerfil`) e `simulacaoId` (**validade de 15 min**; contrato no PLANO_PRODUTO §9.2). **Decidido em 17/11:** com período, gravar usa exatamente o perfil simulado, exige o id e não recalcula (§3.3) | Não: sem os campos novos, igual a hoje | — (**em paralelo com 27.1 e 27.2**) | O aceite anterior da 27.3 (sem o `Gravar = true` que recalculava), mais: avisos nos casos de teste; `409` com id vencido ou com o perfil atual mudado desde a simulação; o perfil gravado é igual, campo a campo, ao simulado |
| 27.3b | API: versões do perfil (**`PerfisVersoesIa`**, entidade `TagPerfilVersaoIa`, tabela aditiva com migration `T37_AddTagPerfilVersao`; nomes decididos em 17/11), cópia da linha antes de gravar na mesma transação (**[17/11] em toda gravação de perfil**: caminho simulado, treino sem período e `retreinar-perfil`, todos pelo mesmo lock; ver tarefa 37, "D3"), "voltar ao anterior" reversível, `GET` do perfil completo de uma tag (com cliente): `GET /api/tags/perfis/{clienteId}/{tagName}` e `POST …/restaurar-anterior` | Não: a predição continua lendo só `PerfisIa` | 27.3a; migration aplicada com backup (padrão da 35.1) e conferida (padrão da 35.2) | Gravar cria a versão; voltar deixa `PerfisIa` igual à versão em todas as colunas; voltar duas vezes volta ao estado original; `PredictionContextLoader` intocada |
| 27.3c | IAFront: tela "Configuração → Treino do perfil" (escolher o período por tag, simular, prévia atual × novo, avisos, gravar, voltar) | Não: a tela só chama a API | 27.3a, 27.3b; 37-D1 | Fluxo completo contra a API com fakes (Bridge falso da tarefa 22) |
| 27.4 | (Opcional, **depois da demo**) o replay usa o mesmo método | Não | 27.3a | Igual à tabela anterior |
| 27.5 | **Ensaio autorizado** com o Bridge: backup Q3; simular pela tela o período escolhido; gravar e voltar numa tag de ensaio | Sim, por minutos, numa tag de ensaio, com volta no mesmo ensaio | 27.2, 27.3c, aprovação | 1.437 pontos por tag e estatísticas iguais às do `p3b_sem.stdout`; avisos iguais aos esperados (PLANO_PRODUTO §3.2: outliers na TAG24, mudança grande em TAG24/27/28/30/31/32, nenhum bloqueio); depois do "voltar", `PerfisIa` igual ao backup |
| 27.6 | **Demo: gravar ao vivo pela tela** só as tags aprovadas na 27.2; anotar a hora | **Sim** | 27.5, aprovação explícita | Igual à tabela anterior |
| 27.7 | Observação; se preciso, **voltar pela tela** (o script Q3 fica de reserva) | — | 25 | Igual à tabela anterior |

- **[2026-11-17] 27.3a dividida em D2a (✅ feito: período, simulação e bloqueios) e D2b (`simulacaoId`, gravação, avisos, série e limites por cliente).** Detalhe na tarefa 37, "D2a".
- **[2026-11-17] D2b dividido em D2b-1 (`simulacaoId`, gravação, `409`, Bridge sem pontos) e D2b-2 (avisos, série, limites por cliente). Ordem: D2b-1 → 27.3b (D3) → D2b-2.** `gravar: true` não é usado contra o banco real antes da 27.3b aplicada. Detalhe na tarefa 37, "D2b".
- **Q3 continua obrigatório:** o "voltar" pela tela **não substitui** o backup completo antes da demo.
- **Risco de demo:** o Bridge precisa ainda devolver o histórico de 12–13/11. A 27.5 confirma; plano B na 27.2.

- **Depende de:**
  - 25, para medir o efeito na IA real (27.7);
  - 8, que esta tarefa absorve no 27.3.
  - 27.1 e 27.2 podem ser feitos sem o Bridge, sem a API e sem a 25.
- **Continua valendo:** P01 (IQR na TAG24) e P02 (reserva parada) não se resolvem com o retreino; ver as tarefas 9, 12 e 24.

#### 27.1 e 27.2 — plano e decisões (aprovados pela responsável em 2026-11-18)
- **Achados que mudaram o desenho [arquivo/código]:**
  - no `PerfisIa` (e no JSON Q3), o `TagName` é `PK2.TAG22`; no `dados/cp300_09a13nov.csv`, é `TAG22` (com `ClienteId = PK2`);
  - o Q3 tem o formato `{origem, tabela, clienteId, colunas, linhas[]}`, com as 20 colunas; as datas vêm como texto do SQLite e os `bool` como 0/1;
  - a regra P21 já está no subcomando `placar`; falta só comparar dois placares;
  - o mapa do placar não tem tag de estado das bombas.
- **Decisões:**
  1. **Formato único:** o do Q3 (o mesmo do `tools/D3c/d3c_ler_copia.py`); o candidato sai no mesmo formato.
  2. **Nomes:** na leitura, aceita `PK2.TAG22` e `TAG22` (retira o prefixo `<cliente>.`, sem diferenciar maiúsculas); o candidato é gravado como no banco (`PK2.TAG22`).
  3. **Tag de `--tags` sem perfil no JSON:** erro (código 2). Sem `--tags`, só as tags que estão no JSON e no CSV; as outras aparecem como `Ignorada: sem perfil`.
  4. **Campos obrigatórios:** `TagName` e os 4 da detecção (`Media`, `DesvioPadrao`, `VariacaoMinimaRelevante`, `ConfiancaDeadband`), finitos. As outras colunas são carregadas se vierem; `Id` é ignorado; coluna desconhecida é recusada.
  5. **Candidato com bloqueio:** o JSON é gravado sem essa tag, o bloqueio vai para o relatório, e a saída é código 1.
  6. **Período candidato:** só **12/11 15:00 a 13/11 15:00** por enquanto. **Pendente:** confirmar quanto tempo de histórico o PSi4 guarda; na demo, esse período precisa estar disponível no Bridge (liga-se ao risco de demo acima e à 27.5).
  7. **Configuração:** sem regime e com `--historico-causal`.
  8. **B-02:** falsos de TAG28/30/32 contados por valor da **TAG43** (contagem por valor, sem definir "parada").
  9. **Regra para aceitar o candidato numa tag:** nenhum evento detectado pelo banco é perdido; atraso no máximo **2 min** maior; falsos fora no máximo **10 % acima** do banco; **TAG24 na madrugada sem piorar**.
  10. O rascunho do inventário não vem para o repositório: o `--perfis` cobre o uso dele; fica em `dados/inventario_pk2/` como registro.
  11. Orquestração da 27.2 num script (`Medir-Perfis.ps1`).
  12. **Commits:** (1) `--perfis` + `simular-perfis`; (2) `placar-comparar` + script; depois a execução da 27.2, com a tabela registrada aqui. O Q3 é copiado para `dados/27_2/` conferindo o hash; as rodadas nunca leem nem escrevem na pasta do backup.
- **27.1 (`--perfis <json>`):** substitui **só o treino**: as linhas do JSON entram no `PerfisIa` em memória em vez do `TreinarPerfil`; a detecção, o histórico móvel, o regime e as colunas da saída não mudam. Não combina com `--treino-*`; exige `--inicio`. Recusas (código 2, nada gravado): cliente diferente do CSV, tag repetida, rótulo TAG60–TAG81, campo da detecção ausente ou não finito, coluna desconhecida, tag pedida sem perfil.
- **`simular-perfis`:** `PerfilTagService.SimularPerfilPorPeriodo` sem mudança, com o histórico do CSV (`[inicio, fim)`), `agora = fim` e os limites padrão de `TreinoPerfil`; trava da TAG73 no período; `--perfis-atuais <q3>` carrega o perfil do banco antes, para os avisos contra ele (prévia offline da 27.5). Saída: JSON no formato Q3 (`DataTreinamento = fim`, sem `simulacaoId`) e um relatório `.avisos.md`.
- **27.2:** 4 janelas fora da amostra (preset 1, madrugada de 11/11, preset 6, preset 3 de 13/11 15:00–22:59) × {banco, candidato}; `placar-comparar` (reaproveita `Cp300Placar.Calcular`) por tag e por evento, por janela e somado, com a contagem por valor da TAG43; confirmação final com o JSON misto (as tags aceitas do candidato e as outras do banco).
- **Aceite do 27.1:** `Compare-Replay.ps1` normal e com `-HistoricoCausal` com 0 diferenças; golden intacto; suíte completa (base 1459) mais os testes novos; teste de ponta a ponta (`simular-perfis` → `--perfis` igual, byte a byte, ao `--treino-inicio/--treino-fim` no mesmo período); INV §4.3 com o Q3 (antes, conferir que os 4 campos do Q3 são iguais aos do `perfil_real_entrada.json`).

#### 27.1 — `--perfis` e `simular-perfis` (✅ feito em 2026-11-18; commit `1ca4a0a`)
- **O que faz [código]:** como no plano acima (decisões 1 a 5). Detalhe de uso no `tools/Cp300OfflineReplay/README.md` §2.5.
  - `--perfis`: um ramo no `ResolveTrainingPeriod` e um `if/else` no bloco do treino de `Cp300Replay.RunAsync`. **O caminho sem a opção ficou o mesmo** (só reindentado dentro do `else`); nenhuma linha de log nova nele.
  - `simular-perfis`: subcomando novo; chama o `PerfilTagService.SimularPerfilPorPeriodo` **sem mudança** (nada em `Services/` foi alterado).
- **Arquivos:**
  - alterados: `tools/Cp300OfflineReplay/Cp300Replay.cs` (`PerfisPath`, `PerfisArquivo`/`PerfisSha256` no resumo, `FiltrarTagsComPerfil`; `SelectTags`, `CountLabelMinutes` e `CheckLabel` de `private` para `internal`, para o subcomando reaproveitar), `Program.cs` (`--perfis`, subcomando `simular-perfis`, `ParseDate` `internal`), `README.md` (§2 e §2.5), `IAApi.Tests/Cp300Replay/Cp300OfflineReplayTests.cs` (só `partial`, para os testes novos reaproveitarem a fixture);
  - novos: `tools/Cp300OfflineReplay/Cp300Perfis.cs` (ler e gravar no formato Q3; `simular-perfis`) e `IAApi.Tests/Cp300Replay/Cp300OfflineReplayPerfisTests.cs`.
  - **Por que um arquivo novo:** não havia leitor de perfis no repositório; o rascunho do inventário fica fora (decisão 10).
- **Testes [teste]:** 31 novos (com os casos de `[Theory]`), offline (arquivos temporários e SQLite em memória).
  - Cobrem: **`simular-perfis` → `--perfis` com saída igual, byte a byte, ao `--treino-inicio/--treino-fim`**; formato Q3 com as 20 colunas substituindo o perfil na detecção; 16 recusas sem gravar a saída; sem `--tags`; trava do treino que não se aplica; trava da TAG73 no `simular-perfis`; bloqueio (JSON sem a tag, relatório); avisos contra os perfis atuais; ida e volta de todas as colunas (carimbo igual); colunas = propriedades de `TagPerfilIa`; nome curto.
  - Mutação (revertida): gravar os `double` arredondados a 4 casas → 2 falhas (ponta a ponta e ida e volta).
  - **Suíte completa: 1490/1490** (1459 + 31). `IAAPI_ATUALIZAR_GOLDEN` vazia; golden sem mudança (os 2 testes golden passam, com a chave desligada e ligada).
  - **`Compare-Replay.ps1`: 0 diferenças em 12 execuções** (`dados/rc2_rodadas/20261118_133532`); **com `-HistoricoCausal`: 0 diferenças em 12** (`dados/rc2_rodadas/20261118_134113`).
- **Conferência com dados observados [arquivo, offline]:** em `dados/27_2/` (fora do git).
  - Q3 copiado do backup do D3c com o mesmo SHA-256 (`D33500D8…F121`); os 4 campos da detecção são iguais aos do `perfil_real_entrada.json` (cópia de 13/11) nas 12 tags.
  - **INV §4.3 reproduzida com `--perfis` e o Q3** (12/11 14:20–14:52, 12 tags, sem regime): nas 50 decisões, **média 32,2, máx. 53,0, mín. 13,9, 0 alarmes**; diferença máxima de nota 0,0005 (arredondamento do CSV do inventário); 0 decisões diferentes.
  - **`simular-perfis` no período aprovado** (12/11 15:00 a 13/11 15:00, `--perfis-atuais` = Q3): 1.437 pontos por tag, 0 bloqueios, TAG73 = 0; **média, desvio, deadband, usados e outliers iguais aos do `dados/p3b_sem.stdout` nas 12 tags**; avisos **iguais aos esperados na 27.5**: `pontos_removidos` só na TAG24 e `mudanca_grande` em TAG24/27/28/30/31/32. Candidato em `dados/27_2/cand_1215_1315.json` (SHA-256 `ACA562E4…C22B`), relatório `cand_1215_1315.avisos.md`. Isso só prepara a 27.2; a medição não foi feita.
- **Não testado:** a linha de comando pelos testes automatizados (os testes chamam a API pública da ferramenta; a linha de comando foi exercitada só nas duas execuções acima).
- A API não foi subida, o Bridge não foi chamado e o `ia_config.db` não foi aberto.
- **Impacto na detecção:** nenhum; só ferramenta offline.
- **Rollback:** reverter o commit. Não há migration nem dados.
- **[18/11] Commit `1ca4a0a`** (aprovado pela responsável).

#### 27.2 (ferramentas) — `placar-comparar` e `Medir-Perfis.ps1` (✅ feito em 2026-11-18; commit `883f0fe`; `-ArgsReplay` no commit `50d5556`; medições em "27.2 — medição")
- **O que faz [código]:** como no plano (decisões 7 a 9, 11 e 12). Uso no `tools/Cp300OfflineReplay/README.md` §6.3 e §6.4.
  - `placar-comparar`: roda o `Cp300Placar.Calcular` uma vez por rodada (janela × conjunto), recusa rodadas não comparáveis (tags, trecho, eventos ou minutos avaliados diferentes) e aplica a regra da decisão 9 **por tag, somando as janelas**. A detecção da tag é o início da primeira sequência de ≥ 3 min dela no evento (uma tag excluída pela janela de 20 min antes não detecta). Separa os falsos de TAG28/30/32 pelo valor da TAG43 (alinhamento de 2 min, o do relatório de regime).
  - `Medir-Perfis.ps1`: `simular-perfis` → replays (`--perfis`, sem regime, `--historico-causal`) → `placar-comparar`, com `manifesto.json`. Confere antes de rodar (código 2, nenhuma pasta): arquivos, SHA-256 do Q3, nomes, datas e **período candidato fora das janelas**. `-SoPlanejar` só mostra os comandos.
  - **Placar:** ganhou `DeteccaoPorTag` (evento) e `MinutosFalsosFora` (tag), só informativos. **As saídas do `placar` não mudaram:** 15 arquivos de 3 replays reais (`preset1_sem`, `preset6_rec`, `madrugada_sem`) iguais, byte a byte, aos do código anterior (o stdout, menos a linha `Saida:`).
- **Arquivos:**
  - alterados: `tools/Cp300OfflineReplay/Cp300Placar.cs` (as duas propriedades), `Program.cs` (subcomando `placar-comparar`), `README.md` (§6.3 e §6.4), `IAApi.Tests/Cp300Replay/Cp300PlacarTests.cs` (só `partial`, para reaproveitar a fixture);
  - novos: `tools/Cp300OfflineReplay/Cp300PlacarComparacao.cs`, `tools/Cp300OfflineReplay/Medir-Perfis.ps1`, `tools/Cp300OfflineReplay/Medir-Perfis.Tests.ps1`, `IAApi.Tests/Cp300Replay/Cp300PlacarComparacaoTests.cs`.
  - **Por que arquivos novos:** o `placar` compara um replay com o gabarito, não um replay com outro; a comparação reaproveita o cálculo dele em vez de repetir. Não havia script para orquestrar a medição.
- **Testes [teste]:**
  - `Cp300PlacarComparacaoTests` (parte da classe `Cp300PlacarTests`): **20 novos**. Cobrem a detecção por tag e os minutos dos falsos no placar; detecção perdida; atraso de +2 min aceito e +3 recusado; ganho só informado; falsos +10 % aceitos, acima recusados, base 0 com 1 a mais recusada; soma das janelas com a regra da noite só na janela da noite; falsos por valor da tag de estado com `sem_estado`; 8 recusas de uso; rodadas não comparáveis; leitura de `--rodada` com caminho `C:\...`; os 5 arquivos de saída.
  - Mutações (revertidas): atraso `>` → `>=` → 1 falha; limite de falsos sem a margem de 10 % → 1 falha. (A troca `<=` → `<` no limite não muda nada por causa da tolerância de `1e-9` da comparação: mutação equivalente.)
  - **Suíte completa: 1510/1510** (1490 + 20). `IAAPI_ATUALIZAR_GOLDEN` vazia.
  - **`Compare-Replay.ps1`: 0 diferenças em 12** (`dados/rc2_rodadas/20261118_140520`); **com `-HistoricoCausal`: 0 diferenças em 12** (`dados/rc2_rodadas/20261118_141019`).
  - **`Medir-Perfis.Tests.ps1`: 41 de 41.** Sintaxe; `-SoPlanejar` (comandos, sem pasta); 9 recusas com código 2 sem pasta; uma execução de verdade sobre CSV e perfis sintéticos (6 passos, manifesto, relatórios). Na 1ª rodada, a execução pegou um defeito do script: o `ConvertTo-Json` do Windows PowerShell 5.1 falhava com `[ordered]` dentro de uma `List` ao gravar o manifesto; trocado por `[pscustomobject]`.
- **Não testado:** a medição da 27.2 com os dados reais (próximo passo, com aprovação); a linha de comando do `placar-comparar` só pelo script de teste (os testes C# chamam a classe).
- A API não foi subida, o Bridge não foi chamado e o `ia_config.db` não foi aberto.
- **Impacto na detecção:** nenhum; só ferramenta offline.
- **Rollback:** reverter o commit. Não há migration nem dados.

#### 27.2 — medição: perfil do banco × candidato, sem regime e com a `combr` (✅ medida em 2026-11-18)
- **Como foi medido [replay, offline]:** `Medir-Perfis.ps1`, sem API e sem Bridge.
  - Entrada `dados/cp300_09a13nov.csv` (SHA-256 `2E9843E1…DC3EC`); banco = Q3 do D3c (`D33500D8…F121`); candidato `cand1215` = 12/11 15:00 a 13/11 15:00, gerado pelo `simular-perfis` (`ACA562E4…C22B`, o mesmo nas duas medições).
  - 4 janelas fora da amostra: preset 1 (11/11 12:55–14:25), madrugada (11/11 00:00–05:30), preset 6 (11/11 15:06–17:40) e preset 3 (13/11 15:00–22:59); TAG22 a TAG33; `--historico-causal`; regra P21 do placar (N = 20 min, D = 3 min); regra da decisão 9.
  - **Sem regime:** `dados/27_2/medicao_20261118_141834/` (commit `883f0fe`).
  - **Com a `combr`** (a configuração da RES3 §4: 3 componentes nas bombas, TAG26 ← TAG45, TAG24 ← TAG46, mapas de §6.2) e `--permitir-falha-no-treino`, necessário só no preset 6, cuja janela móvel de 24 h tem 12 min da obstrução do preset 1: `dados/27_2/medicao_20261118_143225_combr/` (commit `50d5556`, sem alterações locais).
- **Regra da decisão 9, por tag (falsos fora somando as 4 janelas, banco → candidato):** nenhuma tag perdeu detecção nem atrasou mais de 2 min nas duas medições.

  | Tag | Sem regime | Resultado | Com a `combr` | Resultado |
  |---|---|---|---|---|
  | TAG22 | 2 → 5 (+150 %) | recusada (falsos) | 2 → 5 (+150 %) | recusada (falsos) |
  | TAG23 | 24 → 38 (+58 %) | recusada (falsos) | 24 → 38 (+58 %) | recusada (falsos) |
  | TAG24 | 297 → 301 (+1,3 %) | recusada (madrugada 296 → 300) | 2 → 2 | aceita (madrugada 1 → 1) |
  | TAG25 | 0 → 0 | aceita | 0 → 0 | aceita |
  | TAG26 | 254 → 252 | aceita | 55 → 55 | aceita |
  | TAG27 | 288 → 277 | aceita | 15 → 12 (−20 %) | aceita |
  | TAG28 | 105 → 92 | aceita | 3 → 3 | aceita |
  | TAG29 | 362 → 265 | aceita | 5 → 2 (−60 %) | aceita |
  | TAG30 | 57 → 129 (+126 %) | recusada (falsos) | 2 → 2 | aceita |
  | TAG31 | 309 → 298 | aceita | 17 → 14 (−18 %) | aceita |
  | TAG32 | 137 → 171 (+25 %) | recusada (falsos) | 3 → 3 | aceita |
  | TAG33 | 1 → 0 | aceita | 1 → 0 | aceita |

  - Nenhuma tag foi recusada só por ter 0 falsos no banco.
- **Totais das 4 janelas:**

  | | Sem regime: banco | Sem regime: candidato | `combr`: banco | `combr`: candidato |
  |---|---|---|---|---|
  | Eventos detectados (de 11) | 4 | 4 | 6 | 6 |
  | Atraso médio dos detectados | 7,25 min | 7,0 min | 6,2 min | 6,2 min |
  | Falsos fora: preset 1 | 55 | 168 | 24 | 24 |
  | Falsos fora: madrugada | 1.314 | 1.396 | 56 | 62 |
  | Falsos fora: preset 6 | 22 | 53 | 13 | 13 |
  | Falsos fora: preset 3 | 445 | 211 | 36 | 37 |
  | **Falsos fora: total** | **1.836** | **1.828** | **129** | **136** |
  | Coincidências | 659 | 512 | 156 | 176 |

  - **Detectados sem regime** (os mesmos com os dois perfis): desbalanceamento (TAG29, +4), ruído (TAG27, +9/+8), intermitente (TAG22, +16), saturação (TAG23, +0).
  - **Detectados com a `combr`** (os mesmos com os dois perfis): desbalanceamento (TAG29, +7), sensor congelado (TAG32, +14), intermitente (TAG22, +16), ganho (TAG27 + TAG28, +0), circuito aberto (TAG29, +0), saturação (TAG23, +0). O ruído (22) sai, como na RES3 §4, e entram o congelado, o ganho e o circuito aberto.
  - **Não detectados com a `combr`:** obstrução (preset 1), lubrificação (preset 6), drift, ruído e sem atualização (preset 3).
- **Madrugada (331 min por tag, sem falhas):**
  - TAG24: sem regime 296 (banco) e 300 (candidato); com a `combr` 1 e 1.
  - **B-02 sem regime, falsos por valor da TAG43:** banco TAG28 9 com TAG43 = 0 e 21 com TAG43 = 2, TAG30 3 e 1, TAG32 16 e 24; candidato **TAG28 45, TAG30 45 e TAG32 87, todos com TAG43 = 0**. Somando as janelas: banco 25/80, 14/43, 38/99 (TAG43 = 0 / 2); candidato 88/4, 121/8, 169/2.
  - **B-02 com a `combr`:** 0 falsos na madrugada com os dois perfis. Somando as janelas, iguais nos dois: TAG28 3 (TAG43 = 2), TAG30 1 (= 2) e 1 (= 3), TAG32 3 (= 2).
  - **Falsos da madrugada com a `combr`, por tag (banco → candidato):** TAG22 0 → 1, TAG23 20 → 34, TAG24 1 → 1, TAG26 5 → 5, TAG27 12 → 9, TAG29 4 → 1, TAG31 14 → 11.
- **Leitura [inferência a partir dos números]:** sem regime, cada perfil global aprendeu um estado da B-02 e alarma no outro: o do banco (30/10, B-02 parada no treino) alarma com a B-02 ligada (TAG43 = 2); o candidato (dia inteiro, B-02 ligada na maior parte) alarma com ela parada (TAG43 = 0). Com o regime combinado, a referência das bombas vem do estado, e o perfil global só serve de reserva; por isso as diferenças entre os dois perfis caem nas tags de bomba. TAG22, TAG23, TAG25 e TAG33 não têm regime e dão os mesmos números nas duas medições.
- **Conclusões (responsável, 18/11):**
  1. O regime combinado reduz os falsos de ~1.830 para ~130 e sobe as detecções de 4 para 6 de 11.
  2. Com regime, o retreino faz diferença em poucas tags. ~~**Para a demo: retreinar TAG29 e TAG27 (TAG31 opcional); não retreinar TAG22 e TAG23.**~~ As outras tags ficam com o perfil atual.
     - **[23/11, decisão da responsável] Para a demo: retreinar só a TAG29.** A TAG27 foi recusada no preset 2 de 18/11, com o histórico curto (`PLANO_REGIME_COMBINADO.md` §8.6).
- **Pendências:**
  - **TAG23** com falsos de madrugada: 20 com o banco e 34 com o candidato, com a `combr`. A TAG23 não tem regime, então o perfil global é toda a referência dela;
  - **TAG26** com 55 falsos com a `combr` (regime de 1 componente, TAG45), iguais com os dois perfis;
  - **os 5 eventos não detectados** com a `combr`: obstrução, lubrificação, drift, ruído e sem atualização. Ligados à **tarefa 33** (qualidade do sinal; o congelado/sem atualização é a 33.C) e aos limites do método univariado (P06, P41);
  - **tempo de histórico do PSi4** (decisão 6): na demo, o período de 12/11 15:00 a 13/11 15:00 precisa estar disponível no Bridge.
- **Muda a decisão?** Não: só medição offline. O que muda a decisão é gravar o perfil das tags escolhidas (27.5 e 27.6) e ativar o regime (RC-12).

### 28. (LiveMonitor, demo) Toda nota exibida na escala 0–100, ao lado do limiar na mesma escala (P30)
*Planejada em 2026-11-13; **não implementada, exige aprovação**. Liga-se ao P30 (pendência da tarefa 26) e à demo (mesma regra das tarefas 17–20: não muda decisão, pesos, limiares nem contratos HTTP).*

- **Problema** (confirmado no código; não visto na tela):
  - O mesmo campo `Decision.score` chega em duas escalas, conforme a fonte:

    | Fonte | Onde entra | Valor | Escala |
    |---|---|---|---|
    | Persistida (`GET /api/anomalias`) | `src/domain.ts:16`, `parseDecisions` | `score` = `AnomaliaDetectada.Score` = nota ÷ 20 | **0–5** |
    | Diagnóstico (Intelligence Lab) | `src/domain.ts:45-46`, `fromDiagnostic` | `ensemble.normalizedScore` e `ensemble.threshold` | **0–100** |

  - Telas afetadas:
    - `TagCard.tsx:59`: cartão da tag. Mostra "Score · persistido" (0–5) ou "Score normalizado · ensemble" (0–100) **ao lado de "Threshold · ensemble"**. Nas decisões persistidas, o threshold aparece "—", porque a API pública não o informa.
    - `TagCard.tsx:80`: tabela de decisões, coluna "Score persistido".
    - `App.tsx:94-95`: exportação CSV, coluna `score`, com as duas escalas misturadas no mesmo arquivo (a coluna `fonte` diz qual é qual).
  - Na demo, um "2,1" perto de um limiar 60 sugere "muito longe de alarmar", quando a nota real é 42.
- **Fatos do backend que o plano usa** (confirmados no código):
  - `Services/AnomalyDetection/EnsembleDetectionService.cs:406-410`: `Score = scoreFinalNormalizado / 20.0`, `ScoreNormalizado = scoreFinalNormalizado`. Nas saídas antecipadas (entrada inválida, detectores bloqueados), `Score = 0`.
  - `PredictionService` grava `resultadoDetector.Score`; `AnomaliaHistoricoService.Registrar` é o único que cria `AnomaliaDetectada`.
  - O `/ 20.0` existe desde o primeiro commit do arquivo (`76852f9`, 28/07/2026), então todas as linhas persistidas estão na mesma escala. Os dados batem: as 131 anomalias do PK2 têm 3,0–3,73.
  - Diagnóstico (`PredictionDiagnosticCapture.cs:330-341`): `originalScore` = `Score` (÷ 20), `normalizedScore` = `ScoreNormalizado` (0–100) e `threshold` = métrica `limiteEnsemble`. O `EnsembleThreshold` é validado em (0, 100] (`AnomalyDetectionOptionsValidators.cs:20`; 60 no `appsettings.json`).
  - As notas por detector (`detectors[].normalizedScore`) também são 0–100.
- **Onde converter: no domínio (`src/domain.ts`)**, reaproveitando as duas funções que já são a única porta de entrada de cada fonte.
  - **Não no proxy** (`server/proxy.ts`): hoje ele só repassa e filtra o cliente (`proxy.ts:78-80`), e `proxy.test.ts` cobre isso. Converter ali mudaria o JSON que o navegador recebe em relação à API e misturaria responsabilidades.
  - **Não no componente:** a conversão ficaria espalhada em três lugares (cartão, tabela, CSV), sem teste. O projeto não tem testes de componente (não há Testing Library nem jsdom), e criá-los exige instalar dependência.
- **Proposta (pequena e reversível):**
  1. `src/domain.ts`: criar a constante `PERSISTED_SCORE_FACTOR = 20`, com comentário apontando `EnsembleDetectionService.cs:406-410` e o P30.
     - Em `parseDecisions`: `score = x.score × 20` (0–100) e um campo novo `storedScore = x.score`, o valor cru, só para auditoria e CSV.
     - Score ausente ou não finito continua `undefined`, **nunca 0**, para não inventar nota.
  2. `fromDiagnostic` continua usando `normalizedScore` e `threshold` sem conversão. Ela passa a guardar também `storedScore = ensemble.originalScore`.
     - **Conferência em tempo de execução:** se `|originalScore × 20 − normalizedScore| > 0,01`, marca a decisão (`scaleMismatch`). O cartão mostra um aviso discreto em vez de esconder a diferença.
     - Isso protege contra uma mudança futura do fator no backend, e o próprio diagnóstico vira a evidência de que o fator vale.
  3. `src/types.ts`: em `Decision`, deixar documentado que `score` e `threshold` estão em 0–100. Acrescentar `storedScore?` e `scaleMismatch?`.
  4. `src/TagCard.tsx`, só textos (os valores já chegam convertidos):
     - cartão: "Nota do ensemble (0–100)" e "Limiar do ensemble (0–100)", com uma linha "fonte: persistida / diagnóstico";
     - tabela: cabeçalho "Nota (0–100)".
     - **Limiar das decisões persistidas:** continua "—", com o texto "não informado por esta fonte". O monitor não inventa o 60. O limiar só aparece quando a fonte o devolve, e aí já está em 0–100.
     - **Não mexer** no bloco *shadow* multivariado (`TagCard.tsx:72`): é outra métrica, com limiar próprio, e já está rotulado como shadow.
  5. Exportação CSV: tirar a montagem das linhas de `App.tsx` para uma função pura em `domain.ts` (por exemplo, `decisionCsvRows`), para poder testar.
     - A coluna `score` vira `nota_0_100`, e entra `score_api_0_5` com o valor cru (vazio quando não houver).
     - **Isso muda o cabeçalho do CSV do monitor.** Não há leitor conhecido no repositório: o placar lê a exportação de `tools/Cp300Export`, não esta.
  6. `README.md` do LiveMonitor: uma linha em "Estados e correlação" e outra em "Limitações conhecidas" sobre a escala, apontando o P30.
- **Testes** (linha de base em 13/11: `npx vitest run`, 28 de 28 aprovados em 4 arquivos, todos offline; o `fetch` é simulado):

  | Arquivo | Situação | Mudança |
  |---|---|---|
  | `tests/domain.test.ts` (14) | **mudar 2** | "decisão persistida sem timestamp…" (`score: 0`) passa a verificar `score` 0 **e** `storedScore` 0. "usa a decisão final…" tem valores irreais (`normalizedScore: 0.9, threshold: 0.5`) e passa a usar valores do backend (`originalScore: 2.7, normalizedScore: 54, threshold: 60`) |
  | `tests/domain.test.ts` | **criar ~5** | (a) persistida 2,1 → 42 e 3,0 → 60, com `storedScore` preservado; (b) `score` nulo, NaN ou texto → `undefined`, não 0; (c) diagnóstico não é multiplicado (54 continua 54, limiar 60); (d) **a mesma leitura pelas duas fontes dá a mesma nota** (persistida 2,1 ≡ diagnóstico 42); (e) `scaleMismatch` só quando `originalScore × 20` diverge de `normalizedScore` |
  | `tests/domain.test.ts` ou novo `tests/csv.test.ts` | **criar 1–2** | cabeçalho com `nota_0_100` e `score_api_0_5`; linha persistida e linha de diagnóstico na mesma escala |
  | `tests/proxy.test.ts` (7) | **manter**; opcional +1 | Garantir que o proxy repassa `score` sem alterar (já implícito em "transmite apenas GET, filtra cliente…") |
  | `tests/polling.test.ts` (2), `tests/testRuns.test.ts` (5) | manter | Não usam `score` |
  | Componentes | não criar | Sem infraestrutura de teste de componente; os textos do `TagCard` são conferidos no `npm run build` (o `tsc` checa os tipos) e na tela |

- **Arquivos:** `tools/IAApi.LiveMonitor/src/domain.ts`, `src/types.ts`, `src/TagCard.tsx`, `src/App.tsx`, `tests/domain.test.ts` (e talvez `tests/csv.test.ts`), `README.md`. **Não toca** em `server/proxy.ts`, na IAApi, no `appsettings.json` nem na exportação `tools/Cp300Export`.
- **Atenção, patch pendente:** `IAApi_LiveMonitor_clareza_cenario1.patch` (raiz, não versionado) mexe em `App.tsx`, `TagCard.tsx`, `domain.ts`, `types.ts` e `tests/domain.test.ts`. Ele **não está aplicado e não aplica mais** (`git apply --check` falha nos três primeiros); parte dele já parece incorporada (`readingAtBasis`). Ele não muda a escala da nota. Decidir antes se ele será descartado ou refeito, para não implementar a 28 em cima de um conflito. **Atualização de 2026-11-16 (tarefa 21.1):** o patch está **inteiramente incorporado**. Ele só falhava no reverso porque o `sessoes_de_teste` foi aplicado por cima. A recomendação é descartá-lo, e a 28 não tem conflito com ele.
- **Risco:** baixo. É uma ferramenta local de leitura e não muda decisão, contrato nem dado gravado. O risco residual é o backend mudar o fator 20 no futuro; a conferência do item 2 e o teste (d) cobrem isso.
- **Esforço:** **P**, cerca de 2 a 3 h com os testes (~40–60 linhas de código e ~60 de teste).
- **Aceite:**
  - `npx vitest run` com 28 + os novos, todos passando; `npm run build` (com `tsc --noEmit`) sem erro;
  - na tela, com autorização para subir o monitor ligado à IAApi local: uma decisão persistida e o diagnóstico da mesma leitura mostram a **mesma nota 0–100**; nenhuma nota aparece em 0–5 perto do limiar 60;
  - no CSV exportado, `nota_0_100` coerente entre as fontes.
- **Rollback:** reverter o commit. Não há migração, dado nem configuração a desfazer.
- **Depende de:** nada no backend. Para a demo, vem depois das 19 e 20 (sinal de vida), mas é barata o bastante para entrar no mesmo pacote do LiveMonitor.

---

*Item 29 acrescentado em 2026-11-16, por decisão da responsável a partir da tarefa 21.2. Os `B3.23_*` não serão restaurados; o registro de achados é lido pelo git. Tarefa só de leitura. **Fase A concluída em 2026-11-16; fases B e C pendentes.***

### 29. (Conferência, só leitura) Os 30 achados da auditoria B3.23 contra o código atual — **segurança (fase A) = PRIORIDADE ALTA: antes de qualquer demo para fora da equipe**
- **Andamento:** 🟡 **fase A (segurança) ✅ concluída em 16/11; fases B e C ⏳ pendentes.**
  - **Resumo da fase A:** os 8 achados **continuam presentes** (o B323-23 em parte). Viraram **P33 a P40** no `PROBLEMAS_ENCONTRADOS.md`, cada um com a correção mínima proposta e o esforço. **Antes de qualquer demo para fora da equipe, tratar pelo menos P33 (`/api/dev/reset`) e P34 (sem autenticação)**; a mitigação de P34 para a demo é manter a API só em `localhost` (esforço P). **Atualização:** P33 corrigido, P34 mitigado e P39 corrigido em parte pela **tarefa 30** (16/11, sem commit). ~~P35 a P38~~, P40 e o resto de P34/P39 continuam abertos. **Atualização:** P35 a P38 corrigidos pela **tarefa 31** (16/11, sem commit).
  - **Como foi feito:** leitura do código no HEAD `05c64c3`; a API não foi iniciada e nenhum endpoint foi chamado. Para o B323-23, a responsável **autorizou** `dotnet list package --vulnerable --include-transitive` (13 projetos) e `npm audit` no LiveMonitor; ambos só consultam, nada foi instalado nem alterado.

  | Achado | Situação | Evidência (HEAD `05c64c3`) | Nível | Destino |
  |---|---|---|---|---|
  | B323-01 | **Ainda presente** | `Controllers/DevController.cs:14-35`; `Program.cs:44` (sem condição de ambiente) | Confirmado no código | **P33** |
  | B323-02 | **Ainda presente** | `Program.cs:7-44` sem autenticação; ex.: `AnomaliaController.cs:81-86`, `EquipamentoController.cs:51-61`, `MotivosIAController.cs:67-100`. Só o Intelligence Lab tem guarda (`IntelligenceLabLocalReadAccess.cs:35-58`) | Confirmado no código | **P34** |
  | B323-03 | **Ainda presente** | `Controllers/TagRelacoesController.cs:23-43` | Confirmado no código | **P35** |
  | B323-04 | **Ainda presente** | `Controllers/EquipamentoController.cs:72-73`, `:103` | Confirmado no código | **P36** |
  | B323-05 | **Ainda presente** | `Controllers/ProcessoEquipamentoController.cs:24-44` | Confirmado no código | **P37** |
  | B323-06 | **Ainda presente** | `Controllers/FeedbackAnomaliaController.cs:34-35` | Confirmado no código | **P38** |
  | B323-17 | **Ainda presente** | `LocalLlmAnomalyInterpretationService.cs:75-82`; `LmStudioLlmProvider.cs:96-101`; `AnomaliaController.cs:33-59` (stack trace na resposta) | Confirmado no código | **P39** |
  | B323-23 | **Ainda presente, em parte** | SQLite 2.1.11 (alta) na API e em 5 projetos; Xml/Pkcs 10.0.0 (alta) só em testes e 2 ferramentas (**na API, corrigido** pela poda do pacote); `tinypool` (crítica) e `vitest` (moderada) só em desenvolvimento no LiveMonitor | Confirmado nas consultas de vulnerabilidade | **P40** |
  | B323-07 a 16, 18 a 22, 24 a 30 | ⏳ fases B e C | — | — | — |
- **Problema:** a auditoria B3.23 (set/2026, 147 testes) registrou 30 achados (B323-01 a B323-30). Os arquivos foram removidos em `15f1ca9`, e vários achados não aparecem em nenhum documento atual. Pela amostra de 16/11 (tarefa 21.2):
  - o B323-07 já foi corrigido;
  - o B323-08 continua presente (`RegimeEvidenceAdapter.cs:186-200`);
  - o B323-01 (`POST /api/dev/reset`, `DevController.cs:14`) parece continuar exposto, a validar.

  Sem a conferência, a demo pode mostrar uma API com falhas de segurança conhecidas, e um defeito de detecção fica sem registro.
- **Fonte:** `git show 15f1ca9^:Docs/B3.23_CODEX_AUDIT_RESULT.md`. A tabela está em §18 ("Findings Register"); o detalhe de cada achado, nas seções 5 a 17. Os links do relatório apontam para outra pasta (`IA MARRARI/IAApi/`) e números de linha antigos: **localizar pelo símbolo**, não pela linha.
- **Ordem obrigatória:**

  | Fase | Achados | Tema (como descrito na B3.23) |
  |---|---|---|
  | **A: segurança (prioridade alta)** | B323-01 | Sem autenticação; `POST /api/dev/reset` global |
  | | B323-02 | Endpoints globais sem autenticação (exposição ou modificação entre clientes) |
  | | B323-03 | `TagRelacoesController` filtra só por `TagName` (leitura de dados de outro cliente) |
  | | B323-04 | Vínculo equipamento ↔ tag não compara clientes |
  | | B323-05 | Processo ↔ equipamento vinculados só por IDs |
  | | B323-06 | Motivo de feedback validado só por ID |
  | | B323-17 | Resposta bruta do LLM, corpo de erro e stack trace devolvidos ou logados (vazamento de dado industrial) |
  | | B323-23 | Dependências com alertas de severidade alta |
  | **B: detecção** | B323-08 | Envelope do Increasing Noise calculado e não usado na supressão do ROC (um spike real pode ser escondido) |
  | **C: demais** | B323-07, 09–16, 18–22, 24–30 | Bug pós-gap (corrigido na amostra; confirmar), persistência e contrato da API, multivariado fora do fluxo, configuração, observabilidade, encoding, código morto. Correspondências já conhecidas: **B323-09 ↔ tarefa 5**, **B323-21 ↔ tarefa 22 (P28)**, **B323-29 ↔ tarefas 6 e 19**, **B323-20 ↔ P31/tarefa 25 (a confirmar)** |

- **Para cada achado, registrar:**
  - **situação:** **ainda presente**, **corrigido**, **não se aplica** (o código mudou de forma que o achado perdeu sentido) ou **inconclusivo** (só por leitura não dá para decidir; dizer o que faltaria);
  - **evidência:** `arquivo:linha` no HEAD conferido, com o commit anotado. No caso de "corrigido", também o teste que cobre a correção, se houver;
  - **nível da evidência:** confirmado no código, confirmado em teste/log ou histórico a validar (regra do `CLAUDE.md`);
  - **destino:**
    - P novo, para os presentes que ainda não têm registro;
    - P ou tarefa existente, quando já houver (citar);
    - nenhum, para corrigidos ou que não se aplicam.
- **Saída:**
  1. Tabela com os 30 achados neste item, ou em `Docs/CONFERENCIA_B323.md` (decidir na aprovação). Essa tabela substitui a lista da B3.23 como referência viva; o relatório antigo fica só no git.
  2. **Cada achado confirmado como presente vira problema no `PROBLEMAS_ENCONTRADOS.md`** (a partir do P33), no formato atual:
     - o que acontece e evidência;
     - impacto;
     - origem (`B323-xx`);
     - "BACKLOG: não há item", até haver proposta aprovada.
  3. Resumo da fase A **antes** de começar a B. Se houver achado de segurança presente, avisar a responsável na hora, sem esperar o fim da tarefa.
- **Restrições:**
  - **só leitura;** nenhum código, configuração ou dependência alterado. Nenhuma correção nesta tarefa; cada uma vira tarefa própria, com aprovação;
  - **não executar nada para provar falha de segurança:** não subir a API, não chamar `/api/dev/reset` nem outros endpoints, não montar requisição entre clientes. A conferência é por leitura do código, do `Program.cs` (pipeline, `MapControllers`, `UseAuthentication`/`UseAuthorization`, condições de ambiente) e da configuração;
  - **B323-23:** `dotnet list package --vulnerable` consulta o nuget.org, ou seja, manda nomes e versões de pacotes para fora, e **exige autorização antes de rodar**. Sem ela, conferir só por leitura dos `.csproj` e do `obj/project.assets.json` e marcar como "inconclusivo: falta consulta de vulnerabilidades";
  - **B323-17:** ao citar trechos de log ou de resposta, não reproduzir dados industriais nem segredos;
  - testes automatizados só se forem comprovadamente offline (regra do `CLAUDE.md`), e só para mostrar que um teste de correção existe e passa.
- **Risco:** baixo (leitura e documento). **Esforço:** M (fase A: P; fase B: P; fase C: M).
- **Aceite:**
  - os 30 achados na tabela, na ordem A → B → C, cada um com situação, `arquivo:linha`, nível da evidência e destino;
  - todo achado presente tem P no `PROBLEMAS_ENCONTRADOS.md` ou aponta para um registro existente;
  - nenhum arquivo de código, configuração ou dependência alterado (`git status` só com `Docs/`).
- **Rollback:** reverter o commit de documentação.
- **Depende de:** nada. **Prioridade:**
  - a **fase A** vem antes de qualquer demo para fora da equipe (tarefas 17–20 e 28);
  - as fases B e C seguem a ordem normal. O B323-08 entra junto com a investigação de detecção (prioridade 2 do `CLAUDE.md`), sem passar à frente da tarefa 25.

### 30. (Segurança, demo) Correções mínimas de P33, P39 e mitigação de P34 — ✅ **CONCLUÍDA (2026-11-16, sem commit)**
- **Origem:** tarefa 29, fase A. **Aprovada pela responsável em 16/11:** P33 (reset só em Development e local, com a mesma proteção do Intelligence Lab); P39 (erro genérico sem stack trace, resposta bruta da LLM só em Debug, erro da LLM só com o código HTTP); P34 (o `Start-IAApiComLog.ps1` recusa endereço que não seja local). Sem mudar nenhuma decisão de anomalia; sem commit.
- **Arquivos alterados:**
  - **P33:** `Controllers/DevController.cs`; `Controllers/LocalDevelopmentRequestGuard.cs` (**novo**); `Controllers/IntelligenceLabLocalReadAccess.cs`.
    - Por que um arquivo novo: é a regra "Development + loopback" **extraída** do `IntelligenceLabLocalReadAccess`, que passa a chamá-la. Não é uma proteção paralela: existe uma só regra, usada pelas duas guardas.
  - **P39:** `Controllers/AnomaliaController.cs`; `Services/AnomalyDetection/Interpretation/LocalLlmAnomalyInterpretationService.cs`; `src/IAApi.Infrastructure/Llm/Providers/LmStudioLlmProvider.cs` e `OllamaLlmProvider.cs`. O Ollama não está registrado na DI, mas tinha o mesmo vazamento; o ajuste evita que ele volte se o provedor for ligado.
  - **P34:** `tools/Start-IAApiComLog.ps1` (função `Test-EnderecoLocal` e checagem como primeira ação).
  - **Testes novos:**
    - `IAApi.Tests/Security/DevControllerResetGuardTests.cs` (8);
    - `IAApi.Tests/Security/SensitiveDataExposureTests.cs` (6);
    - `tools/Start-IAApiComLog.Tests.ps1` (25 verificações). É o primeiro teste de script do repositório, porque não havia infraestrutura para isso (o Pester 3.4 do Windows não é usado). Ele lê o script pela árvore sintática **sem executá-lo**.
- **Efeito na detecção:** nenhum. A interpretação por LLM é chamada depois da decisão final (`PredictionDecisionOrchestrationService.cs:117-147`), e só mudou o que vai para o log e para o corpo de erro HTTP. O replay confirma (abaixo).
- **Mudanças de contrato:**
  - o corpo de erro `400` de `POST /api/anomalias/tag` perdeu o campo `stack`, e `erro` passou a ser uma mensagem fixa. Nada no repositório lia esses campos;
  - `POST /api/dev/reset` responde `404` fora de Development e local.
- **Execução (16/11, tudo offline; a API não foi iniciada e o Bridge não foi acessado):**
  - **Testes relacionados:** `dotnet test --filter` com `IAApi.Tests.Security` e os testes de endpoint do Intelligence Lab: **53 aprovados, 0 falhas**. São 14 novos e 39 do Intelligence Lab, que provam que a guarda extraída não mudou o comportamento.
  - **Script:** `tools/Start-IAApiComLog.Tests.ps1`: **25 de 25**. Na primeira rodada, o teste pegou um defeito: o .NET Framework expande `[::1]` (corrigido comparando como endereço IP). O script real com `-Url http://0.0.0.0:5145` foi recusado sem criar arquivo.
  - **Compare-Replay**, só as 6 execuções originais, sobre `dados/cp300_10a11nov_derivado.csv` (as `rc0_*` ficaram de fora; ver "Pendências"):
    - **0 diferenças em 6 execuções** (CSV e log iguais, referência do commit `d89eb0c`);
    - saídas em `dados/rc2_rodadas/20261116_111201`;
    - a rodada `20261116_111137` não vale: 0 execuções, ver "Pendências".
  - **Suíte completa:** **1024 aprovados, 0 falhas**.
  - Sem avisos de compilação novos nos arquivos alterados. Continuam os avisos NU1902/NU1903 de pacotes (P40).
- **Ficou de fora** (registrado em P34 e P39):
  - autenticação de verdade (P34, esforço G);
  - o `Console.WriteLine` com pedido e resposta inteiros em `AnomaliaController.cs:33-47`;
  - `ex.Message` em 24 pontos dos controllers;
  - P35 a P38 e P40.
- **Rollback:** reverter os arquivos listados e apagar os 3 arquivos de teste e o `LocalDevelopmentRequestGuard.cs`. Nada foi commitado.
- **Pendências abertas nesta tarefa:**
  - ✅ **Referência `rc0_*` do `Compare-Replay.ps1` a conferir e regenerar.** **Feito em 16/11, depois do fim da exportação (detalhe no fim deste item).** Em 16/11, a exportação estava acrescentando dados ao `dados/cp300_09a13nov.csv`, a origem do `dados/cp300_09a13nov_derivado.csv` usado pelas 6 execuções `rc0_*`. Por isso, a tarefa 30 rodou o Compare-Replay **só com as 6 execuções originais** (`dados/cp300_10a11nov_derivado.csv`). **Quando a exportação terminar:**
    1. regenerar o derivado;
    2. conferir que as `rc0_*` dão resultado **idêntico** no trecho que usam. O arquivo de entrada muda (o SHA-256 do manifesto deixa de bater e o script sai com código 2), mas o trecho 09/11 12:30 → 13/11 07:59 deve ser o mesmo;
    3. regenerar a referência dessas 6 execuções (`-Gerar -Sobrescrever`, que hoje regrava as 12; registrar o commit). Sem isso, as `rc0_*` não servem de regressão.
    - **Resultado (16/11, pedido da responsável; tudo offline, nenhum código alterado):**
      - **CSV novo** (`dados/cp300_09a13nov.csv`):
        - vai de 09/11 12:30 a **13/11 22:59**, com 43 tags, 273.996 linhas e 6.372 minutos; os 2.924 pedaços estão `ok`;
        - as 235.382 linhas do CSV antigo (recuperadas das linhas originais do derivado) estão **todas no novo, idênticas**;
        - não há linha nova dentro do trecho antigo, nem duplicata (tag, minuto). A exportação só acrescentou 38.614 linhas **depois** de 13/11 07:59.
      - **Derivado:**
        - o `rc0_derivar.py` (scratchpad da sessão da RC-0, fora do repositório) foi validado antes de uso: rodado sobre o CSV antigo recuperado, reproduziu **byte a byte** o derivado anterior (SHA-256 `41e47407…`);
        - o derivado novo (`8736ce8e…`) tem as 268.226 linhas até 13/11 07:59 **idênticas e na mesma ordem**, mais 44.002 depois.
      - **Conferência antes de regenerar:**
        - as 6 `rc0_*` rodaram sobre o derivado novo, a partir do scratchpad e sem tocar em `dados/` nem no manifesto, com os argumentos do manifesto e a mesma comparação do script;
        - resultado: **0 diferenças em 6** (CSV por SHA-256, log linha a linha).
      - **Regeneração só das `rc0_*`:**
        - o `-Gerar -Somente` grava um manifesto **só com as execuções selecionadas**. Um `-Gerar -Sobrescrever -Somente rc0_…` no `manifesto.json` apagaria as 6 originais;
        - por isso, o script gerou com `-Manifesto dados\rc2_referencia\manifesto_rc0.json`, no commit **`9cd4983`** e sem mudanças locais. Assim, só os arquivos `rc0_*` da pasta da referência foram regravados, e as 6 entradas foram juntadas ao `manifesto.json`. O manifesto temporário foi apagado;
        - nas 6 entradas `rc0_*`, só mudou `entrada_sha256` (`41e47407…` → `8736ce8e…`). Os 12 arquivos `rc0_*.csv`/`.log` regravados são byte a byte iguais aos anteriores;
        - cada entrada `rc0_*` ganhou `referencia_commit`, `referencia_gerada_em` e `referencia_mudancas_locais`, campos que o script ignora. O topo do manifesto e as 6 entradas originais ficaram intactos: o topo continua com o commit `d89eb0c`, que é o das originais.
      - **Aceite:** `Compare-Replay.ps1` normal, com as **12** execuções: **0 diferenças em 12**, código 0 (`dados/rc2_rodadas/20261116_130537`). As `rc0_*` voltam a servir de regressão.
      - **Backup e rollback:** `dados/rc2_referencia_backup_20261116/` guarda o manifesto anterior, os 12 arquivos `rc0_*` e o derivado anterior (`cp300_09a13nov_derivado.ate_20261113_0759.csv`). Para voltar, basta copiá-los de volta para `dados/rc2_referencia/` e `dados/cp300_09a13nov_derivado.csv`.
      - **Atenção:** o derivado agora cobre até 13/11 22:59. Os números de minutos e de estados da RC-0 (`PLANO_REGIME_COMBINADO.md` §5.7) descrevem o trecho até 07:59.
  - ✅ **`Compare-Replay.ps1` aceitava 0 execuções como sucesso. Corrigido em 16/11 (aprovado pela responsável, sem commit).**
    - **O problema:** `powershell -File … -Somente a,b,c` passava a lista como um único texto. Nenhuma execução casava, e o script terminava com "0 diferenças em 0 execuções" e **código 0**. A rodada foi refeita com `-Command` e uma lista de verdade.
    - **A correção**, só em `tools/Cp300OfflineReplay/Compare-Replay.ps1`:
      - o `-Somente` aceita array **ou** texto separado por vírgula (inclusive misturados, com espaços);
      - a função `Selecionar` aplica o filtro nos dois modos (comparar e `-Gerar`) e sai com **código 2**, com a mensagem "Nenhuma execucao selecionada; nada foi rodado", o que foi pedido e as execuções disponíveis, quando não sobra nenhuma;
      - um `-Somente` só com vírgulas ou espaços também sai com código 2;
      - a ajuda (`.EXAMPLE` e códigos de saída) foi atualizada.
    - **Testes de uso** (o script chamado de verdade; nenhum roda execução):

      | Caso | Chamada | Código |
      |---|---|---|
      | A | `-File -Somente nao_existe` | 2 |
      | B | `-File -Somente "nao_existe,outro"` | 2 |
      | C | `-Command -Somente @('nao_existe','outro')` | 2 |
      | D | `-Command -Somente nao_existe,outro` | 2 |
      | F | `-File -Somente " , "` | 2 |
      | G | `-Command -Gerar -Manifesto <scratchpad> -Somente @('nao_existe')` | 2 |

      - No caso G, nenhuma pasta foi criada.
      - Em todos os casos, `dados/rc2_referencia/manifesto.json` ficou intacto (SHA-256 igual) e nenhuma pasta nova apareceu em `dados/rc2_rodadas`.
      - **Caso E**, `-File -Somente ""`: código **1**. O Windows PowerShell 5.1 descarta o `""` ao montar a linha de comando, e o próprio PowerShell recusa ("Missing an argument for parameter 'Somente'") antes de o script começar. Nada roda, e o erro não se passa por aprovação. Não dá para tratar dentro do script.
    - **Rodadas completas das 6 execuções originais**, com a referência do commit `d89eb0c`; as `rc0_*` ficaram de fora pela pendência acima:
      - `-File -Somente "preset1_sem,preset1_rec,madrugada_sem,madrugada_rec,preset6_sem,preset6_rec"`: **0 diferenças em 6 execuções**, código 0 (`dados/rc2_rodadas/t30_file`);
      - `-Command -Somente @('preset1_sem', …, 'preset6_rec')`: **0 diferenças em 6 execuções**, código 0 (`dados/rc2_rodadas/t30_command`).
    - **Rollback:** reverter `tools/Cp300OfflineReplay/Compare-Replay.ps1`.
    - ✅ **Complemento aprovado e feito em 16/11: nome desconhecido no `-Somente`.**
      - **Antes:** um erro de digitação junto com nomes certos rodava só as execuções que casavam.
      - **Agora:** qualquer nome que não exista no manifesto (ou na lista padrão, no `-Gerar`) faz o script sair com **código 2**, sem rodar nada. A mensagem diz "Nome(s) desconhecido(s) no -Somente: …; nada foi rodado. Execucoes disponiveis: …", com cada nome desconhecido uma vez só.
      - A comparação de nomes não diferencia maiúsculas de minúsculas, como antes.
      - **Testes de uso:**

        | Caso | Chamada | Código |
        |---|---|---|
        | H | `-File -Somente "preset1_sem,preset6_se"` | 2 (lista `preset6_se` e as 12 disponíveis) |
        | I | `-Command -Somente @('preset1_sem','preset6_se','xpto','xpto')` | 2 (lista `preset6_se, xpto`) |
        | J | `-Command -Gerar -Manifesto <scratchpad> -Somente @('preset1_sem','nao_existe')` | 2, sem criar pasta |

        - Os casos A, C, D e F repetidos dão 2. A, C e D agora caem na mensagem de nome desconhecido.
        - O manifesto da referência ficou intacto, e nenhuma pasta nova apareceu em `dados/rc2_rodadas`.
      - **6 execuções originais de novo, referência `d89eb0c`:**
        - `-File`, lista como texto: **0 diferenças em 6**, código 0 (`dados/rc2_rodadas/t30b_file`);
        - `-Command`, lista como array: **0 diferenças em 6**, código 0 (`dados/rc2_rodadas/t30b_command`).

### 31. (Segurança, isolamento entre clientes) Correções mínimas de P35 a P38 — ✅ **CONCLUÍDA (2026-11-16, sem commit; P35 completado pela opção (a))**
- **Origem:** tarefa 29, fase A. **Pedida pela responsável em 16/11:** a correção mínima proposta em cada um, com testes que falham antes e passam depois. No P35, a mudança no contrato HTTP tinha de ser aditiva ou compatível. Sem mudar nenhuma decisão de anomalia; sem commit.
- **Consumidores conferidos antes:** nada no repositório (LiveMonitor, `tools/`, `IAApi.http`, serviços) chama os 4 endpoints. Os serviços do runtime (`ProcessoAnaliseService`, `FeedbackAnomaliaAnaliseService`) só **leem** essas tabelas, e essas leituras não mudaram.
- **Arquivos alterados:**
  - **P35:** `Controllers/TagRelacoesController.cs`: parâmetro **opcional** `?clienteId=`. Com ele, filtra `ClienteId` nas duas consultas. Sem ele, a resposta é a de antes, com o mesmo corpo e os mesmos campos, **exceto** quando a tag existe em mais de um cliente: aí responde `400` (opção (a), ver o complemento abaixo).
  - **P36:** `Controllers/EquipamentoController.cs` (`VincularTag`): `400` quando `request.ClienteId` difere do cliente do equipamento, ao criar e ao atualizar.
  - **P37:** `Controllers/ProcessoEquipamentoController.cs`: `400` quando o processo e o equipamento são de clientes diferentes.
  - **P38:** `Controllers/FeedbackAnomaliaController.cs`: o motivo tem de ser do cliente da anomalia e estar ativo. A resposta de recusa é igual à de motivo inexistente.
  - **Testes:**
    - `IAApi.Tests/Security/ClienteIsolamentoTests.cs` (**novo**, 13 casos de P35 a P37). Não havia teste desses 3 controllers.
    - `IAApi.Tests/FeedbackAnomaliaConsistencyTests.cs` (**estendido**, +4 casos de P38; já testava esse controller).
- **Efeito na detecção:** nenhum. Nenhum caminho de leitura do runtime mudou; só passaram a ser recusadas gravações inconsistentes, e os dados já gravados não foram tocados. O feedback (P38) é posterior à decisão. O replay confirma (abaixo).
- **Mudanças de contrato:**
  - `GET /api/tags/{tagName}/relacoes`: parâmetro opcional (aditivo), mais o `400` da opção (a), só para tag sem `clienteId` em mais de um cliente;
  - `POST /api/equipamentos/{id}/tags`: `400` novo para `ClienteId` vazio ou diferente do cliente do equipamento, que antes era gravado;
  - `POST /api/processo-equipamentos`: `400` novo para clientes diferentes;
  - `POST /api/anomalias/{id}/feedback`: o `400` que já existia agora também vale para motivo de outro cliente ou inativo, com a mesma mensagem.
- **Execução (16/11, tudo offline; a API não foi iniciada e o Bridge não foi acessado). Antes, conferi que os testes não usam banco real, rede nem `WebApplicationFactory`:**
  - **Antes da correção:**
    - com os controllers do HEAD, os testes do P35 **não compilavam** (CS1501: o parâmetro não existia);
    - com só a assinatura do P35 acrescentada (parâmetro ignorado) e P36 a P38 sem correção, **9 falhas e 9 aprovados** de 18. Falharam exatamente os 9 testes do defeito: 3 de P35, 3 de P36, 1 de P37 e 2 de P38. Passaram os 9 de compatibilidade.
    - Numa primeira rodada, houve uma 10ª falha, culpa do teste e não do código: o JSON escapava o "ã". Corrigido lendo o campo `erro`.
  - **Depois da correção:**
    - os 18 testes passam;
    - relacionados (`ClienteIsolamentoTests`, `FeedbackAnomaliaConsistencyTests`, `IAApi.Tests.Security` e Intelligence Lab): **246 aprovados, 0 falhas**.
  - **Compare-Replay**, só as 6 execuções originais, sobre `dados/cp300_10a11nov_derivado.csv`, com a referência do commit `d89eb0c`: `-File -Somente "preset1_sem,preset1_rec,madrugada_sem,madrugada_rec,preset6_sem,preset6_rec"` deu **0 diferenças em 6 execuções**, código 0 (`dados/rc2_rodadas/20261116_114822`). As `rc0_*` ficaram de fora pela pendência da tarefa 30: a exportação ainda grava em `dados/cp300_09a13nov.csv`.
  - **Suíte completa:** **1041 aprovados, 0 falhas** (1024 + 17 novos).
- ✅ **Complemento aprovado e feito em 16/11: P35, opção (a).**
  - **Antes:** sem `clienteId`, a resposta misturava as relações de todos os clientes.
  - **Agora:** sem `clienteId` e com a tag em **mais de um cliente**, contando `ProcessoTagsIa` e `EquipamentoTagsIa` juntas, a resposta é `400` com `"A tag existe em mais de um cliente. Informe o cliente em ?clienteId=."`. Ela não traz relações nem cita os clientes. Com um cliente só, ou sem relações, a resposta é igual à de hoje. Com `clienteId`, nada muda.
  - **Arquivo:** `Controllers/TagRelacoesController.cs`.
  - **Testes:** em `ClienteIsolamentoTests.cs`, o caso "sem `clienteId`, dois clientes, resposta igual" deu lugar a 2 casos de `400` (tag nos dois clientes; processo de um e equipamento de outro), e entraram 2 de compatibilidade (processo e equipamento do mesmo cliente; tag sem relações). Agora são 8 casos `P35_*`.
    - **Antes da mudança:** 2 falhas (exatamente os 2 de `400`, que recebiam `200` com a mistura) e 6 aprovados.
    - **Depois:** 8 de 8.
  - **Execução (offline; a API não foi iniciada):**
    - relacionados (`ClienteIsolamentoTests`, `FeedbackAnomaliaConsistencyTests`, `IAApi.Tests.Security` e Intelligence Lab): **250 aprovados, 0 falhas**;
    - **Compare-Replay**, só as 6 execuções originais, com a referência do commit `d89eb0c`: **0 diferenças em 6**, código 0 (`dados/rc2_rodadas/20261116_115609`);
    - suíte completa: **1045 aprovados, 0 falhas**.
  - **Rollback:** reverter o bloco de ambiguidade em `Controllers/TagRelacoesController.cs` volta à primeira etapa (filtro opcional); reverter o arquivo inteiro volta ao HEAD.
- **Ficou de fora:**
  - procurar no banco vínculos e feedbacks **já gravados** entre clientes diferentes (exige acesso autorizado ao banco);
  - autenticação (P34). Sem ela, o `clienteId` delimita o escopo, mas não é controle de acesso.
- **Rollback:** reverter os 4 controllers e `IAApi.Tests/FeedbackAnomaliaConsistencyTests.cs`, e apagar `IAApi.Tests/Security/ClienteIsolamentoTests.cs`. **Atualização:** a responsável commitou a tarefa em `9cd4983` (16/11); o rollback passa a ser reverter esse commit.

### 32. (Ferramenta) `Compare-Replay.ps1 -Gerar -Somente` apaga do manifesto as execuções não selecionadas — ⏳ **ABERTA (registrada em 2026-11-16; não implementar sem aprovação)**
- **Problema** (confirmado no código, `tools/Cp300OfflineReplay/Compare-Replay.ps1`): no `-Gerar`, o script seleciona as execuções (`Selecionar`, linha 199), roda só essas e grava o manifesto **inteiro** com elas (`WriteAllText`, linha 234).
  - Com `-Sobrescrever -Somente rc0_…` no `dados\rc2_referencia\manifesto.json`, as 6 execuções originais **sairiam do manifesto**. Os arquivos delas continuariam na pasta, mas a comparação deixaria de rodá-las, **sem aviso**.
  - Foi notado ao regenerar a referência `rc0_*` (tarefa 30, "Pendências", 16/11). Lá, o contorno foi gerar num manifesto separado (`-Manifesto dados\rc2_referencia\manifesto_rc0.json`) e juntar as entradas à mão.
- **Risco:** perder parte da regressão sem perceber. A rodada seguinte diria "0 diferenças em 6 execuções", e não 12.
- **Comportamento seguro proposto:**
  - **`-Gerar -Somente`, com manifesto existente** (exige `-Sobrescrever`, como hoje): ler o manifesto, regravar só os arquivos e as **entradas selecionadas** e manter as demais sem mudança, na mesma ordem.
    - Cada entrada atualizada ganha `referencia_commit`, `referencia_gerada_em` e `referencia_mudancas_locais`, os mesmos campos usados à mão em 16/11.
    - O topo do manifesto (`commit`, `gerado_em`, `entrada`, `entrada_sha256`, `appsettings_sha256`) fica como está.
    - Se o `appsettings.json` atual for diferente do registrado, avisar (como a comparação já faz), porque as entradas passariam a vir de configurações diferentes.
  - **`-Gerar` sem `-Somente`, ou manifesto inexistente:** sem mudança (gera tudo do zero).
  - O resumo deve dizer quantas entradas foram atualizadas e quantas mantidas.
- **Aceite:**
  - sobre uma **cópia** do manifesto no scratchpad: `-Gerar -Sobrescrever -Somente <2 nomes>` mantém as outras 10 entradas idênticas (JSON comparado entrada a entrada) e atualiza só as 2;
  - `-Gerar` sem `-Somente` sobre manifesto novo dá o mesmo formato de hoje;
  - os casos de uso da tarefa 30 (nome desconhecido, seleção vazia: código 2, sem criar nada) continuam iguais;
  - `Compare-Replay.ps1` com as 12 execuções dá 0 diferenças, e `dados/rc2_referencia/manifesto.json` fica intacto durante os testes (SHA-256 antes e depois).
- **Esforço:** P. **Efeito na detecção:** nenhum (só a ferramenta de regressão). **Rollback:** reverter `tools/Cp300OfflineReplay/Compare-Replay.ps1`.

### 33. (Correção, proposta) Detectores de qualidade do sinal: valor congelado (33.C) e ruído excessivo (33.R) — ⏳ **ABERTA (registrada em 2026-11-16)**; ✅ **passos 1 e 2 concluídos (2026-11-16, sem commit)**; passos 3 a 6 não aprovados

Detalha a tarefa **10** (P12) e trata o P07 para esses dois casos **sem mexer nos pesos** (tarefa 7). A proposta saiu da leitura do código e de uma checagem offline no CSV do simulador. A IAApi não foi chamada.

> **Decisões da responsável (2026-11-16):** (1) quando o "OU" dispara, nota final = **máximo entre a média e a nota do detector** (opção (a) da 33.1); (2) orçamento de falsos da 33.R aprovado como sugerido (≤ 10 minutos-tag nas 18 h de 12/11 e ≤ 4 fora das falhas no preset 3); (3) P12 atualizado com os achados da 33.0; (4) **passo 1 aprovado e feito** (ver 33.P1).

#### 33.0 O que já existe (regra "reaproveitar antes de criar")

| O que | Onde | Situação |
|---|---|---|
| Lógica de congelamento | `src/IAApi.Engine/Runtime/Regime/Evidence/FrozenSensorEvidenceCalculator.cs` (B3.22.4). Cauda de valores idênticos com ≥ `FrozenMinimumPoints` (10) e ≥ `FrozenMinimumMinutes` (10). Antes dela, nos 30 pontos anteriores, a taxa de passos iguais tem de ser ≤ 0,60. Exige sinal `Continuous` | Confirmado no código. **Sem estado**: dá para chamar de dentro de um detector |
| Lógica de ruído | `.../Evidence/IncreasingNoiseEvidenceCalculator.cs` (B3.22.5). Compara a escala robusta (MAD) dos últimos 30 pontos com uma referência. Exige razão ≥ 3 e centro estável (≤ 2 escalas) | Confirmado no código. **Com estado**: a referência fica presa ao `ActiveRegimeId` do `RegimePolicyEngine`, que é um regime interno, não o regime operacional TAG42/43/46. Mede a dispersão dos **valores**, então também reage a variação lenta de demanda |
| Uso dessas lógicas | `RuntimeFunctionalDecisionContextProvider` → `RuntimeFunctionalDecisionCandidateFactory.Create` (`FrozenSensor` ⇒ `EmitAnomaly`; `IncreasingNoise` ⇒ `NewAnomaly`) | Confirmado no código. **Só o canário PK7** (`RuntimeDecision.AllowedClientIds`). No PK2 e no replay (`Enabled = false`), o contexto é calculado e descartado |
| Família | `DetectorFamily.DataQuality = 7` ("qualidade, ausência, congelamento…") | Existe e ninguém usa |
| Precedente de regra fora da média | `EnsembleDetectionService.Detectar`, `ExperimentalPersistenceTemporalConfirmationEnabled` (desligada por padrão, exclui resultados da soma com `AggregationExclusionReasonCode`) | Confirmado no código |

**Por que não basta ligar o canário runtime no PK2:** isso ligaria de uma vez a recuperação de falso negativo, a política de regime e o baseline duplo, o que não é um passo pequeno nem reversível. Além disso, **o calculador de congelamento não dispararia na falha 20**: no replay `dados/p3b_{sem,combs}.csv`, a TAG24 tem `tipo_tag = Unknown` (confiança 0) nos 480 minutos, inclusive nos 30 da falha, e o calculador devolve `signal-not-continuous` (confirmado no replay e no código; o adaptador recebe a mesma entrada quando não há gap crítico). Só TAG22 e TAG25 saem `Continuous`.

**Por que não basta um detector a mais na média (P07):** com os pesos do `appsettings.json` (soma 0,75 sem IF), um detector novo saturado (100) com todos os outros em 0, que é o caso do congelamento no set-point, dá no máximo `100·w/(0,75 + w)` = **57,1 com w = 1**, o máximo que o validador aceita. Nunca chega a 60. Pior: em leituras normais, ele entraria na média com nota 0 e **diluiria todas as detecções atuais**. Exemplo: Z + MAD + EWMA saturados, que hoje dão 60, cairiam para 50 com w = 0,15, e a TAG29 do preset 6 (60,9) deixaria de alarmar. Cálculo sobre o código; não rodado.

#### 33.1 Desenho comum aos dois (como entra no ensemble sem diluir)

- **Evidência independente, fora da média.** Novo valor `DetectorEvidenceRole.IndependentEvidence` e família `DataQuality`. No `EnsembleDetectionService`, resultados com esse papel:
  - **nunca** entram em `somaPesos`/`somaScoresPonderados`. Ficam em `DetalhesDetectores` com `AggregationExclusionReasonCode = ExcludedIndependentEvidence`. Assim a nota dos outros detectores não muda em nenhuma leitura;
  - quando um deles confirma (`EhAnomalia = true`), a decisão final é anomalia, um **"OU"** com a média. Fica `AggregationPolicy = "WeightedMeanOrIndependentEvidence"`, mais as métricas `evidenciaIndependente = 1` e o nome do detector;
  - **só podem acrescentar alarmes, nunca removê-los** (aceite: nenhum minuto passa de 1 para 0).
- **Nota final quando o "OU" dispara** (decisão da responsável): (a) `max(média, nota do detector)`, que mantém a regra "nota ≥ limiar ⇔ alarme" usada no LiveMonitor (tarefa 28). Ou (b) manter a média e expor a nota do detector só nos detalhes. **Recomendação: (a).**
- **Chaves (desligadas por padrão), no padrão do `RegimeCombinado`:** `AnomalyDetection:ValorCongelado:Habilitado = false` e `AnomalyDetection:RuidoExcessivo:Habilitado = false`, cada uma com `ClientesHabilitados = []` (vazia = nenhum cliente) e com os seus parâmetros, com validador.
  - Com a chave desligada, o detector **nem é registrado** na DI. Isso entra em `LegacyAnomalyDetectionServiceCollectionExtensions`, com uma sobrecarga que recebe `IConfiguration`, como `IsolationForestServiceCollectionExtensions` já faz. O ensemble fica idêntico: mesma lista de detectores, mesma saída e mesmo CSV do replay. Mudar a chave exige reiniciar a API.
  - Cliente fora da lista ⇒ `NaoAplicavel("cliente-fora-da-lista")`.
- **V2:** mapear os dois nomes para `DetectorFamily.DataQuality` em `LegacyDetectorResultV2Adapter.ResolveFamily` e em `EnsembleV2Simulator`. Hoje um nome desconhecido vira `Unknown`, e `DetectorResultV2` recusa `Unknown`.
- **Replay:** `BuildDetectors` (`tools/Cp300OfflineReplay/Cp300Replay.cs:840`) ganha as opções `--detector-congelado` e `--detector-ruido`. Sem elas, a lista atual fica igual.
- **Pré-requisitos para a IA real (não para o replay):** tarefa **25** (P31: hoje a maioria das leituras para na validação e não chega a nenhum detector) e tarefa **6** (cadência). Os dois detectores olham o histórico de 1 min vindo do Bridge, não a sequência de avaliações, então a cadência de ~10 min (P26) não os impede, só atrasa a decisão.

#### 33.C Valor congelado

- **Lógica.** Detector `ValorCongeladoDetector : IAnomalyDetector` que **chama o `FrozenSensorEvidenceCalculator` sem alterá-lo**, com duas diferenças, as duas dentro do detector:
  1. **Tipo do sinal:** aceita `Continuous` **e `Unknown`**. Bloqueia `Discrete`, `Counter` e `Setpoint` em qualquer confiança (estados, comandos, set-points). Isso resolve a TAG24 = `Unknown`.
  2. **Guarda "repouso conhecido"** (nova): não alarma se o valor parado já apareceu parado por ≥ `MinutosRepouso` (padrão 10) no histórico usado na decisão. Cobre bomba parada (0), válvula fechada e qualquer valor em que a tag legitimamente fica parada. Com regime, o histórico já é o do regime, e a guarda de "variação anterior" do próprio calculador também protege.
- **Parâmetros (padrões propostos):** `MinimoPontos = 10`, `MinimoMinutos = 10` e `JanelaAnteriorPontos = 30` (os mesmos de `RegimeShadowOptions`), `TaxaMaximaPassosIguaisAntes = 0,60`, `MinutosRepouso = 10`, tolerância de igualdade exata (1e-12; a V1 não trata micro-oscilação). Nota: `100 × min(1, duração / MinimoMinutos)`; confirma com `HasEvidence`.
- **Checagem offline** (`dados/cp300_09a13nov.csv`, sem a IAApi; confirmado nos dados, simulador). Períodos normais: 12/11 14:15 → 13/11 07:59 e 13/11 15:00–22:59, fora das falhas:
  - maior sequência de valor idêntico **≠ 0** nas TAG22–33: **2 a 4 min** (margem de 2,5× até 10 min);
  - sequências **= 0** (bomba parada ou válvula fechada): TAG32 **119 min**, TAG31 67, TAG28 24, TAG27 21, TAG26 9. Sem a guarda de repouso e sem regime, cada parada viraria alarme falso;
  - falha 20: TAG24 parada **30 min** ⇒ detecção prevista aos **10 min** (15:31), contra 14 min hoje só pela TAG32 no `combs` (P41) [previsão; medir no replay];
  - taxa de passos iguais da TAG24 em operação normal: 0,11 (bem abaixo de 0,60).
- **Riscos de alarme falso e como cada um é coberto:**
  - bomba parada e válvula fechada: guarda de repouso, histórico do regime e taxa anterior;
  - tags de estado e set-point (TAG41–46, TAG44 `Discrete`): bloqueio por tipo; a TAG46 constante por horas também cai em "variação anterior baixa";
  - sensor de resolução grossa que às vezes fica parado mais de 10 min: medir a sequência máxima por tag na operação normal antes de habilitar a tag;
  - limite físico legítimo (nível no máximo, válvula 100 %, saturação do controle): passa pela guarda de repouso se já tiver ocorrido no histórico; se não, alarma (é aceitável sinalizar);
  - histórico contaminado por um congelamento anterior (P13/P25): a guarda aprende o congelamento como "repouso" ⇒ **falso negativo**. Depende das tarefas 8 e 27.
- **Fora do escopo:** Bridge sem pontos novos (gap) ⇒ o calculador devolve `critical-gap`, não aplicável. Isso é da tarefa **18** ("sem dados"). Bridge repetindo o último valor ⇒ é detectado como congelado (desejado).
- **Testes (unitários, offline):** congelado num valor normal com variação antes ⇒ confirma no 10º min, não no 9º; `Unknown` aceito e `Discrete`/`Setpoint`/`Counter` bloqueados; zero longo já visto no histórico ⇒ não alarma; zero sem repouso no histórico ⇒ alarma; taxa anterior > 0,60 ⇒ não alarma; gap crítico ⇒ não aplicável; cliente fora da lista ⇒ não aplicável. Ensemble: papel independente fora da soma (nota idêntica com e sem o detector), "OU" com a chave ligada e nunca removendo alarme; DI com a chave desligada sem registro. Mutação: sem a guarda de repouso, o teste da bomba parada falha.

#### 33.R Ruído excessivo — ❌ **R0 não passou (25/11): separação insuficiente com amostra de 1 min; parado por decisão da responsável** (ver 33.R0)

- **Lógica.** Detector `RuidoExcessivoDetector : IAnomalyDetector`, **sem estado**, baseado na escala robusta das **diferenças de 1 min**. Diferenças não mudam com a variação lenta de demanda nem com o nível da tag, e pegam ruído de média zero, que o EWMA não vê (P07, falha 22).
  - `recente` = 1,4826·MAD das diferenças nos últimos `JanelaMinutos`;
  - `referência` = mesma medida no histórico de 24 h (o do regime, quando houver), sem a janela recente, descartando as diferenças que atravessam um gap maior que 2× a cadência (o histórico do regime é concatenado);
  - `razão = recente / max(referência, piso)`. O piso vem de `BaselineProtectionProfile.RelativeScaleFloor` ou da resolução do sensor; isso protege a bomba parada e sinais quantizados com MAD 0;
  - confirma se a razão ficar ≥ `RazaoMinima` em ≥ M das últimas P janelas (calculadas do próprio histórico, por isso sem estado), **e** se o centro recente estiver estável (≤ 2 escalas da referência, a mesma guarda do `IncreasingNoiseEvidenceCalculator`, para não confundir com degrau ou transição).
  - **Reaproveitamento:** usa `DetectorMath.Median`/`Mad` e as guardas do calculador existente. **Não** usa o próprio calculador, por três motivos: ele tem estado, usa o regime interno e mede os valores, não as diferenças. **Plano registrado (regra do CLAUDE.md):** se a 33.R for aprovada e validada, extrair o núcleo comum e avaliar trocar o `IncreasingNoiseEvidenceCalculator` (PK7) por ele, numa tarefa própria, com regressão do canário. Até lá, as duas lógicas convivem.
- **Parâmetros iniciais (a varrer):** `JanelaMinutos` 10, 15 ou 20; `RazaoMinima` 3, 4 ou 5; M-de-P = 3 de 5; mínimo de 10 diferenças válidas na janela e de 60 na referência.
- **Checagem offline (crua: sem M-de-P, sem guarda de centro, estado = TAG42/43/46 sem a TAG45; confirmado nos dados, simulador):**
  - falha 22 (TAG27, 800 ‰): razão máx. **5,7**, mediana **2,3**, **11 de 29 min ≥ 3**. O sinal existe, mas é **marginal**;
  - minutos-tag normais acima do limiar: **134 com 3**, 61 com 4, 22 com 5. A maior parte na TAG22 (58 com 3; nível) e na TAG26 (38 com 3; a válvula TAG45 não estava na chave de estado).
  - **Conclusão: viabilidade incerta.** Há um único exemplo positivo (falha 22) e uma única semente. O risco de escolher parâmetros que só servem a esses dados é alto.
- **Riscos de alarme falso:** transições de regime e partida ou parada de bomba (diferenças grandes; MAD robusto, guarda de centro, histórico do regime); malhas oscilando (nível TAG22 e válvula TAG26, vistos acima); quantização (piso); referência contaminada por ruído anterior nas 24 h (P25) ⇒ falso negativo; o ruído do simulador pode não ser como o da planta (sem validação em planta).
- **Testes (unitários, offline):** ruído de média zero com a razão acima do limiar em 3 de 5 janelas ⇒ confirma (e o EWMA continua em 0); degrau limpo ⇒ não confirma (guarda de centro); rampa lenta ⇒ não confirma (diferenças constantes); sinal quantizado com MAD 0 ⇒ piso, sem divisão por zero; diferenças que atravessam gap ⇒ descartadas; bomba parada (referência ≈ 0) ⇒ não alarma com variação de 1 unidade; poucas diferenças ⇒ não aplicável. Mutação: sem o piso, o teste da bomba parada falha.

#### 33.M Como medir no replay (antes de qualquer ativação)

- **Períodos** (todos com `--historico-causal` e treino limpo, como na RC-11): preset 3 de 13/11 (15:00–22:59), preset 6 e **18 h normais de 12/11** (12/11 14:15 → 13/11 07:59, com a madrugada). **Configurações:** `sem`, `rec` e `combr`, cada uma com o detector desligado (execuções já existentes) e ligado.
- **Métrica principal: a diferença entre ligado e desligado**, minuto a minuto (`decisao_final`):
  - **minutos ganhos** (0 → 1), classificados pelo placar: na falha e na tag-alvo, coincidência ou **falso fora das falhas**;
  - **minutos perdidos** (1 → 0): têm de ser **0**, por construção;
  - nota dos outros detectores e `nota_final` sem o "OU": **idênticas**;
  - contagem por motivo de não aplicável ou não confirmado (`signal-not-continuous`, `historically-low-variation`, repouso conhecido, piso…), para ver as guardas funcionando nas paradas de bomba.
- **Aceite proposto (para aprovação):**
  - **33.C:** falha 20 detectada **na TAG24** em ≤ 11 min nas 3 configurações; **0 minutos ganhos falsos** nas 18 h de 12/11 e no preset 6, nas 3 configurações; preset 6 com a TAG29 ainda às 15:32 (sem regime) e às 15:37 (`combr`).
  - **33.R:** falha 22 detectada **na TAG27** pela regra do placar (≥ 3 min seguidos) no `combr`; falsos ganhos ≤ orçamento a definir pela responsável (sugestão: ≤ 10 minutos-tag nas 18 h de 12/11 e ≤ 4 fora das falhas no preset 3, cerca de 10 % dos 37 atuais do `combr`). Se nenhuma combinação de parâmetros atender, **a 33.R para** e o resultado é documentado.
- **Regressão:** com as duas chaves desligadas, `Compare-Replay.ps1` com **0 diferenças nas 12 execuções** (sem e com `-HistoricoCausal`) e suíte completa verde.

#### 33.P Passos (cada um com aprovação própria; nenhum altera a decisão com as chaves desligadas)

| Passo | O que | Arquivos | Muda a decisão |
|---|---|---|---|
| C0 | ✅ Checagem offline do congelamento (feita em 16/11, acima). Script fora do repositório | — | não |
| 1 | ✅ **Feito em 16/11, sem commit (33.P1).** Infra: `IndependentEvidence`, exclusão da soma e "OU" atrás das chaves, opções e validadores, família `DataQuality` no V2. Testes com um detector falso | `DetectorEvidenceRole`, `EnsembleDetectionService.cs`, opções novas, `LegacyDetectorResultV2Adapter.cs`, `EnsembleV2Simulator.cs` | não (sem detector registrado) |
| 2 | ✅ **Feito em 16/11, sem commit (33.P2).** `ValorCongeladoDetector` + registro condicional na DI + `--detector-congelado` no replay. Testes unitários | detector novo, `LegacyAnomalyDetectionServiceCollectionExtensions.cs`, `Cp300Replay.cs` | só com a chave |
| 3 | Medição 33.M do congelamento (9 execuções ligadas) e registro na RES3 e em `PROBLEMAS_ENCONTRADOS.md` (P12). **[24/11] Feita como tarefa 43 A1.1, só com a `combr` (7 janelas, mais o preset 4); resultado em `dados/27_2/congelado/resumo.md`; registrado na RES3 §4.7 e no P12 (24/11)** | — | não |
| R0 | Varredura offline do ruído (Python, sem código da IAApi): janela × razão × M-de-P, com TAG45 na chave da TAG26. **Só segue se** alguma combinação detectar a falha 22 dentro do orçamento. ❌ **25/11: não passou** (33.R0); passos 4–6 não serão feitos | `dados/27_2/variabilidade/conferencia/` | não |
| 4 | `RuidoExcessivoDetector` + `--detector-ruido`. Testes | detector novo, DI, replay | só com a chave |
| 5 | Medição 33.M do ruído e registro (P07, P12) | — | não |
| 6 | Ativação no ambiente de teste do PK2 (`ClientesHabilitados = ["PK2"]`), numa sessão acompanhada, **depois das tarefas 25 e 6** | `appsettings` do ambiente de teste | **sim** |

- **Risco:** alto no passo 6 (muda a decisão e o volume de alarmes); baixo nos passos 1–5, com as chaves desligadas e a regressão byte a byte.
- **Esforço:** M (33.C) + M (33.R).

#### 33.R0 Conferência offline da variabilidade (falhas 22 e 12): R0 não passou (2026-11-25)

- **Pedido:** detector genérico de variabilidade anormal por cadastro (padrão T43/T44: limiar do período normal 12/11 15:00 → 13/11 15:00 com multiplicador genérico fixado antes, evidência independente, "OU", chave desligada) para a falha 22 (ruído na TAG27) e a 12 (oscilação da malha). Só conferência offline (Python stdlib, sem a IAApi, sem replay, sem banco; simulador, uma semente). Scripts, saídas e `resumo.md` em `dados/27_2/variabilidade/conferencia/`; regra gravada em `regra_fixada.md` antes de olhar as falhas.
- **Regra fixada só com o treino:** desvio-padrão das diferenças de 1 min (`dif_dp`), W = 10, 3 janelas seguidas, limiar = mediana + **6 σ robusto** (multiplicador da T44). Descartar a janela inteira na troca de estado deu **0 de 30 min aplicáveis nas duas falhas** (a B-02 parte e para dentro delas). Variante B (também fixada antes de aplicar): descarta só o passo da troca e o seguinte (o transitório dura 1 passo no treino), centra por trecho, ≥ 6 de 10 válidas; guarda por tag decidida só pelo treino (TAG23/25/33 sem guarda).
- **Resultado (`passo8_auto.out`):** falha 22 na TAG27 com 1ª confirmação às +12 e 3 seguidas às +24, razão medida/limiar mediana **0,94** (o máximo do treino, 4,3× a mediana normal, passa do valor típico da falha, ~3×: distribuições sobrepostas); falha 12 só na TAG25/TAG33 às +14/+15, razão mediana **0,70**; tags de bomba 0. Falsos fora de falha ativa: preset 2 **+50**, 09–13/11 **+86** (cauda de outras falhas 80, reinício do preset 48, operação normal 25), contra o orçamento 358 → 358 e 58 → 58. W = 20, amplitude, ciclagem de partidas e tags sem guarda (exploratórios, pensados depois de ver as falhas) não resolvem.
- **Causa provável (inferência, código do simulador + dados):** com amostra de 1 min, o ruído do transmissor da TAG27 é ~13 % da variância normal das diferenças; ×8,2 no sensor (800 ‰) vira ~×3 na medida. Na 12, a oscilação do consumo liga e desliga a B-02 a cada 3–6 min, e tratar as trocas de estado corta a própria oscilação.
- **Um detector ou dois:** um só serviria às duas (a mesma medida reage às duas; a autocorrelação das diferenças não distingue ruído de oscilação), mas a separação é insuficiente.
- **Decisão da responsável (25/11): parar, como a 33.R previa.** Nada implementado; `RuidoExcessivoOptions` continua sem uso. Próximos passos registrados em `Docs/COBERTURA_FALHAS_CP300.md`: falha 22 = coletar a tag mais rápido que 1 min (mudança de PSi4/Bridge, fora deste repositório); falha 12 = hipótese de concordância entre tags (TAG25 + TAG33), não medida. Qualquer retomada exige validação cega com outra semente dos presets 2 e 3.
- **Falha 22: próximo passo, depois da demo (decisão da responsável, 26/11):**
  - **[Código e metadados da DLL, só leitura]** O PSi4 grava 1 valor por minuto (`TagProperties.DbMode = EveryMinute` nas 52 tags do dicionário). O contrato `IPowerService` não tem histórico mais fino que 1 min nem carimbo da origem (`Entities.Tag` = nome + valor). O Bridge repassa os registros 1 para 1 (`Program.cs` do Bridge, linhas 538–588).
  - **Plano (b):** um laço no Bridge lê o valor corrente das tags escolhidas a cada 1 s, guarda as amostras num buffer em memória e as expõe por um endpoint novo (aditivo; o contrato atual não muda).
  - **Pré-requisito ainda não verificado:** a função de minuto corrente do PSi4 devolve o valor vivo dentro do minuto. Isso exige um teste com o PSi4, com autorização e com a equipe.
  - Depois disso, coletar a TAG27 por segundo numa rodada do preset 3 e repetir a conferência da 33.R0.
- **Falha 12: detector de concordância (26/11), NÃO passou** (só Python; regra fixada antes de olhar a 12; `dados/27_2/oscilacao12/resumo.md`):
  - **Regra:**
    - medida de vaivém por tag na janela de 10 min: (Σ|d| − |Σd|) / (n · σ do passo normal). Rampas e degraus quase não contam;
    - diferença válida e cadastro da R0 (variante B), sem mudança;
    - z por tag a partir do normal (P1+P2);
    - concordância = o 3º maior z (K = 3), com limite de 6 σ do normal (5,45) e 3 min seguidos.
  - **Resultado:**
    - **12 não detectada no preset 2** (S máx. 2,4) **nem no 2b** (concordância em 1 min; TAG32/TAG28 acima do limite por 14/12 min, mas a 3ª tag só junto em 1 min);
    - falsos a mais: 3 em 09–13/11 (3 min depois do reinício do preset 6) e 3 no 2b (6 min depois do fim da 12);
    - informativo: K = 2 detecta só no 2b, com 19 falsos; K = 4, nada.
  - **[Confirmado no dado]** A oscilação existe nos dois presets. No preset 2 ela liga e desliga a B-02 7 vezes em 30 min, e a proteção de troca de estado da variante B descarta essas diferenças em todas as tags (inclusive TAG25/TAG33, que não têm condição). Isso corta a oscilação, como a R0 já tinha visto.
  - **Hipótese não testada (seria ajuste pós-teste):** proteção de troca de estado só nas tags com condição do equipamento. Exigiria validação com outra rodada do preset 2.
  - Nada implementado.
- **Falha 12: detector de ritmo (26/11), NÃO passou** (só Python; `dados/27_2/ritmo12/resumo.md`):
  - **Proveniência:** regra fixada antes de rodar (`regra.sha256`, 14:56) e medida uma vez, mas **desenhada depois** das tentativas anteriores da 12 (R0 e concordância) e **não cega ao período**: a faixa de atraso de 4 a 10 min contém os 6 min da onda do simulador.
  - **Regra:**
    - autocorrelação da diferença de 1 min (sem proteção de troca de estado) em janela de 30 min, nos transmissores de processo TAG22–39 do dicionário (16 tags; TAG22 e TAG35 fora pelo limite);
    - força do ritmo A(P) para P de 4 a 10 min, com limite de 6 σ do normal por tag;
    - alarme com ≥ 2 tags acima do limite com o mesmo período (±1 min) por 3 min.
  - **Resultado:**
    - **12 não detectada no preset 2 nem no 2b** (0 min de concordância; nenhuma tag passou do limite dentro da 12);
    - **0 falsos** em 09–13/11 e nos presets 2/2b.
  - **[Confirmado no dado]** **O ritmo de 5–6 min aparece** em quase todas as tags dentro da 12, nos dois presets.
  - **[Confirmado no dado]** **A força não separa do normal.**
    - A vai de ~0,1 no normal para 0,3–0,4 (mediana) na 12, com TAG25/TAG33 chegando a 0,5–0,58.
    - O máximo no normal já é 0,43–0,47, e o limite de 6 σ fica acima do que a 12 produz.
  - **[Inferência]** Uma falha de 30 min com 1 amostra/min não separa do normal:
    - a janela de 30 min só fica inteira dentro da falha no último minuto;
    - cada ciclo tem 6 pontos;
    - o PID e o liga-desliga da B-02 deformam a onda.
  - **Decisão da responsável (26/11): 12 encerrada para a demo** (limitação).
  - **Próximo passo, pós-demo:** mais rodadas da 12, inclusive a injeção só de coleta de 27/11 (46.V), ou falhas mais longas, e validação sem conhecer os resultados antes de qualquer ajuste (janela mais longa, estimador sem viés ou multiplicador menor seriam ajuste pós-teste).
- **Falha 12: próximos passos pós-demo (registro da responsável, 26/11; só registro, sem código nem medição; cada passo com aprovação própria):**
  - **(a) Mais rodadas, inclusive mais longas.**
    - Outras rodadas da 12 no simulador, com outras sementes, inclusive a injeção só de coleta de 27/11 (46.V).
    - Pelo menos uma rodada com a falha **mais longa que 30 min**, para a janela caber inteira dentro da falha com vários ciclos (hoje são ~5 ciclos de 6 min com 1 amostra/min).
    - Servem de base para (b) e (c) e para a validação sem conhecer os resultados. Nenhuma regra é ajustada com esses dados antes de ser fixada.
  - **(b) Índice de oscilação de malha de controle sobre o erro em relação ao set-point.**
    - Medida sobre o erro e(t) = PV(t) − SP(t) da malha, e não sobre cada tag isolada. No set-point, o PID corrige rampas e degraus, e a oscilação sustentada fica no erro.
    - Métodos clássicos de monitoramento de malhas, feitos para detectar oscilação com poucos ciclos. Candidatos a escolher na leitura, antes de olhar os dados da 12:
      - integral do erro entre cruzamentos de zero (IAE por meio-ciclo), contando os meios-ciclos grandes numa janela (linha de Hägglund);
      - regularidade dos cruzamentos de zero do erro ou da sua autocorrelação (linha de Thornhill e de Forsman–Stattin).
      - [A confirmar na leitura das referências] quantos ciclos cada método exige e como cada um trata 1 amostra/min.
    - **Genérico por cadastro da malha:** tag da PV, tag do set-point (ou valor fixo), e opcionalmente a tag da saída do controlador e a condição de estado. Mesmo padrão das tarefas 43–45: tabela própria, evidência independente com decisão por "OU", chave desligada por padrão, limiar do período normal com multiplicador genérico fixado antes, gabarito só no placar e nenhum `"TAGnn"` no código.
    - **Exemplo do PK2 (só cadastro, a confirmar no dicionário do CLP):** a malha de pressão da tarefa 13 (erro de controle TAG24 − TAG46).
  - **(c) Ciclagem regular de equipamento, combinada com a oscilação.**
    - **[Confirmado no dado, 33.R0 e concordância]** Na 12, a oscilação liga e desliga a B-02 a cada 3–6 min (7 vezes em 30 min no preset 2). Hoje, a proteção de troca de estado descarta justamente essas diferenças.
    - Medida: trocas de estado de um equipamento cadastrado (`TagsEstadosEquipamentoIa`) em **intervalos regulares** numa janela (contagem e regularidade dos intervalos), contra o normal.
    - **Combinação:** alarme quando a ciclagem regular e o índice de (b) concordam no mesmo período (±1 ciclo). A combinação deve reduzir os falsos de cada um sozinho, e isso é hipótese a medir.
    - Mesmo padrão genérico de (b): a ciclagem vem do cadastro do estado do equipamento, sem código de estado fixo.
  - **Regras comuns:** regra e limites fixados e gravados (com SHA-256) antes de olhar a 12; medição uma vez; aceite com 0 falsos a mais nas janelas normais (09–13/11, presets 2 e 2b); validação sem conhecer os resultados em outra rodada antes de ligar a chave para qualquer cliente. Simulador, não planta real.

#### 33.P1 Passo 1: o que foi feito (2026-11-16, sem commit)

- **O que mudou** (nenhum detector real com o papel novo existe; com as chaves desligadas, a saída é a mesma):
  - `src/IAApi.Engine/Detection/Core/EvidenceSemantics.cs`: `DetectorEvidenceRole.IndependentEvidence = 2`.
  - `src/IAApi.Engine/Observability/DiagnosticContracts.cs`: código `ExcludedIndependentEvidence`.
  - `src/IAApi.Engine/Detection/EvidenciaIndependenteOptions.cs` (novo): base `EvidenciaIndependenteOptions` (`Habilitado = false`, `ClientesHabilitados = []`, `EstaHabilitadoPara(cliente)`, que ignora maiúsculas/minúsculas e espaços), mais `ValorCongeladoOptions` (`AnomalyDetection:ValorCongelado`) e `RuidoExcessivoOptions` (`AnomalyDetection:RuidoExcessivo`). Os parâmetros dos detectores entram nos passos 2 e 4. O `appsettings.json` **não mudou**.
  - `Services/AnomalyDetection/AnomalyDetectionOptionsValidators.cs`: `EvidenciaIndependenteOptionsValidator<T>`. Lista vazia é válida; lista nula ou item em branco, não.
  - `Services/AnomalyDetection/DependencyInjection/AnomalyDetectionServiceCollectionExtensions.cs`: `Configure<>` das duas seções em `AddAnomalyDetectionConfiguration` e validadores em `AddAnomalyDetectionValidation`. **Nada lê essas opções ainda**, então o validador não roda em produção até o passo 2.
  - `Services/AnomalyDetection/EnsembleDetectionService.cs`:
    - um resultado aplicável com papel `IndependentEvidence` **não entra** em `somaPesos`, `somaScoresPonderados`, `quantidadeDetectoresAplicaveis`, `quantidadeAlertas` nem no detector de referência dos limites. Fica nos detalhes com `ExcludedIndependentEvidence` e peso efetivo 0;
    - se algum confirma: `EhAnomalia = true` e nota final = `max(média, maior nota confirmada)`, com a nota limitada a [0, 100] e valor não finito tratado como 0. A política vira `WeightedMeanOrIndependentEvidence`, ou `<política experimental>+IndependentEvidenceOr` com a política temporal experimental ativa;
    - sem nenhum detector da média aplicável e com evidência confirmada: `IndependentEvidenceOnly`, aplicável e anomalia, sem a exceção de soma de pesos zero; sem evidência confirmada continua `NoApplicableDetectors`;
    - métricas novas (`quantidadeEvidenciasIndependentes`, `…Confirmadas`, `evidenciaIndependenteConfirmada`, `scoreEvidenciaIndependenteMaximo`, `scoreMediaPonderada`) **só quando há evidência independente aplicável**. Sem ela, o dicionário continua com as 12 chaves de antes;
    - no ramo experimental, o código de exclusão passou a ser `??=`, para não sobrescrever `ExcludedIndependentEvidence`. Antes desse passo ele era sempre nulo ali, então nada muda.
  - `EnsembleEvidenceParticipationPolicy.cs`: `IndependentEvidence` nunca participa.
  - `LegacyDetectorResultV2Adapter.cs` e `EnsembleV2Simulator.cs`: papel `IndependentEvidence` ⇒ família `DataQuality`, decidida pelo papel e não pelo nome. Os outros detectores seguem pelo nome, como antes.
  - A política de aplicabilidade (tag `Discrete`/`Counter`/`Setpoint` de alta confiança) bloqueia também a evidência independente, como bloqueia qualquer detector (há teste).
- **Testes:** `IAApi.Tests/Detection/EnsembleIndependentEvidenceTests.cs` (novo, **38 casos**, só detectores falsos). Cobrem: nota, decisão e somas idênticas com e sem evidência não confirmada (inclusive os 60 exatos do P07); detalhes fora da agregação; "OU" com `max`; média maior mantida; várias evidências; nota NaN, infinita ou fora da faixa; nunca remove alarme; combinação com a política temporal experimental; somente evidência (confirmada e não confirmada, com peso 0); sem evidência ⇒ 12 métricas; evidência não aplicável ignorada; bloqueio por tag discreta; política de participação; família V2; opções (padrão desligado, seção, filtro de cliente); validador direto e pela DI; `appsettings.json` sem as seções.
  - **Mutações** (temporárias, arquivo restaurado e conferido com `cmp`): evidência dentro da média ⇒ **14 falham**; "OU" desligado ⇒ **8 falham**.
- **Execução** (a IAApi seguiu rodando na sessão de medição, pelo `bin\Debug`; **tudo compilado em `-c Release`**, numa pasta de saída separada, sem tocar no `bin\Debug` em uso):
  - testes relacionados (ensemble, cenários, regime combinado, V2/confiança, persistência, Cp300): **228/228**;
  - suíte completa: **1117/1117** (1079 + 38). O isolamento offline foi conferido (os testes do Bridge usam só `FakeBridgeHandler`);
  - `Compare-Replay.ps1 -Configuracao Release -SemBuild`: **0 diferenças em 12 execuções** (`dados/rc2_rodadas/20261116_154049`); com `-HistoricoCausal`: **0 diferenças em 12** (`20261116_154524`).
- **Rollback:** reverter os 7 arquivos alterados e apagar os 2 novos (`EvidenciaIndependenteOptions.cs` e o arquivo de teste). Não há configuração nova no `appsettings.json` nem migration.

#### 33.P2 Passo 2: o que foi feito (2026-11-16, sem commit)

- **Detector** `src/IAApi.Engine/Detection/ValorCongeladoDetector.cs` (novo), nome `Valor congelado`, papel `IndependentEvidence`, `Peso = 0` (fica fora da média):
  1. cliente fora de `ClientesHabilitados` ⇒ não aplicável (`ClientNotEnabledForDetector`);
  2. **tipo do sinal:** aceita `Continuous` e **`Unknown`**; `Discrete`, `Counter` e `Setpoint`, em qualquer confiança ⇒ não aplicável (`SignalTypeNotSupported`). Antes disso, a política de aplicabilidade do ensemble já bloqueia os tipos de alta confiança, como para qualquer detector;
  3. **trecho contíguo:** o histórico é recortado depois do último gap crítico, porque o histórico do regime é concatenado e o calculador recusa gap crítico. Se a leitura atual estiver separada do histórico por um gap crítico ⇒ não aplicável (`NoContiguousHistory`);
  4. chama o **`FrozenSensorEvidenceCalculator` sem alterá-lo**, com os parâmetros das opções;
  5. **guarda de "repouso conhecido":** se, antes da sequência atual, o histórico **completo** (inclusive trechos antigos do regime) já teve o mesmo valor parado por ≥ `MinutosRepouso`, não alarma. Uma sequência termina quando o valor muda ou há gap crítico;
  6. nota: 100 quando confirma; durante a formação, o progresso (no máximo 99); nos outros casos, 0. As métricas (`pontosIguaisSeguidos`, `duracaoCongeladaMinutos`, `valorCongelado`, `taxaPassosIguaisAntes`, `maiorRepousoAnteriorMinutos`, `repousoConhecido`, `pontosHistoricoContiguo`…) e a explicação ficam nos detalhes.
- **Reaproveitamento:** o recorte do trecho contíguo foi **extraído sem mudança** de `RuntimeFunctionalDecisionContextProvider.CreateContiguousRuntimeInput` para `src/IAApi.Engine/Detection/Core/DetectorInputContiguousTail.cs` (novo). O método antigo ficou, só delegando, porque um teste o chama por reflexão. A comparação do corpo com o `HEAD` deu idêntico (só a assinatura e um `ThrowIfNull` a mais). Não há lógica paralela.
- **Opções** (`ValorCongeladoOptions`): `MinimoPontos = 10`, `MinimoMinutos = 10`, `JanelaAnteriorPontos = 30` e `TaxaMaximaPassosIguaisAntes = 0,60`, os mesmos padrões de `RegimeShadowOptions` (há teste); `MinutosRepouso = 10`. A validação de cada parâmetro (`ValidarParametros`) entra no validador comum. **Chave desligada por padrão; o `appsettings.json` não mudou.**
- **DI:** nova sobrecarga `AddLegacyAnomalyDetectionServices(IConfiguration)`, chamada em `IAApiApplicationServiceCollectionExtensions`. Ela registra os 6 legados e, **só com `AnomalyDetection:ValorCongelado:Habilitado = true`** (lido na inicialização), o detector depois deles, com `ValidateOnStart`. Configuração inválida derruba a inicialização, e não cada avaliação. Mudar a chave exige reiniciar a API.
- **Replay:** `--detector-congelado` (CLI e `Cp300ReplayOptions.DetectorValorCongelado`) registra o detector nas duas instâncias do ensemble, só para o cliente do CSV. O log ganha a linha `Detector de valor congelado: ligado`. A **conferência** (`conferencia`) agora compara a soma das contribuições com `scoreMediaPonderada` quando essa métrica existe: com o "OU", a nota final é 100 e as contribuições reconstroem a média. Sem a opção, a métrica não existe e a conferência é a de antes. README §2 atualizado.
- **Testes:**
  - `IAApi.Tests/Detection/ValorCongeladoDetectorTests.cs` (novo, **28 casos**):
    - série inteira 445–458 (`Unknown`, como a TAG24): confirma aos 10 min, não aos 9 (nota 90);
    - série decimal (`Continuous`) confirma;
    - `digital`/`setpoint`/`contador` não se aplicam;
    - zero com repouso de 30 min no histórico não alarma; zero com só 4 min, alarma; limite exato de 10 × 9 min;
    - tag quase constante antes não alarma; histórico anterior insuficiente não se aplica;
    - histórico com gap crítico usa o último trecho e confirma; repouso num trecho antigo, antes do gap, também conta; leitura atual separada por gap não se aplica;
    - cliente desligado ou fora da lista;
    - ensemble real com os 6 legados: sem o detector **não alarma** (P12) e com ele alarma (`WeightedMeanOrIndependentEvidence`, média inalterada);
    - padrões iguais aos do calculador; validação de cada parâmetro; DI com a chave desligada (6 detectores), ligada (7, o último é o novo) e ligada com parâmetro inválido (recusa).
  - `Cp300OfflineReplayTests.DetectorCongelado_Ligado_AcrescentaSoNaTag24Congelada_NuncaRemoveAlarme` (novo; série sintética já existente):
    - com a opção, 7 linhas por leitura, conferência `ok` e 0 divergências;
    - **nenhum minuto 1 → 0**;
    - ganhos só na TAG24, com nota 100 e decisão 1 a partir dos 10 min parada; antes disso, decisão igual à de sem a opção;
    - o detector fica fora da média; TAG22 e TAG28 nunca confirmam.
  - **Mutações** (temporárias; arquivos restaurados e conferidos com `cmp`):

    | Mutação | Testes que falham |
    |---|---|
    | sem a guarda de repouso | 3 |
    | sem aceitar `Unknown` | 11 |
    | sem o trecho contíguo | 2 |
    | DI ignorando a chave | 1 |
- **Execução** (a IAApi seguiu rodando pelo `bin\Debug`, intocado; tudo compilado em `-c Release`):
  - testes relacionados (detector, evidência independente, ensemble, provider runtime, regime combinado, V2, persistência, Cp300): **267/267**;
  - suíte completa: **1146/1146** (1117 + 29);
  - `Compare-Replay.ps1 -Configuracao Release -SemBuild`: **0 diferenças em 12** (`dados/rc2_rodadas/20261116_160543`); com `-HistoricoCausal`: **0 em 12** (`20261116_161030`);
  - CLI: `--detector-congelado` aceita; opção inexistente recusada. **Não houve replay com dados reais**: isso é o passo 3.
- **Rollback:**
  - reverter `RuntimeFunctionalDecisionContextProvider.cs`, `EvidenciaIndependenteOptions.cs`, `DiagnosticContracts.cs`, `AnomalyDetectionOptionsValidators.cs`, `LegacyAnomalyDetectionServiceCollectionExtensions.cs`, `IAApiApplicationServiceCollectionExtensions.cs`, `Cp300Replay.cs`, `Program.cs`, `README.md` e `Cp300OfflineReplayTests.cs`;
  - apagar `ValorCongeladoDetector.cs`, `DetectorInputContiguousTail.cs` e `ValorCongeladoDetectorTests.cs`.
  - Não há configuração nem migration. Em produção, basta a chave desligada (padrão).
- **Rollback:** desligar a chave e reiniciar a API (o detector deixa de ser registrado); no código, reverter os commits de cada passo.


### 34. (Robustez, demo) LiveMonitor sem sobrecarregar o Bridge e o banco (P42) — ⏳ **EM ANDAMENTO: 34.1 a 34.4 concluídas em 2026-11-17 (sem commit); falta a sessão de aceite; PRIORIDADE ALTA: antes da demo e das sessões 6.0b, 6.1 e 6.2**
- **Problema** (P42; mecanismo confirmado no código, efeito confirmado em log em 16/11):
  - Para um gráfico de 2 h, o `TagHistoricoController` busca **24 h** no Bridge por tag. O LiveMonitor pede isso a cada 15 s, 3 de cada vez. O proxy desiste em 12 s, mas a busca síncrona continua: foram **até 12 simultâneas**, com 36,6 s em média e 4 timeouts.
  - `GET /api/anomalias` devolve **todas** as decisões de todos os clientes e faz **uma consulta de feedback por linha** (~3.200 por chamada). O LiveMonitor chama a cada 2 s; foram ~958 mil consultas em 19 min.
  - **Efeito:** o monitor ficou 4–5× mais lento (ciclo de 131 → 306 s e ≥ 697 s; idade da leitura até 12 min), e o log chegou a 702 MB (P44).
- **O que se reaproveita** (regra do `CLAUDE.md`; nenhum endpoint nem serviço novo):
  - `IHistoricoService.BuscarHistoricoPorPeriodo(cliente, tag, inicio, fim)`, que já existe;
  - a regra de semelhança de `FeedbackAnomaliaAnaliseService.GerarAnaliseFeedbacks`, separada da consulta para ser aplicada em memória;
  - as variáveis do LiveMonitor (`MONITOR_HISTORY_MS`, `MONITOR_POLL_MS`);
  - os dublês `FakeBridgeHandler`/`RecordingHistory` e `tools/IAApi.LiveMonitor/tests/`.
- **Passos** (cada um com aprovação própria; nenhum muda a decisão de anomalia nem o laço do monitor):
  - **34.0 Mitigação sem código** (regra de operação):
    - nas sessões de medição, LiveMonitor fechado, ou aberto só numa fase registrada;
    - export só no fim;
    - na demo, até 34.1–34.4, abrir com poucas tags selecionadas e intervalo de histórico maior (ex.: `MONITOR_HISTORY_MS=60000`; mudança de configuração, exige aprovação; efeito a medir).
  - **34.1 `GET /api/anomalias` sem N+1, com o mesmo JSON:** ✅ **concluída em 2026-11-17 (sem commit)**
    - buscar os feedbacks com o mesmo *join* numa única consulta, agrupar por (cliente, tag) e aplicar a mesma regra em memória;
    - a resposta tem de sair **idêntica**: mesmos campos, ordem e valores de `FeedbackSemelhante`.
    - **Feito (confirmado no código e em teste):**
      - `FeedbackAnomaliaAnaliseService`:
        - o *join* virou `ConsultarFeedbacks()`, o mesmo de antes, sem as colunas `Descricao`/`AcaoTomada`, que a regra não usa;
        - a regra virou `AnalisarFeedbacks`, estática, sem banco e com o mesmo código;
        - `GerarAnaliseFeedbacks`, usado na predição (`PredictionPostDecisionAnalysisService`, `PostDecision.Feedback`), continua com uma consulta por chamada e o mesmo resultado;
        - novo `CarregarFeedbacksPorTag(clienteId?)`: uma consulta, ordenada pelo Id do feedback, agrupada por (cliente, tag) com comparação ordinal (= colação BINARY do SQLite).
      - `AnomaliaController.Listar`: 1 consulta das decisões + 1 dos feedbacks (só a primeira, se a lista vier vazia), em vez de 1 + N. Mesmo tipo anônimo, mesma ordem dos campos.
      - **Desempate do motivo mais comum:** a regra pega o primeiro grupo na ordem das linhas. A consulta por tag não tem `ORDER BY`. Sem índice em `ClienteId`/`TagName` nem em `AnomaliaId` (só a PK e `MotivoAnomaliaIAId`), o SQLite varre `FeedbackAnomaliasIa` na ordem do rowid (= Id). A consulta única ordena pelo Id do feedback e reproduz essa ordem. Há um teste em que o desempate depende da ordem do feedback, oposta à da anomalia.
    - **Teste** (`IAApi.Tests/AnomaliaListarEquivalenciaTests.cs`, SQLite em memória):
      - **referência congelada:** cópia do `Listar` e do `GerarAnaliseFeedbacks` do commit `7177744`, rodada no mesmo banco;
      - **base:** 240 decisões e 7 pares cliente/tag, com `c1` × `C1`, feedback de anomalia inexistente, feedback com tag diferente da anomalia, motivo nulo, empates de `DataDeteccao` e valores negativos;
      - JSON igual byte a byte, no controller e **pelo HTTP** (Kestrel em 127.0.0.1, só o `AnomaliaController`, com o formatador real do MVC);
      - **comandos SQL por chamada (contados por *interceptor*): 2, contra 241 antes**; lista vazia: 1;
      - `GerarAnaliseFeedbacks` (caminho da predição) igual ao de antes em 240 × 7 combinações;
      - **mutação** (feedback em ordem decrescente): 8 testes falham.
  - **34.2 Parâmetros opcionais em `GET /api/anomalias`** (`clienteId`, `desde`, `limite`): ✅ **concluída em 2026-11-17 (sem commit)**
    - **sem eles, a resposta é a de hoje** (contrato preservado);
    - ~~o LiveMonitor (`server/proxy.ts`, `src/api.ts`) passa `clienteId` e um limite compatível com o `mergeDecisions` (1.000);~~ **mudou na execução (pedido da responsável, 17/11): o LiveMonitor passa `clienteId` e `desde`, sem `limite`** (motivo abaixo);
    - o `Export-AnomaliasIaReal.ps1` passa `clienteId` e `desde`;
    - reduz, sem resolver, a exposição entre clientes (P34).
    - **Feito (confirmado no código e em teste):**
      - **IAApi:**
        - `clienteId`: igualdade exata, filtro no SQL. Com ele, a consulta de feedback também é só desse cliente;
        - `desde`: `DataDeteccao >= desde`, inclusivo, na mesma convenção de `DataDeteccao` (hora local da IAApi, sem fuso);
        - `limite`: `Take` depois do `ORDER BY DataDeteccao DESC` (as mais recentes). O `ORDER BY` é o mesmo de antes;
        - `limite < 1`, ou valor que não converte → HTTP 400.
      - **LiveMonitor:**
        - o proxy manda `clienteId` sempre e só repassa `since` → `desde` no formato `yyyy-MM-ddTHH:mm:ss[.f…]`. Outro formato → 404, sem chamar a IAApi;
        - o filtro por cliente no proxy fica, como defesa para IAApi anterior à 34.2;
        - `useMonitor`: a 1ª consulta traz todas as decisões do cliente. As seguintes passam `desde` = `dataDeteccao` mais recente recebida **menos 5 min** (`decisionsSince`, em `domain.ts`), para cobrir linhas gravadas fora de ordem. As repetidas saem pelo ID no `mergeDecisions`.
      - **Por que sem `limite` no LiveMonitor:**
        - hoje cada consulta traz tudo, e `mergeDecisions(…, max(1000, incoming.length))` guarda **todas** as decisões do cliente. A lista da sessão de teste, os contadores e o CSV do monitor usam essa lista;
        - com `limite=1000`, uma sessão com mais de 1.000 decisões (12 tags ≈ 720/h) perderia as mais antigas;
        - com `desde`, cada consulta já cai para os últimos ~5 min. O teto do `mergeDecisions` passou a `max(1000, acumuladas + novas)`, que guarda o mesmo que hoje.
      - **Export:** `?clienteId={Cliente}&desde={Inicio}`. Os filtros locais (cliente, `Inicio`, `Fim`) continuam, então o arquivo sai igual também com IAApi anterior à 34.2.
    - **Testes:**
      - **IAApi** (mesmo arquivo da 34.1), **22/22**:
        - cada parâmetro e a combinação dos três iguais à lista de antes, filtrada pelas mesmas regras;
        - `desde` exatamente igual ao `DataDeteccao` de uma linha → a linha vem;
        - pelo HTTP, `clienteId` + `desde` + `limite` chegam ao filtro; `limite=0`, `limite=abc` e `desde=ontem` → 400.
      - **LiveMonitor** (`npx vitest run`): **32/32** (eram 28) e `tsc --noEmit` sem erro. Novos:
        - rota do proxy com `clienteId`/`desde` e recusa de `since` malformado;
        - `decisionsSince`: volta à hora sem fuso, com offset −03:00 e +05:30;
        - **simulação de 1.100 consultas** com linhas gravadas 1 min fora de ordem: a lista acumulada e os alertas saem **iguais** aos da consulta completa, inclusive acima de 1.000 decisões;
        - mutação (folga 0): 2 testes falham.
      - **Export:** sem teste automatizado. Teste de fumaça com servidor HTTP falso em 127.0.0.1 (não é a IAApi): a versão de antes (HEAD) e a nova geram **o mesmo CSV** (SHA-256 igual); a nova pede `/api/anomalias?clienteId=PK2&desde=2026-11-11T15%3A06%3A00`.
    - **Limitações:**
      - `desde` é comparado como texto no SQLite, no formato do EF (`yyyy-MM-dd HH:mm:ss.FFFFFFF`). Não foi verificado se o banco real tem linhas gravadas fora do EF, em outro formato **[a validar]**. Se tiver, a IAApi pode não devolvê-las, e o filtro local do export não recupera o que não veio.
      - Linha gravada mais de 5 min depois do seu `DataDeteccao` só chega ao LiveMonitor quando ele for reaberto. Hoje `DataDeteccao = DateTime.Now` logo antes do `SaveChanges` (`AnomaliaHistoricoService`).
      - Efeito em sessão real (consultas por chamada, tempo do monitor) **não medido**: é o aceite de sessão desta tarefa.
  - **34.3 Histórico do controller só no período pedido:** ✅ **concluída em 2026-11-17 (sem commit)**
    - `TagHistoricoController` usa `BuscarHistoricoPorPeriodo(cliente, tag, agora − horas, agora)` no lugar das 24 h;
    - preservar o formato da resposta, a ordem, o filtro de `NaN`/infinito e o fallback "últimas 20 leituras";
    - se o período vier vazio (hoje `BuscarHistoricoPorPeriodo` lança exceção para trecho vazio, ver 6.1), cair no caminho atual de 24 h, com o mesmo resultado de hoje;
    - conferir que o período vai ao Bridge com a mesma convenção de hora (`DateTime.Now`, sem fuso) já usada pelo `OperationalRegimeBaselineProvider`;
    - esperado: ~120 pontos em vez de ~1.437 por chamada. O ganho de tempo no Bridge fica a medir (P10: pedaço de 2 h em 1–5 s com o Bridge livre);
    - o `TagTendenciaController` fica como está (o LiveMonitor não o chama).
    - **Feito (confirmado no código e em teste):**
      - `TagHistoricoController` primeiro chama `BuscarHistoricoPorPeriodo(cliente, tag, agora − horas, agora)`. Depois aplica o filtro de `NaN`/infinito, a ordem e o mesmo corte `DateTime.Now − horas` de antes, calculado depois da busca, como antes. O tipo anônimo da resposta e a ordem dos campos não mudaram.
      - **Hora:** `agora` é `DateTime.Now` com `Kind = Unspecified`. Assim o formato `"O"` vai ao Bridge sem offset (`2026-11-17T11:00:00.0000000`), como as datas vindas do próprio Bridge que o `OperationalRegimeBaselineProvider` repassa. Com `Kind = Local`, a URL levaria `-03:00`. O Bridge (`PowerServerCurrentTagsPropGet/Program.cs`, só leitura) lê com `DateTime.TryParse` e, na mesma máquina, consulta o mesmo intervalo nos dois casos.
      - **Volta ao caminho de antes** (`BuscarHistorico`, 24 h), **sem mudança nele**, quando:
        - `horas ≤ 0`, ou maior que `Bridge:HorasHistorico` (lida como no `BridgeHistoricoService`, padrão 24). O caminho de antes nunca mostrava mais do que essa janela. Também cobre `horas` enorme, que antes dava 400;
        - o período falha com exceção que não seja de transporte. Inclui o trecho vazio (`InvalidOperationException`) e o HTTP de erro do Bridge (ex.: o 500 "open operation … 00:00:03" de 16/11), que antes também ia para as 24 h;
        - nada sobra depois do corte. Aí vale o "últimas 20 leituras" das 24 h, como antes.
      - **Tempo limite ou Bridge inacessível** (`TaskCanceledException`/`HttpRequestException` como exceção interna): **não** tenta as 24 h, porque usaria o mesmo transporte e só dobraria a espera. Devolve o mesmo 400 de antes, com a mesma mensagem.
      - `IHistoricoService`, `BridgeHistoricoService`, o `TagTendenciaController` e o laço do monitor não mudaram. O construtor do controller ganhou `IConfiguration`, que já está na DI.
      - O IAFront (`TendenciaAnomaliaCard.tsx`) chama `/tags/historico?tagName=…`, outra rota, sem o cliente no caminho. Não passa por este controller.
    - **Testes** (`IAApi.Tests/TagHistoricoPeriodoTests.cs`, **130/130**, offline):
      - **referência congelada:** cópia do `TagHistoricoController` do commit `45f17fa`, rodada sobre os mesmos dados;
      - **120 combinações** (5 conjuntos × 8 valores de `horas` × 3 valores de `Bridge:HorasHistorico`): status e JSON iguais aos de antes. Conjuntos: 30 h com `NaN`/±infinito; período vazio; últimas 2 h só com `NaN`; nada nas últimas 25 h, com exceção ou com lista vazia (404). `horas`: 2, 1, 6, 24, 25, 0, −3 e `int.MaxValue`. `HorasHistorico`: ausente, 12 e inválido;
      - nas mesmas combinações, as chamadas: **1 período de exatamente `horas` e nenhuma de 24 h** quando o período tem leitura válida; 1 + 1 quando não tem; só a de 24 h com `horas` fora do intervalo;
      - período sem fuso (`Kind = Unspecified`), terminando no momento da chamada; resposta de 2 h com 100–120 pontos;
      - timeout e conexão recusada: o mesmo 400 de antes, **sem** a segunda busca; HTTP 500 do Bridge no período: cai nas 24 h, com o mesmo 200;
      - um `IHistoricoService` que devolve leituras fora do período: o mesmo corte de antes;
      - **com o `BridgeHistoricoService` real** e o `FakeBridgeHandler` (transporte falso, nada sai do processo): **1 requisição** `/historico?tagName=…&inicio=…&fim=…`, sem `horas` e sem offset, com 2 h entre `inicio` e `fim` (antes: `?tagName=…&horas=24`), e o mesmo JSON de antes. Também o período vazio (2 requisições, a 2ª com `horas=24`), o timeout (1 requisição) e o HTTP 500 no período;
      - **mutação** (7 alterações no controller, cada uma desfeita em seguida): `Kind` Local → 2 testes falham; sem a volta às 24 h → 26; volta às 24 h também no timeout → 3; sem o teto de `Bridge:HorasHistorico` → 20; sem o corte depois da busca → 1; sem o filtro de `NaN` no período → 23. Um corte 1 min mais cedo não muda o resultado (o período já começa depois dele), e nenhum teste falha.
    - **Limitações:**
      - Ganho no Bridge **não medido**: são ~120 pontos em vez de ~1.437 por chamada, mas o tempo com o Bridge real é o aceite de sessão.
      - Leitura com data posterior ao `agora` da IAApi (relógios diferentes entre IAApi e Bridge) ficaria de fora no período e entraria nas 24 h. Na mesma máquina não deve ocorrer **[a validar]**.
      - Com período vazio ou HTTP de erro, são duas buscas (2 h + 24 h), até 2 × 60 s. O proxy do LiveMonitor espera por isso (34.4).
  - **34.4 LiveMonitor sem abandonar buscas no Bridge:** ✅ **concluída em 2026-11-17 (sem commit)**
    - na rota de histórico, timeout do proxy ≥ o da IAApi (60 s; sugestão de 65 s), para não disparar uma nova busca da mesma tag enquanto a anterior roda;
    - intervalo padrão de histórico maior (sugestão de 60 s; o gráfico tem 1 ponto/min);
    - testes em `tests/proxy.test.ts` e no *polling*.
    - **Fora do escopo:** cancelamento de ponta a ponta no `BridgeHistoricoService` (síncrono; mexe no histórico de toda leitura; ver tarefa 22, passo 3).
    - **Mudou na execução:**
      - **timeout de 125 s em vez de 65 s:** com a 34.3, a IAApi pode fazer duas buscas no Bridge (período vazio ou HTTP de erro → 24 h), de até 60 s cada. Para o proxy só desistir depois da IAApi, ele espera 2 × 60 s + 5 s;
      - **uma busca por tag no proxy**, além do timeout: se um pedido de histórico de um cliente/tag chega enquanto outro está em curso na IAApi, ele espera a mesma resposta, sem nova chamada. O fechamento da página não cancela mais a chamada de histórico à IAApi (cancelar no proxy não cancelava o Bridge; só abria caminho para uma busca repetida). Isso cobre também troca de seleção de tags, recarga da página e duas abas abertas.
    - **Feito (confirmado no código e em teste):**
      - `server/proxy.ts`: rota de histórico com `HISTORY_TIMEOUT_MS = 125000` e a busca única por caminho (`historyInFlight`). As outras rotas continuam com 12 s (`TIMEOUT_MS`) e são canceladas quando a página fecha. A mensagem do 502 diz o tempo da rota.
      - Padrão de `MONITOR_HISTORY_MS`: **60 s** (era 15 s); o mínimo de 5 s continua. Para voltar ao de antes, `MONITOR_HISTORY_MS=15000` no `.env`.
      - Navegador (`useMonitor`, `polling.ts`) sem mudança: o ciclo do histórico só começa o próximo depois de terminar, com até 3 tags em paralelo.
      - `README.md` do LiveMonitor atualizado (tabela de variáveis e parágrafo do histórico).
      - **Cancelamento de ponta a ponta continua fora do escopo** (ver acima).
    - **Testes** (`npx vitest run`): **39/39** (eram 32) e `tsc --noEmit` sem erro. Novos:
      - `proxy.test.ts`: padrão de 60 s e mínimo de 5 s; histórico **não** aborta aos 120 s e aborta aos 125 s (502 com "125 segundos"); decisões continuam abortando em 12 s; 2 pedidos da mesma tag → **1** chamada à IAApi e a mesma resposta, outra tag → outra chamada, e um pedido depois do fim → nova chamada; página fechada → chamada à IAApi **não** abortada, e o pedido seguinte da mesma tag se junta a ela; decisões continuam abortadas quando a página fecha;
      - `polling.test.ts`: 12 tags com busca de 36,6 s (a média de 16/11), 10 min de *polling*: no máximo **3** simultâneas e **nenhuma** tag repetida enquanto a anterior roda;
      - **mutação** (cada uma desfeita em seguida): timeout de 65 s → 1 teste falha; sem a busca única → 2; fechar a página volta a cancelar a chamada (código de antes, com 125 s) → 3; padrão de 15 s → 1.
    - **Limitações:**
      - A busca única vale por processo do LiveMonitor. Dois LiveMonitors abertos (ou outro cliente da rota) ainda somam buscas.
      - Uma resposta da IAApi que demore mais de 125 s (não deveria, pelos timeouts de 60 s) seria abandonada como antes.
      - Com o padrão de 60 s, o gráfico e o "último valor recebido do histórico" atualizam a cada ~1 min em vez de ~15 s. As decisões continuam a cada 2 s.
- **Arquivos:** `Controllers/AnomaliaController.cs`, `Services/FeedbackAnomaliaAnaliseService.cs`, `Controllers/TagHistoricoController.cs`, `tools/IAApi.LiveMonitor/server/proxy.ts`, `src/api.ts`, `src/useMonitor.ts` (se preciso), `tools/Cp300Export/Export-AnomaliasIaReal.ps1` e README; testes novos em `IAApi.Tests/` e `tools/IAApi.LiveMonitor/tests/`. **[17/11] 34.3–34.4:** `Controllers/TagHistoricoController.cs`, `tools/IAApi.LiveMonitor/server/proxy.ts` e `README.md`; testes em `IAApi.Tests/TagHistoricoPeriodoTests.cs` (novo), `tests/proxy.test.ts` e `tests/polling.test.ts`. `src/` não mudou.
- **Não muda:** a decisão de anomalia, o laço do monitor, `IHistoricoService`, `BridgeHistoricoService` e o contrato HTTP quando os parâmetros novos não são enviados.
- **Aceite:**
  - **offline:**
    - ✅ (17/11) JSON de `GET /api/anomalias` igual ao atual numa base de teste com feedbacks (comparação de ouro);
    - ✅ (17/11) número de comandos SQL por chamada constante (≤ 2), sem crescer com o número de linhas, contado por *interceptor* ou *logger* no teste;
    - ✅ (17/11) histórico com 1 chamada `BuscarHistoricoPorPeriodo` de ~2 h e nenhuma de 24 h, com a mesma resposta numa base fixa, inclusive período vazio;
    - testes do LiveMonitor; suíte completa (isolamento conferido antes); `Compare-Replay.ps1` com 0 diferenças, como sanidade. ✅ **Para 34.1–34.2 (17/11):** LiveMonitor 32/32; suíte completa **1168/1168**; `Compare-Replay.ps1` **0 diferenças em 12 execuções, sem e com `-HistoricoCausal`**. ✅ **Para 34.3–34.4 (17/11):** LiveMonitor **39/39**; suíte completa **1298/1298** (1168 + 130 da 34.3); `Compare-Replay.ps1` **0 diferenças em 12 execuções, sem e com `-HistoricoCausal`**;
  - **sessão** (com aprovação): 30 min com o LiveMonitor aberto nas 12 tags e PERF_DIAG.
    - `Preparation.History` do monitor dentro de ±20 % do valor sem o LiveMonitor (4,9 s em 16/11);
    - 0 timeouts; histórico do LiveMonitor com ≤ 3 buscas simultâneas no Bridge;
    - consultas de feedback por chamada ≤ 2.
- **Risco:** baixo a médio (rotas de leitura usadas pela demo e pelo export; contrato preservado). **Esforço:** M.
- **Rollback:** reverter o commit de cada passo; LiveMonitor com os valores padrão.

### 35. (Ambiente) Aplicar a migration RC-5 no banco local e avisar quando houver migration pendente (P43) — ✅ **35.0, 35.1 e 35.2 CONCLUÍDAS em 2026-11-17 (migration aplicada no banco local e confirmada na sessão 6.0b; sem commit); 35.3 opcional, não aprovada**
- **Resultado da 35.2 (sessão 6.0b, 17/11, 11:44–13:01; `MEDICAO_ETAPA0.md` §10.8; só leitura do log e de uma cópia do banco):**
  - **0** linhas com `no such column`, `MapaEstados` ou `SQLite Error` no log, contra 270 em 16/11;
  - `Preparation.RegimeBaseline` com `Status=Succeeded` em **448 de 448** predições (PK2 413, PK7 35), média de 0,3 ms (era 51,4 ms, com a exceção);
  - "Baseline estatístico: global" em 448 de 448;
  - na cópia do banco (`dados/sessao_6_0b/`), 33 migrations (última: RC-5), coluna `MapaEstados` presente, `TagsRegimesOperacionaisIa` e `TagsRegimesComponentesIa` com 0 linhas, `quick_check = ok`.
  - **PK2:** o caminho agora é "sem configuração" → baseline global, o mesmo de antes, mas sem exceção. Não houve comparação predição a predição (dados de outra sessão). **PK7:** sem regime, nada a registrar.
  - **Aceite da 35.2:** ✅ sem o erro e sem mudança de decisão no PK2 (mesmo baseline).
  - **Efeito colateral favorável [inferência]:** a predição ficou mais rápida, porque não há mais a exceção em toda predição (§10.3, junto com a 36.2 e o reuso).
  - **Para a RC-12:** o banco não bloqueia mais. Continua faltando o aviso da 35.3, e a cópia de segurança antes de qualquer cadastro deve conferir que a IAApi está mesmo parada (P45).
- **Problema** (P43; confirmado em log e no código):
  - O `ia_config.db` local não tinha a coluna `MapaEstados`, que vem da migration `20261113160248_RC5_AddTagRegimeComponente`. **[17/11] Corrigido pela 35.1.**
  - Em 16/11, **270 de 270** predições falharam ao ler `TagsRegimesOperacionaisIa`, e o provider caiu em silêncio no baseline global.
  - A IAApi não aplica nem confere migrations ao subir (continua assim; é a 35.3).
  - ~~Hoje, provavelmente sem efeito no PK2 (sem regime cadastrado em 13/11) [histórico a validar]. PK7 não verificado.~~ **[17/11] Confirmado no banco:** `TagsRegimesOperacionaisIa` tem **0 linhas** (nenhum cliente, nem PK2 nem PK7). O P43 não mudou nenhuma decisão até aqui, e a 35.1 também não muda. **A RC-12 não teria efeito, sem aviso** (agora a coluna existe; o aviso continua faltando, 35.3).
- **Passos** (cada um com aprovação própria):
  - **35.0 Conferência só de leitura** (exige aprovação, porque abre o banco local, que tem configuração dos clientes):
    - com a IAApi parada, `dotnet ef migrations list` para ver as aplicadas e as pendentes;
    - contagem das linhas de `TagsRegimesOperacionaisIa` por cliente, sem expor outros valores;
    - registrar se o PK7 tem regime: isso decide se a 35.1 pode mudar decisões do PK7.
  - **35.1 Cópia de segurança e aplicação** (exige aprovação; muda o banco):
    - IAApi parada; copiar `ia_config.db`, `-wal` e `-shm` para uma pasta fora do controle de versão;
    - `dotnet ef database update`.
    - A RC-5 é aditiva: coluna `MapaEstados` anulável e tabela `TagsRegimesComponentesIa` vazia.
    - Se a 35.0 mostrar outras migrations pendentes, parar e relatar antes de aplicar.
    - Não cadastrar regime nem ligar chaves.
  - **35.2 Conferência na próxima sessão:**
    - 0 linhas `no such column`;
    - PK2 com `RegimeBaseline` "sem configuração", decisão igual à de hoje;
    - PK7: se tiver regime, a decisão pode mudar (o regime volta a valer). Registrar antes e depois.
  - **35.3 (Código, opcional) Aviso de migration pendente:**
    - na subida, `Database.GetPendingMigrations()` → `LogError` com os nomes, **sem aplicar**;
    - quando a consulta de regime falhar, o provider registra um Warning claro, com limite de frequência (hoje só aparece o `fail:` do EF);
    - expor no "sinal de vida" (tarefa 19);
    - o fail-open fica como está;
    - testes offline com SQLite temporário sem a coluna.
- **Não fazer:** aplicar migrations automaticamente na subida, porque mudaria o banco sem decisão humana.
- **Aceite:**
  - 35.0 registrada;
  - 35.1 com cópia conferida (tamanho e abertura);
  - 35.2 sem o erro e sem mudança de decisão no PK2;
  - 35.3 com testes verdes e suíte completa.
- **Resultado da 35.0 (2026-11-17, só leitura; aprovada pela responsável):**
  - IAApi parada: nenhum processo da API e nada escutando na porta 5145 (só processos do VS Code e do MSBuild).
  - Runtime (`IAApiApplicationServiceCollectionExtensions.cs:28-29`) e design-time (`Data/AppDbContextFactory.cs`) usam o **mesmo** arquivo relativo `ia_config.db`, na raiz do projeto (ignorado pelo git, `.gitignore:6`).
  - Para não tocar no original antes da cópia, a leitura foi feita numa **segunda cópia** (no scratchpad da sessão), tirada da cópia de segurança da 35.1. Contagens e metadados sem valores de linha.
  - `PRAGMA integrity_check` = `ok`; `journal_mode` = `wal`.
  - **Migrations:** 33 no repositório; **32 aplicadas** (a última, `20261002183911_B325_AddRichBehaviorSnapshotIdentity`); **só a RC-5 pendente**. Confirmado também por `dotnet ef migrations list` (1 linha `(Pending)`).
  - `dotnet ef migrations has-pending-model-changes`: "No changes have been made to the model since the last migration".
  - `dotnet ef migrations script 20261002183911_B325_AddRichBehaviorSnapshotIdentity 20261113160248_RC5_AddTagRegimeComponente`: só `ALTER TABLE ... ADD "MapaEstados" TEXT NULL`, `CREATE TABLE "TagsRegimesComponentesIa"`, `CREATE UNIQUE INDEX` e a linha no `__EFMigrationsHistory`, numa transação. Nenhuma tabela é reconstruída.
  - **Regimes:** `TagsRegimesOperacionaisIa` com **0 linhas** → **PK7 sem regime cadastrado** (e PK2 também). A 35.1 não muda decisão de nenhum cliente.
- **Resultado da 35.1 (2026-11-17, aprovada pela responsável; sem commit):**
  - **Cópia de segurança** (10:26:14, IAApi parada) em `C:\Users\Laura Marrari\Documents\IA MARRARI\backup_ia_config_2026-11-17\`, fora do controle de versão, com `SHA256SUMS.txt`:

    | Arquivo | Bytes | SHA-256 |
    |---|---:|---|
    | `ia_config.db` | 1.392.640 | `9C9ADE74B99B1012D637E821E73960FDC0E43CAD8CDBB21BA304D338D247882C` |
    | `ia_config.db-wal` | 4.124.152 | `5CC1F6A134EE88EAD22ED3CB29BCEED1A98BEAC77202D0AA86C637AB3875FBB7` |
    | `ia_config.db-shm` | 32.768 | `0268CEAAFD0C6CF44D7A602C0E3F3440FC1C09F253AF13211E40BF1A9D82CB99` |

    - hashes do original e da cópia iguais nos 3 arquivos; conferidos de novo no fim da sessão (iguais, mesmo tamanho);
    - **abertura conferida:** uma cópia dos 3 arquivos abriu com `integrity_check = ok` (é a cópia usada na 35.0).
  - **Efeito colateral esperado (registrado):** o `dotnet ef migrations list` da 35.0 abriu o original e, ao fechar a última conexão, o SQLite consolidou o `-wal` no `.db` e apagou o `-wal` e o `-shm` (checkpoint normal). Antes de aplicar, o conteúdo foi comparado com o da cópia: **mesmas contagens, mesmo SHA-256 do conteúdo de cada tabela, mesmo schema**, `integrity_check = ok`.
  - **Aplicação:** `dotnet ef database update 20261113160248_RC5_AddTagRegimeComponente --no-build` (alvo explícito, para não passar da RC-5). Saída: `Applying migration '20261113160248_RC5_AddTagRegimeComponente'. Done.` Depois, `dotnet ef migrations list` sem nenhuma `(Pending)`.
  - **Schema depois:**
    - `TagsRegimesOperacionaisIa` com a coluna nova `MapaEstados TEXT NULL` (0 valores não nulos) e as 11 colunas antigas iguais;
    - tabela `TagsRegimesComponentesIa` criada (`Id`, `ConfiguracaoId`, `Ordem`, `TagRegime`, `MapaEstados`, `ToleranciaEstado`), FK para `TagsRegimesOperacionaisIa(Id)` com `ON DELETE CASCADE`, `CHECK ("Ordem" >= 2)` e índice único novo `IX_TagsRegimesComponentesIa_ConfiguracaoId_Ordem`; nenhum índice removido;
    - `integrity_check = ok`.
  - **Dados existentes iguais** (contagem por tabela; e SHA-256 do conteúdo de cada tabela, sem a coluna nova):

    | Tabela | Antes | Depois |
    |---|---:|---:|
    | `AnomaliasDetectadas` | 3199 | 3199 |
    | `RuntimeRolloutSnapshots` | 430 | 430 |
    | `PerfisIa` | 13 | 13 |
    | `TagsIaConfig` | 13 | 13 |
    | `TagsComportamentosOcorrenciasIa` | 10 | 10 |
    | `TagsComportamentosSnapshotsIa` | 6 | 6 |
    | `GrupoAnaliseTagsIa` | 3 | 3 |
    | `TagsComportamentosIa` | 2 | 2 |
    | `GruposAnaliseIa` | 1 | 1 |
    | `TagsRegimesOperacionaisIa` | 0 | 0 |
    | as outras 17 tabelas antigas | 0 | 0 |
    | `__EFMigrationsLock` (já existia) | 0 | 0 |
    | `__EFMigrationsHistory` | 32 | **33** (+ RC-5) |
    | `TagsRegimesComponentesIa` | não existia | **0** |

    - a única tabela antiga com conteúdo diferente é `__EFMigrationsHistory` (a linha da RC-5).
  - **Não feito:** nenhum regime cadastrado, nenhuma chave ligada, IAApi não iniciada, nenhum código alterado. O `git status` continua sem mudanças de código (o `ia_config.db` é ignorado).
  - **Observação à parte (não tratada):** o build mostrou `NU1903` (`SQLitePCLRaw.lib.e_sqlite3` 2.1.11 com vulnerabilidade alta conhecida, GHSA-2m69-gcr7-jv3q). Já existia; fica para avaliar fora desta tarefa.
- **Rollback** (atualizado em 17/11):
  - **(a) Desfazer só a RC-5, mantendo o que a IAApi gravar depois de 17/11** (preferível se a IAApi já tiver rodado): com a IAApi parada, na raiz do projeto, `dotnet ef database update 20261002183911_B325_AddRichBehaviorSnapshotIdentity`. O `Down` apaga `TagsRegimesComponentesIa` e a coluna `MapaEstados` (no SQLite, o EF reconstrói `TagsRegimesOperacionaisIa`; hoje com 0 linhas). Perde só o que tiver sido cadastrado nessas duas estruturas. Conferir com `dotnet ef migrations list` (RC-5 volta a `(Pending)`).
  - **(b) Voltar ao estado exato de 17/11, 10:26** (perde tudo o que a IAApi gravou depois, como anomalias e snapshots): com a IAApi parada, mover para fora o `ia_config.db` atual e **também** o `-wal` e o `-shm`, se existirem (não misturar com os da cópia); copiar os 3 arquivos de `backup_ia_config_2026-11-17\` para a raiz do projeto; conferir os SHA-256 com o `SHA256SUMS.txt` **antes** de abrir o banco (abrir consolida o `-wal` e muda os hashes).
  - Na 35.3, reverter o commit.
- **Risco:** baixo (aditivo; confirmado que nenhum cliente tem regime cadastrado). **Esforço:** P.
- **Ordem:** antes da RC-12 (dependência acrescentada na tabela RC), da 6.4 e da demo.

### 36. (Ferramenta) Log da sessão com horário, sem o SQL do EF e com codificação conhecida (P44) — 🔶 **36.1 e 36.2 FEITAS e VALIDADAS em sessão real (2026-11-17, sessão 6.0b; sem commit); 36.3 e 36.4 abertas; 36.5 (P45) proposta, não aprovada**
- **Validação na sessão 6.0b (17/11; `MEDICAO_ETAPA0.md` §10.7; só leitura do log `dados/logs/iaapi_20261117_114435.log`):**
  - **Horário:** ✅ **18.527 de 18.527** cabeçalhos do `ILogger` com `yyyy-MM-dd HH:mm:ss`; nenhum `info:`, `warn:` ou `fail:` sem horário.
  - **SQL do EF:** ✅ **0** `Executed DbCommand`. Não houve falha do EF na sessão, então não deu para ver um `Failed executing DbCommand` aparecendo.
  - **Tamanho:** ✅ registrado: 15,6 MB em 77 min (**~12 MB/h**), contra 702 MB em 87 min em 16/11.
  - **Continua:**
    - 46.890 linhas de `Console.WriteLine` sem horário (tarefa 17);
    - arquivo na página de código do console, com acentos trocados (36.3).
  - **Efeito no tempo [inferência, não isolado]:** a finalização caiu de 347 para 37 ms em média (p95 de 2,3 s para 0,1 s) e a parte da predição fora do Bridge de ~0,9 para ~0,1 s. Parte disso parece vir de não gravar mais cada comando SQL no log.
  - **Efeito colateral:** o log não mostra mais as consultas ao SQLite. A contagem do P42 (~958 mil consultas) não pode ser refeita pelo log, e o aceite da 34 deve usar o tempo do monitor e do `GET /api/anomalias`.
  - **Aceite da 36:** ✅ horário; ✅ sem `Executed DbCommand`; ✅ tamanho por hora registrado.
- **36.5 (Ferramenta, proposta em 17/11; não aprovada) — `Stop-IAApi.ps1` quando o processo não termina em 15 s (P45):**
  - **Evidência:**
    - na sessão 6.0b, o script saiu com código 3 (o `iaapi.pid.json` ficou);
    - o log para às 13:01:35, no meio da busca síncrona de 24 h da PK2.TAG27 ao Bridge, sem nenhuma linha depois;
    - horas depois, o processo já não existia.
  - **Causa não verificada** (hipóteses: E/S de rede pendente no kernel; antivírus ou indexação).
  - **Proposta:**
    - esperar até ~60 s, informando a cada 15 s;
    - gravar a hora do `Stop` e a última linha do log ao lado do log;
    - na saída 3, orientar a conferência antes de mexer no banco: `-Diagnostico`, porta 5145 e abertura exclusiva de `ia_config.db`, `-wal` e `-shm`.
  - **Só ferramenta:** nenhum efeito na detecção.
  - **Testes:** o `Stop-IAApi.ps1` não tem testes. Seria um `tools/Stop-IAApi.Tests.ps1` novo, no padrão do `Start-IAApiComLog.Tests.ps1`, com um processo falso e sem a IAApi.
  - **Rollback:** reverter o script.
  - **Risco:** baixo. **Esforço:** P.
  - **Até lá (regra de operação):** antes de copiar o banco ou aplicar migration (35.1, 27.3b, D3 da 37), conferir o PID, a porta e a abertura exclusiva dos três arquivos, como foi feito em 17/11.
- **Feito em 17/11 (36.1 e 36.2, aprovadas pela responsável; sem commit):**
  - **36.1 (causa confirmada em teste):** sem `Logging:Console:FormatterName`, o provedor de console escolhe o formatador `simple` copiando as opções **antigas** (`Logging:Console:TimestampFormat`) e **descarta** `Logging:Console:FormatterOptions`. O script só definia `FormatterOptions__TimestampFormat`; por isso o horário nunca saiu. As duas hipóteses do plano ("chave não lida como esperado"; "outro formatador ativo") se resumem a isso: a chave não é lida porque nenhum formatador foi nomeado.
    - Teste novo `IAApi.Tests/Monitoring/ConsoleLogFormatoSessaoTests.cs` (5 testes, **5 de 5**): monta o host como o `Program.cs` (`WebApplication.CreateBuilder`, sem iniciar servidor), com configuração em memória, e lê o que o console de fato escreveu. (1) só `FormatterOptions` → **sem** horário (reproduz 16/11); (2) com `FormatterName=simple` → `2026-… info: …`; (3) a chave antiga também funcionaria, mas é a API obsoleta (descartada); (4) SQL do EF em `Warning` some em `Information` e mantém `Warning`/`Error`, sem afetar outras categorias; (5) sem filtro o `Executed DbCommand` aparece (o caso de 16/11).
    - Confirmado em log (16/11): as linhas saíram como `info: Microsoft.Hosting.Lifetime[14]`, e o `config.json` da sessão mostra que a variável do horário **foi** definida. Confirmado no código: o `Program.cs` não configura logging e o `appsettings*.json` não define `FormatterName`.
  - **36.2 (`tools/Start-IAApiComLog.ps1`):**
    - `Logging__Console__FormatterName = simple` acrescentado (corrige o horário);
    - `Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command = Warning` acrescentado (só a sessão; `appsettings*.json` não muda; as falhas do EF continuam no log);
    - **`-ReusarHistorico` (pedido para a sessão 6.0b):** liga `IAAPI_EXPERIMENT_REUSE_PREDICTION_HISTORY=1`; desligado por padrão (a variável é **sempre** definida, `0` sem o switch, para um `1` esquecido na janela não ligar o reuso); recusa subir fora de Development (o gate do experimento só liga nesse ambiente), antes de criar arquivos; gravado no `config.json` (`ReusarHistorico` e a variável); independente do `-PerfDiag`;
    - **atenção:** definir a variável na janela antes de chamar o script **deixou de funcionar** (o script a sobrescreve com `0`); a 6.0b usa `-ReusarHistorico`;
    - todas as variáveis novas estão gravadas no `config.json`; README (`tools/README.md`) atualizado.
  - **Testes do script:** `tools/Start-IAApiComLog.Tests.ps1` passou de 25 para **51 verificações, todas aprovadas**. A seção nova **executa o script** com um `dotnet` falso no PATH (`.cmd` temporário que só imprime as variáveis), sem build, logs numa pasta temporária e porta livre: a IAApi real não sobe, e não há acesso a Bridge, banco ou rede. Cobre `FormatterName`, horário, filtro do EF, `-ReusarHistorico` (`0`/`1`/recusa em Production sem criar pasta), variáveis esquecidas na sessão e `config.json`.
  - **Não validado:** uma subida real. Falta confirmar no log da próxima sessão que toda linha `info:`/`warn:`/`fail:` tem data e hora e que não há `Executed DbCommand`.
  - **Impacto na detecção:** nenhum (só variáveis de ambiente do processo filho e um teste; nenhuma linha de código de produção foi alterada). **Rollback:** reverter `tools/Start-IAApiComLog.ps1`, `tools/Start-IAApiComLog.Tests.ps1`, `tools/README.md` e apagar `IAApi.Tests/Monitoring/ConsoleLogFormatoSessaoTests.cs`.
- **Problema** (P44; confirmado em log):
  - o log de 16/11 saiu **sem data e hora** no início das linhas, embora o script defina `Logging__Console__FormatterOptions__TimestampFormat` (as outras variáveis tiveram efeito);
  - **960 mil** entradas `Executed DbCommand` do EF (`LogLevel:Default = Information`) somaram **702 MB** em 87 min;
  - o texto sai na página de código do console (cp850).
- **Passos** (cada um com aprovação própria):
  - **36.1 Descobrir, offline, por que o horário não saiu:**
    - teste em `IAApi.Tests` que monta o host com a mesma variável em configuração de memória e confere as opções do formatador de console (`SimpleConsoleFormatterOptions.TimestampFormat`) e o formatador escolhido;
    - não sobe a IAApi nem o monitor;
    - hipóteses: a chave não é lida como esperado; outro formatador ativo.
  - **36.2 Script `Start-IAApiComLog.ps1`:**
    - corrigir a variável do horário conforme o resultado da 36.1;
    - acrescentar `Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command = Warning` (as falhas do EF continuam no log, como as do P43);
    - gravar as duas no `config.json`; README; `Start-IAApiComLog.Tests.ps1`.
    - Só a sessão muda; o `appsettings*.json` não.
  - **36.3 Codificação:**
    - documentar no `tools/README.md` que o arquivo sai na página de código do console e como lê-lo;
    - avaliar (é código, exige aprovação) gravar em UTF-8.
  - **36.4 (Opcional) Tamanho:** o log cresce sem rotação (README do script). Avaliar teto ou aviso de tamanho.
- **Aceite:**
  - teste da 36.1 explicando a causa;
  - testes do script verdes;
  - na próxima sessão: toda linha de log com data e hora; nenhuma `Executed DbCommand` (as `Failed executing DbCommand` continuam); tamanho por hora registrado.
- **Rollback:** reverter o script e o README. **Risco:** baixo. **Esforço:** P.
- **Relação:** P27 (passo a, "com data e hora"); tarefa 17 (`Console.WriteLine` continua sem horário); tarefa 6 (tabela por ciclo).

### 37. (Produto, demo) Configuração pela interface: tags monitoradas, janela de treino por tag e associações entre tags — ⏳ **ABERTA (registrada em 2026-11-17; decisões de desenho tomadas em 17/11; [17/11] D2a feito; [17/11] D2b-1 feito; [17/11] D3a feito (commit `a8b1a3f`); [17/11] D3b feito (commit `d240b6d`); [17/11] D2b-2 feito (commit `1a5a31d`); [18/11] D3c feito nas fases 0 a 6 (T37 aplicada no `ia_config.db`; fase 7 pendente); os demais passos sem aprovação)**
- **Documento:** `Docs/PLANO_PRODUTO.md`, com o levantamento completo, o nível de evidência de cada item, o desenho e as decisões.
- **Decisões da responsável (17/11; `PLANO_PRODUTO.md` §8):**
  1. Configuração no IAFront; o LiveMonitor continua só de leitura.
  2. IAFront e LiveMonitor juntos, com proxy no IAFront; **a API e o CORS não mudam** (D1).
  3. Gravar usa **exatamente o perfil simulado**: `simulacaoId` obrigatório com período, sem recalcular; `409` se o id venceu ou se o perfil atual mudou desde a simulação (D2 = 27.3a).
  4. Tabela de versões do perfil **na demo**, com backup antes da migration, nos padrões da 35.1 e da 35.2 (D3 = 27.3b).
  5. **Limites dos avisos: proposta para aprovação** (`PLANO_PRODUTO.md` §3.2). **[17/11] ✅ Aprovados**, configuráveis por cliente (seção `TreinoPerfil`, §9.2). Calibrada com o `dados/cp300_09a13nov.csv`: janelas de 24 h e de 3 h, limpas e com falha, com o mesmo IQR do treino. O script reproduz o `p3b_sem.stdout`. Foi só leitura do CSV, sem compilar, testar, rodar replay nem chamar a API.
     - **Bloqueios:** período invertido ou no futuro; mais de 7 dias; menos de 720 pontos (recusaria o treino de 30/10).
     - **Avisos:** menos de 24 h; buraco ≥ 15 min ou cobertura < 95 %; zeros > 50 % (pega TAG28 77 % e TAG32 97 % de 30/10, sem avisar o rodízio normal, que chega a 39 %); valor constante não nulo ≥ 15 min (limpas: até 5; congelamentos do preset 3: 20 e 30); IQR remove ≥ 10 % (pega o P01 da TAG24, 21 %); ≥ 1 anomalia registrada no período; mudança grande (|Δmédia| > 2 desvios ou razão de desvios fora de [0,5; 2]).
     - **Achado:** zeros e outliers não distinguem uma janela limpa de uma com falha. No runtime, só o congelamento e as anomalias registradas indicam contaminação; a trava da TAG73 continua offline.
     - **Limite da evidência:** dados do simulador; os limites ficam por cliente, em configuração, e devem ser recalibrados com dados da planta.
  6. Regime na demo: configurar e simular pela tela. **Ativar só se a RC-12 passar num ensaio antes da demo** (D8 ganha o ensaio da RC-12; D9 ativa só se ele passar e com aprovação no dia).
     - ~~**Em aberto:** a tarefa 6 continua como pré-requisito da RC-12 e não está feita. A responsável decide antes da D8 se a mantém (a ativação provavelmente fica fora da demo) ou se a dispensa só para o ensaio e a demo.~~ **[17/11] Resolvido:** da tarefa 6, a RC-12 depende só da 6.0b (feita), com o `HistoricoCausal` ligado; a 6.1–6.3 fica pausada.
- **Segunda rodada de decisões (17/11; `PLANO_PRODUTO.md` §9):**
  7. Limites do §3.2 aprovados, configuráveis por cliente; bloqueios (7 dias, 720 pontos) também configuráveis.
  8. Nomes escolhidos por Claude seguindo o padrão do projeto (§9.2):
     - treino: `POST /api/tags/treinar-perfil` (sem período = hoje; com `inicio`/`fim` = simula; com `simulacaoId` + `gravar: true` = grava o simulado), `GET /api/tags/perfis/{clienteId}/{tagName}`, `POST /api/tags/perfis/{clienteId}/{tagName}/restaurar-anterior`;
     - versões: tabela `PerfisVersoesIa` (entidade `TagPerfilVersaoIa`), migration `T37_AddTagPerfilVersao`;
     - regime: `api/regimes-operacionais` (`GET {clienteId}`, `GET {clienteId}/{tagName}`, `POST`, `PUT {id}`, `POST simular`, `PATCH {id}/ativar`, `PATCH {id}/desativar`, `DELETE {id}`);
     - limites: seção `TreinoPerfil` (`Limites`, `LimitesPorCliente`, `SimulacaoValidadeMinutos`), fora de `AnomalyDetection`, padrões na classe, `appsettings.json` sem mudança.
  9. Validade da simulação: 15 min.
  10. Leitura do §3.3 confirmada: com período, gravar exige `simulacaoId`; o `Gravar = true` que recalculava sai.
  11. Script de calibração em `tools/CalibracaoAvisosTreino/` com README: **feito em 17/11** (cópia sem mudança; saída com `dados/cp300_09a13nov.csv` conferida idêntica à da calibração).
  12. e 13. Tarefa 6 e RC-12: ver a decisão registrada na tarefa 6 e na linha RC-12.
- ~~**Ainda pendente:** aprovar os limites do §3.2; nomes das rotas, da tabela de versões e da seção de configuração dos avisos; tempo de vida da simulação (15 min?); confirmar que, com período, o `Gravar = true` que recalculava sai do contrato da 27.3.~~ **[17/11] Tudo decidido** (itens 7 a 13 acima). Nenhum passo de implementação aprovado.
- **Onde fica a tela:** no **IAFront** (`..\IAFront`; React 19, Vite, MUI, Recharts; repositório git próprio; último commit em 28/07/2026).
  - É a interface do produto. Cliente fixo `"PK7"`, com o comentário "virá do login"; chama a API direto em `http://localhost:5145/api`.
  - O **LiveMonitor continua só de leitura**: a lista fechada de GETs e o `405` para outros métodos são a garantia dele. Escrita ali criaria uma configuração em paralelo.
- **Achados [código; não testados]:**
  - IAFront defasado:
    - `GET /tags/tendencia/{tag}` e `GET /tags/historico?tagName=` não batem com as rotas atuais (que exigem `{clienteId}/{tagName}`);
    - a tela "Configurações da IA" grava `ConfiguracoesIA`, que nenhum serviço lê;
    - "Cadastrar Tag" treina 24 h e grava na hora.
  - CORS da API só para `http://localhost:5173`, a mesma porta fixa do LiveMonitor: os dois não sobem juntos como estão.
  - **Regime sem nenhum endpoint:** `TagsRegimesOperacionaisIa` e `TagsRegimesComponentesIa` só são usadas pelo provider, pelo replay e pelos testes.
  - **Risco:** `Ativo` é `true` por padrão, e o provider aplica qualquer linha ativa. Com `RegimeCombinado:Habilitado = false`, aplica só o componente 1, sem mapa (`OperationalRegimeBaselineProvider.cs:106-135`, `:180`). Isso não foi validado.
  - A lista da RC-7 e a chave do regime combinado ficam no `appsettings` (`IOptions`): só mudam com reinício.
  - P15 (`IaAtiva = true` por padrão) e P34 (sem autenticação; várias listas sem filtro de cliente) continuam valendo.
- **Já existe e será reaproveitado:**
  - `TagsIaConfig` e `POST /api/tags/configurar` (relido a cada ciclo);
  - `BuscarHistoricoPorPeriodo`;
  - o desenho da 27.3;
  - CRUD de grupos multivariados, com validações;
  - criação de equipamento e processo;
  - parser de mapa (RC-4), `IsForbidden` (RC-7) e resolver (RC-6).
- **Passos da demo** (cada um com aprovação própria; a ordem é a de corte: se o prazo apertar, sai do fim):
  - **D0** decisões (`PLANO_PRODUTO.md` §6);
  - **D1** IAFront no ambiente da demo: cliente por variável, proxy do Vite para `/api` (a API não muda), menu "Configuração" e `ConfiguracoesIA` fora do roteiro;
  - **D2** = 27.3a, dividido em **D2a (✅ feito em 17/11)** e **D2b**, que se divide em **D2b-1** e **D2b-2**; **D3** = 27.3b; **D4** = 27.3c;
  - **ordem decidida em 17/11: D2a → D2b-1 → D3 → D2b-2 → D4.** `gravar: true` não é usado contra o banco real antes do D3 aplicado;
  - **D5** API de regime, só cadastro: sempre salva inativo, recusa editar configuração ativa e valida reaproveitando a RC-4 e a RC-7;
  - **D6** prévia de cobertura do regime (só leitura; 4 consultas de 24 h por tag de bomba);
  - **D7** tela do regime;
  - **D8** ensaio geral autorizado (27.5 + regime inativo + pré-requisitos da RC-12; IAApi em Development com `-HistoricoCausal -ReusarHistorico`; medir o tempo de ciclo com o regime ligado, `PLANO_PRODUTO.md` §9.3);
  - **D9** demo.
  - **Ativar** o regime (`PATCH /api/regimes-operacionais/{id}/ativar`) é a RC-12. A ativação recusa configuração com mais de 1 componente ou com mapa quando a chave está desligada.
  - **Recomendação:** na demo, o regime é **configurado e simulado, sem ativar**, a não ser que a RC-12 seja aprovada na sessão e haja decisão sobre a tarefa 6, que é pré-requisito dela. **[17/11]** A decisão sobre a 6 foi tomada (6.0b basta); falta passar no ensaio da D8 e a aprovação no dia.
- **Metas da demo (decisão da responsável, 2026-11-18, depois da 27.2):** nenhuma aprovada para implementar; cada uma com aprovação própria.
  1. **Cobrir todos os presets do simulador.** Já medidos no replay: 1, 3 e 6. ~~**Faltam o 2, o 4 e o 5.**~~ **[23/11]** O 5 foi medido ao vivo e no replay (RC-12). O 2 foi medido no replay, mas com histórico curto (221–673 min): medir de novo com 24 h. **Falta o 4.**
  2. **Regime combinado e `HistoricoCausal` ligados por padrão (RC-12)**, incluindo cadastrar no banco os regimes do PK2. **Hoje `TagsRegimesOperacionaisIa` e `TagsRegimesComponentesIa` estão vazias** (0 linhas no D3c). Base: a 27.2 com a `combr` (falsos de ~1.830 para ~130; detecções de 4 para 6 de 11). Continuam valendo os passos D5 a D9 acima e os pré-requisitos da RC-12 (`PLANO_REGIME_COMBINADO.md` §7.9.1).
     - **[18/11] Sessão A da RC-12 feita, sem commit:** `cadastrar-regimes` (carga única; a D5 passa a editar as mesmas linhas), defaults em Development e o script de subida com `-SemHistoricoCausal`/`-SemRegimeCombinado`. O cadastro no banco real é a sessão B (`Docs/ROTEIRO_RC12.md`). Detalhe na linha RC-12.
     - **[23/11] RC-12 aceita com ressalvas; o regime fica ligado por padrão.** Preset 5 medido (19/11) e preset 2 medido no replay com histórico curto. **Lições para a demo (responsável):** PC com pouca RAM (7,7 GB); Bridge e API em janelas próprias, fora do VS Code; sem o Dump; fechar programas pesados. **Retreino na demo: só a TAG29.** Detalhe na linha RC-12.
  3. **Versão limpa da demo** (ligada à **tarefa 21**), nos últimos dias antes da demo.

#### D2a — simulação do treino por período (✅ feito em 2026-11-17; aprovado pela responsável)
- **O que faz [código]:**
  - `POST /api/tags/treinar-perfil` com `inicio` e `fim` **só simula**:
    - não chama `SaveChanges`, não adiciona nada ao contexto e lê o perfil atual com `AsNoTracking`;
    - recorte `[inicio, fim)`: o `BuscarHistoricoPorPeriodo` compartilhado (fim inclusivo) **não mudou**; o ponto do fim é descartado depois da busca.
  - **Resposta (`SimulacaoPerfilResultado`):**
    - `gravado = false`;
    - período normalizado;
    - pontos recebidos, usados e removidos;
    - `perfilAtual` e `candidato` com **todas** as colunas de `PerfisIa`;
    - `bloqueios`.
  - **Sem `inicio`/`fim`:** o mesmo código e a mesma resposta de antes.
  - `gravar` e `simulacaoId` no corpo são ignorados (D2b): **não há como gravar por este caminho**. **[17/11, D2b-1]** Deixou de valer: ver "D2b-1".
- **Fuso (decisão da responsável):** `inicio`/`fim` em horário local do PC, como o Bridge e o `DateTime.Now`.
  - UTC (`Z`) e offset são convertidos para local; local e sem fuso ficam como estão; o valor sai sem `Kind`.
  - É a convenção que o `BuscarHistoricoPorPeriodo` já usa (`"O"` sem offset; comparação sem olhar o `Kind`), conferida no código antes de implementar.
- **Bloqueios (`400` com o mesmo corpo):**
  - fim ≤ início; fim no futuro; duração acima de `DuracaoMaximaDias` (**7**). Esses três são checados **antes** de qualquer busca ao Bridge;
  - pontos recebidos abaixo de `PontosMinimos` (**720**, contados **antes** da limpeza);
  - histórico insuficiente depois da limpeza (mensagem do calculador).
- **Configuração:** `TreinoPerfilOptions`, seção `TreinoPerfil:Limites`.
  - Padrões na classe; `appsettings.json` sem mudança;
  - fora de `AnomalyDetection`. Um teste confirma que só o `PerfilTagService` depende dela.
- **Decisões de implementação (aprovadas em 17/11):**
  1. o método se chama `SimularPerfilPorPeriodo`; `TreinarPerfilPorPeriodo` fica para quando houver gravação;
  2. os 720 pontos são contados antes da limpeza;
  3. o erro do Bridge sem pontos no período continua virando `500`, como no treino de hoje; vira mensagem clara no D2b;
  4. só `inicio` ou só `fim` → `400`;
  5. `simulacaoId`, gravação, avisos, série e limites por cliente ficam no D2b.
- **Reaproveitado, sem duplicar:**
  - `TagProfileStatisticsCalculator`;
  - o `AtualizarPerfil` privado, para preencher o candidato;
  - `BuscarHistoricoPorPeriodo`.
  - O `PerfilTagService` ganhou um parâmetro **opcional** no construtor. Os `new PerfilTagService(...)` do `Cp300OfflineReplay` e do `IntelligenceLabReplay` não mudaram.
- **Arquivos:**
  - `Controllers/PerfilTagController.cs`;
  - `Services/PerfilTagService.cs`;
  - `Services/DependencyInjection/IAApiApplicationServiceCollectionExtensions.cs`;
  - novos: `Configuration/TreinoPerfil/TreinoPerfilOptions.cs`, `DTOs/SimulacaoPerfilResultado.cs`, `IAApi.Tests/PerfilTagSimulacaoPorPeriodoTests.cs`.
- **Testes [teste]:** `PerfilTagSimulacaoPorPeriodoTests`, **20 de 20**. Offline: SQLite em memória e um histórico falso que imita o fim inclusivo do Bridge.
  - Cobrem:
    - o recorte `[inicio, fim)`;
    - "nunca grava", com e sem perfil atual;
    - **candidato igual, campo a campo, ao perfil que o treino de sempre grava sobre os mesmos pontos** (menos `Id` e `DataTreinamento`);
    - 720 passa e 719 bloqueia;
    - os bloqueios de entrada não buscam no Bridge;
    - fim = agora e 7 dias exatos são permitidos;
    - limites lidos da configuração;
    - fuso (`Z`, offset e sem fuso, pelo JSON);
    - controller: sem período, as chaves da resposta são iguais às de antes e grava; com período, `200` sem gravar; bloqueio `400`; `inicio`/`fim` incompletos ou tag vazia `400`;
    - só o `PerfilTagService` depende de `TreinoPerfilOptions`.
  - **Suíte completa: 1323/1323, nova base.**
    - Antes da suíte, o isolamento foi conferido: CLIs de replay com fixtures sintéticas, Bridge com handlers falsos, Kestrel só em loopback, nenhum uso do `ia_config.db` e `IAAPI_ATUALIZAR_GOLDEN` vazia.
    - **Contagem conferida no `git log`:** depois do registro do 1298 (`afe50f3`, tarefa 34.3–34.4), só o `f4020ec` (tarefa 36.1–36.2) mexeu em `IAApi.Tests/`. Ele acrescentou `Monitoring/ConsoleLogFormatoSessaoTests.cs`, com 5 `[Fact]`. 1298 + 5 + 20 = 1323.
  - **Não testado:**
    - o registro real em `AddIAApiApplicationServices`, que sobe o monitor e o banco real (só o bind da seção foi testado);
    - o caminho com o Bridge real (fica para a 27.5).
  - A API não foi subida.
  - `Compare-Replay.ps1` não foi rodado: o replay não usa o caminho novo, e o construtor ganhou só um parâmetro opcional.
- **Impacto na detecção:** nenhum. A `PredictionContextLoader` não foi tocada e nada é gravado.
- **Rollback:** reverter o commit. Não há migration nem dados.

#### D2b — escopo, divisão e ordem (plano aprovado pela responsável em 17/11)
- **Dividido em D2b-1 e D2b-2.** São dois temas que não dependem um do outro: a escrita (D2b-1) e os cálculos só de leitura (D2b-2).
  - **D2b-1:** `simulacaoId` com validade de 15 min (`TreinoPerfil:SimulacaoValidadeMinutos`); gravação **do candidato guardado**, sem nova busca; `409` com id vencido, desconhecido ou já usado, ou com o perfil atual mudado (carimbo; `PLANO_PRODUTO.md` §3.3 e §9.2); erro do Bridge sem pontos vira mensagem clara na simulação. Ver "D2b-1" abaixo.
  - **D2b-2:** avisos e informações do §3.2, com os campos de `TreinoPerfil:Limites`, e `LimitesPorCliente` campo a campo (os bloqueios do D2a também passam a valer por cliente); série do período (1 ponto por minuto, último valor do minuto) para o gráfico.
- **Ordem decidida: D2b-1 → D3 → D2b-2.** Assim, a gravação fica sem versão pelo menor tempo possível. O D2b-2 não grava nada e pode vir depois.
- **⚠️ Regra (decisão da responsável, 17/11): `gravar: true` não é usado contra o banco real antes do D3 aplicado** (migration `T37_AddTagPerfilVersao` aplicada com backup, nos padrões da 35.1 e da 35.2). Até lá, a gravação só roda nos testes offline. Na prática, a 27.5 já depende da 27.3b e da 27.3c.
- **Aviso único de pontos removidos (decisão da responsável, 17/11):** o aviso "pontos usados bem abaixo dos recebidos" e o aviso "muitos outliers" viram **um aviso só** (código `pontos_removidos`, no D2b-2).
  - **Por quê [código]:** os dois medem a mesma razão. O calculador faz `TotalOutliersRemovidos = recebidos − usados` (`TagProfileStatisticsCalculator.cs:67-73`), e o Bridge já filtra NaN e Infinity (`BridgeHistoricoService.cs:165-175`); o que é removido sai pelo IQR. O script de calibração calcula `outl = (n − usados)/n` (`tools/CalibracaoAvisosTreino/avisos_cp300.py:53-54`).
  - **Limite:** o que já existe, **`OutliersMaximoPercentual = 10`** (`PLANO_PRODUTO.md` §9.2), aprovado a partir da saída do script. **Nenhum campo novo.** O script não tem um limite no código; ele só mede.
  - Dispara com `(recebidos − usados)/recebidos ≥ 10 %`. A mensagem fala das duas coisas: "usou X de Y pontos (Z % removidos pela limpeza IQR); pode estar removendo um estado normal, por exemplo a noite".
- **Cuidado para o D2b-2 [código]:** os zeros da calibração são contados sobre os **pontos recebidos**, antes do IQR (`avisos_cp300.py:38`). O `PercentualZeros` do perfil é contado depois da limpeza. Os avisos de zeros usam a definição do script, senão os limites de 10 % e 50 % deixam de valer.
- **Decisões de 17/11 para o D2b:**
  1. `DataTreinamento` na gravação = hora da gravação;
  2. o erro do Bridge na simulação vira o mesmo `400`, com o texto do Bridge como detalhe (inclui status HTTP de erro e resposta vazia, que lançam a mesma exceção; timeout e falha de conexão continuam `500`);
  3. o aviso de anomalias registradas (D2b-2) conta todas as linhas com `EhAnomalia = true` e diz na mensagem quantas foram descartadas;
  4. ordem D2b-1 → D3 → D2b-2.
- **Agrupamento por minuto (D2b-2):** o `PrepararSeriePorMinuto` do `MultivariateCorrelationDiagnosticService` é privado. Para não mexer no multivariado, a série terá ~10 linhas iguais. **Plano de remoção:** unificar num utilitário comum quando o multivariado for mexido por outro motivo.
- **Aceite:** o do D2 no `PLANO_PRODUTO.md` §4.1, mais os dois pedidos de 17/11 (aviso único e mensagem clara do Bridge). Suíte com a base de 1323 mais os novos.

#### D2b-1 — `simulacaoId`, gravação do simulado e Bridge sem pontos (✅ feito em 2026-11-17; aprovado pela responsável)
- **O que faz [código]:**
  - **Simulação sem bloqueio:** devolve também `simulacaoId`, `validaAte` (agora + `SimulacaoValidadeMinutos`, padrão **15**) e `carimboPerfilAtual`. Ela guarda no `SimulacaoPerfilStore` as estatísticas, o período e o carimbo. Com bloqueio, não gera id.
  - **`{ clienteId, tagName, simulacaoId, gravar: true }`** grava o candidato guardado:
    - sem nova busca ao Bridge;
    - passa as mesmas estatísticas pelo mesmo `AtualizarPerfil`;
    - `DataTreinamento` = hora da gravação;
    - roda numa transação explícita (o D3 insere a versão nela) e com um lock único do store;
    - o id é de uso único.
  - **`409`** com `motivo`:
    - `simulacao_desconhecida_ou_vencida`: id desconhecido, vencido, já usado ou perdido num reinício;
    - `perfil_atual_mudou`: carimbo diferente. O id é consumido, porque a prévia ficou velha.
  - **`400`:**
    - id de outra tag ou cliente (o id **não** é consumido);
    - `inicio`/`fim` junto com `simulacaoId`;
    - `gravar: true` com período e sem id;
    - `simulacaoId` sem `gravar: true`;
    - id mal formado ou vazio;
    - tag ou cliente vazios.
  - **Carimbo:** SHA-256 de **todas** as propriedades de `TagPerfilIa`, por reflexão e em ordem de nome. Formato invariante; data pelos ticks. `"sem-perfil"` quando a tag não tem perfil. É `public static` (`PerfilTagService.CalcularCarimbo`) para o D3 reaproveitar.
  - **Bridge sem pontos (só na simulação):** `InvalidOperationException` do `BuscarHistoricoPorPeriodo` vira o bloqueio `400` "O Bridge não devolveu leituras válidas da tag no período", com o texto do Bridge em `detalheBridge`. O método compartilhado e o treino de sempre não mudaram.
- **Quem chama sem período e sem `simulacaoId`:** mesmo código e mesma resposta (`gravar` continua ignorado). Um corpo com `simulacaoId` (mesmo vazio) nunca cai no treino de sempre. `retreinar-perfil` não mudou.
- **Arquivos:**
  - `Controllers/PerfilTagController.cs` (`TreinarPerfilRequest` ganhou `SimulacaoId` e `Gravar`);
  - `Services/PerfilTagService.cs` (parâmetro **opcional** `SimulacaoPerfilStore` no construtor; os `new PerfilTagService(...)` do replay não mudaram);
  - `Configuration/TreinoPerfil/TreinoPerfilOptions.cs`;
  - `DTOs/SimulacaoPerfilResultado.cs`;
  - `Services/DependencyInjection/IAApiApplicationServiceCollectionExtensions.cs` (`AddSingleton<SimulacaoPerfilStore>`);
  - novos: `Services/SimulacaoPerfilStore.cs`, `DTOs/GravacaoPerfilSimuladoResultado.cs`, `IAApi.Tests/PerfilTagGravacaoSimuladaTests.cs`.
- **Por que coisas novas (regra do `CLAUDE.md`):**
  - o store: o `PerfilTagService` é `Scoped`; o `IMemoryCache` não é usado na IAApi; e os stores com `ConcurrentDictionary` existentes guardam estado da detecção. **Plano de remoção:** sai se a simulação passar a ficar no banco;
  - o DTO da gravação: o `SimulacaoPerfilResultado` tem `Gravado` sempre `false` de propósito.
  - Nos testes, os dublês do D2a (`Ambiente`, `HistoricoFalso`, `PerfilExistente`) passaram de `private` a `internal` e ganharam parâmetros opcionais, em vez de serem copiados.
- **Testes [teste]:** `PerfilTagGravacaoSimuladaTests`, **37 de 37** (com os casos de `[Theory]`), mais os 20 do D2a, que continuam passando.
  - Offline: SQLite em memória, o histórico falso do D2a e relógio do teste.
  - Cobrem:
    - id, validade e carimbo na simulação; sem id com bloqueio; validade lida da configuração;
    - gravado igual, campo a campo, ao candidato (menos `Id` e `DataTreinamento`), sem chamar o Bridge;
    - criar a linha quando não havia perfil;
    - 15 min exatos grava, 15 min e 1 s recusa;
    - id desconhecido; id usado duas vezes; store novo (reinício); store compartilhado entre dois serviços;
    - perfil mudado pelo treino de sempre (nada é sobrescrito); duas simulações da mesma tag (a segunda dá `409`); linha criada depois de uma prévia "sem perfil";
    - id de outra tag ou de outro cliente (inclusive com outra caixa) sem consumir o id;
    - toda coluna de `TagPerfilIa` muda o carimbo; o `Kind` da data não muda;
    - controller: `200`, os dois `409`, oito casos de `400` sem buscar e sem gravar, sem período com `gravar: true` igual ao de sempre, Bridge sem pontos dá `400` com detalhe;
    - DI com `Scoped` e `Singleton`: simular num escopo e gravar em outro;
    - o treino de sempre sem pontos continua lançando.
  - **Suíte completa: 1360/1360** (1323 + 37). Isolamento conferido antes: nenhum teste mudou desde o `858251a` além destes; `IAAPI_ATUALIZAR_GOLDEN` vazia. Os testes novos usam só SQLite em memória e dublês.
  - **Ajuste durante a sessão:** um caso de `400` falhou na 1ª rodada (56/57) por defeito **do teste**. O id foi criado com o relógio fixo do teste, e o controller usa a hora real, então o id já estava vencido. O teste passou a criar o id com a hora real. O código não mudou.
  - **Não testado:**
    - o registro real em `AddIAApiApplicationServices` (sobe o monitor e o banco real); o teste de DI repete os mesmos registros;
    - concorrência real entre requisições (o lock foi revisado, não estressado);
    - o caminho com o Bridge real (27.5).
  - A API não foi subida e o Bridge não foi chamado.
  - `Compare-Replay.ps1` não foi rodado: o replay não usa este caminho, e o construtor só ganhou um parâmetro opcional.
- **Impacto na detecção:** só pela gravação explícita, como no treino de sempre. A `PredictionContextLoader` não foi tocada. **Regra acima: não usar `gravar: true` no banco real antes do D3 aplicado.**
- **Risco residual [código]:** o treino de sempre (sem período) não passa pelo lock do store. Uma gravação por ele **entre** a conferência do carimbo e o `SaveChanges` da gravação simulada não seria detectada. A janela é de milissegundos, e o D1 tira o "Cadastrar Tag" do roteiro da demo. **[17/11] Fechado no D3:** todos os caminhos de gravação passam pelo mesmo lock (ver "D3").
- **Rollback:** reverter o commit. Não há migration nem dados.

#### D3 — escopo acrescentado (decisão da responsável, 2026-11-17; a fazer, aprovação própria)
- O D3 continua sendo a 27.3b: tabela `PerfisVersoesIa`, migration `T37_AddTagPerfilVersao`, `GET` do perfil e `restaurar-anterior` (`PLANO_PRODUTO.md` §3.4 e §9.2).
- **Acréscimo: toda gravação de perfil guarda a versão anterior**, e não só o caminho simulado:
  - gravação do simulado (`simulacaoId` + `gravar: true`, D2b-1);
  - treino sem período (`POST /api/tags/treinar-perfil` só com `clienteId` e `tagName`, o `TreinarPerfil` de sempre);
  - `POST /api/tags/retreinar-perfil` (usa o mesmo `TreinarPerfil`);
  - e o próprio `restaurar-anterior`.
- **Todos esses caminhos passam pelo mesmo lock do `SimulacaoPerfilStore`.** A conferência do carimbo e a gravação ficam sem outra gravação no meio, o que **fecha o risco residual do D2b-1**.
- **O contrato HTTP não muda:** o treino sem período e o `retreinar-perfil` continuam com o mesmo corpo e a mesma resposta. A mudança é interna: a cópia da linha atual vai para `PerfisVersoesIa`, na mesma transação.
- **A conferir no plano do D3 [código, antes de implementar]:**
  - o `TreinarPerfil` também é chamado pelo replay (`tools/Cp300OfflineReplay/Cp300Replay.cs:472`, `tools/IntelligenceLabReplay/Program.cs:473`), que constrói o serviço sem o store do DI. Confirmar que gravar versões no banco do replay não muda nenhuma decisão, com `Compare-Replay.ps1` e 0 diferenças, ou desligar as versões nesse caminho com justificativa;
  - o valor de `Origem` para o treino sem período (`gravacao` com período nulo, como no §9.2, ou um valor próprio);
  - o `DevController` apaga todos os perfis (`PerfisIa.RemoveRange`, `Controllers/DevController.cs:29`): decidir se fica fora das versões, por ser só de desenvolvimento.
- **Aceite extra:**
  - os três caminhos de gravação criam a versão na mesma transação;
  - uma gravação pelo caminho de sempre entre a simulação e a gravação simulada continua dando `409`, agora sem janela;
  - as respostas do treino sem período e do `retreinar-perfil` têm as mesmas chaves de antes;
  - a `PredictionContextLoader` continua intocada.

#### D3 — plano e decisões (aprovados pela responsável em 17/11)
- **Divisão:** D3a (tabela, migration e versão nos 3 caminhos de gravação), D3b (`GET` do perfil e `restaurar-anterior`), D3c (backup e aplicação no `ia_config.db`, sem código). Ordem D3a → D3b → D3c; o JSON Q3 do `PerfisIa` é feito na mesma parada do D3c.
- **Decisões:**
  1. os metadados da versão (`Origem`, período, `SimulacaoId`, `DataVersao`) descrevem **a operação que substituiu** o conteúdo guardado (opção (a); cabe no §3.4);
  2. quatro origens: `gravacao`, `treino_24h`, `retreino_24h`, `restauracao`;
  3. se a versão não puder ser gravada, a gravação do perfil falha (`500`) e nada é gravado. Com a tabela inexistente, o log diz que a migration T37 não foi aplicada;
  4. "voltar ao anterior" alterna entre os dois últimos estados (voltar mais de um passo fica para o P2);
  5. sem perfil atual, o voltar dá `404 sem_perfil_atual`; o `DevController` não muda (não cria nem apaga versões);
  6. padrões: o `GET` traz o resumo da `versaoAnterior` e dá `404` sem perfil; `carimboAtual` obrigatório no voltar; coluna `PerfilIaId` sem FK; sem opção para desligar as versões no replay.
- **Conferido antes do D3a [código]:** nenhum caminho automático (monitor, ciclo de predição, startup, hosted service) chama o `TreinarPerfil` ou grava em `PerfisIa`. Só o `PerfilTagController` (HTTP), o `DevController` (HTTP, `RemoveRange`) e os dois replays offline. O `PredictionContextLoader` lê com rastreamento, mas nenhum código atribui campos de `TagPerfilIa` fora do `PerfilTagService`.

#### D3a — versões do perfil nos 3 caminhos de gravação (✅ feito em 2026-11-17; commit `a8b1a3f`)
- **O que faz [código]:**
  - tabela `PerfisVersoesIa` (entidade `TagPerfilVersaoIa`): cópia de todas as colunas de `PerfisIa` (o `Id` vira `PerfilIaId`, sem FK), mais `Origem`, `PeriodoInicio`, `PeriodoFim`, `SimulacaoId` e `DataVersao`; índice `(ClienteId, TagName, DataVersao)`; sem CHECK em `Origem` (validada no código, `OrigemVersaoPerfil`);
  - migration `20261117185507_T37_AddTagPerfilVersao`, só aditiva (`CreateTable` + `CreateIndex`; `Down` = `DropTable`). Gerada com `dotnet ef migrations add` numa **cópia do repositório no scratchpad, sem nenhum `.db`**; só os 3 arquivos gerados vieram para o repositório;
  - com perfil existente, a linha atual é copiada **antes** de ser alterada, na mesma transação, nos 3 caminhos: gravação do simulado (`gravacao`, com período e id), `treinar-perfil` sem período (`treino_24h`) e `retreinar-perfil` (`retreino_24h`, por um parâmetro opcional do `TreinarPerfil`). Sem perfil, nenhuma versão;
  - a cópia da gravação simulada ficou **antes** do `AtualizarPerfil`. O comentário deixado pelo D2b-1 estava depois dele e teria copiado os valores novos;
  - os 3 caminhos passam pelo lock único do `SimulacaoPerfilStore`. No `TreinarPerfil`, a busca ao Bridge e o cálculo ficam **fora** do lock. **Fecha o risco residual do D2b-1** nesta instância;
  - falha ao salvar: transação desfeita, alterações de perfil e versão retiradas do contexto, exceção sobe (`500`). Com `no such table: PerfisVersoesIa`, `LogError` "A migration T37_AddTagPerfilVersao não foi aplicada neste banco … nada foi alterado" e `InvalidOperationException` com o mesmo texto;
  - o **primeiro** treino de uma tag (sem perfil anterior) não insere versão e por isso grava mesmo sem a T37.
- **Contrato HTTP:** não muda (mesmo corpo e mesmas chaves de resposta no treino sem período, no `retreinar-perfil` e na gravação simulada).
- **Arquivos:**
  - novos: `Models/TagPerfilVersaoIa.cs`, `Migrations/20261117185507_T37_AddTagPerfilVersao.cs` e `.Designer.cs`, `IAApi.Tests/PerfilTagVersaoTests.cs`, `IAApi.Tests/PerfilVersaoMigrationTests.cs`;
  - alterados: `Data/AppDbContext.cs`, `Migrations/AppDbContextModelSnapshot.cs` (gerado), `Services/PerfilTagService.cs` (parâmetro **opcional** `ILogger` no construtor; os `new PerfilTagService(...)` do replay não mudaram), `Services/SimulacaoPerfilStore.cs` (só comentários), `Controllers/PerfilTagController.cs` (passa a origem), `IAApi.Tests/Services/AnomalyDetection/RegimeCombinadoMigrationTests.cs` (a RC-5 deixou de ser a última; auxiliares `private` → `internal` para reaproveitar).
- **Testes [teste]:** `PerfilTagVersaoTests` e `PerfilVersaoMigrationTests`, **29 de 29** (com os casos de `[Theory]`). Offline: SQLite em memória, histórico falso do D2a.
  - Cobrem:
    - migration: T37 é a última e vem logo depois da RC-5; `Up` cria as colunas exatas, o índice e nenhuma FK; colunas = as de `PerfisIa` + metadados; `Up` não muda o schema nem as linhas de `PerfisIa`; `Down` volta à RC-5 preservando `PerfisIa`; `Up` de novo; `EnsureCreated` (replay) cria a tabela vazia;
    - cópia: toda coluna de `TagPerfilIa` existe na versão com o mesmo tipo; ida e volta igual em todas as colunas e no carimbo; origem desconhecida lança;
    - treino sem período e `retreinar`: versão com a linha **anterior** (carimbo), origem e metadados; sem perfil, nenhuma versão; dois treinos, duas versões em ordem; origem que não é de 24 h lança sem buscar; histórico insuficiente sem versão; controller com as mesmas chaves de antes;
    - gravação simulada: versão com a linha anterior, período, id e `DataVersao`; sem perfil, nenhuma versão; recusas (`400`, `409`) sem versão e sem mudar o perfil; treino de sempre entre simular e gravar → `409`, só o treino criou versão;
    - lock: a busca acontece fora do lock e a gravação espera o lock;
    - banco só até a RC-5: treino e gravação simulada lançam, `PerfisIa` intacto, log com a T37, contexto sem alterações pendentes; primeiro treino grava;
    - `PredictionContextLoader` lê o mesmo perfil com e sem versões.
  - **Suíte completa: 1389/1389** (1360 + 29). `IAAPI_ATUALIZAR_GOLDEN` vazia; nenhum teste mudou desde o `3a0a6b6` além destes.
  - **`Compare-Replay.ps1`: 0 diferenças em 12 execuções** (`dados/rc2_rodadas/20261117_160054`). O replay nunca tem perfil antes do treino, então não cria versão.
  - **Não testado:** o registro real em `AddIAApiApplicationServices` (logger vindo do host); concorrência real entre requisições (o teste do lock é determinístico, não de carga); o banco real (D3c).
  - A API não foi subida, o Bridge não foi chamado e nenhum `dotnet ef` rodou contra o `ia_config.db`.
- **Impacto na detecção:** nenhum por si só. A `PredictionContextLoader` não foi tocada; a predição não lê `PerfisVersoesIa`.
- **Rollback:** reverter o commit. **[18/11] Depois do D3c**, a T37 está no `ia_config.db`: desfazer antes pelo rollback (a) do D3c.

#### D3b — `GET` do perfil e `restaurar-anterior` (✅ feito em 2026-11-17; commit `d240b6d`)
- **Detalhes decididos pela responsável antes de implementar (17/11)** (não estavam no plano):
  1. resumo da `versaoAnterior`: metadados da versão (`Id`, `Origem`, `DataVersao`, `PeriodoInicio`, `PeriodoFim`, `SimulacaoId`), `DataTreinamento`, `TotalRegistrosUsados` e os 4 campos da detecção (`Media`, `DesvioPadrao`, `VariacaoMinimaRelevante`, `ConfiancaDeadband`);
  2. resposta `200` do voltar no **mesmo formato do `GET`**, mais `mensagem` e `restaurado: true`;
  3. sem a T37, o `GET` (de tag com perfil) e o voltar dão `500` com o log da T37, e nada é alterado;
  4. "versão anterior" = a linha de **maior `Id`** de `PerfisVersoesIa` da (cliente, tag), sem olhar o `PerfilIaId` (que pode mudar ou se repetir depois do reset do `DevController`) nem a `DataVersao` (relógio local, pode empatar). O voltar mantém o `Id` de `PerfisIa` e copia todas as outras colunas da versão, inclusive `DataTreinamento`.
- **O que faz [código]:**
  - `GET /api/tags/perfis/{clienteId}/{tagName}` → `{ clienteId, tagName, perfil, carimbo, versaoAnterior }`: `perfil` com todas as colunas de `PerfisIa`; `carimbo` = `CalcularCarimbo` (o valor a enviar no voltar); `versaoAnterior` nula se não houver. `404 sem_perfil_atual` sem perfil (sem ler a tabela de versões). Só leitura, com o lock único (perfil e versão do mesmo momento);
  - `POST /api/tags/perfis/{clienteId}/{tagName}/restaurar-anterior` com `{ carimboAtual }`: no lock único e numa transação, guarda a linha em uso como versão `restauracao` (período e `SimulacaoId` nulos) **antes** de alterá-la e copia a versão anterior para `PerfisIa` (`SetValues`, `Id` preservado), com o mesmo `SalvarComVersao` do D3a. Voltar de novo desfaz o voltar (decisão 4 do D3). Recusas sem gravar nada: `400` sem `carimboAtual`; `404 sem_perfil_atual`; `409 perfil_atual_mudou` (carimbo não bate); `404 sem_versao_anterior`;
  - um voltar entre a simulação e a gravação simulada faz a gravação dar `409` (§3.3), porque o carimbo muda.
- **Arquivos:** novos `DTOs/PerfilTagConsulta.cs` (`PerfilTagConsulta`, `VersaoPerfilResumo`, `RestauracaoPerfilStatus`, `RestauracaoPerfilResultado`, `RestaurarPerfilAnteriorRequest`; tipos próprios porque o `GravacaoPerfilSimuladoResultado` descreve outra operação) e `IAApi.Tests/PerfilTagRestauracaoTests.cs`; alterados `Services/PerfilTagService.cs` (`ConsultarPerfil`, `RestaurarAnterior`, `BuscarVersaoAnterior`), `Controllers/PerfilTagController.cs` (2 ações), `Services/SimulacaoPerfilStore.cs` (só comentário) e `IAApi.Tests/PerfilTagVersaoTests.cs` (auxiliares `private` → `internal`, para reaproveitar).
- **Testes [teste]:** `PerfilTagRestauracaoTests`, **23 de 23** (com os casos de `[Theory]`). Offline: SQLite em memória, histórico falso do D2a.
  - Cobrem: `GET` sem perfil (`404`), com perfil (todas as colunas, carimbo do banco, sem versão → nula, nada muda), com versões (resumo da última, campos exatos); voltar deixa `PerfisIa` igual à versão em todas as colunas (carimbo) com o mesmo `Id`, e a linha em uso vira versão `restauracao` com os metadados certos; **voltar duas vezes volta ao estado de antes do primeiro voltar**; `200` com as chaves do `GET` e igual ao `GET` seguinte; `409`, `404` (sem perfil, sem versão) e `400` (carimbo nulo, vazio, espaços, corpo ausente) sem mudar nada; escolha pela maior `Id` da mesma tag e cliente, com `PerfilIaId` diferente e `DataVersao` mais antiga; voltar no meio de uma simulação → gravação `409`; voltar espera o lock; sem a T37: `GET` e voltar lançam com o log da T37 e nada muda, `GET` sem perfil dá `404` sem log; `PredictionContextLoader` lê o perfil restaurado; rotas (reflexão + `TemplateMatcher`): cada caminho cai numa única ação, inclusive `GET api/tags/{clienteId}/{tagName}` (`TagConfigController.Buscar`) e `GET api/tags/perfis`.
  - Mutações (revertidas): ordenar por `DataVersao` → 3 falhas; não guardar a linha em uso → 4 falhas.
  - **Suíte completa: 1412/1412** (1389 + 23). `IAAPI_ATUALIZAR_GOLDEN` vazia.
  - **`Compare-Replay.ps1`: 0 diferenças em 12 execuções** (`dados/rc2_rodadas/20261117_161918`).
  - **Não testado:** as rotas no pipeline real do ASP.NET (o teste lê os atributos; a API não foi subida); a serialização em camelCase do host (os testes usam o serializador padrão); concorrência real; o banco real (D3c).
  - A API não foi subida, o Bridge não foi chamado e nenhum `dotnet ef` rodou contra o `ia_config.db`.
- **Contrato HTTP:** só acrescenta as duas rotas; as existentes não mudam (teste de rota).
- **Impacto na detecção:** nenhum por si só; a `PredictionContextLoader` não foi tocada. O voltar muda a detecção da tag como qualquer gravação (o conteúdo restaurado em `PerfisIa`).
- **Rollback:** reverter o commit. Não há migration nem dados novos.

#### D2b-2 — avisos, informações, série por minuto e limites por cliente (✅ feito em 2026-11-17; commit `1a5a31d`)
- **Detalhes decididos pela responsável antes de implementar (17/11)** (não estavam no plano):
  1. **com bloqueio, o `400` traz só os bloqueios**: sem série, avisos ou informações;
  2. **buraco, cobertura e valor congelado são medidos sobre a série por minuto** (minuto de relógio, último valor). Cobertura = minutos com leitura ÷ minutos do período; buraco = minutos seguidos sem leitura, contando as pontas como o script; congelado = minutos seguidos com o mesmo valor não nulo. Com 1 ponto por minuto, dá o número do script, e não depende da taxa do Bridge. **Os zeros continuam sobre os pontos recebidos**, antes do IQR (cuidado do D2b);
  3. **mudança grande com desvio atual zero:** avisa se a média ou o desvio mudaram (limite matemático da regra), com `valor` e `limite` nulos. Sem perfil atual, não há aviso;
  4. **formato:** `avisos` e `informacoes` como listas de `{ codigo, mensagem, valor, limite }`; `bloqueios` continua `List<string>` (contrato do D2a).
- **O que faz [código]:**
  - avisos, na ordem do §3.2: `periodo_curto`, `buraco` (maior buraco **ou** cobertura, um aviso só; `valor`/`limite` da condição que disparou, com prioridade do buraco), `maioria_zeros`, `valor_congelado`, `pontos_removidos` (`(recebidos − usados)/recebidos ≥ OutliersMaximoPercentual`, com a mensagem decidida em 17/11), `anomalias_no_periodo` e `mudanca_grande`;
  - informações: `tag_com_estados` (zeros de `ZerosInformativoPercentual` até `ZerosMaximoPercentual`, inclusive) e `regime_ativo` (a mesma linha de `TagsRegimesOperacionaisIa` que o provider lê, com `Ativo = true`);
  - anomalias: linhas de `AnomaliasDetectadas` da cliente e tag com `EhAnomalia = true` e `DataDeteccao` em `[inicio, fim)`; a mensagem diz quantas têm `Status = Descartada` (decisão 3 do D2b). Leitura `AsNoTracking`;
  - `serie`: 1 ponto por minuto de relógio (início do minuto, horário local, sem fuso), último valor do minuto, sobre os pontos recebidos no recorte `[inicio, fim)`, antes da limpeza;
  - limites: `TreinoPerfilLimites` ganhou os 11 campos do §9.2, com os padrões aprovados. `TreinoPerfil:LimitesPorCliente:{clienteId}` (`TreinoPerfilLimitesCliente`, campos anuláveis) sobrescreve campo a campo os de `TreinoPerfil:Limites` (`TreinoPerfilOptions.LimitesDoCliente`). A chave do cliente é comparada sem diferenciar maiúsculas/minúsculas e sem os espaços das pontas, no padrão da RC-7. A validade da simulação continua global. `appsettings.json` sem mudança;
  - mensagens com vírgula decimal, sem depender da cultura do PC; nada de infinito ou NaN no JSON.
- **O que não muda:** o candidato, o carimbo, o `simulacaoId`, a gravação simulada, o treino sem período e o `retreinar-perfil`. A `PredictionContextLoader` não foi tocada. Só o `PerfilTagService` depende de `TreinoPerfilOptions` (o teste do D2a continua passando).
- **Arquivos:**
  - novos: `Services/AvisosTreinoPerfil.cs` (cálculo puro, sem banco) e `IAApi.Tests/PerfilTagAvisosTests.cs`;
  - alterados: `Configuration/TreinoPerfil/TreinoPerfilOptions.cs`, `DTOs/SimulacaoPerfilResultado.cs` (`Avisos`, `Informacoes`, `Serie`, `AvisoTreinoPerfil`, `PontoSeriePerfil`), `Services/PerfilTagService.cs` (limites por cliente e `PreencherAvisos`) e `IAApi.Tests/PerfilTagSimulacaoPorPeriodoTests.cs` (dublês: `AdicionarLeituras` e opções completas no `Ambiente`).
  - **Por que uma classe nova:** não há cálculo parecido fora da detecção; o `FrozenSensorEvidenceCalculator` tem outra regra e é da detecção. A série por minuto repete o `PrepararSeriePorMinuto` do multivariado, como previsto no D2b. **Plano de remoção:** o mesmo do D2b (unificar quando o multivariado for mexido por outro motivo).
- **Testes [teste]:** `PerfilTagAvisosTests`, **47 de 47** (com os casos de `[Theory]`). Offline: SQLite em memória e o histórico falso do D2a.
  - Cobrem: série (último valor do minuto, ordem, empate, não finitos, `Kind`); buraco no meio (14 não avisa, 15 avisa), nas pontas e cobertura de 90 % com buraco de 1 min; mais de 1 ponto por minuto (cobertura não passa de 100 %); período fora do minuto exato; congelado (14/15 min, zero constante não avisa, buraco interrompe o trecho); zeros 9,9/10/50/50,1 %; pontos removidos 9,93/10 % com a mensagem exata e sem código separado de outliers; período curto 1439/1440 min; anomalias com descartadas; mudança grande nas 6 fronteiras, sem perfil e com desvio zero; regime; ordem dos 7 avisos; pelo serviço: série de 1440 minutos sem avisos numa série limpa, bloqueio sem série nem avisos, contagem de anomalias (`[inicio, fim)`, `EhAnomalia`, outra tag e outro cliente), regime ativo e inativo, mudança contra o perfil do banco, gravar continua igual ao simulado; controller `200` com `avisos`, `informacoes` e `serie` em camelCase; limites por cliente (cada um dos 13 campos sobrescreve só ele, por reflexão; chave sem caixa nem espaços; lidos da configuração; bloqueios e avisos por cliente).
  - Mutações (revertidas): `>=` → `>` no buraco → 1 falha; `>=` → `>` nos pontos removidos → 1 falha; congelado sem exigir valor não nulo → 1 falha.
  - **Suíte completa: 1459/1459** (1412 + 47). `IAAPI_ATUALIZAR_GOLDEN` vazia; desde o `d240b6d`, em `IAApi.Tests/` só mudaram os dublês do D2a, além do arquivo novo.
  - **`Compare-Replay.ps1`: 0 diferenças em 12 execuções** (`dados/rc2_rodadas/20261117_164528`).
  - **Conferência com dados observados [teste, temporário]:** um teste temporário (apagado depois) rodou a simulação do serviço com um histórico falso servindo o `dados/cp300_09a13nov.csv` no período validado `[12/11 15:00, 13/11 15:00)`. Pontos (1.437), maior buraco (1), maior congelado não nulo, % removido, média e desvio iguais aos do script de calibração nas 12 tags (TAG22–TAG33). Avisos iguais aos esperados no §3.2: `pontos_removidos` só na TAG24 (21,0 %), `tag_com_estados` em TAG26/27/28/31/32 (20,0/22,8/19,6/30,9/26,3 %), nenhum bloqueio. A "mudança grande" não foi conferida aqui, porque depende do perfil do banco (fica para a 27.5).
  - **Não testado:** o registro real em `AddIAApiApplicationServices` (só o bind da seção); a serialização do host real (o teste usa `JsonSerializerDefaults.Web`); o Bridge real e o banco do ambiente (27.5).
  - A API não foi subida, o Bridge não foi chamado e nenhum `dotnet ef` rodou contra o `ia_config.db`.
- **Contrato HTTP:** só acrescenta `avisos`, `informacoes` e `serie` à resposta da simulação com período. Sem período e na gravação, nada muda.
- **Impacto na detecção:** nenhum. Os avisos só leem o banco e não entram no candidato nem no carimbo.
- **Rollback:** reverter o commit. Não há migration nem dados.

#### D3c — backup do `ia_config.db`, JSON Q3 e aplicação da T37 (✅ fases 0 a 6 feitas em 2026-11-18; fase 7 pendente)
- **Roteiro:** `Docs/ROTEIRO_D3C.md`, com o script só de leitura `tools/D3c/d3c_ler_copia.py` (commit `ddf455c`). Executado pela responsável em 18/11, fases 0 a 6. **Todos os critérios de "Conferir" foram atendidos e nenhum "PARAR se" disparou** [relatado pela responsável].
- **Nível de evidência:**
  - **[arquivo, conferido por Claude em 18/11]** O que vem dos `resumo.json` de `dados/d3c_20261118/{antes,ensaio,depois}`, do `t37.sql`, e do `SHA256SUMS.txt` e do `q3_PerfisIa_PK2.json` do backup. Os SHA-256 dos 4 arquivos do backup foram recalculados.
  - Nessa conferência, nenhum `.db` foi aberto pelo SQLite. A pasta `dados/` está no `.gitignore`.
  - **[relatado]** Fica só pelo relato o que não deixou arquivo: o build, o `has-pending-model-changes`, a fase 1 (`Stop-IAApi`, processos, portas, abertura exclusiva), as 34 pendentes da 4a, os `Compare-Object` da 4c e da fase 5, e as saídas do `dotnet ef` (`Applying migration…`, `migrations list`).
- **Backup** (`..\backup_ia_config_2026-11-18_D3c`, fora do repositório) **[arquivo]**: os 4 hashes recalculados batem com o `SHA256SUMS.txt`.

  | Arquivo | Bytes | SHA-256 |
  |---|---|---|
  | `ia_config.db` | 1.568.768 | `4DA79235FDF30870D9AC34BD862A04941A3BB9F8A27511567C26EBC96FF081A7` |
  | `ia_config.db-shm` | 32.768 | `9BD8B3292EE5366E5C87E4A2769D5D552E7C35A343963B5E14E4EBC0C47982C1` |
  | `ia_config.db-wal` | 4.124.152 | `18B8B0B9D05D08E72F979D38106D795492BFCDB5AB2C3EFCAAB847117540ABE7` |
  | `q3_PerfisIa_PK2.json` | 11.823 | `D33500D8DB853CBD6088BA49122E302BFA3D3C99A8C79E5CCDDBDA0D88DDF121` |

- **Script da T37** (`dados/d3c_20261118/t37.sql`, SHA-256 `F13BDD38646BFCBA39D66D68A74496916F878B49966C8C1EEA81F76144758A22`) **[arquivo]**:
  - 0 linhas com `ALTER|DROP|ef_temp|UPDATE |DELETE `;
  - 3 linhas com `CREATE|INSERT`.
- **Antes** (cópia do backup; o `.db` tem o mesmo hash do backup) **[arquivo]**:
  - `integrity_check = ok` e `journal_mode = wal`;
  - 33 migrations, a última é a `20261113160248_RC5_AddTagRegimeComponente`;
  - `PerfisVersoesIa` não existe, e `__EFMigrationsLock` tem 0 linhas;
  - **`PerfisIa` tem 13 linhas: PK2 12 e PK7 1**, como na 35.1. Não há `ClienteId` inesperado.
- **JSON Q3** **[arquivo]**:
  - **12 linhas × 20 colunas**, todas do PK2 e da tabela `PerfisIa`, o mesmo número do PK2 em `perfis_por_cliente`;
  - o hash do arquivo do backup é `D33500D8…F121`, igual ao do `SHA256SUMS.txt` e ao da cópia em `antes/`.
  - É a base da 27.5 e da 27.6.
- **Contagens e conteúdo por tabela** **[arquivo]**:
  - o SHA-256 abaixo é do conteúdo (linhas em ordem de `rowid`), não do arquivo;
  - **em `antes`, `ensaio` e `depois`, as 30 tabelas de `depois` têm as mesmas linhas e o mesmo hash, com 2 exceções (as marcadas)**;
  - as 19 tabelas que não aparecem na tabela estão vazias nas três cópias.

  | Tabela | Linhas (antes → depois) | SHA-256 do conteúdo (antes) |
  |---|---|---|
  | `__EFMigrationsHistory` | **33 → 34** | `9d55f45da61fcac892c99ad2177030091d4f3eb1b0690fac8b69727f92dfb58f` (muda: entra a T37) |
  | `PerfisVersoesIa` | **não existe → 0** | — |
  | `PerfisIa` | 13 → 13 | `1ee233260dab610b48d66f80ee1eb9d7cf7166a2be735a8972eb1c178dd2d013` |
  | `TagsIaConfig` | 13 → 13 | `5e0c52bfe08cf27a4529a23bcd529eb6f30929eb71b955420bf8503bb3b85de7` |
  | `AnomaliasDetectadas` | 3.777 → 3.777 | `22521bd3138d924887b6ab02a8e68a14dc6f299fe2c93bca7f653f08f3c5ce3a` |
  | `RuntimeRolloutSnapshots` | 449 → 449 | `82eb25b7554ac334c1caad84c8ab86fa0cacab12af58cf2cf6037c86d34cefa2` |
  | `TagsComportamentosOcorrenciasIa` | 10 → 10 | `428ab4003ee1c6a30a0245949aa49436e16a06fefc1f7ce873d261121403f88f` |
  | `TagsComportamentosSnapshotsIa` | 6 → 6 | `74d5869964e4ff522f8ca5d2a670d8b2bded1cbb17cc5cc9fd7c3cf0bc390231` |
  | `GrupoAnaliseTagsIa` | 3 → 3 | `c5ffe80ce052ace4b7baf87b0fb11bdd1abf5b5a746fad55bb57c2883888bda5` |
  | `TagsComportamentosIa` | 2 → 2 | `2eb58cd7b56ae32f7f818ba65108744e95250a7566745fb953de281a4f1979ae` |
  | `GruposAnaliseIa` | 1 → 1 | `9cb36188a0376553d421b3b616a52e9e9ce3f2d48cadbf867e145f992a0dd8ad` |

  - `TagsRegimesOperacionaisIa`, `TagsRegimesComponentesIa`, `JanelasTreinamentoTagsIa` e `__EFMigrationsLock` continuam com 0 linhas.
- **Comparações** **[arquivo]**:
  - **antes → ensaio** e **antes → depois**:
    - schema: entram só `table PerfisVersoesIa` e `index IX_PerfisVersoesIa_ClienteId_TagName_DataVersao`, e nada sai;
    - migration nova: só a `20261117185507_T37_AddTagPerfilVersao`;
    - `integrity_check = ok` nas três cópias;
  - **ensaio → depois:** tudo igual (tabelas, schema e migrations). O que foi aplicado no original é o que foi ensaiado.
  - O `.db` de `ensaio` tem SHA-256 `E2F135AF…0D20338` e o de `depois` tem `8F9E2551…4F753` (1.626.112 bytes cada). Os dois arquivos diferem em bytes, mas são iguais por conteúdo e schema. A comparação do roteiro é por conteúdo, não pelos bytes do arquivo.
  - Em `depois/`, o `-wal` tem 0 bytes. Isso é coerente com o EF ter consolidado o `-wal` ao fechar, como na 35.1.
- **Efeitos:**
  - a T37 está no `ia_config.db`. Com o código do D3a e do D3b, já não acontece o `500` "sem a T37" (avisos "⚠️ Até o D3c" retirados em 18/11);
  - a condição da regra do D2b ("`gravar: true` não é usado contra o banco real antes do D3 aplicado") está cumprida no banco;
  - mesmo assim, treinar, retreinar, gravar ou voltar no banco real continua sendo a **27.5**, que tem aprovação própria e vem depois da fase 7.
- **Impacto na detecção:** nenhum. `PerfisIa` ficou igual (hash acima), e a predição não lê `PerfisVersoesIa`.
- **Pendente:**
  - **Fase 7** (próxima sessão com a API; aprovação própria; padrão da 35.2):
    - `Select-String -Pattern 'no such table|PerfisVersoesIa|T37_AddTagPerfilVersao|SQLite Error'` no log deve dar 0 linhas;
    - `Preparation.RegimeBaseline` deve continuar `Succeeded`, e "Baseline estatístico: global" deve aparecer em todas as predições;
    - `GET /api/tags/perfis/PK2/<TAG>` (só leitura) deve dar `200` com `versaoAnterior: null`;
    - não chamar `treinar-perfil`, `retreinar-perfil`, a gravação nem o `restaurar-anterior`.
  - Cópia do backup fora da máquina (regra do Q3): não constava nos arquivos conferidos.
  - O script de `UPDATE` gerado a partir do Q3 ainda não existe. Ele precisa ser escrito e aprovado antes da 27.5 (rollback (c) do roteiro).
- **Rollback** (`ROTEIRO_D3C.md`, "Rollback"):
  - **(a)** com a API parada e as conferências da fase 1, `dotnet ef database update 20261113160248_RC5_AddTagRegimeComponente --no-build`. Só apaga `PerfisVersoesIa` e não toca em `PerfisIa`.
  - **(b)** restaurar os arquivos do backup, conferindo o `SHA256SUMS.txt` antes de abrir. Perde o que foi gravado depois de 18/11.

- **Fica para o produto:**
  - **P1** autenticação e política por cliente (P34 definitiva) e login no IAFront;
  - **P2** histórico de treinos (tela sobre a mesma tabela de versões do D3);
  - **P3** sugestão automática de associações (reaproveitar `diagnosticos-multivariados/correlacoes` e `behavior-memory/discover`; sempre como sugestão);
  - **P4** tags monitoradas pela tela, com validação (P15);
  - **P5** grupos multivariados pela tela (ativar e promover continuam atrás das salvaguardas);
  - **P6** editar e excluir equipamento e processo;
  - **P7** lista da RC-7 e chave do regime por cliente, no banco;
  - **P8** consolidação.
- **Plano de remoção do que ficaria em paralelo** (regra do `CLAUDE.md`; detalhe em `PLANO_PRODUTO.md` §5):
  - "Cadastrar Tag" deixa de treinar 24 h e abre a tela de treino;
  - os controles de `ConfiguracoesIA` são ligados de verdade (plano próprio) ou removidos;
  - `retreinar-perfil` vira alias ou é removido depois de conferir os consumidores;
  - decidir se as `JanelasTreinamentoTagsIa` do IF passam ao mesmo fluxo;
  - o cadastro do regime direto no banco (RC-12 original) é substituído pela tela. **[18/11, decisão D1 da RC-12]** Antes da tela, os regimes do PK2 entram por **carga única** com o subcomando `cadastrar-regimes` do `tools/Cp300OfflineReplay` (README §2.6), nas tabelas de sempre (`TagsRegimesOperacionaisIa` e `TagsRegimesComponentesIa`). **A D5 passa a editar essas mesmas linhas**; não há tabela nem formato paralelo. **Plano de remoção:** quando a D5 tiver desativar e excluir, o subcomando sai (ou fica só como ferramenta de teste, decidido na época). Até lá, ele serve só para o rollback da RC-12 (`--desativar`, `--remover`) e recusa uma segunda carga no mesmo cliente;
  - o script de rollback Q3 fica como reserva até o P2.
- **Pré-requisitos que já estavam no backlog e valem para a demo:** 34 (aceite), 35.2, 25 (para a 27.7), 28 e a mitigação do P34 (API só em loopback). O IAFront escreve sem autenticação: nada da demo pode expor a API fora da máquina.
- **Muda a decisão:** só a gravação de perfil (27.6, e a 27.5 por minutos numa tag de ensaio) e a ativação do regime (RC-12). Todos os passos de código são neutros sem essas ações.
- **Risco:** médio (o prazo; a carga no Bridge durante as simulações; a demo ao vivo). **Esforço:** G no total (D2–D7 são M cada).
- **Rollback:** reverter cada commit (IAApi e IAFront separadamente); `Down` da migration das versões; dados do perfil pela tela ou pelo backup Q3; regime com `Ativo = false` e a chave em `false`.

### 38. (Desempenho, preparação da RC-12) Buscar o histórico de cada tag de regime uma vez por ciclo e por cliente e reaproveitar entre as tags que dependem dela — ⏳ **ABERTA (registrada em 2026-11-17 a pedido da responsável; não implementar sem aprovação); [17/11, depois da tarefa 39] DEIXA DE SER URGENTE**
- **[17/11, depois da 6.0c; decisão da responsável] Deixa de ser urgente.** Com a tarefa 39, cada busca ao Bridge custa **~0,12 s** na IAApi (`Bridge.Transport` p50 de 112 ms, p95 de 219 ms; `MEDICAO_ETAPA0.md` §11). As 18 buscas do regime por ciclo custariam **~2 s** [inferência: 18 × ~0,12 s; buscas por período, não medidas], contra os ~64 s estimados abaixo com ~4 s cada. O desenho fica registrado; a tarefa continua aberta, sem prioridade.
- **Problema [código]:**
  - com o regime combinado ligado, o `OperationalRegimeBaselineProvider` faz 1 `BuscarHistoricoPorPeriodo` por componente, de forma síncrona e em sequência (`OperationalRegimeBaselineProvider.cs:335-341` e `:389-409`);
  - as 6 tags de bomba do PK2 usam **as mesmas 3 tags de estado** (TAG42, TAG43 e TAG46; só a ordem muda, `PLANO_REGIME_COMBINADO.md` §7.9);
  - resultado: 18 requisições por ciclo para buscar 3 séries.
- **Efeito esperado [inferência, não medido; ~~válido até a tarefa 39~~ superado em 17/11, ver acima]:** com o custo fixo de ~4 s por requisição (6.0b), 18 → 3 tira ~15 × 4,3 ≈ 64 s do ciclo do PK2 com regime: de ~140 s para ~75 s. O intervalo por tag ficaria em ~2,4 min, em vez de ~3,5 min (hoje, sem regime, 2,2 min).
- **Fatos do código que o desenho usa:**
  - **A janela muda de tag para tag** (`OperationalRegimeBaselineProvider.cs:273-320`): o início é o primeiro ponto do histórico da tag analisada − `LagMinutos` − `ToleranciaAlinhamentoMinutos`; o fim é o maior entre (instante da leitura − lag) e (último ponto da tag − lag). Por isso, um cache com chave exata (tag, início, fim) quase nunca acertaria. É preciso buscar uma janela que cubra as outras e recortar.
  - **Dentro do lote de um cliente, o instante da leitura vem do mesmo `/valores-atuais`** (`MonitoramentoTagsService.cs:54-55`, `:106-108`; `CurrentValuePredictionService.cs:83-84`). O fim da janela tende a ser o mesmo para todas as tags com o mesmo lag. O início varia pouco: o histórico de 24 h de cada tag é buscado em momentos diferentes do ciclo.
  - **O monitor já cria um escopo de DI por ciclo** (`MonitoramentoTagsService.cs:30`), e o provider é `Scoped` (`AnomalyDetectionServiceCollectionExtensions.cs:87-88`). Um cache `Scoped` vive exatamente um ciclo, sem tempo de expiração para gerenciar. Numa requisição HTTP (`POST /api/anomalias/tag`), o escopo tem uma predição só, e nada muda.
  - O filtro do `BuscarHistoricoPorPeriodo` é `>= inicio` e `<= fim`, com deduplicação por `DataHora`, ordenação e exceção quando não há pontos (`BridgeHistoricoService.cs:165-190`). O recorte do cache tem de repetir exatamente isso, inclusive a exceção (o provider transforma a exceção em fallback global com motivo).
- **Por que algo novo (regra do `CLAUDE.md`):**
  - o `PredictionRawHistorySnapshot` é, de propósito, de uma predição só (`Docs/prediction-history-reuse-experiment.md`), e o `PredictionHistoryReuse` reaproveita dentro da mesma predição, não entre tags;
  - o decorador da 6.1/6.4 (janela incremental **entre** ciclos) está pausado e resolve outro problema;
  - esta tarefa segue o mesmo espírito do `PredictionHistoryReuse`: reaproveitar uma busca já feita, sem mudar `IHistoricoService`, o `BridgeHistoricoService`, os detectores nem o contrato HTTP.
  - **Plano de remoção:** se a 6.4 for retomada como decorador de `IHistoricoService` para as tags de regime, decidir na época se este cache continua (deduplicação dentro do ciclo) ou é absorvido pelo decorador.
- **Onde entra no código:**
  1. **Novo** `Services/AnomalyDetection/OperationalRegimeHistoryCycleCache.cs`, registrado como `Scoped`, com chave **(cliente, tag de regime)**. Isolamento por cliente: nada é compartilhado entre clientes, mesmo com o mesmo nome de tag (mesmo critério da 6.1).
     - **1ª busca do ciclo** para a chave: `BuscarHistoricoPorPeriodo(cliente, tagRegime, inicio − margem, fim)`, com margem de 10 min (mesmo valor aprovado para a sobreposição da 6.1). Guarda os pontos e o intervalo coberto.
     - **Buscas seguintes:** se `[inicio, fim]` cabe no intervalo coberto, devolve **uma cópia** do recorte (mesmo filtro e ordem; exceção igual se ficar vazio). Se não cabe (fim depois do coberto, lag diferente, início antes da margem), faz a busca direta, como hoje, sem guardar. O caminho seguro é sempre o de hoje.
  2. **Novo** `Services/AnomalyDetection/OperationalRegimeHistoryReuseOptions.cs` (padrão `RegimeCombinadoOptions`): seção `AnomalyDetection:RegimeOperacional:ReusoHistoricoNoCiclo`, com `Modo = Desligado | Comparar | Usar` (padrão `Desligado`) e `MargemMinutos = 10`. Padrões na classe; o `appsettings.json` não muda.
  3. `OperationalRegimeBaselineProvider.cs`: as duas chamadas (`:335-341` e `:389-409`) passam por um método privado que usa o cache quando ele existe e o modo não é `Desligado`. O cache entra como **parâmetro opcional do construtor** (`= null`, mesmo padrão das opções da RC-7 e da RC-8), para que o replay (`tools/Cp300OfflineReplay`) e os testes atuais continuem construindo o provider sem mudança.
  4. `Services/AnomalyDetection/DependencyInjection/AnomalyDetectionServiceCollectionExtensions.cs` (perto da linha 87): `AddScoped` do cache e ligação das opções.
  5. **PERF_DIAG:** marcar cada busca de regime como `Fetched` ou `Reused`, no mesmo padrão do `HistorySource=ReusedPredictionRaw` da 6.0b, para contar as requisições no log.
  6. Opcional: um switch `-ReusarHistoricoRegime` no `tools/Start-IAApiComLog.ps1` (padrão do `-ReusarHistorico`, tarefa 36.2).
  7. **Sem mudança** no `MonitoramentoTagsService.cs`: o escopo por ciclo já existe. Um teste fixa essa premissa (se alguém passar a criar um escopo por tag, o reuso some, mas sem risco).
- **Modo Comparar (primeira etapa, sem mudar a decisão e sem requisição extra):** a decisão usa a busca direta, como hoje (18 requisições). A primeira busca de cada chave fica guardada, e as seguintes são comparadas com o recorte no trecho comum. O log registra pontos a mais, a menos e com valor diferente, e se a chave de regime atual mudaria.
- **Muda a decisão?**
  - `Desligado` e `Comparar`: não.
  - `Usar`: só se o Bridge devolver dados diferentes, para o mesmo trecho, entre a 1ª busca e as seguintes do mesmo ciclo (segundos a ~1 min depois). Exemplo: ponto do último minuto que ainda não tinha chegado. O modo Comparar mede isso antes.
- **Testes offline** (dublês já existentes, como `RecordingHistory` e `StubHistory`, e o `FakeBridgeHandler` da tarefa 22):
  - 6 tags com a configuração alvo da §7.9: **3 chamadas** com `Usar` e **18** com `Desligado`/`Comparar`; resoluções (`Applied`, `RegimeKey`, estatísticas, motivo) **idênticas** às da busca direta;
  - recorte com início e fim diferentes por tag, fim fora do coberto (cai na busca direta), lags diferentes, recorte vazio (mesma exceção e o mesmo fallback);
  - mesma tag de regime em dois clientes: duas buscas, nada compartilhado;
  - falha na 1ª busca: nada guardado; a tag seguinte busca de novo (igual a hoje);
  - cópia: alterar a lista devolvida não altera o cache;
  - regressão: testes do provider (RC-7, RC-8), `PredictionHistoryReuseTests`, `PerformanceDiagnosticsTests`, `HistoricoCausalTests` e suíte completa; `Compare-Replay.ps1` com **0 diferenças em 12 execuções** (o replay não liga o cache).
- **Medição ao vivo:** só é possível com o regime **ativo**, ou seja, dentro da sessão da RC-12. Proposta para o ensaio da 37-D8:
  - primeiro trecho em `Comparar` (18 requisições, diferenças registradas);
  - depois `Usar` (3 requisições);
  - aceite: 0 diferenças na chave de regime atual em `Comparar`; requisições de regime por ciclo = 3 em `Usar`; tempo de ciclo e idade p95 da leitura medidos nas duas fases.
- **Rollback:** `Modo = Desligado` (ou sem a seção) e reiniciar. Código: reverter o commit.
- **Risco:** baixo com `Desligado`/`Comparar`; médio em `Usar` (afeta o regime só no caso de borda acima).
- **Esforço:** **P a M.** Código P (2 classes pequenas, 2 pontos no provider, DI e marcador de PERF_DIAG); testes M (equivalência, borda e isolamento). Cabe numa sessão de código, mais os dois trechos no ensaio da D8.
- **Depende de:** RC-8 (feita). **Não depende** da 6.1–6.4 (pausadas) nem da investigação do custo fixo do Bridge. **Preparação da RC-12:** recomendada antes do ensaio da 37-D8; não é pré-requisito formal enquanto a responsável não decidir.

### 39. (Desempenho, Bridge — fora deste repositório) Reduzir o custo fixo de ~4 s por requisição do Bridge sem mudar o contrato (P46) — ✅ **CONCLUÍDA (17/11, decisão da responsável); P46 resolvido.** ~~⏳ **ABERTA (registrada em 2026-11-17; diagnóstico só de leitura); PRIORIDADE ALTA: antes da demo, com 39.0 e 39.1 primeiro;~~ ✅ **39.0, 39.1, 39.2 e 39.3 FEITAS (17/11): custo na abertura da conexão (hipótese A confirmada); com a conexão reaproveitada e o cache do catálogo, ~4 s → ~10–30 ms por requisição (Bridge); reconexão (a) OK**; ~~pendentes: **(a)** reconexão depois de 20–30 min ociosa, **(b)** 39.2,~~ ~~falta só **(c)** medir na IAApi o tempo de ciclo e o `Bridge.Transport`~~ **(c) medido na IAApi (6.0c): `Bridge.Transport` p50 de 112 ms; ciclo do PK2 de ~7 s**. 39.4 a 39.6 não aprovadas (só registro)**
- **[17/11] Resultado da 39.0 e da 39.1 (relatado pela responsável; log do Bridge e `netstat` não conferidos nesta análise):**
  - **Tempo por etapa, 30 requisições:** `create` (`Client.Create`: binding, factory, TCP, handshake e `GetInfo("Echo")`) de **2,3 a 5,4 s**; `range` (`SelectiveMinutesRangeGet`) de **2 a 5 ms**; `props` (`CurrentTagsPropGet`, catálogo completo) de **~180 ms**.
  - **39.1:** com o canal fechado no fim de cada requisição, **as conexões não acumulam mais**.
  - **Conclusão (responsável):** o custo é a **abertura da conexão**, ou seja, **hipótese A confirmada**. Situação das outras:
    - **B (catálogo):** ~180 ms; secundária, mas passa a ser **a maior parte do que sobra** depois da 39.3 [inferência];
    - **C (custo por mensagem no servidor):** **descartada como causa principal** [inferência]: o `range` também é uma mensagem autenticada (`UserNameOverTransport`) e custou 2–5 ms;
    - **D (vazamento):** corrigido pela 39.1; o efeito do vazamento na latência não foi isolado;
    - **E (fila da thread única):** **observação, não pendente.** Com pedidos em sequência, não pesa. Só volta a importar se a IAApi (ou o LiveMonitor, P42) fizer pedidos em paralelo;
    - **H (`localhost`):** **sem indício**: a soma `create` + `range` + `props` bate com o `total`. Não medir agora.
  - **Amostra:** as **mesmas 30 requisições** na 39.0/39.1 e na 39.3, **em sequência, uma de cada vez**: **20 `GET /historico`** (PK2.TAG22, 2 h) e **10 `POST /valores-atuais`** (PK2.TAG22 e PK2.TAG27).
  - **Efeito esperado da 39.3 [inferência na época]:** de ~4 s para **~0,2 s** por requisição (`range` + `props`), e para alguns ms se a 39.2 também entrar. **✅ Confirmado pela 39.3 (abaixo).**
    - Falta medir do lado da IAApi (`Bridge.Transport` no PERF_DIAG), que inclui a transferência e a leitura do JSON de 24 h (~1.430 pontos), fora dos tempos acima. É o pendente **(c)**.
  - **Consequências [inferência]:** tarefa 6 (6.1–6.3 provavelmente desnecessárias; ver a tarefa 6); RC-12, em que as 18 consultas de regime por ciclo cairiam de ~70 s para ~4 s, deixando a 38 menos urgente (decisão da responsável).
- **[17/11, 14:12] Resultado da 39.3 (relatado pela responsável; log `[timing]` do Bridge e `Get-NetTCPConnection` conferidos por ela; não conferidos nesta análise):**
  - **Mesmas 30 requisições** da 39.0/39.1 (20 `GET /historico` de 2 h e 10 `POST /valores-atuais`, em sequência).
  - **`create`:** de 2,3–5,4 s para **0,1 ms**.
  - **`total`:** de ~4 s para **~200–230 ms** (`props` ~190–245 ms; `range` 2–10 ms).
  - **Conexão:** **1 conexão TCP estabelecida** (porta 808); **`reconexoes = 0`**.
  - **Previsão confirmada:** o que sobra é o `props` (catálogo completo), alvo da 39.2.
  - **Pendentes:**
    - **(a)** teste de reconexão depois de **20–30 min de ociosidade** (o servidor derruba a sessão por inatividade; `AssertOk()`/`ReConnect()` ainda não exercitados);
    - **(b)** **39.2** (cache do catálogo), que tiraria a maior parte dos ~200 ms restantes;
    - **(c)** **medir na IAApi** o tempo de ciclo e o `Bridge.Transport` (PERF_DIAG; mesmas condições da 6.0b, LiveMonitor fechado). Os tempos acima são do Bridge, com 2 h de histórico; a busca de 24 h da IAApi inclui a transferência e a leitura do JSON. **É a medida que decide a 6.1–6.3** (tarefa 6).
- **[17/11, depois da 39.3] Resultado dos pendentes (a) e (b) (relatado pela responsável; não conferido nesta análise):**
  - **(a) Reconexão: ✅ OK.** Depois de **~23 min** sem pedidos, a conexão tinha caído. O primeiro pedido teve **`reconexoes = 1`**, `create` de **6,2 s**, `total` de **6,6 s** e **`status = 200`** (`AssertOk()`/`ReConnect()` exercitados).
    - Causa provável **[hipótese]:** timeout de ociosidade do servidor (padrão WCF de ~10 min). Com a IAApi pedindo a cada minuto, não deve acontecer.
    - **Keep-alive:** anotado como ideia futura; não necessário agora.
  - **(b) 39.2: ✅ feita.** Cache do catálogo por **10 min**; recarga na falta limitada a **1 vez a cada 30 s**; cache **limpo na reconexão**.
    - Nas mesmas 30 requisições: **1 miss** (`total` de 716 ms) e o resto **hit, com `props` 0**.
    - **`/historico` (2 h): ~27–30 ms; `/valores-atuais`: ~6–8 ms.**
  - **Resumo da tarefa 39:** de **~4 s para ~10–30 ms** por requisição (tempos do Bridge). ~~**Falta só o pendente (c):** medir o ciclo na IAApi.~~
- **[17/11, sessão 6.0c] Resultado do pendente (c) na IAApi [log; `MEDICAO_ETAPA0.md` §11]:** `dados/logs/iaapi_20261117_144047.log`, 14:40–14:51 (~10,5 min, 10 ciclos), mesmas condições da 6.0b (Development, `HistoricoCausal`, `PerfDiag`, `ReusarHistorico`; LiveMonitor fechado, confirmado no log).
  - **`Bridge.Transport`** (busca de 24 h, ~1.431 pontos): p50/p95 de 4.247/5.760 ms → **112/219 ms** (máx. de 400 ms); 130 de 130 com HTTP 200.
  - **Lote do PK2** (12 tags): p50 de 4,1 s → **~14 ms**.
  - **Ciclo do PK2:** 60,8 s → **7,3 s** em média (p50 de 5,5 s; 1,6–16,8 s). **Intervalo por tag:** 2,17 → **1,11 min**. **Idade p95 da leitura:** 1,67 → **1,18 min**. 0 timeouts, 0 falhas.
  - A variação do ciclo vem agora de picos dentro da IAApi (`Bridge.Decode`, `BehaviorBaseline`, `Finalization`), não do Bridge: observação na §11.4, sem tarefa nova.
  - **✅ [17/11, decisão da responsável] Tarefa 39 concluída; P46 resolvido.** Consequências: 6.1–6.3 encerradas (tarefa 6); tarefa 38 deixa de ser urgente.
- **[17/11] Prioridade (decisão da responsável):** **ALTA, antes da demo.** Ordem: **39.0** (medir por etapa) e **39.1** (fechar o canal) primeiro; 39.2 a 39.5 só depois, conforme a medição da 39.0. A prioridade não aprova nenhum passo: cada um continua exigindo aprovação explícita e sessão acompanhada.
- **Ligações:**
  - **Tarefa 6:** é a investigação que a decisão de 17/11 exigia para retomar a **6.1–6.3** (pausadas "até investigar o custo fixo de ~4 s por requisição do Bridge"). Pela regra do aceite da 6.1 (`MEDICAO_ETAPA0.md` §10.10), com ~4 s por requisição o caminho para 1 min passa pela 6.5, por um endpoint em lote no Bridge ou por baixar o custo no próprio Bridge: os passos 39.1–39.3 atacam o terceiro, e a 39.5 é o segundo (a "alternativa" da 6.5).
  - **RC-12:** com o regime combinado ligado, são 3 consultas de histórico por tag de bomba (+18 por ciclo no PK2), estimadas em ~140 s de ciclo com ~4 s cada (`PLANO_REGIME_COMBINADO.md` §7.9.1). A 39 reduz o **custo de cada** requisição; a **tarefa 38** reduz o **número** (18 → 3). As duas se somam. **Não é pré-requisito da RC-12** enquanto a responsável não decidir.
  - Também: 34 (P42, fila no Bridge com o LiveMonitor aberto), 22 passo 3 (cancelamento até o Bridge), P10, P11, P18, P26.
- **Onde:** `..\PowerServerCurrentTagsPropGet\PowerServerCurrentTagsPropGet\Program.cs` (repositório do Bridge, arquivo único) e a DLL `Marrari.PowerServer.dll` (só uso, sem alteração). Na IAApi, só a 39.5 toca código (`Services/BridgeHistoricoService.cs`).
- **Autorização [`CLAUDE.md`]:** mudar o Bridge é editar código de outro repositório **e** executá-lo fala com o PSi4 (integração industrial). Cada passo exige aprovação explícita e sessão acompanhada pela equipe. **Todas as operações usadas são leituras no PSi4** (`GetInfo`, `SelectiveMinutesRangeGet`, `CurrentTagsPropGet`, `SelectiveCurrentMinuteGet`); nada escreve no PSi4 nem no CLP.
- **Contrato:** `/historico`, `/valores-atuais` e `/tags` ficam iguais em todos os passos (rotas, parâmetros, status e corpo JSON). Só a 39.5 acrescenta uma rota nova.

#### 39.0 Medir sem mudar comportamento (primeiro passo) — ✅ **FEITA (17/11; resultado no início da tarefa)**
1. **Cronômetro por etapa** em cada handler (`create`, `range`, `props` com o tamanho do catálogo, `total`): uma linha de log por requisição e o cabeçalho `Server-Timing`. O corpo não muda; a IAApi pode ler o cabeçalho depois, se for útil.
2. **Custo por mensagem × custo de conexão:** numa sessão de diagnóstico, repetir `GetInfo("Echo")` com o canal já aberto e cronometrar. Echo "quente" de ~1 s ⇒ custo por mensagem no servidor (hipótese C); de poucos ms ⇒ conexão e handshake (hipótese A).
3. **IAApi × Bridge:** comparar o `Bridge.Transport` do PERF_DIAG com o `total` do Bridge. Diferença grande ⇒ fora do Bridge (fila da thread única, ou `localhost`). Um `curl -w "%{time_connect} %{time_starttransfer} %{time_total}"` isolado, com a IAApi parada, separa os dois.
4. **Vazamento sem tocar no código:** `netstat -ano` filtrado pelo endereço do servidor, na máquina do Bridge, antes e depois de algumas requisições; o número de conexões deve crescer.
- **Aceite:** tabela com p50/p95 por etapa em ≥ 100 requisições de cada endpoint, com o LiveMonitor fechado (regra da 34.0); hipóteses A, B, C e E confirmadas ou descartadas; vazamento confirmado ou descartado.
- **Regra de decisão:** se o tempo estiver quase todo em `SelectiveMinutesRangeGet`, o gargalo é do PSi4: parar na 39.1 e levar o caso a quem mantém o servidor.
- **Risco:** baixo (só observabilidade; o corpo da resposta não muda). **Rollback:** voltar ao executável anterior (guardar cópia do `bin` antes).

#### 39.1 a 39.3 Correções mínimas, uma por vez, medindo depois de cada uma — ✅ **39.1, 39.2 e 39.3 FEITAS (17/11)**
- ✅ **[17/11, feita: conexões não acumulam mais]** **39.1 Fechar o canal no fim de cada requisição** (`try/finally` com `Abort()` ou `Close()` em `ICommunicationObject`). Elimina o vazamento (D). Risco quase nulo.
- ~~**[17/11] Pendente (b), depois da 39.3:** o `props` (~190–245 ms) é quase todo o tempo que sobra por requisição.~~
- ✅ **[17/11, feita: cache de 10 min, recarga na falta no máximo 1 vez a cada 30 s, limpo na reconexão; 1 miss em 30 requisições, `props` 0 nos hits; `/historico` ~27–30 ms, `/valores-atuais` ~6–8 ms]** **39.2 Cache do catálogo de propriedades** (ataca B): dicionário com `StringComparer.OrdinalIgnoreCase`, validade de ~10 min, montado com `GroupBy` (o código atual usa `FirstOrDefault`, que tolera nomes duplicados; `ToDictionary` direto quebraria). Tira uma ida e volta e o maior volume de dados de toda requisição; `/tags` também ganha.
  - **Efeito colateral:** unidade ou descrição alterada no PSi4 leva até 10 min para aparecer. Não afeta valores nem a decisão da IAApi [a confirmar: a IAApi usa a unidade só para exibição?].
- ~~**[17/11] PRÓXIMO PASSO (aguarda aprovação):** com a hipótese A confirmada pela 39.0, é o passo que ataca a causa principal.~~
- ✅ **[17/11, 14:12, feita: `create` 0,1 ms, `total` ~200–230 ms, 1 conexão TCP, `reconexoes = 0`; ~~falta o teste de reconexão (a)~~ reconexão (a) OK depois de ~23 min ociosa: `reconexoes = 1`, `total` 6,6 s, `status = 200`]** **39.3 Reaproveitar a conexão** (ataca A e o Echo) com a classe que a DLL já tem para isso, **`Marrari.PowerServer.ClientEx`** (`Connect()`, `IsConnectionOk`, `AssertOk()` com lock e reconexão, `ReConnect()`, `Service`), em vez de criar algo novo:
  - um único `ClientEx` no processo; a cada requisição, `AssertOk()` e `clientEx.Service.<Operação>`;
  - em `CommunicationException` ou `TimeoutException`, `ReConnect()` e repetir **uma vez** (seguro, só leituras);
  - **observações do IL:** `Connect()` engole a exceção em `LastException` (conferir o retorno); o `Open` dele usa 9 s (o do `Client.Create`, 3 s); o servidor derruba a sessão por inatividade, então a reconexão é obrigatória.
  - **Limite:** com `UserNameOverTransport`, a autenticação continua em cada mensagem. Se a hipótese C se confirmar, sobra ~1 mensagem × custo por requisição, e só a 39.2 ou mudanças no servidor reduzem mais.
- **Resultado esperado [inferência]:** de "factory + TCP + autenticação + 3 mensagens + catálogo" para "1 mensagem" por requisição. Se ainda sobrar ≥ ~1 s por mensagem, o gargalo é o PSi4 (validação ou consulta) e vai para quem mantém o servidor.
- **Aceite de cada passo:**
  - respostas iguais às de antes para um conjunto fixo de pedidos (mesmas tags e períodos, `/historico`, `/valores-atuais` e `/tags`), comparando o JSON;
  - tempo por etapa (39.0) antes e depois, com a mesma carga;
  - na IAApi: `Bridge.Transport` p50/p95 numa sessão com PERF_DIAG; ciclo do PK2 e idade p95 da leitura (comparáveis à 6.0b);
  - 39.1: número de conexões estável no `netstat`; 39.3: reconexão depois de derrubar a sessão (inatividade ou reinício do serviço, com a equipe).
- **Rollback:** voltar ao executável anterior; cada passo num commit separado no repositório do Bridge.
- **Risco:** baixo (39.1, 39.2); médio (39.3: reconexão e estado compartilhado).
- **Efeito na detecção:** nenhum na lógica. Muda só o tempo: leitura mais nova na decisão e mais avaliações por tag.

#### 39.4 Opcionais, só depois de medir (não aprovados)
- **Atender requisições em paralelo** (fila E): só depois da 39.3, com lock ou um canal por thread. Pode aumentar a carga no PSi4; medir.
- **`/valores-atuais` com `SelectiveCurrentMinuteGet(tags)`** (existe no contrato) no lugar do range de 2 min. **A semântica muda** (minuto corrente, não o último disponível em 2 min) e pode interagir com o recorte causal (P31, `HistoricoCausal`): validar em modo de comparação antes de trocar.

#### 39.5 Endpoint aditivo de histórico em lote (não aprovado; é a "alternativa" da 6.5)
- **Base:** `SelectiveMinutesRangeGet(IEnumerable<string> tagNames, dtStart, dtEnd)` já aceita várias tags e devolve `MinuteRecord`s com o mesmo `TimeStamp` para todas (séries alinhadas por minuto). N tags custam 1 requisição em vez de N, mesmo depois da 39.1–39.3.
- **Bridge:** `POST /historico-lote` com `{ "tags": [...], "horas": 24 }` ou `{ "tags": [...], "inicio": "...", "fim": "..." }`; o `/historico` atual fica intacto.
  - associar valores por `FullName` (sem diferenciar maiúsculas), como já faz `/valores-atuais` (`Program.cs:211-224`), e não por `Tags[0]`, como faz `/historico`;
  - resposta agrupada por tag no formato atual: `[{ tagName, unidade, encontrado, pontos: [{dataHora, valor}] }]`; tag sem dados com `encontrado: false`, não 404;
  - limite de tags × horas no Bridge (o binding aceita até 2 GB por mensagem);
  - datas em ISO 8601 explícito (hoje `DateTime.TryParse` depende da cultura, `:269-270`).
- **IAApi:** um método novo no `BridgeHistoricoService` (estender o que existe, não criar serviço paralelo), com fallback para o `/historico` atual; testes offline com o `FakeBridgeHandler` (tarefa 22). Usos candidatos: as 3 tags de regime da tarefa 38 numa requisição só; a janela da 6.x.
- **Risco:** médio (endpoint novo nos dois lados). **Rollback:** a IAApi volta ao `/historico` (fallback ou chave).

#### 39.6 Achados fora do desempenho (registrados; nenhum passo proposto ainda)
- Endereço do servidor no código diverge do README do Bridge.
- **Credenciais fixas no código** do Bridge (`Program.cs:14-16`). Passar para configuração protegida exige decisão da equipe.
- Respostas 500 com `ex.ToString()` completo (`:70-74`), como o P39 da IAApi.
- `/historico` sem `tagName` consulta uma tag padrão em vez de responder 400 (`:256-257`).
- `valor` pode vir como a string `"NaN"`. **A conferir na IAApi** (leitura do JSON no `BridgeHistoricoService` e no `BridgeValorAtualService`) se esse caso é tratado.
- O executável em uso é o build de Debug.

- **Esforço:** 39.0 P; 39.1 P; 39.2 P; 39.3 M; 39.5 M (Bridge + IAApi).
- **Depende de:** aprovação da responsável e da equipe do Bridge; sessão com acesso ao PSi4. Para medir na IAApi: LiveMonitor fechado ou tarefa 34 aceita.

### 40. (Correção, isolamento entre clientes) `GET /api/tags/bridge/{clienteId}` devolve tags de outros clientes cujo nome começa igual (PK2 → PK29) — 🔶 **`/api/tags/bridge` CORRIGIDO em 2026-12-01 (a pedido da responsável); `/api/clientes/{clienteId}/tags` continua sem filtro**
- **Feito (01/12):** `BridgeTagsService.ListarTagsDoCliente` fica só com `FullName` começando com `<clienteId>.` (sem diferenciar maiúsculas); o `BridgeTagsController` usa. `ClienteTagsController` repassa o JSON cru como antes (rota não citada no pedido). Conferência com o Bridge real: **não feita**.
- **Problema** (observado em 18/11 com GETs na API local e confirmado no código): `BridgeTagsService.BuscarTagsCliente` (`Services/BridgeTagsService.cs:21`) repassa `tags?cliente={clienteId}` ao Bridge, e o `BridgeTagsController` (`Controllers/BridgeTagsController.cs:20-30`) devolve a lista sem filtrar.
  - O Bridge filtra pelo começo do nome: `GET /api/tags/bridge/PK2` devolveu **10.200 tags**: 5.200 `PK2.TAG1`…`PK2.TAG5200` e **5.000 `PK29.TAG1`…`PK29.TAG5000`**.
  - O mesmo vale para `GET /api/clientes/{clienteId}/tags` (`ClienteTagsController`), que usa o mesmo serviço e repassa o JSON cru.
- **Efeito:**
  - **IAFront** (D1 do `PLANO_PRODUTO.md`): a tela Cadastrar Tag oferecia as tags do PK29 como se fossem do PK2. **Contornado no IAFront em 18/11**: o `ClienteContext` mantém só os nomes com prefixo `<cliente>.`.
  - **LiveMonitor:** usa a mesma rota como metadados (`/monitor-api/metadata`, `server/proxy.ts:32`); recebe as tags a mais. Efeito na tela não conferido.
  - **Isolamento:** um cliente cujo id seja prefixo de outro vê o catálogo do outro. Entra no P34 e no P1 do `PLANO_PRODUTO.md`.
- **Correção proposta (não aprovada):** na IAApi, filtrar a resposta por `FullName` começando com `<clienteId>.` (sem diferenciar maiúsculas) num ponto só, usado pelos dois controllers. Conferir antes com a equipe do Bridge se existe filtro exato no próprio Bridge, que seria a correção na origem.
- **Aceite:** `GET /api/tags/bridge/PK2` só com `PK2.*` (5.200 no ambiente atual); `PK29` continua com as suas; teste com Bridge falso devolvendo `PK2.*` e `PK29.*`. Depois, o filtro do IAFront pode sair ou ficar como defesa.
- **Esforço:** P. **Efeito na detecção:** nenhum (só a listagem do catálogo). **Rollback:** reverter o commit.

### 47. (Produto, demo) Importação técnica, painel da IA e detalhe técnico pela tela — 🔶 **A, B e C FEITAS em 01/12 (contrato em `CONTRATO_TELAS_DEMO.md`); faltam as conferências abaixo**
- **A (feita):** `POST /api/importacao-tecnica/{cliente}/simular` e `/aplicar` (`Services/ImportacaoTecnica/`). Usa o mesmo leitor e as mesmas validações do `cadastrar-regras` (`RegrasTagArquivo.Analisar`).
- **B (feita):** `GET /api/configuracao-ia/{cliente}/painel` (`Services/PainelIa/`), só leitura.
- **C (feita):** `GET /api/anomalias/{id}/detalhe-tecnico` (`Services/DetalheTecnico/`). Migration `T47_DetalheTecnico` (só cria `AnomaliasDetalhesTecnicosIa`), **não aplicada em nenhum banco**. Sem ela a detecção segue igual e o detalhe vem como de anomalia antiga, com um aviso no log por anomalia. A mensagem das anomalias novas não traz mais "Risco". **Rollback:** reverter o commit; a tabela pode ficar.
- **D (feita em 01/12):** apagar a tag sem nada ligado a ela (`DELETE /api/tags/{c}/{tag}`, que apagava sem conferir; agora `409` com a lista, `Services/UsoDaTag.cs`). Desativar e reativar já existia (`POST /api/tags/configurar`). `monitoramentoIa` da `visao-cliente` passou a ser o `iaAtiva` da tag (era sempre `true`). Falta a tela no IAFront. **Rollback:** reverter o commit.
- **Substituir depois da demo:** `cadastrar-regras` e `cadastrar-regimes` (`tools/Cp300OfflineReplay`) fazem o mesmo direto no arquivo do banco. Com a importação validada, remover os dois subcomandos e ficar só com a montagem em memória do replay.
- **Arquivo da demo (01/12):** `config/regras/tecnica_PK2_demo.json`, 0 diferença contra a `c27` no replay (detalhe no README da pasta).
- **Banco da demo (01/12):** `dados/demo_0712/banco/ia_config.db`, novo, 41 migrations, vazio; cópia só leitura em `banco_vazio`. Ordem da demo e as 7 relações: passo 7 do `CHECKLIST_ENSAIO_3011.md`.
- **Madrugada de 01/12 17:30 → 02/12 09:00 (medida em 02/12; replay offline, simulador; script pré-registrado `dados/27_2/demo_0712/rodar_tag23_noite.py`, CSV `dados/cp300_0212.csv`, SHA-256 `1650771a…edc9c`; saída `tag23_noite_20261202_132438`).** São 931 min, todos sem falha (TAG73 = 0 e nenhum slot ocupado). Falsos `c27` → as 20 na D2:
  - **total 5,8 → 7,8 /h** (90 → 121);
  - **TAG23 1,0 → 3,0 /h** (16 → 47): 14 → 27 em 17:30–22:00, 2 → 13 em 22:00–06:00 e 0 → 7 em 06:00–09:00;
  - **TAG26 ~2 /h nos dois** (31 → 30), a maior da `c27`; as outras não mudam ou mudam em 1 ou 2 (TAG22 0 → 2, TAG25 1 → 0).
- **Decisão da responsável (02/12):** as 19 na D2; TAG23 a definir entre (i) na D2 e (ii) em 12/11 15:00 → 13/11 15:00 (`cand_1215_1315.json`, σ 56,6).
- **Decisão da responsável (03/12): TAG23 com a (i), D2 para as 20 tags, num lote só** (26/11 09:00 → 27/11 09:00). Motivos:
  - **madrugada de 02/12 17:30 → 03/12 09:00 inválida** para comparar: B-01 e B-02 em Falha (TAG42 = TAG43 = 4) desde 17:35, em 926 dos 931 min. Resultado só como registro (`tag23_noite_0312_20261203_105924`): TAG23 0 → 0 → 0 falsos nos três; total 2576 → 2620 → 2620, quase todo TAG42/TAG43 (916 cada) e TAG24 (679);
  - **ao vivo em 02/12 (15:43–17:21, simulador; a tela treinou as 20 na D2 às 15:38:44, confirmado no log)**: TAG23 com 0 falsos (nenhum dos 15 falsos ao vivo é dela) e falha 03 (injetada 17:05) com 1º alarme às 17:11 (**+6**). Ressalva [replay `excl` da validação 2c, igual ao log em 1480/1480 decisões]: 17:12 sem alarme; a sequência de ≥ 3 min da P21 começa às 17:13 (+8);
  - **presets 2, 2b, 3 e 6**: falsos fora das falhas 161 (i) × 159 (ii), com as mesmas detecções (16 de 24, mesma tag e mesmo atraso).
  - Contraponto já medido: na madrugada de 01/12 → 02/12 a TAG23 foi de 1,0 para 3,0 /h com a D2 (acima).
  - **Perfil da `c27` (30/10, σ 71,3) descartado para a demo.** Período exato [código + Bridge + replay]: treino "últimas 24 h" às 30/10 15:22:03 → 29/10 15:22:03 → 30/10 15:22; o Bridge ainda devolve 30/10 10:54 a 15:21 (230 pontos, TAG73 = 0), e o `SimularPerfilPorPeriodo` de produção em `[29/10 15:22:03, 30/10 15:22:00)` reproduz todos os campos (evidência: `dados/27_2/demo_0712/perfil_tag23_3010/`). A prévia pela API (banco descartável, sem gravar) responde 400, "O período tem 231 pontos; o mínimo é 720." (`PerfilTagService.cs:452`). A responsável decidiu **não baixar** a trava de pontos mínimos.
  - **Madrugada de 02/12 17:30 → 03/12 09:00**, pré-registrada em 02/12 14:40: `c27` × (i) × (ii), `rodar_tag23_noite_0312.py` (hashes em `tag23_noite_0312.sha256`).
  - **Presets 2, 2b, 3 e 6** com a configuração completa da demo (arquivo técnico + as 7 relações do `regras_PK2.json`), `c27` × (i) × (ii) [replay, simulador]: pré-registrado em 02/12 14:43 (`rodar_presets_perfis.py`, hashes em `presets_perfis.sha256`; saída `presets_perfis_20261202_144409`). Controle: `c27` igual à T46.3a nos 4 presets (0 diferença na decisão final). **Detecção igual nos três:** 16 de 24 falhas, mesma tag e mesmo atraso. **Falsos fora das falhas: 156 → 161 → 159** (preset 2: 59 → 62 → 61; 2b: 47 nos três; 3: 36 → 38 → 37; 6: 14 nos três). A diferença vem da TAG22 (+2 nos presets 2 e 3, em (i) e (ii)) e da TAG23 (+1 nos presets 2 e 3 só em (i)); TAG33 −1 no preset 3. Limitação: as relações não são as recalibradas na D2.
- **Pendente:** conferir com a API, o Bridge e o IAFront reais.

### 41. (Correção, regime) No minuto da troca de estado, a API usa o estado anterior do componente — ⏳ **ABERTA; correção A implementada em 03/12 (chave desligada) e REPROVADA pelo critério pré-registrado do 2e; correção na fonte (41.B, chave `Bridge:HistoricoPeriodoIncluiFim`, desligada) implementada e APROVADA pelo critério pré-registrado em 03/12; falta conferir ao vivo. PRIORIDADE MÁXIMA (03/12)**
- **Origem:** sessão C da RC-12, critério 6 (`PLANO_REGIME_COMBINADO.md` §8.4).
- **Problema [código + dados]:**
  - o `OperationalRegimeBaselineProvider` pede ao Bridge o histórico de cada componente com `fim = t`, o minuto da leitura (`OperationalRegimeBaselineProvider.cs:302-341` e `:389-409`);
  - o Bridge devolve `[inicio, fim)`: na exportação de 19/11, cada pedaço de 2 h tem no máximo 120 pontos e começa no `inicio`. O ponto do componente no minuto `t` fica de fora;
  - o replay serve `[inicio, fim]` (`tools/Cp300OfflineReplay/Cp300Replay.cs:1388`, `inclusiveEnd: true`) e usa o estado novo.
- **Efeito medido [log + replay, preset 5 de 19/11]:**
  - 72 das 74 divergências API × replay caem no minuto em que TAG42, TAG43, TAG45 ou TAG46 mudou de valor; fora desses minutos, 0 divergências de origem, chave ou decisão;
  - a API compara a leitura com a classe do estado anterior: **6 dos 47 falsos** da API na janela estável 1 (TAG26 às 14:07, 14:22 e 15:09; TAG30 às 14:15; TAG28 e TAG32 às 14:46). Exemplo: às 14:46 a B-02 desliga (TAG43 2 → 0), e a TAG28 com ~0 é comparada à classe "B-02 ligada" (média 178).
- **Decisão da responsável (23/11):** corrigir **do lado da API**, incluindo o minuto atual na busca do componente. O replay já usa o minuto atual e não muda.
- **A definir no plano (nada decidido):**
  - como incluir o minuto `t` sem mudar o contrato do Bridge (por exemplo, pedir até o minuto seguinte e filtrar `≤ t` na IAApi);
  - conferir se o ponto `t` do componente já está no histórico do Bridge quando a API avalia a leitura (~0,6 min depois de `t`, idade média medida); se não estiver, o efeito persiste;
  - efeito no regime de 1 componente (TAG24 e TAG26), que passa pelo mesmo provider;
  - testes offline com um Bridge falso de fim exclusivo e aceite com a equivalência API × replay da RC-12 (origem e chave ≥ 99 %).
- **Muda a detecção:** sim, só no minuto da troca de estado. Exige aprovação e uma nova medição ao vivo.
- **Rollback previsto:** reverter o commit.
- **03/12/2026: passo 0, correção A e medição pré-registrada** (sem commit; detalhe em `dados/27_2/correcao_a/`):
  - **Confirmado [Bridge, 02/12]:** `GET /historico?inicio&fim` devolve `[inicio, fim)`; com `fim` 1 ms depois, o minuto entra. **[log, 02/12]** o ponto do minuto da leitura já está no Bridge quando a API avalia (a consulta por horas às 17:11:28 trouxe 17:11).
  - **Passo 0 (replay):** `--historico-periodo-fim-exclusivo` (desligada por padrão; `Compare-Replay` 0 diferenças em 12 sem ela; teste novo).
  - **Validação 2c (pré-registrada):** tarde de 02/12 com os perfis D2 (os treinados ao vivo às 15:38:44): o replay com fim exclusivo reproduz o log ao vivo em **592/592** pares de origem e chave do regime e **1480/1480** decisões (o replay inclusivo: 95,4 % e 1468/1480). Dos 15 falsos ao vivo (10 em minuto de troca), o exclusivo reproduz 15; o inclusivo, 9.
  - **Correção A:** `AnomalyDetection:RegimeOperacional:IncluirMinutoDaLeitura` em `OperationalRegimeForbiddenTagsOptions` (classe existente, decisão da responsável), **desligada e fora de qualquer appsettings**; só as consultas do regime pedem `fim + 1 min` e descartam o que passar do minuto da leitura. Replay: `--regime-inclui-minuto-leitura`. 8 testes novos; suíte com 2550 aprovados; `Compare-Replay` 0 diferenças.
  - **Medição 2e (pré-registrada em 03/12 11:06; `rodar_correcao_a.py`, hashes em `correcao_a.sha256`):** 8 bases (madrugada 01/12, 27/11, 30/11, presets 2, 2b, 3 e 6, tarde 02/12), perfis `c27`, modos `incl`, `excl` e `excl_a`. **Critério: nenhuma detecção de `incl` ou `excl` perdida em `excl_a` → NÃO ATENDIDO: A REPROVADA** (decisão da responsável, 03/12: o veredito fica, sem reinterpretação). Perdidas em `excl_a` (e também em `excl`): 08 em 27/11 (2 eventos) e no preset 2; 07 no preset 2; 21 no preset 3. Contra `excl`, a A não perde nenhuma e recupera 04 (preset 2) e 26 (preset 3); a 05 de 30/11 volta de +23 para +20. Falsos (só relato): em minuto de troca 48 → 179 → 48; fora 329 → 298 → 298; total 377 → 477 → 346. Falha 03 de 02/12 com a A: TAG23 continua às 17:11; TAG27 e TAG31 somem; TAG26 fica.
  - **Passo 2f:** com a A, o regime fica igual ao `incl` em 100 % dos pares; o que ainda difere vem só de "Relação entre tags" (TAG25, TAG34–37) e "Balanço de massa" (TAG22). **[código]** a janela da relação só é avaliável com todas as tags em todos os minutos, inclusive o da leitura (`RelacaoTagsDetector.cs:23-37`), e o `SeriesRegrasService` pede as séries com `fim` = minuto da leitura. **[inferência, código + replay]** ao vivo, as relações e o balanço provavelmente nunca são avaliados; o log não confirma nem descarta (só registra relação não aplicada por linha inválida ou tag proibida).
  - **Falha do pré-registro:** o caminho dos controles de 27/11 e 30/11 estava errado e eles foram pulados; conferidos depois, fora do pré-registro: 0 diferenças.
- **41.B (aprovado detalhar em 03/12; não implementar antes do plano):** inventário de todas as consultas por período ao Bridge; correção preferida na fonte (`BridgeHistoricoService` ou equivalente), atrás de chave própria desligada, pedindo `fim + 1` e descartando o que passar do minuto da leitura (objetivo: ao vivo = replay inclusivo); log/contador de relação avaliada × não avaliável (motivo); pré-registro novo nas mesmas 8 bases com `incl`, `excl` e `excl` + correções. Critério: nenhuma detecção de `incl` perdida em `excl` + correções; falsos só relatados.
  - **Inventário (03/12) [código]:** 14 chamadas de `BuscarHistoricoPorPeriodo`. Só 3 rodam a cada leitura ao vivo com `fim` = minuto da leitura: regime (`OperationalRegimeBaselineProvider`, simples e combinado), séries das relações e séries do balanço (`SeriesRegrasService`). A consulta por horas (`BuscarHistorico`, média, congelado, contador, estado, faixa, HistoricoCausal) já traz o minuto da leitura e não é afetada. Offline: `PerfilTagService` e `RelacaoTagsCalibracaoService` já cortam `< fim` (sem efeito); `BehaviorMemorySnapshotRebuildService` já pede `fim + 1 s` (sem efeito); `TagHistoricoController` pede `fim` = agora com segundos (sem efeito prático); `DadosTreinamentoTagService`, `BehaviorHistoryCollectionService`, treino/backtest/diagnóstico multivariado e `DetalheTecnicoService` ganham o último ponto do período (só quando forem rodados com a chave ligada).
  - **[código]** com o fim exclusivo, a relação nunca é avaliada ao vivo: o detector exige as tags auxiliares no minuto da leitura (`RelacaoTagsDetector.cs:256-265`, "Sem leitura de … em t", `NoContiguousHistory`); o balanço tem a mesma exigência.
  - **Implementado em 03/12 (aprovado pela responsável; sem commit):**
    - chave `Bridge:HistoricoPeriodoIncluiFim` (desligada por padrão, fora de qualquer appsettings) no `BridgeHistoricoService`: pede ao Bridge `fim + 1 min` e o filtro de sempre corta em `fim`. Funções `FimPedidoAoBridge` e `DentroDoPeriodo` compartilhadas com o replay (`--historico-periodo-inclui-fim`);
    - contadores em memória e log por leitura de relação/balanço avaliados ou não (motivo, detalhe, última avaliada, última não avaliável) em `AvaliacaoRegrasSeriesContadores` (singleton; registrado no `PredictionService` depois da decisão, só leitura, protegido por try/catch). Classe nova: não havia contador equivalente (os stores existentes são da decisão runtime e do multivariado). Linhas `RELACAO ENTRE TAGS: AVALIADA | NAO AVALIAVEL` e `BALANCO DE MASSA: …`, só em tags com a regra. Replay: `--contadores-relacao-balanco` (resumo no fim do log). GET `/api/relacoes-tags/{cliente}/status` (03/12, depois da medição, aprovado pela responsável): `{ desde, itens: [ { tipo, tagPrevista, avaliadas, naoAvaliaveis, ultimaAvaliacao, ultimoResultado, ultimoMotivo, ultimoDetalhe, relacoesAplicaveis, relacoesTotal } ] }`, no contrato da tela (`IAFront/src/services/relacoesTags.ts`); só leitura dos contadores;
    - testes novos: `BridgeHistoricoPeriodoFimTests`, `AvaliacaoRegrasSeriesContadoresTests` e `Cp300OfflineReplayFimDoPeriodoTests`.
  - **Regressão (03/12):** suíte com 2572 aprovados, 0 falhas; `Compare-Replay` 0 diferenças em 12 (csv e log).
  - **Medição pré-registrada (03/12 12:54; `dados/27_2/correcao_41b/rodar_41b.py`, hashes de 45 arquivos em `correcao_41b.sha256`; saída `medir.out`):** as 8 bases com perfis `c27` e a tarde de 02/12 com `d2`, modos `incl`, `excl` e `excl_f` (fim exclusivo + correção na fonte, A desligada).
    - **Controle:** `incl` e `excl` iguais byte a byte às saídas do 2e nas 9 rodadas (a 41.B desligada e os contadores não mudam nenhuma decisão).
    - **Critério (nenhuma detecção de `incl` perdida em `excl_f`): ATENDIDO.** Recupera, contra `excl`: 08 em 27/11 (2 eventos), 04, 07 e 08 no preset 2, 21 e 26 no preset 3; a 05 de 30/11 volta de +23 para +20.
    - **Expectativa:** `excl_f` idêntico a `incl` byte a byte nas 9 rodadas (0 pares com decisão diferente).
    - **Falsos (só relato), `c27`:** em minuto de troca 48 → 179 → 48; fora 329 → 298 → 329; total 377 → 477 → 377. `d2` (tarde): 13 → 17 → 13.
    - **Contadores (todas as rodadas):** relação avaliada 15631 de 16705 em `incl` e `excl_f`, 0 em `excl` (motivo `NoContiguousHistory`; TAG25 `DetectorReturnedNotApplicable`: as 3 relações dependem do estado das bombas); balanço 3265 de 3341 em `incl` e `excl_f`, 0 em `excl`.
    - **Falha 03 (tarde 02/12):** `excl_f` igual a `incl` (TAG23 desde 17:11 com `d2`; TAG27 e TAG31 às 17:11 só em `excl`).
    - **Falta:** confirmação ao vivo (chave ligada no appsettings do `Subir-Demo`, ≥ 2 h, linhas `AVALIADA`). Decisão da responsável.
    - **Âncora do pré-registro** (`dados/` fica fora do git por ser dado industrial): SHA-256 `rodar_41b.py` = `0c536dd5af0b20646451becea2f0bce37097b0520a01f8c90391de5127ef6a3f`; `correcao_41b.sha256` = `45170f267a0b969f16daefcc1d677976050924e8eaa06a3d260a92f64ff774ef`; `medir.out` = `4f3bada772c03ea67de6a69f266a4497789320a35f90bc9125a2f21c0ac145dd`; DLL Release do replay = `9795edc273412490b9eb791a83a9c6377b5fe9018a626e510ccae4a7d5b37b43`.
  - **Correção A:** fica no código com a chave desligada até a demo. **Remover A depois de 7/12** (chave `IncluirMinutoDaLeitura`, `BuscarHistoricoDoRegime`, flag `--regime-inclui-minuto-leitura` e testes T41), se a 41.B for aprovada: com a fonte corrigida, a A é redundante (as duas juntas dão a mesma saída que a fonte sozinha; teste no replay).
  - **Próximo passo, se a medição passar:** ligar a chave no appsettings que o `Subir-Demo` usa e conferir ao vivo por ≥ 2 h (linhas `AVALIADA` das relações e do balanço).
  - **07/12/2026: replay do fim de semana (`fds_0412`), só relato (falsos por hora e por tag, relação/balanço avaliados; sem critério de aprovação):** CSV `dados/cp300_fds_0412_0712.csv`, 04/12 17:30 → 06/12 22:58, limpo (TAG61/65/69/73 = 0; TAG42/43 nunca 4). Pré-registro em `dados/27_2/fds_0412/` (`rodar_fds_0412.py`, hashes em `fds_0412.sha256`): `c27` e `d2` × `incl`, `excl` e `excl_f`.
    - **1ª execução INTERROMPIDA às 11:51 por falta de memória** (pedido da responsável, para subir a demo; iniciada às 11:23, ainda na 1ª de 6 rodadas, `c27 incl`). **Nenhum resultado foi olhado nem será usado:** durante a execução só se conferiu o andamento (tamanho do CSV e horário da última linha, às 11:43) para estimar o fim. A saída parcial `medir_20261207_112329/` e o `medir.out` (vazio) são **inválidos**.
    - **Será rodada de novo, idêntica** (mesmo script e mesmos hashes, conferir `fds_0412.sha256` antes), **depois que a responsável parar a demo**. Âncora: SHA-256 `rodar_fds_0412.py` = `4ef3dccc2f837de18eb97a692fdc21e3854f26d1dc1caea284e9f59d1f5cd17f`; `fds_0412.sha256` = `3769145385ccc51eeef35407033b43557f01057b4b7b114397ba02b92bdba60a`. Duração medida: ~28 min por rodada (~2 h 50 min no total).
  - **08/12/2026, medição ao vivo `aovivo_0812` — esclarecimento da condição 1, registrado às ~10:50, antes de T0 (11:30) e sem nenhum dado da medição olhado** (decisão da responsável). No 1º ciclo da demo (API no ar às 10:43), a linha `Maior gap` do bloco `HISTORICO PREPARADO PARA DETECÇÃO` mede, nas tags com regime, o histórico **já filtrado pelo regime** (TAG24 301 min, TAG26 56 min, TAG27–32 139 min, com `Gap crítico: True`), não buraco de dado: o histórico bruto do Bridge (`/historico?horas=24`, 10:39) tem maior buraco de 2 min nas 20 tags (só falta 08/12 03:42), e o filtro por regime sobre esses dados reproduz exatamente 301/56/139 (trocas de set-point e de bombas = operação normal). Pela letra, a condição nunca passaria com trocas de regime nas 24 h. **Condição 1 passa a valer para o histórico bruto:** `Maior gap` do log nas 12 tags sem regime e Bridge sem filtro nas 8 com regime, ≤ 5 min, no último ciclo antes de T0. O `Maior gap` filtrado continua relatado (`monitor_aovivo.py`, sem mudança). Os "1239 min" das bombas citados no pré-registro (07/12) provavelmente vêm do mesmo efeito (a validar). Hashes do `aovivo_0812.sha256` não mudam (o pré-registro não foi editado).
  - **08/12/2026, `aovivo_0812`: resultado (simulador; só relato, sem critério de aprovação).** Demo no ar às 10:43 (`Subir-Demo -ReusarBridge`, código `9360b30` + docs `7fab8e2`, `global.json` local). Condições de início conferidas no último ciclo antes de T0 (leitura 11:28): 1 OK (com o esclarecimento acima; Bridge bruto 2 min, só falta 08/12 03:42), 2 OK (47 min de aquecimento), 3 OK (responsável; TAG61/65/69/73 = 0 nas 24 h), 4 OK (nenhum build/replay; 747 MB livres, 0 páginas/s em T0); 7 carimbos e hashes do `aovivo_0812.sha256` iguais. **T0 = 11:30; medição [11:30, 13:30) completa, sem interrupção nem desvio** (condição 1 reconferida a cada 30 min: 2 min). Demo parada às 14:31.
    - **Ressalva principal: período sem troca de bomba nem de set-point** (B-01 operando e B-02 parada o tempo todo; set-point 450). Só a XV-01 mudou: fechou 11:34, abriu 11:57–11:58, fechou 12:29–12:30, abriu 13:00–13:01, fechou 13:23. O resultado não diz nada sobre o comportamento em troca de bomba ou de set-point.
    - **Relação/balanço (log):** 102 de 102 leituras avaliadas em todas (balanço TAG22, relações TAG25 e TAG34–37), 0 não avaliáveis. Com anomalia: só a relação TAG25 (3: 13:11, 13:14, 13:17; 1 de 3 relações aplicável, a "só B-01"). Status da API desde 10:43: TAG25 134 avaliadas / 8 não avaliáveis (as 8 no aquecimento, `DetectorReturnedNotApplicable`), demais 142 / 0.
    - **Alarmes (`ehAnomalia = true`, GET `/api/anomalias`): 7** (por hora da detecção: 11h TAG22 = 1, TAG26 = 1; 12h TAG26 = 1; 13h TAG23 = 1, TAG25 = 3); 0 no aquecimento; 0 nas tags das bombas, na TAG24 e nas temperaturas.
    - **Regime:** TAG24 e TAG27–32 com o regime aplicado em 102 de 102 leituras; TAG26 em 99 de 102. As 3 quedas no perfil global (linhas do Passo 0) foram todas na TAG26 em **estado de passagem da XV-01**: 11:57 Abrindo (1 amostra do estado em 24 h), 12:29 Fechando (3), 13:00 Abrindo (2). 0 quedas fora de passagem; sem "partindo"/"parando" de bomba (não houve troca).
    - **Ciclos (`ciclos.py`):** 102 ciclos; período mediano 70 s (69–84); 0,85 ciclo por minuto; predição das 20 tags com mediana de 10,2 s (máx. 24,7). Memória no fechamento: 417 MB livres, 869 páginas/s.
    - **Extra (pedido em 08/12, fora do pré-registro): alarmes como no replay** (minutos-tag com alarme, pelo minuto da leitura): **7 em 2 h = 3,5/h** (cada tag avaliada em 102 de 120 minutos, 85 %; ÷ 0,85 ≈ 4,1/h, só indicativo). Referência do `fds_0412` (d2, histórico completo, ~29,5 h): ~10,7/h, concentrados em poucas horas (06/12 04h: 46; 17–18h: 36–40) e nas tags TAG26 (105), TAG31 (54), TAG23 (39). Comparação só descritiva: 2 h sem troca contra ~29,5 h com trocas.
    - **Comparação descritiva com 07/12 [12:30, 14:30) (pedida no pré-registro; mesmo cálculo pelo log de 07/12):** em 07/12, 147 minutos-tag com alarme (73,5/h; 101 de 120 minutos avaliados), quase todos depois da **troca de bombas às 13:25** (B-01 → B-02) e da **troca de set-point 4,5 → 3,8 bar às 13:47**: TAG28/TAG32 com 18 cada (13:25–13:46), TAG24/27/29/31 com 24–25 cada (13:47–14:15, enquanto o regime caiu no perfil global: 24 leituras em cada uma), TAG30 7, TAG23 4, TAG26 1, TAG33 1. Antes da troca (12:30–13:24): 2 (TAG23 12:43; TAG26 12:46, no minuto em que a XV-01 fechou). Relação/balanço em 07/12: 101 de 101 avaliadas (TAG22, TAG34–37), 0 com anomalia; as relações da TAG25 ainda não existiam. Ressalvas: em 07/12 o histórico de 24 h tinha o buraco do PSi4 e não havia Passo 0; hoje não houve troca de bomba nem de set-point. Nenhum veredito.
    - **Fim do congelamento:** encerrado às 13:31 de 08/12, depois do fechamento. O `aovivo_0812.sha256` deixa de bater quando o `tecnica_PK2_demo.json` mudar (merge da `feat/comparacao-clp`); esperado. O `PREREGISTRO.md` não foi editado.
  - **08/12, diagnóstico dos alarmes da relação TAG25 "só B-01" (13:11, 13:14, 13:17; só leitura, nada recalibrado):** resíduo médio de 10 min de −65,6 a −69,2 (−1,04 a −1,12 da tolerância 61,5) de 13:09 a 13:18; às 12:55 já estava em −0,67. B-01 operando, set-point 450, XV-01 aberta 13:01–13:22 (nível 402 → 794), TAG25 ~280–330 e TAG33 ~53–60 (demanda baixa). **[Dado]** A calibração (12/11 15:00 → 13/11 15:00, 383 min) foi quase toda em set-point 380 e teve **0 minutos com set-point 450 e TAG25 < 400** (maior \|resíduo\| 29,7 = 0,48 da tolerância). Nas 24 h até a medição, essa região tem resíduo mediano −53,4 (válvula aberta, 38 min) e −41,3 (não aberta, 35 min); as outras ficam perto de 0 (set-point 450 com TAG25 ≥ 400) ou em +18 (set-point 380). **Conclusão: a relação está sendo usada fora da faixa em que foi calibrada.** A válvula soma ~12 pontos, mas não dá para separar o efeito dela do da demanda. Não é falha de processo.
    - **TAG22 e TAG26 às 11:57: coincidem com a abertura da XV-01** (estado 1 às 11:57; nível em 400 = LON). A TAG22 alarmou pelo perfil global (404 contra média 603,5, nota 60,48). A TAG26 alarmou pela queda no perfil global no estado "Abrindo" (1 amostra; tarefa 24). Fonte: interpretação e evidências do log; o detalhe técnico no banco não foi lido.
  - **08/12, merges (pedidos pela responsável):**
    - `7d4a044` (`feat/comparacao-clp`): 2620/2620;
    - `c26f992` (`feat/treino-por-estado`): 2633/2633;
    - `cdf0f32` (`feat/apagar-relacao`): 2638/2638, conflito só em `CONTRATO_TELAS_DEMO.md`, seções E e F mantidas;
    - `Compare-Replay.ps1`: **0 diferenças em 12 execuções**, depois do 1º merge e depois dos 3. Push depois de cada replay;
    - o `aovivo_0812.sha256` deixa de bater no `tecnica_PK2_demo.json` (seção `comparacaoClp` do merge 1), como previsto;
    - **a T48 (`ComparacoesClpIa`) não entra sozinha**: a API não aplica migrations (conferido no código), e o banco da demo está na T47 (conferido, só leitura). Aplicar em 09/12, antes da reimportação, com backup do banco e autorização.
  - **08/12, pré-registro das injeções IA × CLP (`dados/27_2/injecoes_0912/`, revisado antes da 1ª injeção):**
    - código `cdf0f32`; a 10 em 08/12; 08 → 03 → 09 e as exploratórias 04 → 05 em 09/12; categoria principal pela IA3;
    - checklist do simulador antes de cada injeção, com "nenhum rearme nos últimos 60 min" (W94 = 1 também rearma: `MAQUINA_21`, `RSTQ`);
    - tags da falha pelo mapa da campanha `placar_mapa_0912.json`: 03, 05 e 10 corrigidas pelo código do simulador; o mapa da ferramenta não muda;
    - **a decidir depois da campanha:** se essas correções entram em `tools/Cp300OfflineReplay/placar_falhas_cp300.json`; se entrarem, o mapa da campanha deixa de existir;
    - hashes em `injecoes_0912.sha256`: PREREGISTRO `0cca9beb…19cb67`, script `cd0b782a…624968`, mapa `0ae3dbb0…2fde`.
  - **08/12, 15:51–16:30: falha 10 injetada** (B-02, W04 = 2; W09 = 1 às 15:50; severidade máxima registrada 878 ‰). Demo parada às 16:45. API fora do ar de 16:45 até 17:31, sem injeção em andamento. SHA-256 do log `iaapi_20261208_151812.log`: `1a7b8cac…6cdd6`. Desvio do item 2 do checklist (W73 = 2 com o preset concluído) e o resto da execução em `dados/27_2/injecoes_0912/EXECUCAO.md`. Nenhuma olhada no resultado da IA.
  - **08/12, ~17:00: 2ª revisão do PREREGISTRO** (decisões da responsável, antes da 08):
    - campanha até 11/12, na ordem fixa; só o que não couber até 11/12 vira "não injetada";
    - uma injeção só começa se o fim + 60 terminar antes da próxima troca de set-point (TAG46: ~13:46 e ~18:47);
    - item 5 por dia;
    - novo item 8 do checklist: não começar se a última troca da TAG44 + 4 h cair entre o início e o fim + 10.
    - **Novo hash do PREREGISTRO: `c865800e…8a1c29`.** Script, mapa e configuração sem mudança.
    - Agenda de 09/12 (plano): injeções à tarde, 08 às ~14:06 e 03 às ~15:51.
  - **08/12, ~17:05: 3ª revisão do PREREGISTRO (antes da 08):** o item 8 passa a ser "não começar se a última troca da TAG44 + 4 h for anterior ao fim da injeção + 10 min, inclusive quando esse horário já passou sem rodízio; nesse caso, esperar o rodízio e a nova principal em Operando há ≥ 10 min". Um desarme da principal também troca a TAG44 e zera o contador (simulador, `ESTADO 25`). **Novo hash do PREREGISTRO: `1813f6cd…871e15`.**
  - **09/12, falha 08** (B-01, W04 = 1; W09 = 1 às 14:12; início oficial 14:13 e fim 14:52 pelo Bridge; sem desarme). Desvios do checklist (decisões da responsável, antes da injeção; detalhes no `EXECUCAO.md`, entradas das 14:02–14:05):
    - **item 2:** W73 (TAG74) = 2 com TAG76 = 3 (preset concluído) e TAG75 = 15. Tratado como "nenhum preset rodando", como na 10;
    - **item 6:** aceito com desvio. TAG34 = 39,7 °C e TAG36 = 29,7 °C (14:01) ficaram 0,3 e 0,9 °C acima da faixa de antes da 10 (08/12 14:51–15:50: TAG34 ≤ 39,4; TAG36 ≤ 28,8). **Motivo:** a 10 foi na B-02; a B-01 estava em operação havia 30 min, com TAG34 estável desde 13:53 e TAG36 desde 13:47. É temperatura de operação, não resíduo de injeção.
  - **09/12, falha 03: desvios do checklist** (decisões da responsável; `EXECUCAO.md`, entradas das 15:11–15:55):
    - **item 2:** o mesmo da 08 (TAG74 = 2, TAG75 = 15, TAG76 = 3; preset concluído);
    - **item 6, critério próprio (decidido às 15:20, antes de nova leitura):**
      - não aceitar com desvio a TAG34 em 59,5 °C (15:10), porque era resíduo da 08 e o CLP podia desarmar por temperatura em vez de cavitação;
      - a 03 começa com **TAG34 ≤ 39,8 °C** (operação estável da B-01 de 13:53–14:12, a mesma referência aceita na 08) **e** o item 7 fechado. Se não fechar, injeta às 16:22 pela regra dos 60 min e registra o item 6 como não cumprido.
      - **O texto do item 6 manda a faixa de antes da 1ª injeção (a 10). Foi usada outra referência, e só na TAG34.**
      - O critério fechou às 15:44 (TAG34 39,6). O item 7 fechou às 15:35:06.
      - Às 15:57, último minuto antes do início: TAG34 38,1 e TAG36 27,9, dentro da faixa de antes da 10. **TAG35 = 20,8 e TAG37 = 21,2** (B-02 parada, esfriando), 0,1 e 0,3 °C **abaixo** do mínimo dessa faixa (20,9 e 21,5). **Desvio sem efeito** (classificação da responsável, 09/12): a bomba estava parada e esfriando, e o item 6 trata de calor residual, não de temperatura abaixo da faixa.
  - **09/12, desvio da falha 03, injetada em dois slots** (classificação e decisão da responsável, antes de qualquer resultado):
    - **o que aconteceu:** W09 = 1 às 15:57, mas o comando de injetar foi escrito **duas vezes**. O código 3 entrou nos slots A e B no mesmo minuto (15:58): TAG61 = 3 e TAG65 = 3, alvo 0 nos dois, rampa, com o B ~4 s atrás. O slot C ficou vazio.
    - **efeito no processo:** os slots se combinam pelo máximo, não pela soma (`SIM_ANOMALIAS_CP300.c`, linha 4525: `FSV[FIA]=(SVA>FSV[FIA]?SVA:FSV[FIA])`). Na prática, é uma injeção só.
    - **decisão:** a 03 conta como **uma** injeção. Vale o **slot A** (início oficial 15:58; o fim é o último minuto com TAG61 = 3). O slot B é duplicado e **não entra no placar como segunda injeção**.
    - **medição:** o `medir_injecoes_0912.py` (congelado no hash do pré-registro) monta uma injeção por slot e vai listar a 03 também pelo slot B. A linha do slot B fica fora do placar por esta decisão. O corte da janela do CLP só usa início estritamente posterior, por isso o B não corta a janela do A.
  - **09/12, desvio previsto: rearme depois da 03** (decisão da responsável, antes do fim):
    - só se houver desarme, com **W94 = 1 depois de 16:48** (fim + 10 da IA) e os slots A e B zerados; a hora é anotada no `EXECUCAO.md`;
    - a demo para logo depois;
    - **efeito esperado:** o 1º aviso do CLP e o desarme da medição não mudam, porque os dois acontecem antes do rearme. A sequência de TAG48/TAG49 relatada pode mostrar o "Desliga Alarme" e a partida fria dentro da janela do CLP (até fim + 60).
  - **09/12, desvio: olhada parcial durante a 03** (registro pedido pela responsável):
    - **o que aconteceu:** **entre 15:58 e 16:07**, a responsável abriu a tela IA × CLP durante a 03 (início 15:58, fim previsto ~16:37) e viu registros da IA e nenhum do CLP. Foi sem intenção.
    - **hora:** a responsável não sabe o minuto exato. 15:58 é o início da 03; 16:07 é quando ela comentou no chat que estava vendo a tela. A API não grava no log os acessos a `api/comparacao-clp` (conferido no `iaapi_20261209_110946.log`, só buscando a rota).
    - **decisões das 16:01, 16:02 e 16:04:** a responsável as propôs com base nas regras (slot duplo, BACKLOG, B-02 parada). Nenhuma depende do que a tela IA × CLP mostra.
    - **alcance:** nenhuma decisão foi ou será tomada com base nisso. As regras de 09/12 e de 10/12 já estavam fixadas (PREREGISTRO `1813f6cd…871e15`; decisões de 09/12 no `EXECUCAO.md`).
    - O PREREGISTRO pede "nenhuma olhada parcial" e diz que "nenhum desvio é decidido olhando resultados parciais". Este é o desvio.
  - **10/12, ~10:43: 4ª revisão do PREREGISTRO, item 6 em números** (decisão da responsável, antes de qualquer leitura de temperatura de 10/12 e antes da 09):
    - **bomba em Operando:** variação ≤ 1,0 °C em 10 min e TAG34/35 ≤ 40,8 °C, TAG36/37 ≤ 31,0 °C. É o patamar estável a 380 antes das injeções (enrolamento 39,8; mancal 30,0, os dois da B-01) + 1,0 °C;
    - **bomba parada:** o mesmo teto, sem limite inferior;
    - **outro regime** (duas bombas em Operando ou set-point ≠ 380): o item não bloqueia e fica "não avaliável", com os 4 valores e o regime;
    - se não fechar em 60 min, vale a regra dos 60 min;
    - **limitação:** a variação a 380 foi estimada pelos resumos de 08 e 09/12, não por série minuto a minuto. A B-02 usa o patamar da B-01 como proxy.
    - Os números vêm só de dados de antes da 1ª injeção. A fonte de cada um está no `EXECUCAO.md`, entrada de 10/12 10:43.
    - **Novo hash do PREREGISTRO: `56ccbb3e…d0e6e4`.** Script, mapa e configuração sem mudança.
  - **10/12, ~14:00: 5ª revisão do PREREGISTRO, 10/12 é o último dia da campanha** (decisão da responsável, por agenda: ela não trabalha em 11/12; antes da 09 e antes de qualquer resultado de 10/12):
    - substitui o "até 11/12" da 2ª revisão;
    - hoje entram a 09 e, se couber, a 04, na ordem fixa; **a 04 só começa se o início for até 16:38** (o item 8 dá 16:50 hoje; vale o mais cedo);
    - **"não injetada" por motivo de agenda:** a 05, sempre, e a 04, se não couber até 16:38. As duas já eram exploratórias no plano; as principais (10, 08, 03 e 09) entram todas;
    - **novo hash do PREREGISTRO: `8a90b772…08c1af`.** Os outros 8 arquivos do `injecoes_0912.sha256` foram conferidos e não mudaram.

### 48. (Produto, relação entre tags) Apagar e recalibrar relação pela tela — 📝 **REGISTRADA em 07/12/2026 (só registro; depois da demo)**
- **Problema (confirmado no código e no uso em 07/12):**
  - não existe DELETE de relação; os endpoints são `simular`, `aplicar` (grava ativa), `restaurar-anterior`, `ativar` e `desativar`;
  - o botão **Recalibrar** some quando a relação está inativa;
  - o nome é único por tag prevista **mesmo com a relação inativa** (`RelacaoTagsCalibracaoService.cs`, verificação de nome repetido); só o recalibrar com `relacaoId` ignora o próprio nome. Em 07/12, uma relação da TAG25 criada com período errado e deixada inativa impediu criar outra com o mesmo nome; foi preciso ativar e recalibrar.
- **A decidir:** apagar de verdade ou só arquivar (some da tela e libera o nome, mantendo o histórico de versões); Recalibrar também com a relação inativa (grava a versão nova inativa?).
- **Aceite (a detalhar):** pela tela, apagar ou arquivar uma relação inativa e criar outra com o mesmo nome; recalibrar uma relação inativa sem ativá-la; nada muda nas relações ativas nem na decisão.
- **07/12, implementado na API na branch `feat/apagar-relacao` (worktree `IAApi_apagar`), SEM merge antes da medição de 08/12:** `DELETE /api/relacoes-tags/{clienteId}/{id}?carimboAtual=…`, só relação inativa (409 `relacao_ativa` se ativa). Sem migration: a linha inteira vai para `TagsRelacoesVersoesIa` com origem `apagada` (mesmo `RelacaoIaId`; o id não é reaproveitado, AUTOINCREMENT) e sai de `TagsRelacoesIa` na mesma transação. Some da lista, libera o nome, não ativa/restaura/recalibra mais. Detecção sem mudança (lê só relações ativas; `PredictionContextLoader`, confirmado no código). Contrato: `CONTRATO_TELAS_DEMO.md` §F. Testes: 4 novos + rota. **Pendências:** (i) recalibrar uma relação inativa sem ativá-la (hoje aplicar grava ativa) — não feito; (ii) o detalhe técnico liga a anomalia à relação pelo **nome** (`DetalheTecnicoService.RelacoesAsync`): depois de apagar e reutilizar o nome, o link de uma anomalia antiga pode apontar para a relação nova (o conteúdo explicado é o capturado na decisão, e esse não muda); (iii) a tela no IAFront.

### 49. (Correção) Acento no nome da relação gravado errado ("só" → "sÃ³") — 📝 **REGISTRADA em 07/12/2026 (só registro; depois da demo)**
- **Sintoma (observado em 07/12):** o nome "TAG25 · só B-01" aparece como "sÃ³" (UTF-8 lido como Latin-1); o `ultimoDetalhe` do `GET /api/relacoes-tags/{cliente}/status` também apareceu com "condiÃ§Ã£o".
- **Hipóteses a separar (nenhuma confirmada):** (1) a tela envia o corpo sem `charset=utf-8`; (2) a gravação no SQLite; (3) só a leitura pelo PowerShell 5.1 (`Invoke-RestMethod` decodifica como Latin-1 quando a resposta não traz o charset). O texto do detector está certo no código-fonte (conferido em 07/12), o que favorece (3) para o `ultimoDetalhe`; o nome gravado pode ser (1) ou (2).
- **Primeiro passo:** ler o nome direto no banco (bytes) e pela tela; se o banco tiver "sÃ³", é (1) ou (2).
- **Aceite:** nome com acento criado pela tela aparece igual na tela, no banco e no `/status`.
- **07/12, conferido (só leitura, `dados/demo_0712/banco/ia_config.db` aberto em modo somente leitura):** o nome da relação id 5 está gravado **certo** em UTF-8: `54 41 47 32 35 20 C2B7 20 73 C3B3 20 42 2D 30 31` = "TAG25 · só B-01" (`C2 B7` = "·", `C3 B3` = "ó"). Não há dupla codificação (seria `C3 83 C2 B3`). **A tela enviou certo e a API gravou certo: o erro está só na leitura**, no PowerShell 5.1 (o `Invoke-RestMethod`/console decodifica o UTF-8 como Latin-1/1252), o mesmo do `ultimoDetalhe` (texto certo no código-fonte). Hipóteses (1) e (2) descartadas. Correção, se quiser: na leitura por script, `Invoke-WebRequest` + `[Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray())`, ou PowerShell 7; nada a mudar na API nem na tela.

### 50. (Documentação e demo) `FLUXO_DA_IA.md` como visão geral; pendências achadas na leitura do fluxo — 📝 **REGISTRADA em 10/12/2026 (decisão da responsável); (b) e (c) antes da demo, não agora**
- **(a) Documentação (decisão da responsável, 10/12):**
  - o `Docs/FLUXO_DA_IA.md` (commit `3d782eb`) **passa a ser a visão geral** da lógica da IA. Ele cobre ponta a ponta:
    - a leitura e a escolha do "normal" (perfil, regime, comportamento);
    - os 6 detectores, a votação e as regras e relações;
    - os fluxos de configuração;
    - ao vivo × replay × placar;
    - o exemplo da falha 03 de 02/12;
    - a tabela de parâmetros;
  - o `Docs/MAPA_DETECCAO.md` (11/11) **fica como histórico**, sem atualização. Ele descreve só a detecção estatística da época, antes de regimes, regras, relações, recorte causal e detalhe técnico.
  - Novas mudanças na lógica da IA atualizam o `FLUXO_DA_IA.md`.
  - **Os 16 pontos da seção 8 do `FLUXO_DA_IA.md` são dedução, não confirmação.** Antes de entrarem como fato em outro documento, precisam ser conferidos no código.
- **(b) "Sugerir τ" chama rota inexistente na IAApi (antes da demo):**
  - **o que se sabe:** o botão da tela de relações do IAFront chama `POST relacoes-tags/{cliente}/sugerir-tau`. A IAApi não tem essa rota, e o botão só funciona no modo falso (`services/relacoesTags.ts`).
    - Isso vem da leitura do IAFront feita em 10/12 e **não foi conferido linha a linha** (seção 8, item 11, do `FLUXO_DA_IA.md`).
  - **o que fazer antes da demo:** **esconder o botão ou não usá-lo na demo.** A escolha é da responsável. Na API, o τ continua sendo digitado no pedido de calibração (1 a 2000 min).
  - **aceite:** na demo, nenhum caminho da tela de relações chama uma rota inexistente.
- **(c) Sino com "Risco elevado" sem anomalia no PK2 (conferir antes da demo):**
  - **o que se sabe (código):**
    - o sino (IAFront, `listarNotificacoes`) mostra as leituras com `ehAnomalia` **ou** risco alto/crítico;
    - o `RiskScoreService` soma +35 por anomalia, +5 a +25 pelo Score, até +25 pela criticidade da tag e +15 por relacionada anômala;
    - por isso, uma leitura **sem anomalia** pode chegar a "alto" (≥ 60) e aparecer no sino como "Risco elevado".
  - **o que não se sabe:** se isso acontece no PK2, com as criticidades e relacionadas cadastradas.
  - **como conferir (só leitura, antes da demo):** contar, numa sessão da demo, as leituras com `ehAnomalia = false` e risco alto/crítico (`GET /api/anomalias`), e ver o que o sino mostra.
  - **se acontecer:** a decisão (manter, filtrar no front ou explicar na demo) é da responsável.

### 51. (IAFront) Zerar os 9 problemas do `npm run lint` — 📝 **REGISTRADA em 10/12/2026 (decisão da responsável); depois da demo, nada corrigido agora**
- **Contexto (10/12):** no passo A da `feat/visual` (worktree `IAFront_visual`, `a034a33`), o `npx tsc -b` e o `npm run build` passaram, e o `npm run lint` deu **6 erros e 3 avisos**.
  - **Já existiam antes da `feat/visual`:** o `git blame` aponta commits de julho (`a44fb09`, `f3545e7`, `c2d250f`), que já estavam na `feat/demo-front`. O eslint nas versões de `cc55151` (ponta da demo antes do merge, via `git show` + `eslint --stdin`) deu os mesmos 9, com as mesmas regras.
  - **Merge na demo** (`IAFront`, `feat/demo-front`, `git merge --ff-only feat/visual`, `cc55151` → `a034a33`, sem push): o lint continuou com os mesmos 9 e o build passou. O critério da responsável era "o lint não ganha nenhum problema novo".
- **Os 9 problemas** (linhas em `a034a33`):
  - erros:
    - `src/components/AI/FeedbackHistoricoCard/FeedbackHistoricoCard.tsx:19`, `react-hooks/set-state-in-effect`;
    - `src/components/AI/TendenciaAnomaliaCard/TendenciaAnomaliaCard.tsx:70`, `react-hooks/set-state-in-effect`;
    - `src/components/AI/TendenciaAnomaliaCard/TendenciaAnomaliaCard.tsx:120`, `@typescript-eslint/no-explicit-any`;
    - `src/contexts/ClienteContext.tsx:67`, `react-hooks/set-state-in-effect`;
    - `src/contexts/ClienteContext.tsx:96`, `react-refresh/only-export-components`;
    - `src/pages/Processos/CadastrarProcesso.tsx:60`, `@typescript-eslint/no-explicit-any`;
  - avisos (`react-hooks/exhaustive-deps`): `FeedbackAnomaliaDialog.tsx:97`, `BibliotecaConhecimento.tsx:52`, `CentralIA.tsx:85`.
- **O que fazer (depois da demo, com aprovação para editar código):** corrigir os 5 arquivos sem mudar o comportamento das telas.
  - Os `set-state-in-effect` mexem no carregamento (o estado "carregando" e a chamada à API), então pedem cuidado.
  - O `only-export-components` pede tirar o que não é componente do `ClienteContext.tsx` para um arquivo à parte.
- **Aceite:** `npm run lint` com 0 erros e 0 avisos; `npx tsc -b` e `npm run build` passando; as telas afetadas conferidas à mão (Anomalias com tendência e histórico de feedback, troca de cliente, cadastro de processo, Biblioteca, Central IA).
- **Rollback:** reverter o commit da correção.

### 52. (IAFront) Dashboard avisar "sem conexão com a IA" quando a API não responde — 📝 **REGISTRADA em 10/12/2026 (decisão da responsável); depois da demo, só registro**
- **Observado (10/12):** com a API parada, o console mostra só 502, sem erro de renderização, e o Dashboard fica vazio.
- **Confirmado no código** (`a034a33`, `src/pages/Dashboard/Dashboard.tsx`): a falha de `GET /dashboard-geral` só vai para o `console.error`. Sem dados, a tela mostra o mesmo que mostraria numa resposta vazia: cartões com "-", gráfico de saúde em **0%** e "Nenhuma anomalia recente encontrada", "Nenhum equipamento cadastrado" e "Nenhum processo cadastrado". Quem olha pode ler isso como dado real.
- **O que fazer (depois da demo, com aprovação para editar código):** na falha da chamada, mostrar o aviso "sem conexão com a IA" e não exibir 0% nem os textos de "nenhum ... cadastrado/encontrado". Antes, procurar no front um aviso de erro já existente para reaproveitar. Conferir se os dashboards de equipamento e de processo têm o mesmo caso (não verificado).
- **Aceite:** com a API parada, o aviso aparece e nada se passa por dado; com a API no ar, a tela fica como hoje.
- **Rollback:** reverter o commit da melhoria.

### 42. (Regime, PK2) Cadastrar regime TAG23=TAG42+TAG43 (mapa 2:2;*:0) no banco real — planejar roteiro em fases; reconfirmar com preset 2 de 24 h — ❌ **FECHADA COMO NÃO APLICADA (26/11, decisão da responsável): recusada pela decisão 9 nos dois presets 2, com falsos marginais de nível e vazão; nada cadastrado. Revisar junto com o "normal aprovado por estado" depois da demo** (registrada em 2026-11-23)
- **Origem:** pendência "TAG23 sem regime" da RC-12. A TAG23 dava 17 dos 45 falsos estáveis do preset 5 (`PLANO_REGIME_COMBINADO.md` §8.3).
- **Estudo offline (23/11, replay):**
  - método da 27.2: perfil do banco (Q3), `--historico-causal`, regra P21, `placar-comparar` com a `combr` como base, `combr` nas outras tags;
  - nas outras tags, nenhuma decisão nem nota mudou;
  - saídas em `dados/27_2/tag23/`.
- **Falsos da TAG23 por candidato:**

  | Regime da TAG23 | Preset 1 | Madrugada | Preset 6 | Preset 3 | Preset 5 (estável / transitório) | Preset 2* | Total | Saturação | Entupimento | Decisão 9 |
  |---|---|---|---|---|---|---|---|---|---|---|
  | `combr` (sem regime) | 0 | 20 | 0 | 4 | 17 / 2 | 0 | 43 | +0 | +9 | base |
  | 42+43+46 | 0 | 12 | 0 | 0 | 8 / 0 | 3 | 23 | +0 | +9 | aceito |
  | **42+43 (escolhido)** | 0 | 13 | 0 | 0 | 8 / 0 | 3 | **24** | +0 | +9 | aceito |
  | só 46 | 0 | 14 | 0 | 8 | 23 / 2 | 4 | 51 | +0 | +9 | recusado |
  | só 45 | 0 | 24 | 0 | 9 | 16 / 5 | 3 | 57 | **perdida** (falso às 21:17, P21) | +9 | recusado |

  \* Preset 2 com só 221–673 min de histórico. Os falsos do preset 5 foram medidos com o preset 2 nas 24 h.

- **Por que 42+43 e não 42+43+46:** mesmo resultado (24 × 23); classes maiores, sem fallback na madrugada (0 × 3); uma busca de regime a menos por ciclo (22 × 23). O set-point é do recalque e mexe pouco na sucção.
- **Efeito estimado no critério 5 da RC-12:** falsos estáveis do preset 5 de 45 para 36 em 138 min (**15,7/h**; **21,6 %** dos 167 sem regime).
- **Ressalvas:**
  - **nível e vazão:** a TAG23 acompanha o nível do reservatório (TAG22) e a vazão (TAG25), que variam de forma contínua. Os falsos que sobram (~metade) são pressão alta com nível alto de madrugada e pressão baixa com nível baixo e consumo de 900 ‰. Um regime por estado não acompanha o nível;
  - **tarefa 41:** no minuto da troca de estado das bombas, a API usa o estado anterior; a TAG23 passa a ter o mesmo efeito;
  - validação só no simulador e no replay.
- **Reconfirmação com o preset 2 de 24 h (26/11, replay offline, base completa das tarefas 43–45; `dados/27_2/preset2b/resumo.md`):**

  | | Preset 2 de 18/11 (`ctl` → `ctl23`) | Preset 2b de 25/11 (`p2b` → `p2b23`) |
  |---|---|---|
  | Falsos fora da TAG23 | 0 → 2 (15:06 e 15:09; notas 60,1 e 61,4) | 0 → 4 (14:10, 14:11, 17:06, 17:07; notas 62,6 a 65,3) |
  | Falha 03 | +9 → +9 | +9 → **+4** |
  | Detecções perdidas | 0 | 0 |
  | Decisão 9 | TAG23 **recusada** (base 0) | TAG23 **recusada** (base 0) |

  - Os 2 falsos marginais da medição de 24/11 (`presets_2e4`, só `combr`) continuam, nos mesmos minutos, também com a base completa.
  - Os 4 novos são de nível e vazão (ressalva acima): 14:10–14:11, com a TAG23 alta e o nível alto (TAG22 755), 1–2 min depois do fim da 04; 17:06–17:07, com a TAG23 baixa e o nível caindo (TAG22 511 → 463).
  - O regime só mudou linhas da TAG23 (0 minutos 1 → 0) e nunca caiu no perfil global (453 de 453 min no regime).
- **Decisão da responsável (26/11): fechar como não aplicada.** Nada cadastrado; o roteiro em fases e a medição ao vivo não serão feitos. Revisar junto com o "normal aprovado por estado" depois da demo.
- **Muda a detecção:** não (nada cadastrado).

### 43. (Detecção, genérico por cadastro) Grupo A da cobertura CP300: valor congelado, contador de vida, estado do equipamento, faixa válida e TAG34–37 — ⏳ **ABERTA; plano aprovado em 2026-11-24 (decisões abaixo); prazo 30/11; feitos A1.1, G0 e A3; feitas e aprovadas a A4 e a A2 (24/11); A5 sem e com regime medidas e não aprovadas (24/11); opção "só evidência independente" com código pronto e medição s20 pendente (24/11)**
- **Origem:** `Docs/COBERTURA_FALHAS_CP300.md` ("Caminhos mais curtos"): falhas 01, 05, 08, 09, 11, 20, 23, 25, 30, 32 e 33. Continua a tarefa **33** (passo 3 = A1.1 abaixo).
- **Requisito obrigatório (responsável, 24/11): tudo genérico, nada baseado no simulador.**
  - O gabarito do simulador (TAG60–TAG81) só serve ao placar. Nunca é entrada da IA nem aparece na lógica de decisão. A lista `AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente` (RC-7) passa a valer também para as regras: o cadastro recusa a tag e, na execução, a regra fica não aplicável.
  - Nenhum nome de tag, código de estado ou limite fixo no código. Os parâmetros por tag ou equipamento ficam no banco, no estilo do regime operacional. O `appsettings` só tem a chave liga/desliga por cliente e padrões genéricos.
  - Os valores de cadastro vêm da documentação do equipamento ou instrumento, ou de operação normal. Nunca são escolhidos para um preset passar; os CSVs só conferem.
  - Outro cliente usa as regras só com cadastro. Aceite: a busca por `"TAGnn"` em `Services`, `src`, `Controllers`, `Models`, `Configuration` e `Data` continua dando **0** (era 0 em 24/11).
- **Decisões da responsável (24/11):**
  1. 4 tabelas novas (abaixo), com uma migration; aprovado.
  2. Cadastro por linha de comando (`cadastrar-regras`); **API REST de cadastro fica no BACKLOG**, ao lado da 37-D5; aprovado.
  3. Tag só de regra **com perfil treinado** (o `PredictionService` exige perfil, `PredictionService.cs:154`); aprovado. Avaliar tag só de regra sem perfil fica para depois. **Critério de aceite novo:** nas tags com `TagContextoIa.TipoRepresentacao` `contador` ou `digital` (TAG40, TAG42, TAG43, TAG45 no PK2), os 6 detectores da média dão **0 alarmes**.
  4. Retenção da faixa válida = **0**. A falha 23 pode aparecer como "sinal breve" no placar (quedas de 1–2 min, regra de 3 min seguidos), e isso é aceito.
  5. TAG45 no cadastro de estado e extensão do evento 01 no placar; aprovado.
  6. Escalas da faixa válida: os valores de fábrica comentados no programa do CLP, marcados como **"a confirmar"** no arquivo de cadastro (os reais ficam nos registradores RLO/RHI).
  7. Corte do calendário aprovado (abaixo). Injeções A6 na **sexta, 27/11, de manhã**.
- **Desenho:** cada regra é um detector de **evidência independente** (papel da 33.P1): fica depois do `DetectionInputValidator`, fora da média, decisão por "OU" e nota final `max(média, 100)`; só acrescenta alarmes (nenhum minuto 1 → 0). A política de aplicabilidade libera os detectores de regra (interface marcadora) só nas tags com linha de cadastro daquela regra; o congelado continua bloqueado em `Discrete`/`Counter`/`Setpoint`. Nada é uma etapa antes do ensemble.
- **Cadastro (uma migration; todas com `Id`, `ClienteId`, `TagName`, `Ativo`, `DataCriacao`, `DataAtualizacao`, único por `ClienteId` + `TagName`):**

  | Tabela | Colunas próprias |
  |---|---|
  | `TagContadorVidaIa` | `AvancoEsperadoPorMinuto`; `ValorMaximo` (nula = não volta a 0); `ToleranciaPercentual` e `JanelaMinutos` (nulas = padrão) |
  | `TagEstadoEquipamentoIa` | `EquipamentoIaId` (FK, mesmo cliente); `EstadosAnomalos` (`valor=rótulo;…`); `ToleranciaEstado` (0,001) |
  | `TagFaixaValidaIa` | `Minimo`, `Maximo` (unidade da tag); `MinimoIndicaFalha`, `MaximoIndicaFalha`; `Tolerancia`; `RetencaoMinutos` (nula = padrão) |
  | `TagValorCongeladoIa` | `MinimoMinutos`, `MinimoPontos`, `ToleranciaIgualdade`, `MinutosRepouso`, `JanelaAnteriorPontos`, `TaxaMaximaPassosIguaisAntes` (nulas = padrão); `Ativo = false` desliga a tag |

  - Reaproveitados: `EquipamentoIa` (nome do equipamento na mensagem), `TagContextoIa` (`Descricao`, `AcoesRecomendadas`, `TipoRepresentacao`), `TagIaConfig`, a lista de tags proibidas e a infraestrutura do `cadastrar-regimes` (nunca cria banco, simula sem `--gravar`, transação, só o cliente informado).
  - Chaves (padrões no código, `appsettings.json` sem mudança): `AnomalyDetection:ValorCongelado` (já existe; ganha `ToleranciaIgualdade`), `:ContadorVida` (`ToleranciaPercentualPadrao` 10, `JanelaMinutosPadrao` 3), `:EstadoEquipamento`, `:FaixaValida` (`RetencaoMinutosPadrao` 0). Todas com `Habilitado = false` e `ClientesHabilitados = []`.
  - Leitura: o `PredictionContextLoader` estendido traz as regras da tag para `DetectorInput.Regras`; só consulta com alguma chave ligada para o cliente.
  - Replay: `--regras regras_<cliente>.json` (mesmo carregador do cadastro), `--detector-contador-vida`, `--detector-estado`, `--detector-faixa` e `--perfis` repetível.
  - Mensagem: montada só com o cadastro, no campo `Mensagem` que já existe (contrato igual), com `AcoesRecomendadas` no fim quando houver.
- **Cadastro do PK2 (arquivo `regras_PK2.json`):**
  - contador de vida: TAG40, `AvancoEsperadoPorMinuto = 60`, `ValorMaximo = 59999` (dicionário do CLP: "0...59999, +1 por publicação de 1 s"); tolerância e janela padrão;
  - estado do equipamento: TAG42 → Bomba B-01, TAG43 → Bomba B-02, TAG45 → Válvula de entrada XV-01, todas com `4=Falha` (dicionário do CLP, W41/W42/W44);
  - faixa válida (fábrica, **a confirmar**): TAG22 0–1000, TAG23 0–2500, TAG24 0–1000 e TAG34/35 0–2000, TAG36/37 0–1500, com mínimo indicando falha; TAG25/26 0–1500, TAG27/28 0–500, TAG29/30 0–2000, TAG31/32 0–600, TAG33 0–500, sem mínimo indicando falha; máximo indicando falha em todas (regra de falha do próprio CLP, `MAQUINA_3` estado 11);
  - valor congelado: nenhum ajuste (padrões);
  - além disso: `TagIaConfig` + perfil + `TagContextoIa` (`TipoRepresentacao` `contador` na TAG40 e `digital` na TAG42/43/45) para TAG34–37, TAG40, TAG42, TAG43 e TAG45; os 3 `EquipamentoIa`, se não existirem.
- **Passos (cada um com o seu aceite; nenhum liga a IA real):**

  | Passo | O que | Sessões | Situação |
  |---|---|---|---|
  | A1.1 | Medir o `ValorCongeladoDetector` com os padrões, sem código (= passo 3 da 33): falhas 20, 30 e 33 + falsos; a 25 fica para a A5 (TAG34 fora do `--perfis` atual) | 1 | ✅ **24/11, aceite atendido com 1 ressalva** (`dados/27_2/congelado/resumo.md`): 20 na TAG24 às +10; 30 às +10; 33 às +8; 0 minutos 1→0; 0 falsos ganhos nas janelas normais; nota da média idêntica. Ressalva: 3 alarmes no preset 4 às 19:44, 1 min depois do fim da falha 33; a decisão 9 recusa TAG25/29/32 ali. **Ressalva aceita pela responsável (24/11): dado ainda parado depois do fim marcado no gabarito, não falso real; placar sem mudança.** Registrado na RES3 §4.7 e no P12 |
  | G0 | Migration e 4 tabelas, carregador, `cadastrar-regras`, `PredictionContextLoader` → `DetectorInput.Regras`, `--regras`/`--perfis` repetível, liberação de tipo, ajuda comum na DI | 2 | ✅ **Parte 1 em 24/11, commit `4dc53e3`** (ver "G0 parte 1" abaixo): migration T43, modelos, validação, leitor do JSON e `cadastrar-regras`. ✅ **Parte 2 em 24/11, sem commit** (ver "G0 parte 2"): regras no `DetectorInput`, chaves novas desligadas, liberação de tipo só com cadastro, registro comum na DI, `--regras` e `--perfis` repetível no replay |
  | A4 | Faixa válida | 1,5 | ✅ **24/11, aprovada pela responsável; commit "T43 A4"** (ver "A4" abaixo e `dados/27_2/faixa/resumo.md`): falha 27 às +0 na TAG23; falha 23 às +16 como antes, com sinal breve a partir de +2 (retenção 0) e 2 minutos ganhos (TAG22 18:30, 18:34); 0 falsos a mais (09–13/11 358 → 358; preset 2 58 → 58); 0 minutos 1→0; 28 confirmações = as 28 leituras no limite da conferência offline |
  | A3 | Estado do equipamento + placar (`bombas.estado`, `ALVO.estado`, `estendeEnquanto` no mapa json; TAG45 na falha 11) | 2 | ✅ **24/11, aprovada pela responsável; commit "T43 A3"** (ver "A3" abaixo e `dados/27_2/estado/resumo.md`): falha 01 às +0 na TAG42; 0 falsos a mais em 09–13/11; preset 2 com 0 falsos a mais com a extensão e +15 (TAG42 15:29–15:43) sem ela; 0 minutos 1→0; 6 da média sem nenhum alarme na TAG42/43/45 |
  | A2 | Contador de vida | 1,5 | ✅ **24/11, aprovada pela responsável com 1 ressalva; commit "T43 A2"** (ver "A2" abaixo e `dados/27_2/contador/resumo.md`): falha 30 às **+1** (TAG40, 17:00; congelado às +10); falha 32 detectada às **+10** (18:44–18:46; depois 9 min seguidos); 0 falsos a mais (09–13/11 358 → 358; preset 2 58 → 58); 0 minutos 1→0; 32 confirmações = as 32 da conferência offline. **Ressalva aceita (como na A1.1):** 17:14 e 19:04 no preset 4, 1º minuto depois das falhas 30 e 32, com avanço de 15 no dado; TAG40 recusada pela decisão 9 só no preset 4 |
  | G1 | Mensagem no formatador | 0,5 | ✅ **26/11, commit "G1: mensagem em português quando uma regra confirma"** (ver "43.G1" abaixo) |
  | A5 | TAG34–37 sem regime (perfis via `simular-perfis`) | 1 | ❌ **24/11, medida, NÃO aprovada pela responsável** (+125 falsos nas janelas normais; ver "A5 sem regime" abaixo e `dados/27_2/tag34_37/resumo.md`): falha 08 às +1 (TAG35, média); falha 25 às +10 (TAG34, valor congelado); falha 09 não detectada pelo placar (TAG36 excluída pela P21); falsos fora 09–13/11 **358 → 483** e preset 2 **58 → 136**, todos da média. **A5 com regime também medida e NÃO aprovada (24/11):** 09–13/11 **358 → 1.027**; preset 2 **58 → 176**. Decisão: TAG34–37 "só regras" (congelado + faixa), por opção genérica de cadastro. ✅ **Opção só evidência independente (commit `5312a35`) medida na `s20` (25/11; ver "43.A5"): aceite atendido.** Falha 25 às +10 (TAG34, congelado); falsos 09–13/11 **358 → 358** e preset 2 **58 → 58**; 16 tags idênticas; 6 da média com 0 alarmes na TAG34–37. 08 e 09 **não detectadas, limitação: inércia térmica** |
  | A6 | Injeções 05 e 11 (operador, 27/11 de manhã) e replay | 0,5 | — |
  | R | Regressão (`Compare-Replay.ps1` 12 + 12, suíte, busca de literais = 0) e registro | 0,5 | — |

  - **Ordem:** 25/11 A1.1 + G0 (1); 26/11 G0 (2) + A4; 27/11 A6 (manhã) + A3 + A2; 30/11 medições, A5, G1 e R.
  - **Depois de 30/11 (corte aprovado):** A5 com regime, a frase no LiveMonitor, A1.2 (tolerância e ajuste por tag do congelado, se a medição pedir), a API de cadastro e a tag só de regra sem perfil.
- **Aceites:**
  - **A1.1:** falha 20 detectada na **TAG24** em ≤ 11 min; falhas 30 e 33 com ≥ 3 min seguidos de alarme dentro da falha; **0 minutos 1 → 0**; **0 falsos ganhos** nas janelas normais (18 h de 12/11, preset 6, preset 2); nota da média idêntica.
  - **A2:** falha 30 e 32 detectadas; conferência offline com o cadastro do PK2 (awk, sem a IAApi): 30 com 14 de 15 min, 32 com 3 min seguidos aos +10, 2 minutos isolados fora (1º minuto após a recuperação).
  - **A3:** falha 01 às +0 na TAG42; números com e sem a extensão do evento.
  - **A4:** nenhuma leitura no limite fora das falhas 23 e 27 nos 3 CSVs (conferido offline); 27 continua às +0.
  - Comum: critério de aceite novo da decisão 3; nenhum minuto 1 → 0; busca de literais = 0; `Compare-Replay.ps1` com 0 diferenças com as chaves desligadas.
- **Limitações registradas:** tag só de regra exige perfil (risco: o treino pode recusar contador ou estado; conferir com `simular-perfis`); cadastro por linha de comando sobre o SQLite, numa ferramenta de nome herdado; escalas do PK2 a confirmar no CLP; a extensão do evento 01 usa valores do simulador, mas só no mapa do placar; a lista de tags proibidas fica sob a chave `RegimeOperacional` (nome impreciso).
- **Muda a detecção:** só com as chaves ligadas; a ativação no ambiente de teste é um passo à parte, depois das tarefas 25 e 6. **Rollback:** chave em `false` e reiniciar; `cadastrar-regras --desativar`; no código, reverter os commits de cada passo.

#### 43.G0-P1 G0 parte 1: o que foi feito (2026-11-24, sem commit)

- **Migration `20261124152804_T43_AddRegrasTag`** (gerada com `dotnet ef migrations add`, que não abre o banco; só aditiva): tabelas `TagsContadoresVidaIa`, `TagsEstadosEquipamentoIa`, `TagsFaixasValidasIa` e `TagsValoresCongeladosIa`, índice único (`ClienteId`, `TagName`) em cada uma, FK `EquipamentoIaId` → `EquipamentosIa` com `Restrict` (apagar um equipamento com regra falha), CHECKs `AvancoEsperadoPorMinuto > 0`, `Maximo > Minimo` e `EstadosAnomalos` não vazio. `Down` apaga só as 4 tabelas. Snapshot: 216 linhas acrescentadas, 0 removidas. **Não aplicada em nenhum banco real** (os arquivos `ia_config.db*` ficaram com o mesmo tamanho e a mesma data).
- **Modelos** (`Models/`): `TagContadorVidaIa`, `TagEstadoEquipamentoIa`, `TagFaixaValidaIa` e `TagValorCongeladoIa`, com as colunas aprovadas. **Acrescentado:** `Observacao` (texto opcional, até 500) em todas, para registrar a origem do valor e o "a confirmar" da decisão 6. `AppDbContext`: 4 `DbSet` e configuração.
- **Validação e leitor** (`Services/AnomalyDetection/RegrasTag/`, no projeto principal para a API e o runtime reaproveitarem): `EstadosAnomalosMapa` (`valor=rótulo;...`, forma canônica, `Encontrar` com tolerância), `RegrasTagValidacao` (só invariantes genéricos; mesmos limites de `ValorCongeladoOptions` no congelado; linha de congelado ativa sem nenhum ajuste é recusada) e `RegrasTagArquivo` (JSON com comentários e vírgula final; campo desconhecido recusado; confere o cliente; recusa tag repetida e tag proibida; mostra todos os erros de uma vez).
- **Subcomando `cadastrar-regras`** (`tools/Cp300OfflineReplay/CadastroRegrasTag.cs`): `--db --cliente (--arquivo | --listar | --desativar | --remover) [--gravar] [--appsettings]...`. Reaproveita a infraestrutura do `cadastrar-regimes`, extraída **sem mudar o comportamento nem as mensagens** para `CadastroBanco.cs` (banco existente, conexão só leitura sem `--gravar`, conferência da migration, grafia da tag em `TagsIaConfig` com ou sem `<cliente>.`). Carga única por cliente; equipamento resolvido pelo nome no mesmo cliente; transação conferida antes do commit. As tags proibidas vêm da seção `AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente` (padrão: `appsettings.json` + `appsettings.Development.json`), e não do `Cp300Replay.IsLabelTag`, que fixa TAG60–81 e fica só no replay. README §2.7.
- **Testes novos: 85** (todos offline, SQLite em memória ou temporário, nomes fictícios): `RegrasTagMigrationTests` (8), `RegrasTagValidacaoTests` (58, inclui a busca de `"TAGnn"` nas pastas da IA e nos 2 arquivos novos da ferramenta = 0) e `CadastroRegrasTagTests` (19). Ajustado: `PerfilVersaoMigrationTests.T37_EhAUltima_EVemLogoDepoisDaRc5` → `T37_VemLogoDepoisDaRc5` (a T37 deixou de ser a última). Mutações temporárias, com os arquivos restaurados e conferidos com `cmp`: sem a lista de tags proibidas no arquivo ⇒ 2 falham; sem a carga única ⇒ 1 falha.
- **Execução (Release):** testes relacionados (regras, `cadastrar-regimes`, migrations) **126/126**; **suíte completa 1627/1627** (1542 + 85); `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261124_123657`) e com `-HistoricoCausal` **0 em 12** (`20261124_124147`). Linha de comando conferida com banco inexistente (código 1, nada criado) e uso incorreto (código 2).
- **Nada lê as tabelas na detecção**; nenhum cadastro do PK2; banco real intocado.
- **Rollback:** apagar os 4 modelos, `Services/AnomalyDetection/RegrasTag/`, `CadastroRegrasTag.cs`, `CadastroBanco.cs`, a migration T43 (+ `Designer`) e os 3 arquivos de teste; reverter `AppDbContext.cs`, `AppDbContextModelSnapshot.cs`, `Cp300CadastroRegimes.cs`, `Program.cs`, `README.md` e `PerfilVersaoMigrationTests.cs`.
- **Commit:** `4dc53e3` (24/11; documentação no `83fcc2d`). Sem push.
- **Parte 2 (planejada; feita, ver 43.G0-P2):** `PredictionContextLoader` → `DetectorInput.Regras`; carga das regras no replay (`--regras`, com o mesmo leitor; equipamentos em memória) e `--perfis` repetível; liberação de tipo de sinal para detectores de regra (interface marcadora); ajuda comum na DI para os detectores de evidência independente; chaves `ContadorVida`, `EstadoEquipamento` e `FaixaValida` (padrões genéricos, desligadas). A leitura da `TagsValoresCongeladosIa` pelo detector e a `ToleranciaIgualdade` configurável são a **A1.2**, que ficou para depois de 30/11 (corte aprovado); a tabela já existe.

#### 43.G0-P2 G0 parte 2: o que foi feito (2026-11-24, sem commit)

Nenhum detector de regra existe ainda (A2–A4). A parte 2 só leva o cadastro até o detector, atrás das chaves desligadas. **Com todas as chaves novas desligadas, nada é consultado e a decisão não muda.**

- **Regras no `DetectorInput`** (Engine): `DetectorInput.Regras` (`RegrasTagEntrada`: `RegraContadorVida`, `RegraEstadoEquipamento`, `RegraFaixaValida`, `AjusteValorCongelado`), nulo por padrão; copiado em `DetectorInputContiguousTail`. O `EstadosAnomalosMapa` foi movido para o Engine (`src/IAApi.Engine/Detection/RegrasTag/`), sem mudar o código, para o detector de estado (A3) usar.
- **Leitura** (`PredictionContextLoader.CarregarRegras`, chamada pelo `PredictionService` logo depois da preparação): só as tabelas das chaves ligadas para o cliente e só as linhas ativas. O ajuste do congelado vem mesmo inativo, porque `Ativo = false` desliga o detector na tag. Sem nenhuma chave ligada para o cliente, **nenhuma consulta**. Tag na lista de tags proibidas do cliente ⇒ nulo. Linha inválida no banco ou falha ao ler ⇒ a regra não é aplicada, sem derrubar a avaliação. `RegrasTagChaves` junta as 4 chaves e a lista de tags proibidas.
- **Chaves novas** (`EvidenciaIndependenteOptions.cs`, padrões só no código; `appsettings.json` sem mudança): `AnomalyDetection:ContadorVida` (`ToleranciaPercentualPadrao` 10, `JanelaMinutosPadrao` 3), `AnomalyDetection:EstadoEquipamento` e `AnomalyDetection:FaixaValida` (`RetencaoMinutosPadrao` 0, decisão 4). Todas com `Habilitado = false` e `ClientesHabilitados = []`; com validador. Uma chave com parâmetro inválido fica tratada como desligada na leitura das regras, com aviso; com a chave ligada, o registro do detector (`ValidateOnStart`) derruba a inicialização.
- **Liberação de tipo de sinal:** interface `IDetectorDeRegraCadastrada` (`TemCadastroPara`). A `DetectorApplicabilityPolicy` recebe a entrada (parâmetro opcional) e libera um detector de regra **só** quando a tag tem a linha de cadastro daquela regra. Sem a linha, ou com a linha de outra regra, a tag continua bloqueada para tudo; o congelado e os 6 detectores da média continuam bloqueados em tag discreta/contador como antes.
- **DI:** `AddEvidenciaIndependente<TOptions>` registra um detector de evidência independente só com a chave ligada, com `ValidateOnStart`. O valor congelado passou a usá-lo (mesmo comportamento; os testes de DI da 33.P2 seguem iguais).
- **Replay:** `--regras <arquivo.json>` carrega as regras no banco em memória com o mesmo leitor e a mesma montagem do `cadastrar-regras` (`MontarLinhasAsync`; equipamentos criados pelo nome). Regras de tags fora do replay ficam de fora, com uma linha no log; rótulos TAG60–TAG81 recusados. `--perfis` pode repetir (`Cp300Perfis.Unir`; tag em dois arquivos é recusada). O detalhamento lê as regras como o `PredictionService`. As chaves de contador, estado e faixa ficam desligadas no replay até os detectores existirem.
- **Testes novos: 37** (offline; nomes fictícios, fora as tags do CSV sintético do replay):
  - `RegraCadastradaAplicabilidadeTests` (15): **critério de aceite**: tag de estado ou contador **sem linha de cadastro** continua bloqueada para tudo (6 legados + congelado ligado + regra de teste: os 8 com `BlockedByApplicabilityPolicy`, regra nunca chamada, resultado igual ao de hoje), nos 4 casos (estado e contador, por tipo cadastrado e por classificação estatística, com conferência de alta confiança); cadastro de outra regra não libera; com a linha da regra, só ela é liberada; política direta; tag contínua sem mudança;
  - `RegrasTagLeituraTests` (15): chaves desligadas sem consulta (tabelas apagadas); as 4 regras; só a chave ligada; linha inativa e ajuste inativo do congelado; outra tag e outro cliente; tag proibida; estados inválidos no banco; falha ao ler; `PredictionService` real levando a regra ao detector só com a chave ligada; padrões, seção e validação das chaves; `AddEvidenciaIndependente`;
  - `Cp300OfflineReplayRegrasTests` (7): `--regras` sem chave ligada dá **saída igual byte a byte** e log igual fora das linhas das regras; com o congelado ligado, as regras são lidas e a saída não muda; rótulo recusado; arquivo de outro cliente recusado; `--perfis` repetido igual a um arquivo só; tag em dois arquivos recusada.
- **Execução (Release):** **suíte completa 1664/1664** (1627 + 37); com todas as chaves novas desligadas, `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261124_130640`) e com `-HistoricoCausal` **0 em 12** (`20261124_131115`). Banco real intocado; nada do PK2 cadastrado.
- **Rollback:** reverter os 14 arquivos alterados (inclusive a volta do `EstadosAnomalosMapa.cs` para `Services/AnomalyDetection/RegrasTag/`) e apagar `RegrasTagEntrada.cs`, `IDetectorDeRegraCadastrada.cs`, `RegrasTagChaves.cs` e os 3 arquivos de teste. Sem migration nem configuração nova.

#### 43.A3 Estado do equipamento: o que foi feito (2026-11-24; aprovada; commit "T43 A3", sem push)

- **Detector** (`src/IAApi.Engine/Detection/EstadoEquipamentoDetector.cs`): evidência independente e `IDetectorDeRegraCadastrada` (liberado numa tag discreta só com a linha de estado da tag). Lê `DetectorInput.Regras.EstadoEquipamento`; confirma quando a leitura atual casa com um estado da lista (dentro de `ToleranciaEstado`). Mensagem só com o cadastro: `"<equipamento> em <rótulo> (estado <valor>)."` (na `Explicacao`; o campo `Mensagem` é a G1). Sem a linha ⇒ não aplicável com o código novo `NoRegisteredRule`; chave desligada ou cliente fora ⇒ `ClientNotEnabledForDetector`. DI: `AddEvidenciaIndependente<EstadoEquipamentoOptions>`, depois do congelado. Nada fixo no código (busca de `"TAGnn"` = 0).
- **Placar** (só ferramenta): campo `estado` nas bombas (TAG42/TAG43), `ALVO.estado` na falha 01, TAG45 na falha 11 e `"estendeEnquanto": { "tag": "ALVO.estado", "valor": 4 }` na 01 (o evento vai até a bomba sair de Falha; preset 2: 15:24–15:43 em vez de 15:28). `placar --sem-extensao` e `placar-comparar --sem-extensao` dão a leitura anterior. O evento guarda `FimGabarito`; a severidade continua só do slot.
- **Replay:** `--detector-estado` (chave ligada só para o cliente do CSV) e `--tipo-representacao TAGx=tipo` (repetível; grava o `TagContextoIa.TipoRepresentacao` no banco em memória, lido pela produção e pelo detalhamento; recusa rótulos). Sem as opções, saída igual byte a byte. README §2, §4 e §6.1.
- **Cadastro do PK2 para o replay** (fora do código, `dados/27_2/estado/`): `regras_PK2.json` (TAG42 Bomba B-01, TAG43 Bomba B-02, TAG45 Válvula de entrada XV-01, `4=Falha`) e `perfis_TAG42_43_45.json` (`simular-perfis` em 09/11 12:30 → 10/11 12:30, 24 h limpas; o trecho limpo do preset 2 tinha 402 pontos < 720 e foi recusado).
- **Testes novos: 33** (offline): `EstadoEquipamentoDetectorTests` (20: confirmação e mensagem com nomes fictícios, tolerância, sem cadastro, chave/cliente, leitura não finita, ensemble com tag digital, varredura sem 1→0 e com a média idêntica, DI), `Cp300PlacarExtensaoTests` (10: extensão, condição falsa no fim, buraco, alvo 0, só na falha com a seção, mapa inválido, mapa do repositório, `placar-comparar --sem-extensao`) e `Cp300OfflineReplayEstadoTests` (3).
- **Execução (Release):** **suíte completa 1697/1697** (1664 + 33); `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261124_134003`) e com `-HistoricoCausal` **0 em 12** (`20261124_134547`).
- **Medição** (`dados/27_2/estado/resumo.md`; `combr15` = `combr` + TAG42/43/45 com tipo `digital`, sem o detector, contra `estado` = `combr15` + `--detector-estado`): preset 2 com a falha 01 às **15:24 (+0) na TAG42** (antes: não detectada); 20 minutos-tag ganhos, todos na TAG42 com valor 4; **0 minutos 1→0** em 38.610; linhas dos 6 da média idênticas e 0 aplicáveis na TAG42/43/45. Falsos fora: preset 2 **58 → 58 com a extensão** e **59 → 74 sem ela** (TAG42 recusada pela regra por tag); 09–13/11 (preset1, madrugada, preset6, normal18h, preset3) **358 → 358**. As 12 tags do `combr15` saíram idênticas linha a linha às do `combr`.
- **Limitações:** TAG43 = 4 e TAG45 = 4 nunca ocorreram nos CSVs (a falha 11 segue sem medida; A6). A diferença com e sem a extensão é uma decisão de placar: o detector acerta o dado (a bomba fica em Falha por 20 min), e o gabarito marca só a injeção de 5 min.
- **Rollback:** apagar `EstadoEquipamentoDetector.cs` e os 3 arquivos de teste; reverter `DiagnosticContracts.cs`, `LegacyAnomalyDetectionServiceCollectionExtensions.cs`, `Cp300Placar.cs`, `Cp300PlacarComparacao.cs`, `Cp300Replay.cs`, `Program.cs`, `placar_falhas_cp300.json` e `README.md`. Em execução: a chave `AnomalyDetection:EstadoEquipamento` continua desligada por padrão (nada no `appsettings`).

#### 43.A4 Faixa válida: o que foi feito (2026-11-24; aprovada; commit "T43 A4", sem push)

- **Detector** (`src/IAApi.Engine/Detection/FaixaValidaDetector.cs`): evidência independente e `IDetectorDeRegraCadastrada`. Lê `DetectorInput.Regras.FaixaValida`. Leitura abaixo de `Minimo − Tolerancia` ou acima de `Maximo + Tolerancia` ⇒ sempre falha; até `Tolerancia` de um limite ⇒ falha só com a flag daquele lado (`MinimoIndicaFalha`/`MaximoIndicaFalha`); o resto, válida (semântica do modelo `TagFaixaValidaIa`). Retenção: `RetencaoMinutos` da linha, nula = `RetencaoMinutosPadrao` da chave (0, decisão 4); com N > 0, confirma até N min depois da última leitura inválida do histórico. Mensagem só com o cadastro e a leitura: `"Leitura <v> no máximo da escala cadastrada (<min> a <max>): indica falha do instrumento ou do sinal."` (na `Explicacao`; o campo `Mensagem` é a G1). Sem a linha ⇒ `NoRegisteredRule`; chave desligada ou cliente fora ⇒ `ClientNotEnabledForDetector`. DI: `AddEvidenciaIndependente<FaixaValidaOptions>`, depois do estado. Nada fixo no código (busca de `"TAGnn"` = 0).
- **Replay:** `--detector-faixa` (chave ligada só para o cliente do CSV, retenção padrão 0). As opções dos detectores de regra passaram a um registro interno `EvidenciasDeRegra` (estado, faixa) no `Cp300Replay`. Sem a opção, saída igual byte a byte. README §2 e §2.7.
- **Cadastro do PK2 para o replay** (fora do código): seção `faixaValida` (TAG22–TAG33) acrescentada ao `dados/27_2/estado/regras_PK2.json`, com as escalas de fábrica da tabela acima e `"observacao": "valor de fábrica, a confirmar no CLP"`; tolerância e retenção padrão. TAG34–37 = A5.
- **Testes novos: 37** (offline): `FaixaValidaDetectorTests` (classificação e mensagem com escalas fictícias, flags, fora da escala, tolerância e fronteiras, retenção 0/da linha/padrão, sem cadastro, chave/cliente, leitura não finita, ensemble com tag digital, varredura sem 1→0 e com a média idêntica, DI) e 2 testes de replay em `Cp300OfflineReplayFaixaTests` (decisão = antes OU leitura inválida; tag sem cadastro igual; regras sem a chave = saída byte a byte).
- **Execução (Release):** **suíte completa 1734/1734** (1697 + 37); `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261124_142950`) e com `-HistoricoCausal` **0 em 12** (`20261124_143436`).
- **Medição** (`dados/27_2/faixa/resumo.md`; `combr15` contra `faixa` = `combr15` + `--detector-faixa`): conferência offline nos 4 CSVs: leituras no limite só na TAG22 (8, falha 23) e na TAG23 (20, falha 27). Replay: as 28 são as únicas confirmações; 2 minutos-tag ganhos (TAG22 18:30 e 18:34), **0 minutos 1→0** em 38.610; colunas dos 6 da média idênticas; as 6 `combr15` idênticas byte a byte às da A3. Placar: **falha 27 às +0** (TAG23); **falha 23 às +16** nas duas rodadas, com a faixa confirmando desde +2 (18:04) em minutos soltos ou pares (sinal breve, decisão 4); falsos fora 09–13/11 **358 → 358** e preset 2 **58 → 58**; 15 de 15 tags aceitas.
- **Limitações:** escalas de fábrica, a confirmar nos `RLO`/`RHI` do CLP; só 2 das 12 faixas chegam ao limite nos CSVs; amostragem de 1 min capta 8 das quedas de 20–120 s da falha 23.
- **Rollback:** apagar `FaixaValidaDetector.cs`, `FaixaValidaDetectorTests.cs` e `Cp300OfflineReplayFaixaTests.cs`; reverter `LegacyAnomalyDetectionServiceCollectionExtensions.cs`, `Cp300Replay.cs`, `Program.cs` e `README.md` da ferramenta; tirar a seção `faixaValida` do `regras_PK2.json` (cópia anterior em `dados/27_2/faixa/regras_PK2_antes_A4.json`). Em execução: `AnomalyDetection:FaixaValida` continua desligada por padrão (nada no `appsettings`).

#### 43.A2 Contador de vida: o que foi feito (2026-11-24; aprovada com 1 ressalva; commit "T43 A2", sem push)

- **Detector** (`src/IAApi.Engine/Detection/ContadorVidaDetector.cs`): evidência independente e `IDetectorDeRegraCadastrada` (liberado numa tag `contador` só com a linha de contador da tag). Lê `DetectorInput.Regras.ContadorVida`. Referência = última leitura com `DataHora <= agora − janela`; avanço = soma dos passos até a leitura atual, cada um **módulo `ValorMaximo + 1`** quando o cadastro tem `ValorMaximo` (sem ele, recuo vale 0); avanço médio = soma ÷ minutos decorridos; confirma se o avanço médio **e** o avanço do último intervalo (leitura anterior → atual, por minuto) ficam `< AvancoEsperadoPorMinuto × (100 − tolerância)/100`. A segunda condição (pedido da responsável em 24/11; não estava no texto da tarefa) desliga o alarme no mesmo minuto em que a comunicação volta, sem mudar janela, tolerância nem placar. Tolerância e janela da linha; nulas = padrões da chave (10 %, 3 min). Lacuna: conta pelo tempo decorrido; se um passo cobre tempo para uma volta inteira ⇒ não aplicável (`NoContiguousHistory`); histórico mais curto que a janela ⇒ `InsufficientHistory`; sem a linha ⇒ `NoRegisteredRule`; chave desligada ou cliente fora ⇒ `ClientNotEnabledForDetector`. Mensagem só com o cadastro e as leituras (na `Explicacao`; o campo `Mensagem` é a G1): `"Contador parado em <v> nos últimos <n> min; o cadastro espera <a> por minuto (mínimo <m>, tolerância <t> %): indica falha de comunicação ou do equipamento."` (e a variante de avanço baixo). DI: `AddEvidenciaIndependente<ContadorVidaOptions>`, depois da faixa. Nada fixo no código (busca de `"TAGnn"` = 0). Nenhum código de motivo novo (contrato igual).
- **Replay:** `--detector-contador-vida` (chave ligada só para o cliente do CSV, padrões da chave); `EvidenciasDeRegra` ganhou o contador; `ChavesDasRegras` passa a chave à leitura das regras. Sem a opção, saída igual byte a byte. README §2 e §2.7.
- **Cadastro do PK2 para o replay** (fora do código): seção `contadorVida` no `dados/27_2/estado/regras_PK2.json` (TAG40, 60/min, `valorMaximo` 59999, `observacao` com o dicionário do CLP, W39/HBT); perfil `dados/27_2/contador/perfil_TAG40.json` (`simular-perfis`, 09/11 12:30 → 10/11 12:30, 1.433 pontos, 0 bloqueios, sem avisos); tipo `contador` por `--tipo-representacao`.
- **Testes novos: 42** (offline): `ContadorVidaDetectorTests` (40: avanço normal, parado, baixo, fronteira das duas condições, **comunicação volta ⇒ alarme desliga no mesmo minuto**, volta no meio do minuto ainda alarma, último intervalo baixo com média normal não alarma, último intervalo sobre lacuna, volta a 0 com e sem `ValorMaximo`, conta do passo, lacuna com avanço/parada/maior que uma volta, histórico curto, leitura atual no histórico, padrões da chave, tag sem cadastro, **tag proibida** via `PredictionContextLoader`, chave/cliente, leitura não finita, ensemble com tag contador, varredura sem 1→0 e com a média idêntica, DI) e `Cp300OfflineReplayContadorTests` (2: decisão da TAG40 = regra calculada no teste minuto a minuto, com volta a 0 sem alarme e o alarme desligando no minuto da retomada, 6 da média bloqueados e TAG22 igual; regras sem a chave = saída byte a byte). Mutações temporárias, com o arquivo restaurado e conferido com `cmp`: passo sem módulo ⇒ 6 testes falham; sem a segunda condição ⇒ 3 falham.
- **Execução (Release):** **suíte completa 1776/1776** (1734 + 42); `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261124_154007`) e com `-HistoricoCausal` **0 em 12** (`20261124_154443`).
- **Medição** (`dados/27_2/contador/resumo.md`; `cv0` = `combr15` + TAG40 contra `cv` = `cv0` + `--detector-contador-vida`; preset 4 também com o congelado): conferência offline nos CSVs = **32 minutos, todos no preset 4**, e o replay confirma exatamente esses 32; 9 voltas a 0 sem alarme; **0 minutos 1→0** em 44.160; linhas dos 6 da média idênticas, 0 aplicáveis e 0 alarmes na TAG40; as 15 tags anteriores idênticas linha a linha às `combr15` da A4 (e ao `combr`/`cong` da A1.1 no preset 4). Placar: **falha 30 às +1** (TAG40, 17:00–17:13; o congelado só às +10; com os dois, +1 pela TAG40); **falha 32 detectada às +10** (18:44–18:46, depois 18:49–18:57, 9 min seguidos; antes não detectada); 31 e 33 sem mudança; falsos fora 09–13/11 **358 → 358** e preset 2 **58 → 58**, 16 de 16 tags aceitas.
  - **1ª medição (só a média, `dados/27_2/contador/v1_so_media/`):** 32 às +4, mas 6 alarmes colados ao fim das falhas (17:14–17:16, 19:04–19:06), 4 deles da cauda da janela de 3 min. A segunda condição tirou esses 4. Na 32, ela desliga os minutos de +60 entre os blocos parados, e os 3 min seguidos passam de +4 para +10.
- **Ressalva (aceita pela responsável em 24/11, como na A1.1):** no preset 4, **17:14 e 19:04**, o 1º minuto depois das falhas 30 e 32, com avanço de 15 no próprio dado (a publicação voltou no meio do minuto). A decisão 9 recusa a TAG40 só no preset 4 (0 → 2 falsos fora; 37 → 39 na janela). Placar sem mudança.
- **Limitações:** simulador; replay, não IA real (interrupção real pode chegar como ausência de leitura, tarefa 18); falha 31 sem sinal a 1/min.
- **Falha 31, conferência (a) de 26/11: idade do dado pelo contador de vida, NÃO passou** (só Python; regra fixada antes de olhar a TAG40; `dados/27_2/idade_tag40/resumo.md`):
  - **Medida:** idade relativa I(t) = acumulado de (passo − avanço esperado) menos a mediana de [t−70, t−11]; tolerância de 6 σ do normal (piso de 1 s); 3 minutos seguidos.
  - **Normal:** passo exatamente 60 em 2.859 de 2.859 minutos.
  - **31:** **sem sinal**. O acumulado varia 0 s em 31 min (passos de 59–61); alarme só na cauda da 30, e a P21 exclui. A 33 é igual.
  - **Falsos:** 49 no preset 4 (cauda da 30 e da 32: o contador para e não recupera os segundos), 0 em 09–13/11 e nos presets 2/2b.
  - **[Inferência]** No simulador, o atraso vale só para os valores de processo, não para o contador. Sem carimbo da origem (leitura do Bridge, 26/11), a 31 não tem sinal no histórico de hoje. Nada implementado.
- **Rollback:** apagar `ContadorVidaDetector.cs`, `ContadorVidaDetectorTests.cs` e `Cp300OfflineReplayContadorTests.cs`; reverter `LegacyAnomalyDetectionServiceCollectionExtensions.cs`, `Cp300Replay.cs`, `Program.cs` e `README.md` da ferramenta; tirar a seção `contadorVida` do `regras_PK2.json` (cópia anterior em `dados/27_2/contador/regras_PK2_antes_A2.json`). Em execução: `AnomalyDetection:ContadorVida` continua desligada por padrão (nada no `appsettings`).

#### 43.A5a TAG34–37 sem e com regime: medidos, não aprovados (2026-11-24; sem código)

- **Situação:** ❌ **medido, não aprovado pela responsável (24/11)**, por causa dos +125 falsos nas janelas normais de 09–13/11. Detalhe em `dados/27_2/tag34_37/resumo.md`.
- **Perfis:** `simular-perfis` em 09/11 12:30 → 10/11 12:30 (período limpo da A3), `dados/27_2/tag34_37/perfis_TAG34_37.json`. Resultado: 0 bloqueios, nenhum aviso; na TAG35, 128 de 1.433 pontos removidos (8,9 %).
- **Cadastro (fora do código):** faixa válida da TAG34/35 0–2000 e da TAG36/37 0–1500 no `dados/27_2/estado/regras_PK2.json`, com mínimo e máximo indicando falha e `"observacao": "valor de fábrica, a confirmar no CLP"`. Fonte: `SIM_ANOMALIAS_CP300.c`, EA13–EA16 e `MAQUINA_3` estado 11. A cópia anterior está em `dados/27_2/tag34_37/regras_PK2_antes_A5.json`.
- **Medição:**
  - **Rodadas:** `t16` = `cv0` da A2 com os 4 detectores de evidência ligados; `t20` = `t16` + TAG34–37, sem `--regime`.
  - **Regressão:** as 16 tags saíram idênticas linha a linha (0 minutos 1→0). A faixa não confirmou nenhum minuto na TAG34–37; o congelado confirmou só na falha 25.
  - **Falha 08:** detectada às **+1** (TAG35, média; 39 de 40 min).
  - **Falha 25:** detectada às **+10** (TAG34, só o valor congelado; 20:02–20:31).
  - **Falha 09:** **não detectada pelo placar**. A TAG36 alarma nos 70 minutos da falha, mas foi excluída pela P21 (10 alarmes em 15:55–16:07, durante a falha 10 na mesma bomba). Hipótese a verificar no simulador: se essa subida antes da 09 vem da falha 10.
- **Falsos fora (`placar`):** 09–13/11 **358 → 483** (TAG34 46, TAG35 47, TAG36 30, TAG37 2); preset 2 **58 → 136** (TAG34 2, TAG35 53, TAG37 23). Todos vêm da média, em três padrões:
  - bomba parada, com motor ou mancal frio;
  - bomba operando há muito tempo, com motor quente;
  - partida e rodízio das bombas.

  Além disso, há a cauda de resfriamento depois do fim marcado das falhas 08 e 09 (41 minutos).
- **Limitação:** o `placar-comparar` recusa rodadas com tags diferentes (`t16` × `t20`). Por isso não há regra por tag (decisão 9); foi usado o `placar` de cada rodada.
- **A5 com regime: medida, NÃO aprovada pela responsável (24/11).** Detalhe na 2ª parte de `dados/27_2/tag34_37/resumo.md`.
  - **Rodada:** `r20` = `t20` + regime combinado da `combr` na TAG34–37 (TAG34/36 ← TAG42+TAG43+TAG46; TAG35/37 ← TAG43+TAG42+TAG46; mesmos mapas).
  - **Falhas:** 08, 09 e 25 iguais à rodada sem regime (08 às +1; 25 às +10; 09 não detectada pelo placar).
  - **Falsos fora:** 09–13/11 **358 → 483 (sem regime) → 1.027 (com regime)**; preset 2 **58 → 136 → 176**; todos da média. A decisão 9 (r20 × t20) recusa as 4 tags em 09–13/11.
  - **Causa provável (inferência dos dados do replay):** o desvio do baseline cai de 50–130 para 4–15 por chave. A temperatura tem inércia térmica, então o estado do minuto não a descreve (ex.: TAG34 em 454 às 00:01 depois da troca 450 → 380, contra média 363 da chave).
- **Decisão da responsável (24/11):** não medir mais variantes. A TAG34–37 fica **"só regras"** (valor congelado + faixa válida, sem os 6 detectores da média), por uma opção genérica de cadastro. Plano aprovado em 24/11; ver "43.A5" abaixo.
- **Pendência registrada (não corrigir sem aprovação):** `placar --janela-antes 0` sai com código 2 e a mensagem `Must be less than or equal to upperValue. (Parameter 'lowerValue')`. Porém o `tools/Cp300OfflineReplay/README.md` §6 diz que `0` desliga a verificação, e o `Cp300Placar.cs:356` só recusa valores negativos. A causa no código não foi investigada.

#### 43.A5 Opção só evidência independente: código pronto (24/11), medição s20 feita (25/11)

- **Situação:** código e testes prontos e aprovados pela responsável (24/11), inclusive os 2 desvios do plano (abaixo); commit `5312a35`. **Medição `s20` feita em 25/11, aceite atendido** (ver "Medição s20" abaixo).
- **Opção:** `TagsIaConfig.SomenteEvidenciaIndependente` (bool, padrão `false`).
  - **Migration:** `20261124193324_T43_A5_SomenteEvidenciaIndependente`, só aditiva (`AddColumn` com padrão 0; `Down` = `DropColumn`). Gerada com `dotnet ef migrations add`, sem abrir banco; **não aplicada em nenhum banco real** (`ia_config.db*` com o mesmo tamanho e a mesma data).
  - **Contrato HTTP:** `[JsonIgnore]` no `TagIaConfig`, então o JSON dos controllers fica igual; um teste confere o literal. O cadastro é pelo `cadastrar-regras` (a API de cadastro já está no BACKLOG).
- **Detecção:**
  - **Marcador:** `IDetectorDeEvidenciaIndependente` (Engine), implementado pelo `ValorCongeladoDetector` e herdado pelo `IDetectorDeRegraCadastrada`.
  - **Política:** com `DetectorInput.Regras.SomenteEvidenciaIndependente`, a `DetectorApplicabilityPolicy` bloqueia quem não tem o marcador (os 6 da média), com o código `BlockedByApplicabilityPolicy` (sem código novo). O resto da política não muda: por exemplo, o congelado continua bloqueado em tag discreta.
  - **Entrada:** `RegrasTagEntrada.SomenteEvidenciaIndependente` (propriedade `init`; entra no `Vazia`).
- **Leitura:** o `PredictionContextLoader.CarregarRegras` lê a opção do `TagsIaConfig` **só com alguma chave de regra ligada para o cliente**. Sem nenhuma chave, nada é lido e nada muda; tag proibida continua nula.
  - **Desvio 1 (aprovado):** essa leitura é uma consulta leve própria, em vez de reaproveitar o `TagIaConfig` que o `PredictionService` já lê. Assim, o replay (detalhamento) e a produção usam o mesmo caminho.
- **Cadastro:**
  - **Arquivo:** seção `somenteEvidenciaIndependente` no `regras_<cliente>.json` (`RegrasTagArquivo`). A tag precisa de alguma regra ativa no mesmo arquivo; tag repetida e tag proibida são recusadas; `"ativo": false` não liga.
  - **`cadastrar-regras`:** grava a opção; `--listar` a mostra como `somente-evidencia`; `--desativar` e `--remover` a desligam. A `observacao` não é gravada (o `TagsIaConfig` não tem a coluna). O subcomando passa a exigir a migration A5, com mensagem própria.
- **Replay:** `--regras` aplica a opção pela mesma montagem do cadastro. A linha `Regras (--regras)` só muda quando a opção existe no arquivo. README §2.7 atualizado.
- **Testes novos: 27** (offline; nomes fictícios, fora as tags do CSV sintético do replay):
  - `SomenteEvidenciaIndependenteTests` (10): política, marcador, ensemble com pico, evidência confirmando, sem a opção igual;
  - `SomenteEvidenciaLeituraTests` (8): migration `Up`/`Down` com linha existente, leitura com e sem chave, tag proibida, outro cliente, contrato JSON;
  - `CadastroRegrasTagTests` (7): gravar, desativar e remover, tag sem regra, repetida e proibida, `ativo: false`, banco sem a A5;
  - `Cp300OfflineReplaySomenteEvidenciaTests` (2): a decisão da tag = só a faixa, as outras tags iguais, os 6 bloqueados só nela; regras sem chave = saída byte a byte.
  - **Desvio 2 (aprovado):** os auxiliares `CriarBanco` de `CadastroRegrasTagTests` e `Cp300CadastroRegimesTests` passaram a gravar o `TagsIaConfig` por SQL (funciona em migrations antigas). `RegrasTagMigrationTests.T43_EhAUltima_EVemLogoDepoisDaT37` passou a `T43_VemLogoDepoisDaT37`.
- **Execução (Release):**
  - **Suíte completa:** **1803/1803** (1776 + 27).
  - **`Compare-Replay.ps1 -Configuracao Release -SemBuild`:** **0 diferenças em 12** (`dados/rc2_rodadas/20261124_164501`); com `-HistoricoCausal`, **0 em 12** (`20261124_164944`).
  - **Busca de `"TAGnn"`** nas pastas da IA: 0.
- **Aceite previsto da `s20`** (`t20` + opção na TAG34–37, as mesmas 6 janelas):
  - falha 25 às +10 na TAG34 (congelado);
  - falsos fora 09–13/11 358 → 358 e preset 2 58 → 58;
  - as 16 tags idênticas linha a linha à `t16`.
  - As falhas 08 e 09 deixam de ser detectadas (só a média as pegava): limitação registrada.
- **Medição `s20` (25/11; `dados/27_2/tag34_37/resumo.md`, 3ª parte):**
  - **Cadastro (fora do código):** seção `somenteEvidenciaIndependente` (TAG34, TAG35, TAG36, TAG37) no `dados/27_2/estado/regras_PK2.json`; cópia anterior em `dados/27_2/tag34_37/regras_PK2_antes_s20.json`. Só no replay (`--regras`); `cadastrar-regras` não executado, nenhum banco real tocado.
  - **Método:** o mesmo da `t20` (`rodar_a5.py s20`), binário Release do `5312a35` (árvore limpa), mesmas 6 janelas, congelado, estado, faixa e contador ligados. Log: `so evidencia independente 4 (TAG34,TAG35,TAG36,TAG37)`.
  - **Regressão:** as 16 tags idênticas linha a linha à `t16` nas 6 janelas (0 minutos 1 → 0). Na TAG34–37, os 6 da média `BlockedByApplicabilityPolicy` em todos os 10.296 minutos-tag (0 alarmes); congelado e faixa iguais aos da `t20` minuto a minuto.
  - **Falha 25:** às **+10** na TAG34 (congelado; 20:02, confirmada 20:04, 30 min seguidos). Únicos alarmes da TAG34–37 nas 6 janelas.
  - **Falsos fora:** 09–13/11 **358 → 358** (t20: 483) e preset 2 **58 → 58** (t20: 136); 0 na TAG34–37.
  - **Falhas 08 e 09:** **não detectadas, limitação: inércia térmica** (só a média as pegava, e a média nessas tags não separa a falha do transitório térmico normal; ver 43.A5a).
  - Eventos detectados: 09–13/11 6 → 7 de 11; preset 2 3 de 7 (igual à `t16`).
- **Rollback:**
  - **Em execução:** `cadastrar-regras --desativar` ou as chaves de regra desligadas.
  - **No código:** reverter o commit "T43 A5". A migration é só aditiva.

#### 43.G1 Mensagem em português quando uma regra confirma (2026-11-26; commit "G1: mensagem em português quando uma regra confirma", sem push)

- **O que muda:** com a leitura em anomalia e algum detector de evidência independente confirmado (estado, faixa, contador, congelado, balanço, relação: item de `DetalhesDetectores` com papel `IndependentEvidence`, aplicável e votando), o campo `Mensagem` passa a ser `"{descrição da tag}: {frase da regra}"`, com `" Ações recomendadas: a; b."` no fim quando o `TagContextoIa` tem `AcoesRecomendadas`. A frase é a `Explicacao` que o detector já monta só com o cadastro; duas regras confirmadas juntam as frases na ordem dos detectores (repetidas uma vez só). Sem `Descricao`, usa o nome da tag (como a mensagem de hoje).
- **O que não muda:** sem regra confirmada (ou leitura normal), a mensagem é a de hoje; a promoção multivariada continua com a mensagem multivariada; o contrato HTTP é o mesmo campo; a decisão não é tocada (só texto, depois da decisão).
- **Arquivos:** `PredictionResponseFormatter.MontarMensagemRegraConfirmada` (novo método; devolve nulo sem regra); `PredictionPostDecisionAnalysisService.AnalisarAsync` (parâmetro opcional `resultadoDetector`; usa o método novo antes do `MontarMensagemCliente`); `PredictionService` (passa o `resultadoDetector`). Teste novo: `IAApi.Tests/Detection/MensagemRegraConfirmadaTests.cs` (11, nomes fictícios).
- **Execução (Release):** testes novos 11/11; **suíte completa 2322/2322**; `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261126_170856`); com `-HistoricoCausal` **0 em 12** (`20261126_171340`). Busca de `"TAGnn"` em `Services`, `src`, `Controllers`, `Models`, `Configuration` e `Data` = **0**. O replay não grava o campo `Mensagem`, então o Compare-Replay só confirma que a decisão não mudou; a frase é coberta pelos testes.
- **Limitação:** a frase só aparece quando a decisão final é anomalia (`EmitAnomaly`). A frase no LiveMonitor continua depois de 30/11 (corte aprovado).
- **Rollback:** reverter o commit (3 arquivos + o teste).
- **Números em pt-BR na frase (2026-11-27; commit "mensagens das regras com números em pt-BR", sem push):** a `Explicacao` dos 6 detectores escrevia "0.42" e "48210" e ia assim para a `Mensagem`. Agora cada detector monta a mesma frase duas vezes: a `Explicacao` técnica, **igual à de antes** (JSON de detalhes, logs, replay, prompts), e a `ExplicacaoCliente` (novo, `[JsonIgnore]` em `DetectorResult` e `DetectorDebugItem`; copiado no `EnsembleDetectionService`), com os números pelo `NumeroPtBr` (Engine, `Detection/Core`): vírgula decimal, ponto de milhar, casas pela grandeza sem zeros à direita (|v| ≥ 100 → até 1; 1–100 → até 2; < 1 → 3 algarismos significativos), porcentagem como "45 %", independente da cultura da máquina. O formatador usa a `ExplicacaoCliente` e cai na `Explicacao` quando ela é nula. Horários (`HH:mm`), janelas e persistências inteiras não mudam. **Arredondamento só na frase:** um valor congelado 1234,567 aparece como "1.234,6"; o número exato continua nas métricas e na `Explicacao`. Testes novos: **25** — 17 em `MensagemRegraConfirmadaTests` (formatador, recaída, JSON sem o campo, `NumeroPtBr` com 13 valores em 3 culturas, porcentagem e NaN) e 8 nos testes dos detectores (frase técnica igual à de antes + frase pt-BR; congelado em en-US e pt-BR; expoente "^0,5" da relação). **Execução (Release):** testes relacionados 604/604; **suíte completa 2347/2347** (2322 + 25); `Compare-Replay.ps1 -Configuracao Release` **0 diferenças em 12** (`dados/rc2_rodadas/20261127_112959`); com `-HistoricoCausal` **0 em 12** (`20261127_113633`); busca de `"TAGnn"` = 0. A decisão não é tocada (só texto). Rollback: reverter o commit.

### 44. (Detecção, genérico por cadastro) Balanço de massa do reservatório (falha 07) — ⏳ **ABERTA; plano aprovado em 2026-11-25 (decisões abaixo); prazo 30/11; etapas 44.1 e 44.2 sem commit; `calibrar-balanco` depois de 30/11; 26/11: 07 parcial (não detectada com o nível baixo no preset 2b), nada muda no balanço; 44.5 (janela mais longa e CUSUM) avaliada e não aprovada: **07 encerrada como parcial (W = 10)**; equilíbrio sensibilidade × cauda a definir com o cliente**
- **Origem:** `Docs/COBERTURA_FALHAS_CP300.md`, falha 07 ("Balanço de massa: ΔTAG22 contra (TAG26 − TAG25)"). Mesmos requisitos da tarefa **43**: genérico, nada baseado no simulador, gabarito só no placar, nenhum `"TAGnn"` no código, chave desligada por padrão, evidência independente com decisão por "OU".
- **Ideia:** a variação do nível tem de bater com entrada − saída. Quando o nível cai mais rápido do que o balanço explica, por um tempo seguido, é anomalia (unilateral: sobra de nível não alarma).
- **Conferência offline (25/11; scripts em `dados/27_2/balanco/conferencia/`; sem a IAApi; simulador):**
  - Coeficiente físico (documentação: 50 m³ ↔ escala 0–1000; vazão em 0,1 m³/h): k = 0,1/60/0,05 = **1/30 = 0,03333**. Pelo período normal 12/11 15:00 → 13/11 15:00 (mínimos quadrados, janelas de 10 min): **0,03327** (−0,2 %), viés −0,056 un/min.
  - Resíduo médio de 10 min (un. de nível/min), pior caso normal: −1,13 (treino, sem transição), −2,02 (treino, com partida/parada de bomba ou válvula), −1,83 (09–11/11, fora do treino). **Falha 07:** mediana −3,6, p5 −4,3. **Falha 06:** mediana +0,14, mín −0,72 (igual ao normal).
  - Detector simulado (W = 10, 3 min seguidos, tolerância 6 σ robusto = 2,95 un/min ≈ 8,9 m³/h, regra de salto 8 σ do resíduo de 1 min = 30,7 un): **07 às 21:23 (+9), 28 min; 0 falsos nas 6 janelas do placar; 0 min de cauda.** Com 5 σ: +8, 32 min, 2 min de cauda.
  - **Reinício do simulador** no início dos presets (nível forçado a 600: +82 em 11/11 12:56 e 18/11 14:54; **−70 em 13/11 15:02**): sem a regra de salto, 8 falsos no preset 3.
  - **Falha 06 não é coberta:** o vazamento fica depois do FT-01, então a água perdida é medida como saída e o balanço fecha.
- **Decisões da responsável (25/11):**
  1. Coeficiente **pela física**, conferido pelos dados.
  2. Tolerância = **6 σ robusto** do resíduo do período normal, fixada agora como padrão genérico (antes do replay).
  3. Fluxos numa **coluna de texto** (`tag=fator;…`, sinal + entrada, − saída), no estilo do `EstadosAnomalos`.
  4. Entra agora, antes de 30/11. O **`calibrar-balanco` fica para depois de 30/11**; os valores do PK2 entram no `regras_PK2.json` com a origem na `Observacao`.
  5. `nivelMaximoAplicavel`: o LSH do dicionário do CLP, se existir. **Não existe valor:** o dicionário só tem `ED13 LSH Chave de Nível Alto (1=Nível Alto)`; os 95 % aparecem só no modelo da planta do simulador (MAQ 26) e não são usados. Fica **nulo, "a confirmar"**.
- **Desenho:**
  - `BalancoMassaDetector` (Engine), evidência independente e `IDetectorDeRegraCadastrada`, ligado à tag de nível. Previsto por minuto = `Coeficiente × Σ(fator_i × vazão_i) + Vies` (vazões pela média trapezoidal dos dois minutos). Déficit = média de (real − previsto) nos últimos `JanelaMinutos`; confirma se o déficit ficar abaixo de `−ToleranciaDeficit` por `PersistenciaMinutos` avaliações seguidas.
  - Não aplicável (códigos existentes): sem a linha; chave desligada ou cliente fora; minuto faltando em qualquer tag; histórico curto; passo de 1 min com |resíduo| > `SaltoMaximoPorMinuto` dentro da janela; nível fora de `NivelMinimoAplicavel`–`NivelMaximoAplicavel`.
  - Vazões: o `PredictionService`, depois do `CarregarRegras`, busca cada tag de vazão com `IHistoricoService.BuscarHistoricoPorPeriodo`, só no trecho necessário e cortado em "agora" (respeita o `HistoricoCausal`). Falha na busca ⇒ regra não aplicada. As séries chegam ao detector dentro da regra; o Engine continua puro.
  - Mensagem só com o cadastro e as leituras; diz "possível vazamento ou erro de medição de nível/vazão" (não afirma vazamento).
  - Chave `AnomalyDetection:BalancoMassa` (`Habilitado = false`, `ClientesHabilitados = []`, `JanelaMinutosPadrao` 10, `PersistenciaMinutosPadrao` 3). Lista de tags proibidas vale para o nível e para cada vazão.
- **Cadastro:** tabela `TagsBalancosMassaIa` (padrão das 4 tabelas da T43: `Id`, `ClienteId`, `TagName` = nível, `Ativo`, `Observacao`, datas, único por `ClienteId` + `TagName`) com `Fluxos`, `Coeficiente`, `Vies`, `ToleranciaDeficit`, `SaltoMaximoPorMinuto`, `JanelaMinutos`, `PersistenciaMinutos`, `NivelMinimoAplicavel`, `NivelMaximoAplicavel`, `EquipamentoIaId` (opcional, para a mensagem). Seção `balancoMassa` no `regras_<cliente>.json` e no `cadastrar-regras`.
- **Cadastro do PK2 (`regras_PK2.json`):** TAG22; `TAG26=+1;TAG25=-1`; coeficiente 0,03333 (física; conferido em 0,03327); viés 0; tolerância 2,95; salto 30,7; janela e persistência padrão; nível máximo nulo, "a confirmar".
- **Etapas (parar ao fim de cada uma; sem commit):**

  | Etapa | O que | Situação |
  |---|---|---|
  | 44.1 | Migration, modelo, validação, leitor do JSON (`balancoMassa`) e `cadastrar-regras` | ✅ **25/11, commit `9f1d582`** (ver "44.1" abaixo) |
  | 44.2 | Detector, busca das vazões no `PredictionService` (com o `HistoricoCausal`), `--detector-balanco` no replay e testes | ✅ **25/11, commit `90cda7d`**: suíte **1912/1912** (+50); `Compare-Replay` 0 em 12 (`20261125_120338`) e com `-HistoricoCausal` 0 em 12 (`20261125_120748`); mutação (sem a regra de salto) ⇒ 3 testes falham |
  | 44.3 | Medição (6 janelas + preset 2) e placar | ✅ **25/11, aceite atendido** (`dados/27_2/balanco/resumo.md`): 07 às **+9** (TAG22, 21:23); falsos 358 → 358 e 58 → 58; 06 sem mudança; 28 confirmações = conferência; P21 ok; `s20n` = `s20` byte a byte |
  | 44.3b | Preset 2b (25/11, nível baixo) | ⚠️ **26/11: 07 não detectada** (ver "Preset 2b" abaixo) → cobertura da 07 **parcial**; nada muda no balanço |
  | 44.4 (depois de 30/11) | `calibrar-balanco` | — |
  | 44.5 | Avaliar uma janela mais longa ou soma acumulada (CUSUM) para vazamento menor que ~9 m³/h | ❌ **26/11, NÃO aprovada, encerrada** (ver "44.5" abaixo). Quatro tentativas, **todas feitas depois de ver o preset 2b**: W = 15 (+5 e +1 falsos de cauda), W = 15 + último minuto (+1 de cauda), CUSUM k = 0,5 σ / h = 5 σ (+21 e +8 de cauda) e CUSUM + desligar pela média de 10 min (+5 e +2 de cauda). A 07 fica **parcial** e o **W = 10 continua** |

- **Aceites:** falha 07 detectada (esperado +9 na TAG22); falsos fora 09–13/11 358 → 358 e preset 2 58 → 58; 06 sem mudança; 0 minutos 1 → 0; confirmações = as 28 da conferência; `Compare-Replay.ps1` com 0 diferenças com a chave desligada (12 + 12); suíte completa; busca de `"TAGnn"` = 0.
- **Preset 2b (26/11; replay offline da base completa, `dados/27_2/preset2b/resumo.md` e `balanco_07.out`): 07 parcial.**
  - **Nível alto, detectada:** no preset 2 de 18/11, com a TAG22 em 654–792, a 07 é detectada às +9. O déficit de 10 min fica entre −3,1 e −4,7.
  - **Nível baixo, não detectada:** no preset 2b, com a TAG22 em 454–474, o déficit fica em torno de **−2,8**, contra a tolerância de **2,95**. Há 3 avaliações seguidas só de +24 a +26, então só 1 confirmação (17:46, +26), que o placar mostra como sinal breve.
  - A conta offline com o cadastro dá os mesmos minutos do replay.
  - O risco previsto abaixo se confirmou. Que a causa seja o nível baixo é hipótese, não verificada no simulador.
  - **Decisão da responsável (26/11):** nada muda no balanço. Fica registrado como **parcial**, com a limitação de vazamento menor que ~9 m³/h. Próximo passo (44.5): avaliar uma janela mais longa, depois da demo.
- **44.5 Janela mais longa e CUSUM: quatro tentativas, NÃO aprovadas, encerradas (26/11; só medição, offline; `dados/27_2/balanco15/resumo.md` e `dados/27_2/balanco_cusum/resumo.md`):**
  - **Aviso obrigatório:** **todas** as tentativas foram feitas **depois** de ver o resultado do preset 2b (07 não detectada com W = 10), por pedido da responsável. A escolha da janela e da regra não é cega.
  - **Encerramento (decisão da responsável, 26/11):** a cauda não é aceita como ressalva, porque o vazamento já acabou (é atraso da média, não dado anormal). A 07 fica **parcial**; o balanço continua com **W = 10** e tolerância 2,95; nada foi implementado nem aplicado no cadastro.
  - **1ª tentativa, W = 15:**
  - **Tolerância:** 6 σ robusto do resíduo de 15 min no mesmo período normal (12/11 15:00 → 13/11 15:00), pelo mesmo método da 44 (`balanco2.py`; W = 10 reproduz 0,492 → 2,95). Dá σ = 0,3509, tolerância **2,11** (~6,3 m³/h). Multiplicador, coeficiente, viés, salto e persistência sem mudança.
  - **Cadastro intacto:** o `config/regras/regras_PK2.json` não mudou; o replay usou a cópia `dados/27_2/balanco15/regras_PK2_b15.json`.
  - **Resultado:**
    - 07 detectada nos dois presets 2: **+9** (18/11, 31 min) e **+11** (2b, 29 min). Eventos do 2b: 3 → 4 de 7.
    - Falsos fora: preset 2 de 18/11 **58 → 63**; preset 2b **47 → 48**; 09–13/11 358 → 358.
    - **Todos os falsos a mais são cauda depois do fim da 07:** 5 min (21:54–21:58) e 1 min (18:00). Com W = 10 a cauda era 0.
    - Decisão 9: TAG22 **recusada** nos dois presets 2.
  - **Conferências:** replay = conferência offline nos mesmos minutos; só a TAG22 muda; 0 minutos 1 → 0. Folga no normal 0,70 da tolerância, igual à do W = 10, com 0 confirmações fora das falhas nos 3 CSVs inteiros.
  - **Aceite da 1ª tentativa:** ❌ não passou em "0 falsos a mais" (cauda).
  - **2ª tentativa, W = 15 + último minuto (só conferência em Python, sem código):**
    - **Regra fixada antes de rodar** (`conf_ultimo.py`, SHA-256 `e0d53123…cbc53c`): a da 1ª tentativa, mais a condição da A2/45.2b (o resíduo do próprio minuto também abaixo de −2,11, no mesmo sentido).
    - **Montagem conferida:** a decisão da TAG22 (média da base OU balanço) com a regra W = 10 é igual à `decisao_final` da base em todos os minutos.
    - **07:** detectada nos dois presets 2, às **+9** (maior sequência 27 min) e às **+11** (maior sequência só **4 min**; 19 de 40 min com alarme).
    - **Falsos a mais:** preset 2 de 18/11 **+1** (21:57, cauda 4 min depois do fim); preset 2b 0; 09–13/11 0.
    - A regra tirou 5 dos 6 minutos de cauda. O de 21:57 sobrou porque o resíduo de 1 min (σ ~3,8, maior que a tolerância) caiu abaixo de −2,11 por acaso.
  - **Aceite da 2ª tentativa:** ❌ não passou em "0 falsos a mais" (1 minuto de cauda).
  - **3ª tentativa, CUSUM sobre o resíduo de 1 min (só conferência em Python, sem código; `dados/27_2/balanco_cusum/`):**
    - **Regra fixada antes de rodar** (`cusum.py`, SHA-256 `a2bdd515…444000`), com os parâmetros clássicos de livro:
      - resíduo de 1 min do balanço atual, com coeficiente, viés e salto do cadastro;
      - σ = 3,8187 (1,4826 · MAD do resíduo de 1 min no período normal 12/11 15:00 → 13/11 15:00; `sigma1.py`);
      - folga k = 0,5 σ = 1,91; limite h = 5 σ = 19,09;
      - unilateral (só a queda do nível); a soma volta a zero quando fica negativa, no salto e sem o passo;
      - alarme enquanto a soma passa de h.
    - **07:** detectada nos dois presets 2, às **+9** (31 min seguidos) e às **+17** (2b, 23 min seguidos).
    - **Normal:** **0 alarmes** nos três CSVs inteiros, fora das falhas e dos 30 min depois delas; maior soma 0,76 h. 0 falsos a mais em 09–13/11.
    - **Cauda:** **+21** falsos (preset 2 de 18/11; 24 min de cauda) e **+8** (2b). A soma chega a 4 h num vazamento longo e só desce ~k por minuto depois do fim.
    - **Aceite da 3ª tentativa:** ❌ não passou em "0 falsos a mais" (cauda).
  - **4ª tentativa, CUSUM + desligar pela média de 10 min:**
    - **Regra fixada depois de ver a cauda**, antes de medir de novo, e medida uma única vez (`cusum_desliga.py`, SHA-256 `a4f8e79c…27c8bd`).
    - O CUSUM fica sem mudança, e o alarme só vale se o déficit médio dos últimos 10 min (janela do cadastro) for maior que k. Não há parâmetro novo.
    - **07:** **+9** (31 min seguidos) e **+17** (2b, maior sequência 19 min).
    - **Falsos a mais:** **+5** (preset 2 de 18/11) e **+2** (2b), todos cauda; 0 em 09–13/11.
    - **Aceite da 4ª tentativa:** ❌ não passou em "0 falsos a mais" (cauda).
  - **Conclusão (26/11):**
    - nas quatro tentativas, ganhar sensibilidade a vazamentos menores que ~9 m³/h trouxe cauda depois do fim da falha;
    - **o equilíbrio entre sensibilidade a vazamentos pequenos e cauda depois do fim é uma decisão operacional, a definir com o cliente**;
    - até lá, a 07 fica **encerrada como parcial**, com **W = 10** (tolerância 2,95); nada foi implementado nem aplicado no cadastro.
- **Riscos:** menor vazamento detectável ~9 m³/h com W = 10 (a mesma falha com o nível baixo pode não ser detectada; **confirmado no preset 2b, 26/11**); cauda de até W min; extravasor e erro de medidor também quebram o balanço; P21 pode excluir a TAG22 na 07 se a média alarmar nela nos 20 min antes; simulador, uma semente, uma injeção.
- **Rollback:** chave em `false`; `cadastrar-regras --desativar`; no código, reverter as etapas (migration só aditiva).

#### 44.1 Cadastro: o que foi feito (2026-11-25, sem commit)

- **Migration `20261125143253_T44_BalancoMassa`** (gerada com `dotnet ef migrations add`, que não abre o banco; só aditiva): tabela `TagsBalancosMassaIa`, índice único (`ClienteId`, `TagName`), FK opcional `EquipamentoIaId` → `EquipamentosIa` com `Restrict`, CHECKs `Coeficiente > 0`, `ToleranciaDeficit > 0` e `Fluxos` não vazio. `Down` apaga só a tabela. Snapshot: 84 linhas acrescentadas, 0 removidas. **Não aplicada em nenhum banco real** (`ia_config.db*` com o mesmo tamanho, a mesma data e o mesmo SHA-256 antes e depois).
- **Modelo** `Models/TagBalancoMassaIa.cs` e `AppDbContext` (DbSet + configuração). **Mapa** `FluxosBalancoMapa` (Engine, ao lado do `EstadosAnomalosMapa`): `tag=fator;…`, fator finito e ≠ 0, tag sem repetição, forma canônica com sinal.
- **Validação** (`RegrasTagValidacao.Validar(TagBalancoMassaIa)`): só invariantes genéricos (fluxos válidos, o nível não é vazão de si mesmo, coeficiente e tolerância > 0, viés finito, salto > tolerância, janela e persistência 1–1440, nível máximo > mínimo, equipamento > 0).
- **Arquivo** (`RegrasTagArquivo`): seção `balancoMassa`; obrigatórios `fluxos`, `coeficiente` e `toleranciaDeficit`; tag proibida recusada no nível e em cada vazão; o balanço conta como regra para `somenteEvidenciaIndependente`. `RegrasTagPlano.Tags` inclui só o nível (as vazões não precisam estar em `TagsIaConfig`).
- **`cadastrar-regras`:** grava, lista (`balanco-massa`), desativa e remove; carga única conta o balanço; exige a migration T44. Vazões com a grafia do `cadastrar-regimes` (a de `TagsIaConfig`, senão o prefixo `<cliente>.` quando o nível o ganhou e a vazão não tem `.`, senão como veio) e conferidas de novo na lista de tags proibidas pelo nome gravado. README §2.7.
- **Replay:** `--regras` ignora a seção `balancoMassa` até a 44.2 (`BalancosMassa = []` no filtro; saída e log iguais).
- **Testes novos: 59** (offline; SQLite em memória ou temporário; nomes fictícios): `BalancoMassaMigrationTests` (8), `BalancoMassaValidacaoTests` (44) e `CadastroRegrasTagTests` (+7, `Balanco_*` e banco sem a T44). Ajustado: `SomenteEvidenciaLeituraTests.A5_EhAUltima_…` → `A5_VemLogoDepoisDaT43_…` (a A5 deixou de ser a última); `ContarRegras` do teste do cadastro passa a contar a tabela nova.
- **Execução (Release):** relacionados **227/227**; **suíte completa 1862/1862** (1803 + 59); `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261125_113813`) e com `-HistoricoCausal` **0 em 12** (`20261125_114242`); busca de `"TAGnn"` nos arquivos novos e alterados = 0.
- **Nada lê a tabela na detecção;** nenhum cadastro do PK2 gravado; banco real intocado.
- **Rollback:** apagar `TagBalancoMassaIa.cs`, `FluxosBalancoMapa.cs`, a migration T44 (+ `Designer`) e os 2 arquivos de teste novos; reverter `AppDbContext.cs`, `AppDbContextModelSnapshot.cs`, `RegrasTagValidacao.cs`, `RegrasTagArquivo.cs`, `CadastroRegrasTag.cs`, `Cp300Replay.cs`, `README.md`, `CadastroRegrasTagTests.cs` e `SomenteEvidenciaLeituraTests.cs`.

#### 43–45.P2b Medição do preset 2b (2026-11-26; replay offline, sem código nem banco)

- **Dados:** `dados/cp300_preset2b_24h.csv`, preset 2 rodado de novo em 25/11 (TAG76 = 1 de **11:00 a 18:29**) com 24 h limpas antes. Faltam só 2 min (08:19 e 10:53), antes do replay. Histórico de 1.438 pontos por tag na janela móvel (o preset 2 de 18/11 tinha 493).
- **Método:** a rodada `r20b` da 45.5 (base completa: `combr` + congelado, estado, faixa, contador, só regras na TAG34–37, balanço e relação), com o `config/regras/regras_PK2.json`, e o mesmo binário Release (`--no-build`). **Controle:** a mesma base no preset 2 de 18/11 saiu idêntica byte a byte ao `relacao/preset2_r20b.csv`. Saídas em `dados/27_2/preset2b/`.
- **O simulador inverteu as bombas:** a 01 caiu na B-02, e as falhas 03, 04, 06 e 08 têm a B-01 como alvo. **A detecção funcionou na outra bomba.**

  | Falha | Preset 2b | Preset 2 de 18/11 |
  |---|---|---|
  | 01 | **+0, TAG43** (estado, mesmo cadastro) | +0, TAG42 |
  | 03 | +9, TAG23 | +9, TAG23 |
  | 04 | **+17, TAG27** | +25, TAG27 |
  | 06, 08, 12 | não | não |
  | 07 | **não** (balanço com 1 confirmação, +26; ver tarefa 44) | +9, TAG22 |
  | Eventos | **3 de 7** | 4 de 7 |
  | Falsos fora | **47** (TAG26 29, TAG27 4, TAG31 4, TAG32 3, TAG28 2, TAG29 2, TAG30 2, TAG24 1) | 58 |

  - As regras deram 0 falsos fora.
  - A relação confirma na 03 (+27) e na 04 (+36), depois da detecção atual, como no preset 2 de 18/11.
  - A 08 agora cai na TAG34 (só regras) e não é pega: é a limitação de inércia térmica da 43.A5.
- **Decisões da responsável (26/11):**
  - a 07 fica **parcial** e nada muda no balanço (tarefa 44);
  - a TAG23 = TAG42 + TAG43 fica **fechada como não aplicada** (tarefa 42).
- **Limitações:**
  - simulador, uma semente, uma injeção por falha; replay, não a IA real;
  - com as bombas e o nível diferentes, o preset 2b não repete exatamente o preset 2 de 18/11.

### 45. (Produto + detecção, genérico por cadastro) Relação entre tags, configurável pelo cliente — ⏳ **PLANO aprovado em 2026-11-25 (ordem 45.1 → 45.2 → 45.5 → 45.3 → 45.4 → 45.6 → 45.7); feitas 45.1, 45.2 (+ 45.2b) e 45.5 em 25/11: aceite atendido, falha 21 detectada às +22 no replay; 45.3 (calibração e prévia pela API, sem gravar) e 45.4 (aplicar, versões e voltar) feitas em 25/11.** Faltam 45.6 e 45.7, cada uma com aprovação própria. A validação com outra rodada do preset 3 continua pendente (depois da demo). **26/11: rótulos dos estados do equipamento (commit "T45.5", sem push; ver "45.5R" abaixo).** **26/11: extensão planejada (relação dinâmica: τ opcional, entrada com expoente, descontinuidade com sentido configurável) na tarefa 46, plano 46.P; pós-demo, sem código.**

#### 45.P Plano de produto (2026-11-25, só plano)

- **Pedido:** detector genérico por cadastro (`TagsRelacoesIa`), com a busca de séries da T44 reaproveitada (o multivariado em observação **não** é usado). A calibração fica **dentro da API**: dadas a tag prevista, as entradas, uma condição de estado opcional e um período normal, a API devolve uma prévia sem gravar e só grava ao aplicar, com versão e voltar ao anterior, no padrão D2/D3 do perfil. Tela no IAFront no padrão da "Treino do perfil" (D4). O `regras_PK2.json` vira só exemplo para o replay; na demo, a relação é criada pela tela.
- **Regra de detecção:** a regra fixada da conferência, sem a variante "família" (essa foi escolhida depois de ver as falhas).
  - previsto = intercepto + Σ coef·entrada;
  - desvio = média de (real − previsto) em `JanelaMinutos`;
  - para avaliar, os W minutos precisam ter todas as tags e a condição em todos;
  - confirma com |desvio| > `ToleranciaDesvio` em `PersistenciaMinutos` avaliações seguidas, dos dois lados.
  - Evidência independente, `IDetectorDeRegraCadastrada`, "OU", chave `AnomalyDetection:RelacaoTags` (`Habilitado = false`, `ClientesHabilitados = []`, `JanelaMinutosPadrao` 10, `PersistenciaMinutosPadrao` 3).
  - Várias linhas ativas na mesma tag prevista: cada uma é avaliada, e confirma se qualquer uma confirmar.
  - Mensagem só com o cadastro (nome da relação, descrições do `TagContextoIa`): "relação fora do normal; possível erro de medição de uma das tags ou mudança no processo".
- **Cadastro:** tabela `TagsRelacoesIa`. Colunas comuns às da T43/T44: `Id`, `ClienteId`, `TagName` (prevista), `Ativo`, `Observacao`, datas. Colunas próprias:
  - identificação: `Nome` (único por `ClienteId` + `TagName` + `Nome`);
  - modelo: `Entradas` (`tag=coef;…`, parser da T44), `Intercepto`, `Sigma1Minuto`, `ToleranciaDesvio`, `Multiplicador`;
  - condição: `CondicaoEstado` (`tag=valor;…`, nula = sempre; parser novo, porque o da T44 recusa fator 0);
  - janela: `JanelaMinutos` e `PersistenciaMinutos` (nulas = padrão);
  - origem da calibração: `PeriodoInicio`, `PeriodoFim`, `Pontos`, `R2`, `SimulacaoId`;
  - `EquipamentoIaId` opcional.
  - Versões em `TagsRelacoesVersoesIa`: cópia de todas as colunas mais `RelacaoIaId` (sem FK), `Origem` (`calibracao`, `restauracao`, `ativacao`, `desativacao`) e `DataVersao`, como a `PerfisVersoesIa`. Uma migration só aditiva (`T45_RelacaoTags`).
- **API (`api/relacoes-tags`; as rotas existentes não mudam):**

  | Rota | Faz | Respostas |
  |---|---|---|
  | `GET {clienteId}` | lista as relações do cliente (resumo, ativa, data da calibração) | `200` |
  | `GET {clienteId}/{id}` | relação com todas as colunas, `carimbo` e resumo da `versaoAnterior` | `200`, `404 relacao_inexistente` |
  | `GET {clienteId}/estados?tags=…&inicio=…&fim=…` | combinações de valores das tags de estado no período, com minutos e % (só leitura) | `200`, `400` |
  | `POST simular` | `{ clienteId, relacaoId?, nome, tagPrevista, entradas[], condicao[{tag, valor}], inicio, fim }` → prévia sem gravar | `200`, `400 { bloqueios }` |
  | `POST aplicar` | `{ clienteId, simulacaoId }` grava o candidato guardado, sem nova busca | `200`, `409 simulacao_desconhecida_ou_vencida`/`relacao_mudou`, `400` |
  | `POST {clienteId}/{id}/restaurar-anterior` | `{ carimboAtual }`; alterna entre os dois últimos estados (decisão 4 do D3) | `200`, `404 sem_versao_anterior`, `409` |
  | `PATCH {clienteId}/{id}/ativar` / `desativar` | com `{ carimboAtual }` e versão; desativar é o rollback de uma relação nova | `200`, `409` |

  - **Prévia (`200`):**
    - `simulacaoId`, `validaAte` (15 min), `carimboAtual` (`"sem-relacao"` numa relação nova);
    - `candidato`: intercepto, coeficientes por tag, `sigma1Minuto`, `sigmaJanela`, tolerância, multiplicador, janela, persistência, R², pontos;
    - `atual` (com `relacaoId`) para comparar;
    - `serie` por minuto: `dataHora`, `real`, `previsto`, `residuo`, `desvio`, `naCondicao`;
    - `aplicabilidade` (% dos minutos do período com janela avaliável);
    - `folgaPeriodo` (maior |desvio| ÷ tolerância no próprio período);
    - `estadosObservados`, `avisos` e `informacoes` (`{ codigo, mensagem, valor, limite }`, formato do D2b-2).
    - Com bloqueio, o `400` traz só os bloqueios, como no D2b-2.
- **Calibração (pura, sem banco):**
  - série por minuto (último valor do minuto, recorte `[inicio, fim)`, rotina do D2b-2 extraída para um utilitário comum, como já planejado);
  - mínimos quadrados nos minutos com todas as tags e a condição verdadeira;
  - σ robusto (1,4826·MAD) das médias de W minutos inteiramente na condição;
  - tolerância = `Multiplicador` (padrão **6**) × σ.
  - Deve reproduzir o `relacao.py fixar` sobre o CSV (aceite).
  - **Bloqueios:** os do D2a (período, 7 dias, futuro); tag prevista entre as entradas; tag repetida; tag proibida (RC-7) na prevista, nas entradas ou na condição; mais de `EntradasMaximas` (proposta 4); menos de `MinutosMinimos` minutos válidos (**proposta 300, a aprovar**; o treino de 24 h deu 383–595 por estado); entradas redundantes (matriz singular); Bridge sem pontos (mensagem do D2b-1).
  - **Avisos (limites a aprovar, por cliente):** `r2_baixo` (< 0,9); `pouco_aplicavel` (aplicabilidade < 20 %: o estado troca muito); `folga_baixa` (folga > 0,8); `buraco`/`valor_congelado` em qualquer tag (regras do D2b-2); `anomalias_no_periodo` (prevista e entradas); `estados_misturados` (sem condição, com alguma tag de estado do cliente mudando no período).
  - **Configuração:** seção `RelacaoTags:Calibracao` (`Multiplicador`, `MinutosMinimos`, `EntradasMaximas`, `SimulacaoValidadeMinutos` e os limites dos avisos, com `LimitesPorCliente`), padrões na classe, `appsettings.json` sem mudança.
- **Estados das bombas:**
  - Uma relação vale para **uma** condição de estado. Para três estados (só B-01, só B-02, as duas), são três relações, calibradas e versionadas separadamente; a tela tem "duplicar para outro estado".
  - A rota `estados` e a prévia mostram as combinações observadas no período e quantos minutos cada uma tem.
  - Minutos de troca de estado ficam fora naturalmente: a janela precisa estar inteira na condição, na calibração e na execução.
  - **Limitação herdada da conferência:** com a auxiliar ligando e desligando a cada 5–15 min, a relação fica pouco aplicável (21: 7 de 40 min). A prévia mostra isso no aviso `pouco_aplicavel`. A variante que mistura estados na janela fica fora até a validação cega.
- **Escrita e concorrência:**
  - um store de simulação com lock único para as gravações da relação: o `SimulacaoPerfilStore` é extraído para uma base genérica, com o perfil sem mudança de comportamento;
  - toda gravação (aplicar, restaurar, ativar, desativar) copia a linha atual para `TagsRelacoesVersoesIa` na mesma transação;
  - sem a T45 no banco: `500` com o log da migration e nada alterado;
  - o `cadastrar-regras` **recusa** a seção `relacoesTags` (só o replay a lê), para haver um único caminho de escrita com versão.
- **Execução:**
  - o `PredictionContextLoader.CarregarRegras` lê as linhas ativas da tag prevista, só com a chave ligada para o cliente;
  - o `BalancoMassaVazoesService` vira um serviço de séries das regras: balanço sem mudança, mais as entradas e as tags da condição de cada relação; cada tag é buscada uma vez por avaliação; o trecho é cortado em "agora" (`HistoricoCausal`);
  - falha na busca ⇒ regra não aplicada, como na T44.
- **Replay:** `--detector-relacao`; seção `relacoesTags` no `RegrasTagArquivo`. O `regras_PK2.json` ganha, como exemplo, as 3 linhas da família A da conferência (`TAG25 ← TAG33, TAG24`, uma por estado), com a `observacao` "exemplo para o replay; na demo, criada pela tela".
- **Tela (IAFront, Configuração → "Relações entre tags", padrão D4):**
  - lista das relações com ativa/inativa;
  - passos guiados: ① tag prevista → ② entradas e condição (com as combinações observadas) → ③ período (o período validado como sugestão) → ④ prévia → ⑤ aplicar; e voltar ao anterior;
  - prévia: gráfico real × previsto, gráfico do desvio com a faixa ± tolerância, coeficientes, aplicabilidade, folga e avisos;
  - reaproveita `PassoGuiado`, `SeletorPeriodo`, `AvisosSimulacao`, `ConfirmarAlteracaoDialog`, `VoltarAnterior`, `PassoAplicar`, `Ajuda`, `formatar`, `estilo` e `TagTrendChart`. O `TagTrendChart` ganha uma 2ª linha opcional; o desvio usa as `faixas` que já existem;
  - novos: `SeletorEntradas`, `SeletorCondicao`, `services/relacoesTags.ts` com modo de dados falsos (como `treinoPerfil.fake.ts`), rota e item do menu;
  - aplicar, voltar, ativar e desativar só com `VITE_PERMITIR_GRAVAR_RELACAO=1`.
- **Ordem decidida (25/11):** 45.1 → 45.2 → 45.5 → 45.3 → 45.4 → 45.6 → 45.7 (a medição no replay vem antes da calibração pela API).
- **Etapas (sessões; cada uma com aprovação própria, sem commit sem aprovação):**

  | Etapa | O que | Sessões |
  |---|---|---|
  | 45.1 | Migration T45 (2 tabelas), modelos, validação, parsers, seção `relacoesTags` no leitor (replay) e recusa no `cadastrar-regras` | 1 — ✅ **25/11, commit "T45.1"** (ver "45.1" abaixo) |
  | 45.2 | Detector, serviço de séries generalizado da T44, leitura no `PredictionContextLoader`, `--detector-relacao`; regressão do balanço | 1–1,5 — ✅ **25/11, commits `77f760a` (T45.2) e `d6b8e6e` (T45.2b)** (ver "45.2" e "45.2b" abaixo) |
  | 45.3 | Calibração pura + `simular` + `estados` + store genérico | 1–1,5 — ✅ **25/11, commit "T45.3"** (ver "45.3" abaixo) |
  | 45.4 | `aplicar`, versões, `GET`, `restaurar-anterior`, `ativar`/`desativar` | 1 — ✅ **25/11, commit "T45.4"** (ver "45.4" abaixo) |
  | 45.5 | Medição no replay com o exemplo (6 janelas + preset 2, placar) | 0,5 — ✅ **25/11:** `r20` não passou (358 → 364, 58 → 65, cauda); com a 45.2b, `r20b` **passou** (358 → 358, 58 → 58; 21 às +22) (ver "45.5" abaixo) |
  | 45.6 | Tela no IAFront (modo de dados falsos → API local só com prévia → gravar com a variável) | 1,5–2 |
  | 45.7 | Backup e T45 no `ia_config.db` (padrão D3c); ensaio acompanhado pela tela | 0,5–1 |

- **Aceites:**
  - **45.1:** migration `Up`/`Down` e `EnsureCreated`; validação só com invariantes genéricos; busca de `"TAGnn"` = 0.
  - **45.2:** chave desligada ⇒ nenhuma consulta e `Compare-Replay` 12 + 12 com 0 diferenças; testes da T44 sem mudança; no replay, confirmações iguais às do `relacao.py medir` (mesmos minutos); nenhum minuto 1 → 0; critério da decisão 3 da T43.
  - **45.3:** com um histórico falso servindo o `cp300_09a13nov.csv`, coeficientes, σ e tolerância iguais aos do `regras_fixadas.json` (diferença relativa ≤ 1e-6); nunca grava; bloqueios sem buscar no Bridge.
  - **45.4:** os testes do D2b-1/D3 adaptados à relação (id de uso único, 15 min, `409` por carimbo, versão na mesma transação, voltar duas vezes volta ao início, sem a T45 nada muda); os testes do perfil sem mudança com o store genérico.
  - **45.5:** 21 como na conferência (+22; P21 provável); 0 falsos a mais em 09–13/11 e no preset 2.
  - **45.6:** `npm run build` e `npm run lint`; roteiro manual no modo de dados falsos e contra a API local sem gravar.
  - Comum: suíte completa.
- **Decisões da responsável (25/11):**
  1. **aplicar já ativa a relação** (a chave por cliente controla a detecção);
  2. **aprovados** `MinutosMinimos` = 300, `EntradasMaximas` = 4 e os limites dos avisos (R² < 0,9; aplicabilidade < 20 %; folga > 0,8);
  3. **o `cadastrar-regras` recusa relações**; o replay continua lendo a seção `relacoesTags` do JSON;
  4. **chave `AnomalyDetection:RelacaoTags` ligada para o PK2 só em Development** (`appsettings.Development.json`, na 45.7).
- **Riscos:**
  - **Valor de detecção baixo:** na conferência, só a 21 chega ao limite (folga normal 0,998; P21 provável); 02 e 06 não separam. Na demo, o que se mostra é a configuração e a prévia, não uma falha detectada.
  - **Custo no Bridge (corrigido em 25/11 pela responsável):** a relação da TAG25 com condição busca 4 tags por avaliação (TAG33, TAG24, TAG42, TAG43). Depois da tarefa 39, cada requisição leva ~10–30 ms e o ciclo do PK2 é ~7 s, então o acréscimo esperado é pequeno [inferência]. Medir o ciclo no ensaio da 45.7.
  - **Calibração pelo cliente:** um período contaminado dá uma tolerância errada. Só avisos protegem; o voltar desfaz.
  - **Aplicabilidade baixa** com estados que trocam muito.
  - **Atribuição:** o alarme cai na tag prevista, mas a falha pode estar em qualquer tag da relação.
  - **Migration no banco real:** com backup, no padrão D3c.
  - **IAFront sem testes automáticos:** só build, lint e roteiro manual.
  - **Prazo:** ~7–8 sessões não cabem antes de 30/11 junto com a T43/T44.
- **Rollback:**
  - em execução: chave desligada ou `desativar` pela tela;
  - no banco: a migration é só aditiva;
  - no código: reverter as etapas;
  - no IAFront: reverter os commits da tela.

#### 45.1 Cadastro e versões: o que foi feito (2026-11-25; commit "T45.1", sem push)

- **Migration `20261125163107_T45_RelacaoTags`**, gerada com `dotnet ef migrations add` numa cópia do repositório no scratchpad, sem nenhum `.db`; só aditiva.
  - Tabela `TagsRelacoesIa`: colunas do plano, índice único (`ClienteId`, `TagName`, `Nome`), FK opcional `EquipamentoIaId` → `EquipamentosIa` com `Restrict` e CHECKs `ToleranciaDesvio > 0`, `Sigma1Minuto > 0`, `Multiplicador > 0`, `Entradas` e `Nome` não vazios.
  - Tabela `TagsRelacoesVersoesIa`: cópia de todas as colunas mais `RelacaoIaId`, `Origem` e `DataVersao`, sem FK, índice (`ClienteId`, `RelacaoIaId`).
  - `Down` apaga só as 2 tabelas. Snapshot: 194 linhas acrescentadas, 0 removidas.
  - **Não aplicada em nenhum banco real** (`ia_config.db*` com o mesmo SHA-256 antes e depois).
- **Modelos:**
  - `Models/TagRelacaoIa.cs`;
  - `Models/TagRelacaoVersaoIa.cs`, com `CopiarDe`/`ParaRelacao` no padrão do `TagPerfilVersaoIa` e `OrigemVersaoRelacao` (`calibracao`, `restauracao`, `ativacao`, `desativacao`; validada no código, sem CHECK);
  - `AppDbContext`: 2 `DbSet` e configuração.
  - Período, pontos, R² e `SimulacaoId` fazem parte da própria relação e vêm na cópia; `Origem`/`DataVersao` descrevem a operação que substituiu o conteúdo.
- **Parsers** (Engine, `src/IAApi.Engine/Detection/RegrasTag/`):
  - **`ListaTagNumero`**: parser comum de `tag=número;...`, extraído do `FluxosBalancoMapa` da T44, que passou a usá-lo **com as mesmas mensagens e a mesma ordem** (travadas antes da extração por `ListaTagNumeroTests`, 14 casos, verdes no código antigo e no novo);
  - **`EntradasRelacaoMapa`** (`tag=coeficiente`, ≠ 0);
  - **`CondicaoEstadoMapa`** (`tag=valor`, zero permitido; −0 vira 0);
  - formatação canônica em "R".
- **Validação** (`RegrasTagValidacao.Validar(TagRelacaoIa)`), só invariantes genéricos:
  - nome obrigatório (até 100);
  - entradas válidas; a prevista não é entrada nem faz parte da condição; uma tag não fica na condição e nas entradas;
  - intercepto finito; σ, tolerância e multiplicador > 0;
  - janela e persistência entre 1 e 1440;
  - período completo e crescente; pontos ≥ 1; R² finito ≤ 1; equipamento > 0.
  - O limite de 4 entradas e os 300 minutos são da calibração (45.3), não da linha.
- **Arquivo** (`RegrasTagArquivo`):
  - seção `relacoesTags`; obrigatórios `nome`, `entradas`, `intercepto`, `sigma1Minuto`, `toleranciaDesvio` e `multiplicador`;
  - tag + nome repetidos recusados, sem diferenciar caixa: `Mapear` ganhou uma chave opcional, e as outras seções não mudam;
  - tag proibida na prevista, nas entradas e na condição;
  - forma canônica;
  - a relação conta como regra para `somenteEvidenciaIndependente` e na mensagem "nenhuma regra";
  - `RegrasTagPlano.Relacoes`; `Tags` não inclui as relações (45.2).
- **`cadastrar-regras`** (decisão 3): arquivo com `relacoesTags` é **recusado inteiro antes de abrir o banco** (`ArgumentException`, código 2, nada feito; conferido pela linha de comando com um banco vazio no scratchpad). Linhas de `TagsRelacoesIa` não contam na carga única e não são tocadas por `--desativar`/`--remover`.
- **Replay:** `--regras` lê e valida a seção (erro nela derruba o replay; rótulo TAG60–TAG81 recusado), mas nada é gravado até a 45.2 (`Relacoes = []` no filtro): saída e log iguais. README §2.7.
- **Testes novos: 88** (offline; SQLite em memória ou temporário; nomes fictícios, fora as tags do CSV sintético do replay):
  - `ListaTagNumeroTests` (14);
  - `RelacaoTagsMigrationTests` (8);
  - `RelacaoTagsValidacaoTests` (62): mapas com mensagens exatas, linha, arquivo, versão com paridade de colunas por reflexão e ida e volta em todas as colunas;
  - `CadastroRegrasTagTests` (+3, `Relacao_*`);
  - `Cp300OfflineReplayRegrasTests` (+1).
  - Ajustado: `BalancoMassaMigrationTests.T44_EhAUltima_…` → `T44_VemLogoDepoisDaA5_…` (a T44 deixou de ser a última).
  - Mutações temporárias, com os arquivos restaurados e conferidos com `cmp`: sem a recusa no `cadastrar-regras` ⇒ 2 falham; sem a chave tag + nome ⇒ 1 falha.
- **Execução (Release):**
  - relacionados **492/492**;
  - **suíte completa 2000/2000** (1912 + 88);
  - `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261125_133831`) e com `-HistoricoCausal` **0 em 12** (`20261125_134306`);
  - busca de `"TAGnn"` em `Services`, `src`, `Controllers`, `Models`, `Configuration` e `Data` = **0**.
- **Nada lê as tabelas na detecção;** nenhuma chave nova; banco real intocado; `regras_PK2.json` sem mudança (o exemplo entra na 45.2).
- **Rollback:** reverter o commit "T45.1" (migration só aditiva, não aplicada em banco real).

#### 45.2 Detector: o que foi feito (2026-11-25; commit `77f760a`, sem push)

- **Detector** (`src/IAApi.Engine/Detection/RelacaoTagsDetector.cs`): evidência independente e `IDetectorDeRegraCadastrada` (aplicável só na tag prevista com linha cadastrada).
  - Lê `DetectorInput.Regras.Relacoes`, uma regra por linha ativa, em ordem de `Id`.
  - **Por relação:**
    - resíduo = real − (intercepto + Σ coeficiente × entrada);
    - desvio = média do resíduo nos `JanelaMinutos` minutos que terminam em E, avaliável só com todas as tags presentes e a condição de estado (|valor − cadastro| ≤ `ToleranciaCondicao`, padrão 0,001) em todos os minutos;
    - confirma com |desvio| > tolerância em `PersistenciaMinutos` janelas seguidas, dos dois lados.
  - **Várias relações na tag:** "OU" entre elas; aplicável se alguma for avaliável na janela do minuto da leitura.
  - **Não aplicável:** sem a linha ⇒ `NoRegisteredRule`; chave desligada ou cliente fora ⇒ `ClientNotEnabledForDetector`; histórico curto ⇒ `InsufficientHistory`; minuto faltando ⇒ `NoContiguousHistory`; fora da condição ou séries não lidas ⇒ `DetectorReturnedNotApplicable`.
  - **Causalidade:** só pontos até a hora da leitura.
  - **Mensagem** (na `Explicacao`) só com o cadastro e as leituras: nome da relação, equipamento, tags de entrada e a frase "possível erro de medição de uma das tags ou mudança no processo".
  - Nada fixo no código.
- **Chave** `AnomalyDetection:RelacaoTags` (`RelacaoTagsOptions`): `Habilitado = false`, `ClientesHabilitados = []`, `JanelaMinutosPadrao` 10, `PersistenciaMinutosPadrao` 3, `ToleranciaCondicao` 0,001, com validador. DI: `AddEvidenciaIndependente<RelacaoTagsOptions>`, depois do balanço. `appsettings` sem mudança (a ligação no PK2 em Development é a 45.7).
- **Leitura** (`PredictionContextLoader.CarregarRegras`): só com a chave ligada para o cliente.
  - Linha inválida no banco ou com entrada ou tag da condição proibida ⇒ só aquela relação fica de fora (com log).
  - Sem relação, `Relacoes` = o vazio padrão (resultado igual ao de antes).
- **Séries:** o `BalancoMassaVazoesService` virou `SeriesRegrasService` (`git mv`; caminho e mensagens do balanço iguais).
  - Busca também as entradas e as tags da condição, cada tag uma vez, de `agora − max(janela + persistência)` até `agora`.
  - Falha ⇒ todas as relações da tag sem séries (não aplicáveis).
  - O `PredictionService` chama o serviço quando há balanço ou relação (rótulo de desempenho `Prediction.SeriesRegras`).
- **Replay:** `--detector-relacao`; as relações do `--regras` vão **só para o banco em memória** (prevista no replay; entradas e condição vêm do CSV).
  - A linha `Regras (--regras)` ganha `, relacao entre tags N (...)` só com N > 0.
  - Prevista fora do replay ⇒ linha no log.
  - README §2.7.
- **Exemplo do PK2** (fora do código): seção `relacoesTags` no `dados/27_2/estado/regras_PK2.json` (SHA-256 `25230838…845D`; cópia anterior `dados/27_2/relacao/regras_PK2_antes_45.json`).
  - São as 3 linhas da família A do `regras_fixadas.json` (TAG25 ← TAG33, TAG24, uma por estado das bombas), com a origem na `observacao`.
  - Só para o replay; o `cadastrar-regras` recusa.
- **Testes novos: 66** (offline):
  - `RelacaoTagsDetectorTests` (contas, persistência, condição, várias relações, falta de dados, causalidade, chave, ensemble com "OU" e sem 1 → 0, DI);
  - `RelacaoTagsLeituraTests` (loader e serviço de séries; balanço e relação na mesma tag);
  - `Cp300OfflineReplayRelacaoTests` (decisão = antes OU a regra calculada no teste; sem a chave, saída byte a byte; prevista fora do replay).
  - Ajustados: `BalancoMassaLeituraTests` (nome do serviço) e o teste da 45.1 do replay (a relação agora é gravada; log com a relação).
  - Mutações temporárias, com o arquivo restaurado: só um lado ⇒ 3 falham; condição ignorada ⇒ 6 falham.
- **Execução (Release):**
  - **suíte 2066/2066**;
  - `Compare-Replay` **0 em 12** (`dados/rc2_rodadas/20261125_140731`) e com `-HistoricoCausal` **0 em 12** (`20261125_141124`);
  - busca de `"TAGnn"` = 0; banco real intocado.

#### 45.5 Medição no replay (2026-11-25; `dados/27_2/relacao/resumo.md`)

- **Método:** o da T44 (`b20`): mesmas 6 janelas e argumentos (`rodar_45.py`).
  - `b20n` = `b20` com o código e o arquivo de regras novos, sem `--detector-relacao`: **idêntica byte a byte à `b20`** nas 6 janelas.
  - `r20` = `b20n` + `--detector-relacao`.
  - Conferência em Python com o cadastro: `conferencia/relacao_conf.py`.
- **`r20`:**
  - 0 minutos 1 → 0;
  - confirmações = conferência (23 e 45, mesmos minutos);
  - mas falsos fora **358 → 364** e **58 → 65**, e a decisão 9 recusou a TAG25;
  - os 13 a mais são a **cauda** depois das falhas 03, 04, 20 e 24 (a média de 10 min ainda carrega a falha);
  - a 21 seguiu não detectada: TAG25 excluída pela P21 pelos alarmes de 15:52–15:53, cauda da 20.
- **Decisão da responsável (25/11):** aplicar a regra aprovada no contador de vida (A2), como princípio de desenho comum, sem mudar janela, tolerância nem os 6 σ ⇒ 45.2b.

#### 45.2b Relação desliga quando volta ao normal (2026-11-25; commit `d6b8e6e`, sem push)

- **Regra:** a relação só confirma se as janelas **e** o resíduo do minuto da leitura estiverem fora da tolerância, **no mesmo sentido**. Quando a relação volta ao normal, o alarme desliga no mesmo minuto.
- **Ordem seguida:**
  1. Regra fixada no script da conferência antes do código (`relacao_conf.py --ultimo-minuto`; sem a opção, saída idêntica à v1).
  2. Medida na conferência: fora das falhas **13 → 0**. Por falha: 03 13 min (+27), 04 3 min (+37), 20 10 min (+20) e 24 24 min (+6), todas iguais; **21 com 4 min em vez de 5**, ainda a partir de +22 (perde só 16:38).
  3. Implementada no detector.
- **Código:** `RelacaoTagsDetector` (condição no fim da avaliação de cada relação; métrica `ultimoMinutoForaDaTolerancia`; a mensagem sem confirmação diz se o último minuto ficou dentro ou fora).
- **Testes:** +7, entre eles **`RelacaoVoltaAoNormal_AlarmeDesligaNoMesmoMinuto`**; os casos de mesmo sentido, sentido oposto e igual à tolerância; bilateral. A regra do teste do replay ganhou a condição (confirmações 14 → 9 no CSV sintético).
  - Mutação temporária (sem a condição) ⇒ 6 falham; arquivo restaurado e conferido.
- **Execução (Release):** **suíte 2073/2073**; `Compare-Replay` **0 em 12** (`dados/rc2_rodadas/20261125_145042`) e com `-HistoricoCausal` **0 em 12** (`20261125_145502`).
- **Medição `r20b`** (`rodar_45b.py`, base `b20`):
  - 0 minutos 1 → 0;
  - confirmações = conferência (**16 = 16** e **38 = 38**, mesmos minutos; 0 nas outras janelas);
  - falsos fora **358 → 358** e **58 → 58**; decisão 9 com **20 de 20 tags aceitas**;
  - **falha 21 detectada às +22** (16:34, TAG25; P21 aplicada, nenhuma tag excluída); eventos 09–13/11 **7 → 8 de 11**;
  - 03, 04, 20 e 24: a relação confirma **depois** da detecção atual (03 +27 contra +9; 04 +37 contra +25; 20 +20 contra +10; 24 +6 contra +0); placar igual nessas falhas;
  - 06 e 02: 0 confirmações.
- **Limitações:** simulador, uma semente; replay, não IA real; folga normal de 0,998 da tolerância (10/11 23:53, conferência); aplicabilidade baixa com a auxiliar alternando (21: 7 de 40 min); a 21 tem 4 min seguidos (mínimo 3). A validação com outra rodada do preset 3 continua pendente (depois da demo).
- **Rollback:** chave desligada (padrão); no código, reverter `d6b8e6e` e `77f760a`; no replay, tirar a seção `relacoesTags` do `regras_PK2.json` (cópia anterior guardada).

#### 45.3 Calibração e prévia: o que foi feito (2026-11-25; commit "T45.3", sem push)

- **Rotas** (`Controllers/RelacoesTagsController.cs`, `api/relacoes-tags`; nenhuma rota existente muda; a `api/tags/{tag}/relacoes` é outra coisa):
  - `GET {clienteId}/estados?tags=a,b&inicio=&fim=`: combinações de valores das tags no período, com minutos, % dos minutos do período e minutos sem leitura;
  - `POST simular`: `{ clienteId, relacaoId?, nome, tagPrevista, entradas[], condicao[{tag, valor}], inicio, fim }` → prévia (`200`) ou `400` só com os bloqueios (como no D2b-2); pedido mal formado → `400 { erro }`.
- **Nunca grava:** o banco só é lido (`AsNoTracking`); aplicar é a 45.4.
- **Dados:** uma busca por tag pelo caminho normal (`IHistoricoService.BuscarHistoricoPorPeriodo`), recorte `[inicio, fim)`, 1 ponto por minuto (`AvisosTreinoPerfil.MontarSeriePorMinuto`, a rotina do D2b-2).
- **Calibração pura** (`Services/RelacoesTags/CalibracaoRelacaoTags.cs`), o método do `relacao.py fixar`: mínimos quadrados (equações normais com Gauss-Jordan e pivô parcial, na mesma ordem de contas do script); σ robusto 1,4826·MAD; tolerância = multiplicador (6) × σ das médias de W min inteiramente válidas; R²; aplicabilidade (% dos minutos do período com janela avaliável); folga (maior |desvio| ÷ tolerância). Janela, persistência e tolerância da condição = padrões da chave `AnomalyDetection:RelacaoTags` (10, 3, 0,001), gravados explícitos no candidato.
- **Serviço** (`RelacaoTagsCalibracaoService`), com códigos estáveis:
  - **bloqueios antes da busca** (o Bridge não é chamado): período invertido, no futuro e acima de 7 dias (D2a); `prevista_nas_entradas`; `tag_repetida` (nas entradas, na condição, prevista na condição, tag na condição e nas entradas); `tag_proibida` (RC-7, na prevista, nas entradas e na condição); `entradas_demais` (> 4); `cadastro_invalido` (validação da 45.1 numa linha provisória, por exemplo nome > 100);
  - **depois da busca:** `bridge_sem_pontos` (mensagem do D2b-1 com a tag e `detalheBridge`; a busca para); `minutos_insuficientes` (< 300); `entradas_redundantes` (Cholesky da correlação das entradas, 1 − R² < 1e-10; pega entrada constante);
  - **acrescentados (não estavam na lista aprovada; necessários para a linha ser válida/gravável):** `relacao_inexistente`, `relacao_de_outra_tag` e `nome_repetido` (com `relacaoId` ou nome já usado na tag), `sem_janela_avaliavel` (nenhuma janela de W min na condição) e `variacao_nula` (σ ≤ 1e-9 × maior |prevista|: ajuste exato);
  - **avisos:** `r2_baixo` (< 0,9), `pouco_aplicavel` (< 20 %), `folga_baixa` (> 0,8), `buraco` (por tag, qualquer tag da relação), `valor_congelado` (por tag, **só prevista e entradas**: na condição o estado constante é o esperado), `anomalias_no_periodo` (prevista e entradas), `estados_misturados` (sem condição, com as tags de `TagsEstadosEquipamentoIa` ativas do cliente mudando no período);
  - **informações:** `minutos_na_condicao`; `estados_nao_conferidos` (tag de estado sem pontos; não bloqueia);
  - `estadosObservados`: das tags da condição; sem condição, das tags de estado do equipamento do cliente;
  - `atual` (com `relacaoId`) e `carimboAtual` (`"sem-relacao"` numa relação nova); sem a tabela T45 no banco ⇒ exceção (500) com o log da migration `T45_RelacaoTags`, nada alterado.
- **Configuração:** seção `RelacaoTags:Calibracao` (`RelacaoTagsCalibracaoOptions`: `Multiplicador`, `MinutosMinimos`, `EntradasMaximas`, `DuracaoMaximaDias`, limites dos avisos, `LimitesPorCliente` campo a campo, `SimulacaoValidadeMinutos` 15), padrões na classe, `appsettings.json` sem mudança.
- **Store genérico:** `SimulacaoStore<T>` (`Services/SimulacaoStore.cs`) extraído do `SimulacaoPerfilStore`, que virou subclasse com o mesmo `Registrar` e o mesmo comportamento (dicionário, validade inclusiva, uso único, limpeza das vencidas, lock por store). `SimulacaoRelacaoStore` guarda o candidato imutável (`CandidatoRelacao`), a relação de origem e o carimbo, por 15 min. DI: serviço `Scoped`, store `Singleton`.
- **Carimbo:** `CarimboLinha` (cálculo extraído do `PerfilTagService.CalcularCarimbo`, mesmo hash do perfil, conferido contra cópia congelada do código anterior); na relação, só colunas simples (sem a navegação do equipamento).
- **Testes novos: 54** (offline; SQLite em memória, histórico falso por tag, nomes fictícios):
  - `RelacaoTagsCalibracaoTests` (53): prévia, recorte (inclusive fim no meio do minuto), condição, nunca grava, `relacaoId`, cada bloqueio (os de antes da busca com 0 chamadas ao histórico), limites por cliente, avisos e informações, validade de 15 min e da configuração, store (uso único, vencidas, locks independentes do perfil), carimbos, rota `estados`, controller, DI;
  - `RelacaoTagsCalibracaoCsvTests` (1), **aceite**: histórico falso servindo o `dados/cp300_09a13nov.csv`, as 10 linhas do `regras_fixadas.json` (A, B e C) com `n` e `nW` exatos; diferença relativa **≤ 1e-6 contra a precisão total** (maior: 9,9e-15) e dentro do arredondamento gravado no JSON (6 casas nos coeficientes, 4 em tolerância, σ e R²). Fica **ignorado** (não aprovado) se faltar um dos arquivos de `dados/` (fora do git).
  - **Por que duas comparações:** o JSON é arredondado, e o próprio `relacao.py` em precisão total difere dele em até 2e-5 (relativo); a referência em precisão total foi gerada pelas funções do script (`dados/27_2/relacao/calibracao_45_3/referencia_45_3.py` → `referencia_precisao_total.json`).
  - **Período:** o treino do script é fechado `[12/11 15:00, 13/11 15:00]`; na API o recorte é `[inicio, fim)`, então o teste usa fim = 13/11 15:01 (mesmos 1.441 minutos).
  - No CSV, só B/ambas31 e B/ambas32 têm avisos (`r2_baixo` e `folga_baixa`; R² 0,60 e 0,51); as 3 linhas da família A (as do exemplo do replay) saem sem aviso, aplicabilidade 22–37 %, folga 0,38–0,49.
  - Mutações temporárias, com os arquivos restaurados e conferidos com `cmp`: condição ignorada ⇒ 6 falham (inclusive o do CSV); fim inclusivo no recorte do serviço ⇒ 1 falha (só aparece com fim fora do minuto exato; com fim no minuto, o cálculo também corta).
- **Execução (Release):** suíte completa **2127/2127** (2073 + 54; 0 ignorados, o teste do CSV rodou); `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261125_153940`) e com `-HistoricoCausal` **0 em 12** (`20261125_154407`).
- Nada lê o store nem a seção na detecção; nenhuma chave nova da detecção; banco real intocado; busca de `TAGnn` nos arquivos novos = 0.
- **Limitações:** a rota `estados` não limita o número de tags (cada uma é uma busca de até 7 dias); a `simular` busca as tags de estado do cliente quando não há condição (buscas a mais); simulador, não planta.
- **Rollback:** reverter o commit "T45.3" (nada no banco; sem chave nova; o store do perfil volta à classe única).

#### 45.4 Aplicar, versões e voltar: o que foi feito (2026-11-25; commit "T45.4", sem push)

- **Rotas novas** (`api/relacoes-tags`; as da 45.3 e as antigas não mudam; teste de rotas: cada caminho cai numa única ação):
  - `GET {clienteId}`: lista (id, nome, prevista, ativa, entradas, condição, tolerância, R², período, data da calibração = `DataAtualizacao` ou `DataCriacao`);
  - `GET {clienteId}/{id}`: todas as colunas, `carimbo` e resumo da `versaoAnterior`; `404 relacao_inexistente`;
  - `POST aplicar` `{ clienteId, simulacaoId }`: `200`; `400` (id mal formado ou de outro cliente, sem consumir o id); `409 simulacao_desconhecida_ou_vencida` (desconhecido, vencido, já usado, perdido num reinício) ou `relacao_mudou` (carimbo diferente do da prévia, relação apagada, ou nome usado por outra relação da tag desde a prévia; o id é consumido);
  - `POST {clienteId}/{id}/restaurar-anterior` `{ carimboAtual }`: alterna entre os dois últimos estados (decisão 4 do D3); `400` sem carimbo, `404 relacao_inexistente`/`sem_versao_anterior`, `409 relacao_mudou` (inclusive nome da versão em uso por outra relação);
  - `PATCH {clienteId}/{id}/ativar` e `desativar` `{ carimboAtual }`: `200` (com `alterado = false` e sem versão se a relação já estava no estado pedido), `400`, `404`, `409`.
  - Toda gravação responde com o mesmo formato do `GET` da relação (`relacao`, `carimbo`, `versaoAnterior`), mais `mensagem`, `acao` e `alterado`.
- **Serviço** `RelacaoTagsGravacaoService` (`Scoped`), no padrão do D3a/D3b do perfil:
  - lock único do `SimulacaoRelacaoStore` em todas as gravações e consultas;
  - **aplicar grava exatamente o candidato guardado**, sem nova busca nem recálculo, e **deixa a relação ativa** (decisão 1). Relação nova: linha criada, sem versão (desativar é o rollback). Recalibração: a linha atual vai para `TagsRelacoesVersoesIa` (origem `calibracao`) **antes** de ser alterada, na mesma transação; ficam o `Id`, a tag, o equipamento, a observação e a data de criação;
  - voltar: a versão de maior `Id` da relação volta para `TagsRelacoesIa` (todas as colunas, menos o `Id`) e a linha em uso vira versão `restauracao`;
  - ativar/desativar: versão `ativacao`/`desativacao`;
  - falha ao salvar ⇒ nada gravado (a transação é desfeita e as alterações saem do contexto); sem as tabelas da T45 ⇒ exceção (500) com o log da migration `T45_RelacaoTags`.
- **Limite da rota `estados`** (pedido de 25/11): `RelacaoTags:Calibracao:Limites:TagsEstadosMaximas` (também por cliente); nulo = `EntradasMaximas` + 4 (padrão 8). Acima do limite: `400` com o bloqueio `tags_demais`, sem buscar no Bridge.
- **Testes novos: 34** (`RelacaoTagsGravacaoTests`; offline; SQLite em memória e histórico falso; nomes fictícios), no padrão do D2b-1/D3a/D3b: aplicar (coluna a coluna igual ao candidato; relação nova sem versão; recalibração com versão e ativa), uso único, 15 min (vale no limite, vence 1 tick depois), id desconhecido e reinício, outro cliente sem consumir, relação mudada/apagada/nome tomado (409), sem a tabela de versões (nada gravado, log da T45), voltar (igual à versão; duas vezes volta ao início; depois de desativar reativa; recusas sem mudança), ativar/desativar com versão e sem versão quando já está no estado, lista e consulta, limite da rota `estados` (padrão 8; configurável; acompanha as entradas), controller (códigos de resposta) e rotas.
  - **Ponta a ponta em SQLite temporário** (arquivo em `%TEMP%`, `Migrate()` com a cadeia real de migrations, apagado no fim): antes, o detector não tem regra; `simular` → `aplicar` (requisições e contextos separados, mesmo store) → o `PredictionContextLoader` lê a relação com os valores do candidato → o `RelacaoTagsDetector` (chave ligada só no teste) fica aplicável e sem anomalia no normal e confirma com a relação quebrada (+5 na prevista); depois de `desativar`, volta a não ter regra.
  - Mutações temporárias, com o arquivo restaurado e conferido com `cmp`: aplicar sem guardar a versão ⇒ 6 falham; voltar sem guardar a linha em uso ⇒ 3 falham; aplicar sem ativar ⇒ 1 falha.
- **Execução (Release):** suíte completa **2161/2161** (2127 + 34); `Compare-Replay.ps1 -Configuracao Release -SemBuild` **0 diferenças em 12** (`dados/rc2_rodadas/20261125_160412`) e com `-HistoricoCausal` **0 em 12** (`20261125_160914`).
- Banco real intocado; nenhuma chave da detecção mudou (a ligação do PK2 em Development é a 45.7); busca de `TAGnn` nos arquivos novos = 0.
- **Limitações:** o restaurar não confere se o equipamento da versão ainda existe (FK; apagar equipamento com relação é raro); `simular` sem condição ainda busca as tags de estado do cliente.
- **Rollback:** em execução, `desativar` (ou a chave desligada); no código, reverter o commit "T45.4".

#### 45.4b Campo tag nos avisos e rota das tags de estado (2026-11-25; commit "T45.4b", sem push)

Pedido pelo plano da tela (IAFront).

- **Campo `tag` nos avisos da prévia** (`POST simular`): os avisos agora usam o tipo `AvisoRelacaoTags` (`codigo`, `mensagem`, `valor`, `limite`, `tag`). `tag` é preenchido em `buraco` (qualquer tag da relação, inclusive da condição) e `valor_congelado`; nos outros (`r2_baixo`, `pouco_aplicavel`, `folga_baixa`, `anomalias_no_periodo`, `estados_misturados`) fica `null`. Código e mensagem não mudam. Os bloqueios e as informações continuam no formato do D2b-2.
  - **Por que um tipo próprio, e não um campo no `AvisoTreinoPerfil`:** esse tipo é usado também na resposta do perfil (D2b-2). Um campo novo nele mudaria aquele contrato.
- **Rota nova `GET api/relacoes-tags/{clienteId}/tags-estado`** (`RelacaoTagsCalibracaoService.ListarTagsEstado`): lista as tags de estado que já estão no cadastro do cliente. Entram as de `TagsEstadosEquipamentoIa` (ativas ou não, com `equipamentoIaId` e o nome do equipamento) e as tags de estado dos regimes operacionais (`TagRegime` da configuração e dos componentes 2..N, com as tags analisadas que as usam em `tagsDosRegimes`).
  - Só lê o banco (`AsNoTracking`); o Bridge não é chamado.
  - Tags proibidas do cliente ficam de fora (a prévia as bloquearia).
  - Comparação sem caixa e sem espaços nas pontas; ordem ordinal.
  - Nenhum nome de tag no código.
  - Respostas: `200`; `400` sem `clienteId`.
- **Testes novos: 9** (offline; SQLite em memória e histórico falso; nomes fictícios):
  - 8 em `RelacaoTagsAvisosETagsEstadoTests`: tag em buraco e congelado (código, mensagem, valor e limite como antes), buraco na tag da condição, tag nula nos outros avisos, JSON (`tag` presente e `null`; perfil, bloqueios e informações sem o campo), rota com equipamento e regimes (outro cliente fora; regime inativo entra), lista vazia e tags proibidas, nada gravado, controller;
  - 1 caso novo no teste de rotas (cada caminho cai numa única ação).
- **Execução (Release):** suíte completa **2170/2170** (2161 + 9). `Compare-Replay.ps1 -Configuracao Release`: **0 diferenças em 12** (`dados/rc2_rodadas/20261125_165513`) e com `-HistoricoCausal` **0 em 12** (`20261125_170130`).
- Banco real intocado; nenhuma chave da detecção mudou.
- **Rollback:** reverter o commit "T45.4b".

#### 45.5R Rótulos dos estados do equipamento (2026-11-26; commit "T45.5: rótulos dos estados do equipamento", sem push)

Pedido pela tela: mostrar "Bomba B-01 = Operando" em vez de "= 2". **Nome:** o commit usa "T45.5" como pedido; esta seção é "45.5R" para não se confundir com a "45.5 Medição no replay".

- **Cadastro:** coluna nova `TagEstadoEquipamentoIa.RotulosEstados` (texto opcional, `valor=rótulo;…`, mesma sintaxe e mesmo parser de `EstadosAnomalos`; nulo = sem rótulos). `EstadosAnomalos` não muda.
  - **Migration `20261126145232_T45_5_RotulosEstados`** (gerada com `dotnet ef migrations add`, que não abre o banco): só `AddColumn` nulo; `Down` só tira a coluna. Snapshot: 3 linhas acrescentadas. Sem CHECK (no SQLite exigiria reconstruir a tabela).
  - **Validação** (`RegrasTagValidacao`): sintaxe, valor repetido, tolerância que casa dois valores, e o mesmo valor com rótulo diferente do de `EstadosAnomalos` (a tela e a mensagem do detector mostrariam textos diferentes). Rótulos que não incluem o valor anômalo são aceitos.
  - **Arquivo de regras e `cadastrar-regras`:** campo `rotulosEstados` aceito em `estadoEquipamento` (vazio = nulo; gravado na forma canônica); `--listar` mostra `Rotulos=…` só quando houver (descrição das outras linhas igual). O subcomando passa a exigir a migration T45_5 (mensagem clara, nada gravado), no padrão de A5 e T44.
- **Rotas (só leitura do banco; Bridge não chamado para os rótulos):**
  - `GET api/relacoes-tags/{clienteId}/tags-estado`: campo `rotulosEstados` (`[{ valor, rotulo }]`, ordem cadastrada) em cada tag; **nulo** sem rótulos, para tag só de regime ou com texto inválido no banco. Linha inativa também devolve os rótulos (são descritivos).
  - `GET api/relacoes-tags/{clienteId}/estados`: cada valor das combinações ganha `rotulo` (casado com a `ToleranciaEstado` da linha; caixa e espaços ignorados na tag); **nulo** fora dos rótulos ou sem cadastro. Tipos próprios (`EstadoObservadoRotulado`, `ValorEstadoRotulado`, `RotuloEstado`) para **não mudar** o `ValorEstado` (condição do pedido) nem a prévia `simular`, que continua sem o campo (mesmo critério da 45.4b).
- **Detecção:** não lê a coluna. O `PredictionContextLoader` projeta só `EstadosAnomalos`, `ToleranciaEstado` e o equipamento; teste com rótulos nulos, válidos, divergentes e inválidos dá a mesma regra, e num banco **sem** a migration a regra é lida como antes.
- **PK2** (`config/regras/regras_PK2.json`): `rotulosEstados` da TAG42/TAG43 (`0=Parada;1=Partindo;2=Operando;3=Parando;4=Falha;5=Manutenção`) e da TAG45 (`0=Fechada;1=Abrindo;2=Aberta;3=Fechando;4=Falha`), do dicionário do CLP (`Docs/Simulador/Tags_CP300_SIM_ANOMALIAS.csv`, W41/W42/W44), com a origem na `observacao`. "Manutenção" com acento (o CSV grafa "Manutencao"). `estadosAnomalos` segue `4=Falha`. O arquivo agora difere da cópia histórica `dados/27_2/estado/regras_PK2.json` (não tocada); READMEs atualizados com o novo SHA-256.
- **Testes novos: 39** (offline; SQLite em memória ou temporário, histórico falso; nomes fictícios, fora o teste que lê o JSON versionado do PK2): `RotulosEstadosTests` (27: validação, arquivo, PK2, `tags-estado`, `estados`, JSON das duas rotas, `simular` sem o campo), `RotulosEstadosMigrationTests` (9: última migration sem mudança pendente, `Up` sobre linha existente, `Down`/`Up`, detector igual com qualquer rótulo e sem a migration) e `CadastroRegrasTagTests` (3: simular/gravar/listar com rótulos, sem o campo grava nulo e a descrição não muda, banco sem a T45_5 recusado). Ajustados: `RelacaoTagsMigrationTests` (a T45 deixou de ser a última) e `RegrasTagMigrationTests` (coluna nova na lista).
- **Execução (Release):** testes relacionados **414/414**; **suíte completa 2209/2209**; `Compare-Replay.ps1 -Configuracao Release` **0 diferenças em 12** (`dados/rc2_rodadas/20261126_120315`) e com `-HistoricoCausal` **0 em 12** (`20261126_120723`). Busca de `"TAGnn"` em `Services`, `src`, `Controllers`, `Models`, `Configuration`, `Data` e `DTOs` = **0**.
- **Banco real intocado:** `ia_config.db*` com o mesmo SHA-256 antes e depois. **A migration não foi aplicada em nenhum banco.** Num banco sem ela, as rotas `tags-estado` e `estados` (que leem a coluna) falham; a detecção não (teste acima). Aplicar a T45_5 no banco local (o estado das migrations dele não foi conferido nesta sessão) é um passo à parte, com aprovação (como a tarefa 35).
- **Rollback:** reverter o commit "T45.5". Num banco onde a migration tiver sido aplicada: `dotnet ef database update T45_RelacaoTags` (tira só a coluna).

#### 45.RT Consulta das regras por tag (2026-11-26; commit "regras-tags: consulta das regras por tag", sem push)

Pedido pela tela (IAFront, `src/services/regrasTags.ts`, contrato combinado antes da rota existir). Vale para as regras das tarefas 43, 44, 45 e 46.

- **Rota nova `GET api/regras-tags/{clienteId}`** (`RegrasTagsController` + `RegrasTagsConsultaService`, `Scoped`): lista pura de `RegrasDaTag` = `{ tagName, somenteRegras, faixaValida?, estadoEquipamento?, contadorVida?, valorCongelado?, balancoMassa?, relacoes }`, no formato do IAFront. Sempre `200`, com lista vazia sem regras (`400` só com `clienteId` em branco, como nas outras rotas).
  - **Controller e serviço novos (e não uma ação no `RelacoesTagsController`):** o prefixo é outro (`api/regras-tags`) e a consulta junta as 6 regras, não só a relação. Nada em paralelo a substituir: o `--listar` do `cadastrar-regras` é da linha de comando e continua.
  - `ligada` = a chave daquela regra (`AnomalyDetection:FaixaValida`, `:EstadoEquipamento`, `:ContadorVida`, `:ValorCongelado`, `:BalancoMassa`) ligada para o cliente, pelo `RegrasTagChaves` (o mesmo da detecção). As relações não têm `ligada`; trazem `ativa` (a linha).
  - **Quais linhas:** das 5 regras por tag, só as **ativas** (as que a detecção lê); das relações, **todas**, com `ativa`. Linha com texto inválido no banco (estados, fluxos, entradas, condição) fica de fora, como na detecção.
  - **Estado:** `estadosAnomalos` com o rótulo do próprio `EstadosAnomalos` (nulo se vazio); `rotulos` = `RotulosEstados` na ordem cadastrada, vazio sem rótulos.
  - **Valor congelado:** só tags com linha ativa em `TagsValoresCongeladosIa`; `minimoMinutos` = o da linha, nulo = `ValorCongelado:MinimoMinutos` da chave. **Limitação (já registrada na G0):** o `ValorCongeladoDetector` ainda não lê o ajuste da tag (A1.2, depois de 30/11); com a chave ligada, ele roda em toda tag contínua com o padrão da chave, com ou sem linha.
  - **Balanço:** `papel` `nivel` na tag de nível e `vazao` em cada tag dos fluxos (com `tagNivel`, campo que não estava no contrato do IAFront; omitido no papel `nivel`). Tag que é nível de um balanço e vazão de outro fica com o papel de nível; vazão em dois balanços fica com o primeiro (ordem de `Id`). `fluxos` na forma canônica.
  - **Relações:** `prevista` na tag da linha e `entrada` em cada tag das entradas (a mesma tag com dois expoentes conta uma vez). A tag da condição não entra.
  - **somenteRegras:** `TagsIaConfig.SomenteEvidenciaIndependente`, num DTO próprio. O `[JsonIgnore]` do `TagIaConfig` continua (teste), e as rotas que devolvem o `TagIaConfig` não mudam. Só entram tags com alguma regra ou com `somenteRegras`.
  - **Tags proibidas** do cliente nunca aparecem; balanço ou relação com alguma tag proibida (nível, vazão, entrada ou condição) sai inteiro, porque a detecção não os aplica.
  - **Banco sem alguma migration:** cada seção é uma consulta própria; falha no banco (`DbException`) ⇒ só aquela seção some, com aviso no log. Sem a T45_5, o estado vem com `rotulos` vazio (a detecção lê o estado sem a coluna). As colunas da T46 não são lidas.
  - Só lê o banco (`AsNoTracking`); o Bridge não é chamado; a detecção não usa o serviço. Comparação de tag sem caixa e sem espaços nas pontas; ordem ordinal.
- **Acréscimo pequeno:** `RegrasTagChaves.ValorCongelado` (as opções, como já existia para o balanço e a relação).
- **Testes novos: 17** (`RegrasTagsConsultaTests`; offline, SQLite em memória com as migrations reais, nomes fictícios): lista vazia e controller; tag só com perfil fora; todas as seções com `ligada` pela chave do cliente (outro cliente ligado não conta) e nada no rastreador; estado sem rótulos; balanço (nível vence vazão); relações (inativa com `ativa = false`, ordem de `Id`, expoente repetido, condição fora); linhas inativas, outro cliente e texto inválido; tags proibidas; grafia diferente da mesma tag; banco só com a T43, banco antes da T43 e banco com a T45 sem T45_5/T46; JSON no contrato do IAFront; `[JsonIgnore]` do `TagIaConfig`; rota numa única ação.
- **Execução (Release):** **suíte completa 2291/2291** (2274 + 17); `Compare-Replay.ps1 -Configuracao Release` **0 diferenças em 12** (`dados/rc2_rodadas/20261126_154407`) e com `-HistoricoCausal` **0 em 12** (`20261126_154754`); busca de `"TAGnn"` em `Services`, `src`, `Controllers`, `Models`, `Configuration`, `Data`, `DTOs` e `Migrations` = **0**. Mutação temporária, com o arquivo restaurado e conferido com `cmp`: balanço sem o filtro de vazão proibida ⇒ 1 falha. Banco real intocado; nenhuma chave da detecção mudou.
- **Rollback:** reverter o commit (sem migration nem configuração nova).

#### 45.7 Ensaio de 30/11: resultados da A5 à A9 na cópia (só registro)

Cópia `dados/t43t46_20261130/ensaio` (A0 a A4 já feitas, migration 40); logs e saídas em `dados/t43t46_20261130/logs`. Banco original **intocado** em todas as fases (3 hashes iguais aos do backup). Simulador, não planta real. Ordem usada: A5, A6, **A8, A7**, A9 (a A8 antes da A7, decisão da responsável).

- **A5 (14:56–14:57):** 3 equipamentos, 8 tags (TAG34–37, 40, 42, 43, 45), 4 contextos (`contador` na TAG40, `digital` na TAG42/43/45), 8 perfis no D2 **sem bloqueio** (1437 de 1440 pontos); avisos `valor_congelado` na TAG42 (278 min), TAG43 (240) e TAG45 (191), previstos. 20 tags com `iaAtiva = true`.
- **A6 (14:58, API parada):** versionado recusado (código 2); 25 regras gravadas (faixa 16, contador 1, estado 3, balanço 1, `somente-evidencia` 4); 2ª gravação recusada (código 1); schema igual.
- **A8 (15:21, com as chaves ligadas e a 05 em andamento; calibração no D2):** 7 prévias sem bloqueio e sem descontinuidade; 7 relações ativas, com os papéis esperados. TAG25: R² 0,991 / 0,993 / 0,978. Temperatura (TAG34, 36, 35, 37): R² 0,884 / 0,797 / 0,876 / 0,713 e tolerâncias 326,8 / 155,6 / 306,8 / 166,1 (conferência de 30/11: 328,9 / 150,7 / 307,0 / 153,8; diferença da TAG36 e da TAG37 não investigada). Avisos `r2_baixo` e `estados_misturados` nas 4.
- **A7 (16:20–16:35, TAG73 = 0 nas amostras, com as 7 relações):** 0 erros de banco, 0 regras ou relações não aplicadas, 0 `RECUSADO`/`FAIL-OPEN`; regime `APLICADO` nas 8 tags; 20 tags em `regras-tags`; rótulos 6/6/5; 0 anomalias em 239 decisões; 0 alarmes na TAG40/42/43/45. As `relacoes` vazias foram conferidas às 15:20, antes da A8.
  - **Ciclo:** 11 ciclos, 20/20, média 14,8 s (9,4 a 31,8 s); **1,25 min por tag** (alerta ~1,5; RC-12 ~1,1). De 15:20 a 16:20, média 12,3 s. Custo das relações não isolado (só 2 ciclos sem elas: 17,5 s e 9,3 s).
  - **Memória:** mínima de **45 MB** às 16:23, média de 801 MB. Na mesma janela rodaram a exportação do CSV (gravado às 16:24) e dois replays em outra sessão (16:24:40 em diante): pode ter piorado o ciclo (hipótese). Há lacuna de amostras entre 16:20 e 16:23.
  - **Não verificado:** relação da condição atual no diagnóstico, aquecimento das relações com τ e a relação da TAG25 com as duas bombas.
- **Alarmes falsos por hora ao vivo (15:51–16:51, configuração completa): 1 alarme, 1,0 por hora** (965 decisões): TAG26 às 16:41, valor 6, pelos detectores da média; 0 das regras novas. Referência: 19,6/h no preset 5 de 19/11, antes das regras.
  - **Ressalva:** 1,0/h com só a B-02 operando e sem troca de bomba na hora inteira (TAG73 = 0 nas amostras, com lacunas em 16:19–16:23 e 16:36–16:40). **Não é comparável direto com os 19,6/h.** Na parada da B-01 às 15:50, logo antes da hora medida, saíram 5 alarmes.
  - **A fazer:** medir de novo em 1/12, por várias horas, **com ciclos de bomba**.
- **A9 (16:53–16:54, 3ª cópia `rollback`, API parada):** `--desativar` deixou 21 regras com `Ativo = 0` e desligou as 4 `somente-evidencia`; `Down` até a T37 (40 → 34, `integrity_check` ok); as 7 tabelas e as colunas novas saíram; **schema igual ao de antes** (61 objetos); as 13 linhas de antes de `TagsIaConfig` e de `PerfisIa` ficaram, mais 8 novas. O rollback **não** tira as tags, os perfis, os contextos e os equipamentos criados pela API.
  - **Cuidado na parte B:** o `Down` da T46 avisou que uma operação (`PRAGMA foreign_keys = 0`) não roda em transação. Interrompido, o banco fica parcialmente revertido e exige correção manual. Ter o backup à mão e não interromper.

#### 45.7 Ensaio de 30/11: ajustes das ferramentas para depois da demo (só registro; nada alterado)

Vistos na subida e na parada da A5 (cópia `ensaio`). Nenhum afetou o banco original (hashes iguais) nem o cadastro. Cada correção exige aprovação própria.

- **Subir-Demo, falso aviso de PID:** "A API que respondeu não é a desta subida (PID 99420, iniciada em 19/11)". A rota respondeu às 14:53:41 e o `iaapi.pid.json` só foi reescrito às 14:53:43 pelo `Start-IAApiComLog`; o Subir-Demo leu o registro antigo. **[confirmado no log]** O dono da 5145 era a API desta subida (PID 30944). Proposta: esperar o `demo_api.status.txt` = "subiu" antes de ler o registro.
- **Subir-Demo, "1 tags com regra":** aparece com a lista vazia (a rota respondeu `[]`, A5) **e também com 20 tags** (subida da A7/A8, conferida direto na rota); a tabela "Regra / Ligada" saiu toda "sem regra cadastrada". Ou seja, **o resumo do script não serve para a A7**: usar a rota. **[código]** O resumo usa `@(Invoke-RestMethod ...)` e o PowerShell 5.1 devolve a lista como um objeto só, então o `Count` vira 1 e o aviso "voltou vazio" não aparece. Causa inferida, coerente com os dois casos, não testada. Proposta: desdobrar com `| ForEach-Object { $_ }`.
- **Parar-Demo / Stop-IAApi, código 1 falso:** "PID 30944 ainda está vivo após 15 s" e "janela do IAFront" em aberto, só 3 s depois do pedido; 11 s depois, os dois não existiam mais. Na 2ª chamada, também acusou a janela do log, que logo depois não existia. **[confirmado no log]** O `Wait-Process` voltou antes da saída (causa não investigada; a exceção é engolida pelo `catch` vazio). O `demo.pid.json` ficou no disco.
- **Subir-Demo, `-SemPerguntar` pula todos os avisos:** autorizado só para a memória, seguiu também com o do VS Code (2 janelas). Proposta: uma opção que aceite só o aviso de memória.

#### 45.C Conferência offline (2026-11-25; não aprovada como detector naquele momento)

- **Pedido:** detector genérico de relação entre tags por cadastro: uma tag é prevista a partir de outras por um modelo linear aprendido no período normal 12/11 15:00 → 13/11 15:00. Quando real − previsto fica fora da tolerância por um tempo seguido, é anomalia. Mesmos requisitos das tarefas 43 e 44: coeficientes e tolerância do período normal com multiplicador genérico fixado antes (6 σ); condição de aplicação por estado do equipamento; evidência independente com decisão por "OU"; chave desligada; mensagem só com o cadastro; gabarito só no placar. Só conferência offline (Python stdlib `-I`, sem a IAApi, sem replay, sem banco; simulador, uma semente, uma injeção por falha).
- **Arquivos:** scripts, saídas e `resumo.md` em `dados/27_2/relacao/conferencia/`. A regra foi gravada em `regras_fixadas.json` (SHA-256 `e32df0a7…c721`) **antes de olhar as falhas**, com a previsão física de cada falha. A exploração feita depois de ver as falhas está separada em `explorar_saida.txt`, `detalhar_saida.txt`, `succao_saida.txt` e `p21_saida.txt`.
- **O que já existia (código):** o multivariado (`CP300-B01-Piloto`, TAG27/29/31) é uma distância conjunta de Mahalanobis sobre valores brutos, com limiar fixo 75 (`MultivariateDetector.cs:10`). Não tem tag prevista, persistência nem condição de estado. Fica só observando: a fusão vale só para o PK7 e a promoção está desligada (`appsettings.json:77-99`). Foi treinado com 119 amostras e não roda no replay. **Não serve como base do detector.** Se a tarefa for retomada, a infraestrutura a estender é a da T44 (busca das séries de outras tags com o `HistoricoCausal`, `tag=fator;…`, janela, persistência, não aplicável).
- **Regra fixada:** previsto = b0 + Σ bi·entrada_i, por mínimos quadrados no treino; desvio = média de (real − previsto) em W = 10 min, com a janela inteira na condição; tolerância = 6 σ robusto do desvio no treino; bilateral; N = 3. 10 linhas, uma por estado das bombas (TAG42/TAG43 = (2,0), (0,2), (2,2)):
  - **A:** TAG25 ← TAG33, TAG24;
  - **B:** frequência ← TAG25, TAG24;
  - **C:** TAG25 ← frequência, TAG24.
- **Resultado com a regra fixada:**
  - **0 confirmações** em operação normal e depois de partidas e paradas, no treino, em 09–13/11 fora dele e no preset 2.
  - **Maior folga normal: 0,998 da tolerância na A/B01so em 10/11 23:53.** A causa não foi identificada: não é extrapolação de faixa, e acrescentar a TAG23 como entrada não ajuda.
  - Depois de falhas reais (03, 04, 20, 24) ficam até 11 confirmações por linha.
- **Por falha:**
  - **21 (drift TAG25, preset 3): no limite.**
    - Confirma às **+22**, 5 min seguidos, pico 1,22–1,39 × tolerância. Fica aplicável só em 7 de 40 min, porque a B-02 auxiliar liga e desliga a cada 5–15 min.
    - Exploração feita depois de ver as falhas (linhas da mesma tag juntas, resíduo normalizado, estados misturados na janela): +22, 18 min, pico 2,0 contra 0,8 no normal. **Sem validação cega.**
    - **P21 provável [inferência, placar não rodado]:** a falha 20 deixa confirmações na TAG25 às 15:52–15:53. Isso cai nos 20 min antes da 21 (16:12), então a TAG25 seria excluída e a 21 não contaria no placar.
  - **02 (obstrução do recalque, preset 1): insuficiente.** Aplicável em 9 de 12 min; pico 1,08 num único minuto, sem confirmação. Na exploração, a 02 só aparece com W = 3, e essa configuração dá falso depois de troca de estado (até 7,5 × tolerância). O sinal forte vem na partida da auxiliar (13:37), justamente onde os falsos de transição aparecem.
  - **06 (vazamento no recalque, preset 2): insuficiente, pela física.** Pico ≤ 0,40 na regra fixada e ≤ 0,47 em todas as variantes. O vazamento fica depois do FT-01, então a água perdida é medida como demanda (TAG25 ↑). A bomba vê mais vazão, e frequência, corrente e potência sobem como a curva da bomba manda. Nenhuma relação entre as tags medidas quebra (simulador, MAQ 26: o vazamento entra como consumo da rede).
- **Decisão da responsável (25/11): não implementar agora.** 02 e 06 ficam registradas como limitação. A 21 fica a validar com **outra rodada do preset 3 depois da demo**, medindo a folga normal (0,998 na regra fixada) e o efeito da P21 (cauda da falha 20). Nada implementado; nenhum código, banco ou replay tocado.

### 46. (Produto + detecção, genérico por cadastro; pós-demo) Comportamento físico da tag — 📝 **REGISTRADA em 2026-11-26 (só registro, sem código); depois da demo, com aprovação própria em cada parte; 26/11: modelo lento por estado conferido em duas rodadas e não aprovado; relação dinâmica com a corrente (hipótese da carga) conferida e não aprovada (+24 falsos, todos de cauda ou do degrau do simulador); 08 e 09 encerradas para a demo depois das três tentativas; confirmação com a regra de salto da T44 não passou (0 falsos de outro tipo, mas a 08 é perdida e a 09 atrasa); regra de descontinuidade só por queda também não passou (08 detectada, (b) e (c) zerados, mas a 09 é excluída pela P21); decisão da responsável (26/11): 08 validada offline (conferência) com a regra de queda, implementação pendente; 09 não detectada; plano da extensão da relação entre tags feito (46.P, sem código, pós-demo)**
- **Origem:** falhas 08 e 09 não detectadas por inércia térmica (43.A5). A média não separa o aquecimento da falha do transitório térmico normal, e o regime por estado não descreve uma tag que demora a chegar ao equilíbrio (43.A5a: TAG34 em 454 logo depois da troca 450 → 380, contra média de 363 da chave). A TAG23 na tarefa 42 (fechada) mostrou o mesmo problema com nível e vazão.
- **Partes:**
  1. **Campo de comportamento por tag:** `rápido`, `lento`, `acumulador`, `estado` ou `contador`, configurável pela tela. Hoje existe o `TagContextoIa.TipoRepresentacao` (`contador`, `digital`); antes de criar campo novo, avaliar se ele pode ser estendido (regra do CLAUDE.md).
  2. **Importador genérico do dicionário de tags do CLP:** traz descrição, unidade, escala e um comportamento sugerido, e o usuário confere antes de gravar. Ponto de partida: o dicionário do CP300 (`Docs/Simulador/Tags_CP300_SIM_ANOMALIAS.csv`), já usado à mão no cadastro das tarefas 43 e 44; o importador não pode depender do formato do simulador.
  3. **A IA sugere o comportamento pelos dados:** por exemplo, pelo tempo de resposta depois de uma troca de estado. É só sugestão; quem decide é o usuário.
  4. **Modelo de resposta lenta:** por estado, aprende no período normal o valor de equilíbrio e a velocidade de aproximação (por exemplo, primeira ordem), e compara a leitura com a trajetória esperada desde a última troca. Alvos: falhas **08** e **09**.
- **Requisitos:** os mesmos das tarefas 43–45 (genérico, nada baseado no simulador, gabarito só no placar, nenhum `"TAGnn"` no código, chave desligada por padrão, evidência independente por "OU").
- ~~**Opcional até 30/11 (só se der tempo, sem código):** conferência offline em Python da 08 com o modelo lento.~~ **Feita em 26/11, duas rodadas, NÃO aprovada** (só conferência em Python, sem código; `dados/27_2/temperatura_lenta/resumo.md`):
  - **Regra fixada antes de olhar as falhas** (`regra.py`, `aprender.py`, `medir.py`; SHA-256 em `regra.sha256`):
    - 1ª ordem por estado da bomba da tag: TAG34/36 ← TAG42, TAG35/37 ← TAG43 (dicionário do CLP);
    - a cada minuto, o previsto anda 1/τ do caminho até o equilíbrio do estado atual; malha aberta;
    - Eq e τ por mínimos quadrados no período normal;
    - tolerância = 6 σ robusto da média de 10 min;
    - alarme com a média de 10 min por 3 min seguidos **e** o último minuto além da tolerância, no mesmo sentido (A2/45.2b);
    - set-point fora.
  - **1ª rodada** (aprendido em 12/11 15:00 → 13/11 15:00):
    - **08:** +11 no preset 2 de 18/11 (TAG35, 29 min seguidos, cauda 16 min); **não detectada no preset 2b**, porque a B-01 parou às 15:30, no início da falha, e a TAG34 só esfriou (675 → 458; sem sinal no dado);
    - **09:** sinal em 70 de 70 min, mas TAG36 excluída pela P21 (alarme às 16:07, 1 min antes; a subida vem da falha 10);
    - **falsos fora:** **+122** em 09–13/11 (A5 sem regime: +125), +16 no preset 2 (A5: +78), 0 no 2b.
  - **2ª rodada** (hashes em `rodada2.sha256`):
    - aprendido nos dois períodos normais (09/11 12:30 → 10/11 12:30 e 12/11 15:00 → 13/11 15:00), com validação cruzada;
    - **08:** +12 no preset 2 (cauda 15); não detectada no 2b;
    - **09:** +1, mas no limite (o alarme começou 2 min mais tarde que na 1ª rodada);
    - **falsos fora:** **+101** em 09–13/11 e +15 no preset 2;
    - **validação cruzada:** aprendido em 12/11 e medido em 09/11 ⇒ **61 falsos**; com os dois juntos, 32 dentro do próprio período de aprendizado (B-01, 38–74 min depois de partir).
  - **Conclusão das duas rodadas:**
    - **equilíbrio estável** entre os períodos: diferenças entre 0,01 e 0,27 da tolerância;
    - **τ instável:** de 0,25× a 4× entre os períodos no estado operando;
      - na **B-01**, o τ cai para 0,25–0,32× (TAG34 101 → 25 min; TAG36 145 → 46 min), e é onde ficam **todos** os falsos (aquecimento depois de partir, até 2 h depois da troca de estado);
      - na **B-02**, o τ varia de 1,95× a 4× (TAG35 22 ↔ 43 min; TAG37 15 ↔ 60 min), mas com **0 falsos** em todas as rodadas e combinações;
    - **hipótese [inferência, não verificada]:** a temperatura depende da **carga** (por exemplo, a bomba sozinha ou com a outra), não só do estado; um τ por estado não descreve isso;
    - todos os falsos caem até 2 h depois de uma troca de estado da bomba; nenhum perto de troca do set-point.
  - **Decisão da responsável (26/11):** o modelo lento **não passa**. **08 e 09 encerradas para a demo** como limitação (TAG34–37 continuam só com evidência independente). Nada implementado nem aplicado.
- **3ª tentativa, hipótese da carga (26/11), NÃO aprovada** (só conferência em Python, sem código; `dados/27_2/temperatura_carga/resumo.md`):
  - **Regra fixada antes de rodar** (SHA-256 em `regra.sha256`):
    - relação dinâmica Eq(t) = a + b × I(t)², com a corrente do motor da mesma bomba escolhida pelo dicionário do CLP: TAG27 (IT-01) → TAG34/36; TAG28 (IT-02) → TAG35/37;
    - o previsto anda 1/τ do caminho até o equilíbrio a cada minuto; **um τ por tag**, sem estados;
    - a, b e τ por busca no período normal; mesma regra de alarme (6 σ, média de 10 min e último minuto, 3 min seguidos);
    - aceite: 0 falsos a mais em 09–13/11, no preset 2 e no 2b.
  - **Parâmetros entre os dois períodos normais:** a e b parecidos (a até 0,13 da tolerância; b de 0,94× a 1,19×); τ estável na **B-01** (0,65×; no modelo por estado era 0,25–0,32×) e instável na **B-02** (2,5× e 4,2×, sem falsos).
  - **Validação cruzada:** **0 alarmes** nas 6 combinações, inclusive fora da amostra (no modelo por estado eram 61 e 32).
  - **08:** +12 no preset 2 (28 min, cauda 17); não detectada no 2b (bomba parada, sem sinal no dado).
  - **09:** **+26** (16:34), 44 min seguidos, **sem exclusão pela P21** (antes +1, no limite).
  - **Falsos fora:** **+24 em 09–13/11** (modelo por estado: +101), **+25 no preset 2** (antes +15), 0 no 2b. Nenhum de aquecimento depois da partida. Sobram dois tipos:
    - **cauda** depois do fim marcado da 08 e da 09 (33 minutos-tag; o dado ainda está quente);
    - **degrau no início do preset** (16 minutos-tag, TAG34): em todos os inícios de preset as quatro temperaturas vão a ~22 °C em 1 min com qualquer corrente. **[Inferência, não verificada no simulador]:** reinício do estado térmico do simulador ao carregar o preset.
  - Nenhum alarme dentro da 22 (ruído na TAG27, a própria entrada), que o modelo por estado tinha.
- **Conclusão das três tentativas (A5, modelo lento por estado e relação com a corrente):**
  - **08 e 09 ficam encerradas para a demo** como limitação; TAG34–37 continuam só com evidência independente (faixa e congelado). Nada implementado nem aplicado.
  - A temperatura do enrolamento e do mancal segue a **carga** (corrente²) com inércia de primeira ordem. O estado da bomba sozinho não basta: o aquecimento da B-01 depois de partir era o que o modelo por estado não cobria.
  - Nenhuma das três atinge 0 falsos. Na relação com a corrente, todos os falsos que sobram são cauda depois da falha ou degrau no início do preset. **Nenhum modelo que veja a 08 ou a 09 zera a cauda enquanto o placar marcar só a injeção [inferência].**
  - **Pontos em aberto para a responsável decidir (pós-demo, só registro):**
    - como o placar deve tratar a cauda depois do fim marcado;
    - confirmar no simulador o reinício térmico no início do preset e se esses minutos entram na contagem;
    - investigar o τ instável da B-02;
    - medir falhas na própria corrente, que é a entrada do modelo.
- **Confirmação com regras já aprovadas (26/11), NÃO passou** (só conferência em Python; `dados/27_2/temperatura_carga/resumo.md`, "Conferência de confirmação"):
  - **Modelo sem mudança.** Entram duas regras, fixadas antes de rodar (SHA-256 em `salto.sha256`), e a medição foi feita uma vez:
    - **salto da T44:** resíduo do passo de 1 min > 8 σ do normal ⇒ não aplicável por 10 min. Salto de 13,7 a 20,8 (1,4–2,1 °C/min); 0 saltos nos períodos normais;
    - **classificação dos falsos:** (a) cauda com o dado acima do previsto desde o fim da falha; (b) reinício do preset; (c) outro.
  - O aceite usou a variante literal (o previsto segue igual). Uma variante só informativa, declarada antes, recomeça o previsto no salto.
  - **Falsos (c): 0** nas duas variantes. 09–13/11 de +24 para **0**; preset 2 de +25 para **+1**, que é (b): TAG34 às 15:07, porque o previsto em malha aberta continua alto depois dos 10 min. Na variante informativa, 0.
  - **08 perdida:** a rampa da falha (+29 a +67 por minuto, 3–7 °C/min) vira salto nos 40 de 40 min.
  - **09 atrasa** de +26 para **+55** (10 min seguidos; informativa +17, 6 min).
  - A cauda (a) some porque o resfriamento rápido também vira salto.
  - **[Inferência]** Com 8 σ, o salto não separa o degrau de reinício (−5 a −46 °C em 1 min) da rampa das próprias falhas. Na 07 (T44) isso não acontecia, porque o vazamento muda o resíduo aos poucos. Nenhum multiplicador novo foi testado (seria ajuste pós-teste).
  - **Resultado:** não passa. O plano da extensão da 45 não foi feito. **08 e 09 seguem encerradas para a demo.** Como não sobrou (c), a decisão entre encerrar de vez ou retomar depois da demo fica com a responsável.
- **Regra de descontinuidade só por queda (26/11), NÃO passou** (só conferência em Python; `dados/27_2/temperatura_carga/resumo.md`, "Conferência da regra de descontinuidade por queda"):
  - **Proveniência:** desenhada **depois** de ver o reinício do simulador e o resultado do salto simétrico; não é cega. Fixada antes de rodar (`medir_queda.py`, SHA-256 em `queda.sha256`) e medida uma vez. Modelo sem mudança (hashes iguais aos de `salto.sha256`).
  - **Regra:** um motor ou mancal não esfria mais rápido que o limite do modelo. Queda do resíduo de 1 min além de 8 σ1 (o mesmo σ1 e multiplicador do salto) ⇒ descontinuidade do dado: o previsto recomeça no real e a regra fica não aplicável por 10 min. **Subidas não disparam.**
  - **Aceite:** 08 no preset 2, 09 com os horários do placar, 0 falsos (c) e 0 (b); (a) como ressalva (A1.1).
  - **08:** ✅ **+12**, 28 min (como sem a regra). 2b continua sem sinal no dado.
  - **Falsos:** **(b) 0 e (c) 0**; só 2 minutos-tag (a), o 1º minuto depois do fim da 08 e da 09 (+1 em 09–13/11, +1 no preset 2, 0 no 2b).
    - Descontinuidades: todos os reinícios e o resfriamento logo depois do fim da 08 e da 09/10 (−16 a −28 por minuto); nenhuma dentro de falha nem no normal.
    - O simulador esfria depois do fim das falhas mais rápido que o limite do modelo [confirmado no dado]. Isso só corta a cauda.
  - **09:** ❌ **excluída pela P21**: a TAG36 alarma desde 16:04, 4 min antes do início no placar (16:08), dentro da falha 10 (desbalanceamento).
    - **[Confirmado no dado]** Depois do reinício das 15:08, o real volta de 223 a 393 em ~36 min, enquanto o previsto, recomeçado em 223 com τ = 65 min, chega só a ~300. O resíduo fica num patamar de +93 a +105 por 40 min, colado na tolerância (99), e passa dela às 16:03.
    - **[Inferência]** Esse alarme é o descompasso da recuperação depois do reinício, não o sinal da 09, que só cresce a partir de ~16:20. Sem a regra, o previsto ficava em ~390 e coincidia por acaso com o patamar de volta.
  - **Resultado:** não passa. O plano da extensão da 45 **não foi feito**. É o mais perto do aceite até agora (08, (b) e (c) atendidos); a 09 cai por outro efeito do mesmo reinício do simulador. Nada foi ajustado depois de rodar. **08 e 09 seguem encerradas para a demo.**
  - **Ponto em aberto para a responsável (só registro):** o reinício do preset não é só um degrau no dado. Depois dele, o simulador reaquece com uma dinâmica bem mais rápida (τ ≈ 12 min [estimativa], contra 65 do modelo). Confirmar no simulador o que o reinício faz e se os minutos até a volta ao patamar devem entrar no placar.
- **Decisão da responsável (26/11), depois da regra de queda:**
  - **08 validada offline (conferência), implementação pendente** (redação pedida pela responsável em 26/11; antes estava "aceita como detectada"), com a relação dinâmica e a regra de descontinuidade por queda: +12 no preset 2 (TAG35), (b) = 0, (c) = 0. A cauda (a) de 1 min depois do fim é ressalva, como na A1.1. No 2b continua sem sinal no dado (limitação).
  - **09 não detectada:** a exclusão pela P21 vem da recuperação depois do reinício do simulador, não de falso de outro tipo.
  - **A regra foi desenhada depois de ver o reinício.** A aceitação vale para esta conferência em Python. Antes de ligar em produção, é preciso validar sem conhecer os resultados, com outra rodada do preset 2 (ver 46.P).
  - Registrado em `Docs/COBERTURA_FALHAS_CP300.md` (linhas 08 e 09).
  - **Na IA nada muda até implementar:** a TAG34–37 segue só com evidência independente.
- **Próximo passo (pós-demo, com aprovação própria em cada etapa):** a extensão da relação entre tags, plano **46.P** abaixo.

#### 46.P Plano da extensão da relação entre tags: relação dinâmica (2026-11-26; só plano, sem código; pós-demo)

- **Objetivo:** levar para o produto, de forma genérica, por cadastro, o que a conferência aceitou para a 08: previsto com inércia de 1ª ordem, entrada com expoente e regra de descontinuidade. Tudo como **extensão da tarefa 45** (`TagsRelacoesIa`, `RelacaoTagsDetector`, calibração e prévia): sem detector, tabela nem tela novos (regra do CLAUDE.md de reaproveitar o que existe).
- **Modelo (o mesmo da conferência; `dados/27_2/temperatura_carga/regra.py` e `medir_queda.py`):**
  - Eq(m) = intercepto + Σ coef·entrada(m)^p, com o expoente p por entrada (padrão 1);
  - **com τ:** P(m) = P(m−1) + [Eq(m) − P(m−1)] / τ. **Sem τ (nulo):** P(m) = Eq(m), que é a relação de hoje, por um caminho de código sem nenhuma mudança. Com τ = 1 as duas contas coincidem, mas a relação estática continua com τ nulo;
  - desvio, janela, persistência, tolerância (6 σ das médias de W min) e a regra do último minuto da 45.2b: **sem mudança**. São iguais aos da conferência (`medias`/`alarmes`);
  - **passo de 1 min:** e(m) = [y(m) − y(m−1)] − [Eq(m) − y(m−1)] / τ. Com τ = 1, e(m) é o resíduo de 1 min de hoje. Por isso o `Sigma1Minuto` existente passa a guardar o σ robusto desse passo, sem coluna nova e com o mesmo significado na relação estática;
  - **descontinuidade:** e(m) além de `MultiplicadorDescontinuidade` × `Sigma1Minuto` (padrão 8) **no sentido cadastrado** (`queda`: e < −limite; `subida`: e > +limite; `ambos`: |e| > limite).
    - O previsto recomeça no real em m, e a relação fica não aplicável de m a m + `BloqueioMinutos` − 1 (padrão 10).
    - O alarme exige as `PersistenciaMinutos` avaliações seguidas aplicáveis, como na conferência.
    - Sentido nulo = regra desligada.
- **Cadastro (migration só aditiva `T46_RelacaoDinamica`; as mesmas colunas também em `TagsRelacoesVersoesIa`):**
  - `TauMinutos` (double nulo; com valor, entre 1 e 2000);
  - `SentidoDescontinuidade` (texto nulo: `queda`, `subida` ou `ambos`; validado no código, como a `Origem`);
  - `MultiplicadorDescontinuidade` (double nulo = padrão da opção).
  - O bloqueio fica só na opção `AnomalyDetection:RelacaoTags:Descontinuidade:BloqueioMinutos` (10), sem coluna. Ver decisão (c).
  - **Expoente** no texto de `Entradas`, sem coluna nova: `TAG27^2=0.00879;TAG28=1.5`. Forma canônica sem `^1`, e `tag=coef` continua igual.
    - O parser fica no `EntradasRelacaoMapa`; o `ListaTagNumero` e o balanço não mudam (testes da T44 sem mudança).
    - Expoente finito em [0,5; 3] (proposta). Expoente não inteiro com entrada negativa ⇒ minuto não avaliável, com mensagem.
    - A chave de repetição passa a ser tag + expoente: `TAG27=…;TAG27^2=…` é permitido, `TAG27^2` duas vezes é recusado. Ver decisão (a).
  - Validação (`RegrasTagValidacao`): sentido sem τ é permitido? Ver decisão (b); multiplicador > 0; τ e expoente nos intervalos.
  - Arquivo do replay: `tauMinutos`, `sentidoDescontinuidade` e `multiplicadorDescontinuidade` na seção `relacoesTags`. O `cadastrar-regras` continua recusando.
- **Execução:**
  - **Sem estado entre ciclos (aquecimento):** o previsto começa no real no 1º minuto do trecho buscado. O trecho vai de `agora − (aquecimento + janela + persistência)` até `agora`, com aquecimento = ⌈`AquecimentoTaus` × τ⌉ (padrão 5 τ: a diferença inicial cai para e⁻⁵ ≈ 0,7 %), limitado a `AquecimentoMaximoMinutos` (padrão 1440).
    - Com o τ da conferência (31–65 min), são 155–325 min por avaliação.
    - Minuto faltando ⇒ recomeça no real, como na conferência.
    - O estado não fica na memória da API, então API e replay dão o mesmo resultado e um reinício da API não muda nada.
  - **`SeriesRegrasService`:** com τ, o trecho das entradas e da condição cresce para incluir o aquecimento. **A conferir na 46.2:** se o histórico da prevista que chega ao detector (`input.Historico`) cobre o aquecimento. Se não cobrir, buscar também a prevista no mesmo serviço, de forma causal.
  - **`RelacaoTagsDetector`:** com τ nulo, o caminho de hoje fica intacto. Com τ, simula o previsto no trecho, marca as descontinuidades e avalia as janelas com o mesmo `AvaliarJanela`, mas sobre o previsto simulado.
  - Motivo de não aplicável na descontinuidade: `DetectorReturnedNotApplicable` (código existente; ver decisão (d)).
- **Mensagem (só com o cadastro e as leituras):**
  - confirmada: "Relação "X" (equipamento) fora do normal: TAG36 ficou em média 120 acima do previsto por TAG27² com resposta lenta (τ 65 min) nos últimos 10 min, em 3 avaliações seguidas (tolerância ±99,4…). Possível erro de medição de uma das tags ou mudança no processo.";
  - descontinuidade: "Descontinuidade em TAG36 às 15:08: variação de −168 em 1 min, além do limite de 13,7 que a relação permite (sentido: queda). Previsto recomeçado no valor real; relação não aplicável até 15:17.";
  - métricas novas: `tauMinutos`, `minutosAquecimento`, `limiteDescontinuidade`, `minutosDesdeDescontinuidade` e `passoAtual`.
- **Calibração na prévia (`CalibracaoRelacaoTags`, rota `simular` sem mudança de contrato para quem não manda os campos novos):**
  - pedido com `tau`: nulo (estática, como hoje), número (fixo) ou `"auto"`; `sentidoDescontinuidade`; e entradas com expoente;
  - **τ automático:** grade geométrica de 2 a 2000 min (48 valores) e refino de ±25 % (21 valores). Para cada τ, intercepto e coeficientes por mínimos quadrados lineares (o previsto é linear nos parâmetros com τ fixo). Escolhe o τ de menor RMS, como no `aprender.py`;
  - σ das médias, tolerância de 6 σ e `Sigma1Minuto` (σ robusto do passo) no próprio período; limite = multiplicador × `Sigma1Minuto`;
  - a prévia ganha, na `serie`, `previsto` (dinâmico), `passo` e `descontinuidade`, e no `candidato`, `tauMinutos`, `limiteDescontinuidade` e `minutosAquecimento`;
  - **avisos novos** (limites a aprovar):
    - `tau_na_borda` (τ no extremo da grade);
    - `tau_instavel` (τ da 1ª e da 2ª metade do período com razão > 2; a B-02 da conferência teve 2,5–4,2× sem falsos, por isso é só aviso);
    - `descontinuidades_no_periodo` (o período de calibração deveria ter 0);
    - `aquecimento_longo` (aquecimento limitado pelo máximo);
  - **bloqueios novos:** τ fixo fora de [1, 2000]; expoente fora do intervalo; período menor que aquecimento + `MinutosMinimos`;
  - um só período por calibração, como hoje. A conferência usou dois (P1+P2). Calibração com vários períodos fica como extensão futura, se a validação pedir.
  - `aplicar`, versões, `restaurar-anterior`, `ativar` e `desativar`: só copiam as colunas novas, sem regra nova.
- **Tela (IAFront, "Relações entre tags", 45.6):**
  - no passo ② (entradas), expoente por entrada (padrão 1) e "resposta lenta": sem / automática / fixa (τ em min);
  - "descontinuidade do dado": desligada / queda / subida / ambos, com ajuda: "escolha o sentido em que o processo não consegue variar tão rápido; uma falha que varia rápido nesse sentido fica escondida";
  - na prévia, o gráfico real × previsto dinâmico com as descontinuidades marcadas (as `faixas` existentes) e os avisos novos.
- **Etapas (cada uma com aprovação própria; depois da 45.6/45.7 ou junto, a decidir):**

  | Etapa | O que | Sessões |
  |---|---|---|
  | 46.1 | Migration T46 (3 colunas × 2 tabelas), modelo, validação, expoente no `EntradasRelacaoMapa`, seção do arquivo e leitura no replay | 1 |
  | 46.2 | Detector dinâmico (aquecimento, descontinuidade, mensagem), `SeriesRegrasService` com o aquecimento, replay | 1,5 |
  | 46.3 | Calibração do τ na prévia, avisos e bloqueios; colunas novas no aplicar e nas versões | 1 |
  | 46.4 | Medição no replay: janelas da T44 + presets 2 e 2b, placar | 0,5 |
  | 46.5 | Tela (expoente, resposta lenta, sentido, gráfico) | 1 |
  | 46.6 | Backup e T46 no `ia_config.db` (padrão D3c); ensaio pela tela | 0,5 |

  **Tamanho: ~5,5 sessões (médio).** Não cabe antes da demo.
- **Aceites:**
  - **46.1:** migration `Up`/`Down` e `EnsureCreated`; `Entradas` sem `^` com a mesma forma canônica e as mesmas mensagens de hoje; testes da 45.1 e da T44 sem mudança; busca de `"TAGnn"` = 0.
  - **46.2:**
    - τ nulo ⇒ `Compare-Replay` 0 em 12 + 12 e testes da 45 sem mudança;
    - com as relações do `aprendido_P1P2.json` (coef = b/100 por causa do A×10, expoente 2, τ e intercepto iguais, `queda`), o previsto do replay depois do aquecimento fica a ≤ 1 % da tolerância do previsto do `medir_queda.py`, e as confirmações são as mesmas minuto a minuto (diferenças listadas e explicadas pelo aquecimento);
    - mutação temporária (sentido ignorado; descontinuidade sem recomeço) ⇒ testes falham.
  - **46.3:** com o histórico falso servindo o CSV, a, b e τ iguais aos do `aprendido_P2.json` (o aprendizado de um período só; diferença relativa ≤ 1e-6); nunca grava; bloqueios sem buscar no Bridge.
  - **46.4:**
    - 08 detectada no preset 2 (+12, TAG35);
    - 0 falsos (b) e 0 (c) em 09–13/11, preset 2 e 2b; a cauda (a) como ressalva;
    - a 21 da 45.5 continua detectada (+22) e os falsos da `r20b` não sobem fora das tags novas;
    - **validação sem conhecer os resultados**, com outra rodada do preset 2 (outra semente), antes de ligar a chave para qualquer cliente. É condição, porque a regra de descontinuidade foi desenhada depois de ver o reinício.
  - **46.5:** `npm run build` e `npm run lint`; roteiro manual no modo de dados falsos.
  - Comum: suíte completa.
- **Decisões para a responsável:**
  - (a) expoente: intervalo [0,5; 3] e permitir a mesma tag com expoentes diferentes (polinômio)?
  - (b) descontinuidade só com τ, ou também na relação estática?
  - (c) bloqueio por linha ou só na opção?
  - (d) motivo de não aplicável: o código existente (recomendado; diagnóstico sem mudança de contrato) ou um código novo `DataDiscontinuity`?
  - (e) limites dos avisos novos;
  - (f) ordem em relação à 45.6/45.7.
- **Riscos:**
  - **Validação:** simulador, uma semente, uma injeção, e a regra de descontinuidade escolhida depois de ver o reinício (sobreajuste possível). Por isso, a validação com outra rodada é condição da 46.4.
  - **Sentido errado esconde falhas:** uma falha que varia rápido no sentido cadastrado vira descontinuidade. Foi o que aconteceu com o salto simétrico na 08. A tela avisa, mas a escolha é do cliente.
  - **Depois de uma descontinuidade, o processo pode ter outra dinâmica:** foi o caso da 09, em que o simulador reaquece mais rápido que o τ. O recomeço no real não resolve isso.
  - **Cauda (a):** o alarme continua no 1º minuto depois do fim marcado.
  - **τ instável entre períodos** (B-02: 2,5–4,2×): só aviso.
  - **Entrada com falha:** uma falha na própria corrente muda o previsto. Na 22 não houve alarme; outras falhas da corrente não foram medidas.
  - **Custo:** o aquecimento busca 155–325 min de 2–4 tags por avaliação. Pequeno com o Bridge da tarefa 39 [inferência]; medir no ensaio.
  - **Atribuição:** o alarme cai na tag prevista (temperatura), mas a causa pode estar na entrada.
- **Rollback:** τ e sentido nulos ⇒ relação de hoje; chave `AnomalyDetection:RelacaoTags`; migration só aditiva; reverter as etapas; `desativar` pela tela.

#### 46.P-E Versão enxuta até 30/11 (pedido da responsável, 26/11; só plano, sem código; cada etapa com aprovação própria)

- **Escopo:** τ opcional, expoente na entrada e descontinuidade com sentido configurável. **O τ vem do cadastro** (o da conferência: TAG34 44,8; TAG36 65,1; TAG35 30,5; TAG37 34,9 min). Sem calibração do τ, sem tela.
- **Fora da versão enxuta (fica no 46.P completo, pós-demo):** τ automático na prévia; avisos novos (`tau_na_borda`, `tau_instavel`, `descontinuidades_no_periodo`, `aquecimento_longo`); campos na tela (45.6); calibração com vários períodos.
- **Decisões (a)–(d) do 46.P, com os padrões recomendados, para não travar:**
  - (a) expoente em [0,5; 3], com a mesma tag em expoentes diferentes permitida;
  - (b) descontinuidade só com τ;
  - (c) bloqueio só na opção (10 min);
  - (d) motivo de não aplicável com o código existente.
  - A responsável pode mudar qualquer uma antes da E1.
- **Etapas e ordem:**

  | Ordem | Etapa | O que | Sessões |
  |---|---|---|---|
  | 1 | E1 | Migration aditiva T46 (`TauMinutos`, `SentidoDescontinuidade`, `MultiplicadorDescontinuidade` em `TagsRelacoesIa` e `TagsRelacoesVersoesIa`), modelo, validação, expoente no `EntradasRelacaoMapa`, seção `relacoesTags` do replay com os 3 campos | 1 |
  | 2 | E2 | `RelacaoTagsDetector` dinâmico (aquecimento de 5 τ, máximo de 1440 min; descontinuidade; mensagem; métricas), `SeriesRegrasService` com o aquecimento (e a prevista, se o histórico não cobrir), replay | 1,5 |
  | 3 | E3 | Medição no replay: as 4 relações TAG34–37 (do `aprendido_P1P2.json`: coef = b/100 com `TAGnn^2`, intercepto a, τ, `queda`) no `config/regras/regras_PK2.json`; 6 janelas + presets 2 e 2b. **Portão antes de usar ao vivo** | 0,5 |
  | 4 | E4 | API: `simular`/`aplicar` aceitam `tauMinutos` (fixo, do pedido), `sentidoDescontinuidade` e expoente. Com τ fixo, intercepto e coeficientes por mínimos quadrados lineares; `Sigma1Minuto` = σ do passo; versões copiam as colunas. É o único caminho de escrita (o `cadastrar-regras` recusa relações) | 0,5 |

  **Tamanho: 3,5 sessões.** A validação cega de 27/11 (46.V) roda em paralelo, só em Python, e não depende do código.
- **Aceites:**
  - **E1:** `Up`/`Down` e `EnsureCreated`; `Entradas` sem `^` com a mesma forma canônica e as mesmas mensagens; testes da 45.1 e da T44 sem mudança; busca de `"TAGnn"` = 0.
  - **E2:** τ nulo ⇒ `Compare-Replay` 0 em 12 + 12 e testes da 45 sem mudança. Com as 4 relações, o previsto do replay fica a ≤ 1 % da tolerância do `medir_queda.py` depois do aquecimento, e as confirmações são as mesmas minuto a minuto (diferenças listadas).
  - **E3:** 08 +12 (TAG35) no preset 2; (b) = (c) = 0; 21 ainda +22; falsos da `r20b` sem subir fora da TAG34–37.
  - **E4:** com o histórico falso servindo o CSV e τ fixo, intercepto e coeficientes iguais aos do mínimos quadrados com τ fixo da conferência no mesmo período (diferença relativa ≤ 1e-6); nunca grava sem `aplicar`.
- ~~**Conflito de agenda:** antes da demo também faltam a 45.6 (tela, 1,5–2 sessões) e a 45.7 (…). 3,5 + 2–3 sessões não cabem até 30/11.~~ **Correção da responsável (26/11):** a 45.6 já está quase pronta (R0 a R5a feitas); falta só a R5b, junto com a 45.7. Para uma relação T46 existir no banco ao vivo, continuam sendo precisos a 45.7 **e** a migration T46 no `ia_config.db` (padrão D3c).
- **Agenda decidida (26/11):**
  - **E1** em 26/11;
  - **E2** em 26/11 e na tarde de 27/11;
  - **E3** na tarde de 27/11, com os dados da validação cega (46.V);
  - ~~**E4** na manhã de 30/11, **só se a 46.V passar**;~~ **E4 antecipada para 26/11 (pedido da responsável; ver "46.4"): só a capacidade na API; o uso ao vivo continua dependendo da 46.V**;
  - **45.7** (com a R5b da 45.6) na tarde de 30/11.

#### 46.1 (E1) Cadastro: o que foi feito (2026-11-26; commit "T46.1", sem push)

- **Migration `20261126171245_T46_RelacaoDinamica`** (gerada com `dotnet ef migrations add`, que não abre o banco): só `AddColumn` nulo de `TauMinutos` (REAL), `SentidoDescontinuidade` (TEXT) e `MultiplicadorDescontinuidade` (REAL) em `TagsRelacoesIa` e `TagsRelacoesVersoesIa`; `Down` tira só as colunas. Snapshot: 18 linhas acrescentadas.
  - **Sem CHECK**, como na T45.5: no SQLite, um CHECK novo obrigaria a reconstruir a tabela. A validação fica no código.
  - **Não aplicada em nenhum banco** (`ia_config.db*` com o mesmo SHA-256 antes e depois).
- **Modelos:**
  - `TagRelacaoIa` com as 3 colunas e `SentidoDescontinuidadeRelacao` (`queda`, `subida`, `ambos`);
  - `TagRelacaoVersaoIa` copia e restaura as 3 (`CopiarDe`/`ParaRelacao`; o teste por reflexão cobre).
- **Validação** (`RegrasTagValidacao`):
  - τ entre 1 e 2000;
  - sentido entre os três valores e só com τ (decisão (b));
  - multiplicador da descontinuidade finito, > 0 e só com o sentido.
- **Expoente** (`EntradasRelacaoMapa`): `tag^p=coef`, p de 0,5 a 3 (decisão (a)).
  - O `ListaTagNumero` (comum com o balanço da T44) não mudou: o `^p` é separado depois.
  - Forma canônica sem `^1`; a mesma tag com expoentes diferentes é aceita; a mesma tag com o mesmo expoente é recusada.
  - Sem `^`, mensagens e forma canônica iguais às de antes.
  - `EntradaRelacao` ganhou `Expoente` (padrão 1), `Aplicar` (expoente 1 devolve o próprio valor) e `Termo`.
- **Detector estático** (`RelacaoTagsDetector`): o previsto usa `coef × entrada^p`, e a mensagem mostra `tag^p`; sem expoente, conta e texto iguais aos de antes.
  - Valor negativo com expoente não inteiro ⇒ não aplicável, com motivo (`DetectorReturnedNotApplicable`).
  - τ e descontinuidade ainda **não** são avaliados (T46.2). O `PredictionContextLoader` não foi tocado: um banco sem a T46 continua lendo as relações.
- **Arquivo de regras:** `tauMinutos`, `sentidoDescontinuidade` (gravado em minúsculas; vazio = nulo) e `multiplicadorDescontinuidade` na seção `relacoesTags`.
  - **O replay recusa** relação com τ ou sentido até a T46.2 (código 2), para não avaliá-la como estática sem aviso.
  - README §2.7 atualizado.
- **Testes novos: 46** (offline; SQLite em memória, CSV sintético; nomes fictícios):
  - `RelacaoDinamicaCadastroTests`: expoente, validação, arquivo;
  - `RelacaoDinamicaMigrationTests` (4): última migration sem mudança pendente, `Up` sobre linhas existentes, gravar e ler, sem CHECK novo, `Down`/`Up`;
  - `RelacaoTagsDetectorTests` (3): `^1` igual, `^2` no previsto e na mensagem, fora do domínio;
  - `Cp300OfflineReplayTests` (3): `^1` com saída igual byte a byte; relação dinâmica recusada.
  - **Ajustados:** `RotulosEstadosMigrationTests` (a T45_5 deixou de ser a última), `RelacaoTagsMigrationTests` (colunas da T45 conferidas parando na T45) e o teste de ida e volta da versão (com as colunas novas).
  - **Mutações temporárias**, com os arquivos restaurados e conferidos: previsto sem o expoente ⇒ 1 falha; sentido sem τ aceito ⇒ 2 falham.
- **Execução (Release):**
  - **suíte completa 2255/2255**;
  - `Compare-Replay.ps1 -Configuracao Release` **0 diferenças em 12** (`dados/rc2_rodadas/20261126_142748`) e com `-HistoricoCausal` **0 em 12** (`20261126_143310`);
  - busca de `"TAGnn"` em `Services`, `src`, `Controllers`, `Models`, `Configuration`, `Data`, `DTOs` e `Migrations` = **0**.
- **Rollback:** reverter o commit "T46.1". Num banco onde a migration tiver sido aplicada: `dotnet ef database update T45_5_RotulosEstados` (tira só as colunas).

#### 46.2 (E2) Detector da relação dinâmica: o que foi feito (2026-11-26; commit "T46.2", sem push)

- **Detector** (`RelacaoTagsDetector`): com `TauMinutos`, caminho dinâmico. Sem τ, o caminho da 45 fica sem mudança.
  - **Sem memória entre ciclos:** o previsto começa no real no início do trecho, 5 τ antes das janelas (`AquecimentoTaus` = 5, `AquecimentoMaximoMinutos` = 1440). Depois anda `1/τ` até o equilíbrio `Intercepto + Σ coef × entrada^p`.
  - Minuto sem alguma tag, fora da condição ou fora do domínio do expoente ⇒ o previsto recomeça no real no minuto válido seguinte.
  - **Descontinuidade** (sentido `queda`, `subida` ou `ambos`): passo de 1 min `e = [y(m) − y(m−1)] − [Eq(m) − y(m−1)] / τ` além de `multiplicador × Sigma1Minuto` (padrão 8) ⇒ o previsto recomeça no real.
    - A relação fica não aplicável por `BloqueioDescontinuidadeMinutos` (10); a confirmação exige as avaliações seguidas aplicáveis, como na conferência.
  - Desvio, tolerância, persistência e último minuto (45.2b): iguais aos da estática.
  - A classificação de dado faltando, fora da condição e fora do domínio na janela atual é a mesma da estática.
  - **Mensagens:**
    - alarme: "… acima do previsto por TAG^2 com resposta lenta (τ 20 min) nos últimos 10 min …";
    - descontinuidade: "Descontinuidade em X às HH:MM: variação de −50 em 1 min além do limite de 3 que a relação permite (sentido: queda). Previsto recomeçado no valor real; relação não aplicável até HH:MM.";
    - previsto recomeçado dentro da janela (início do histórico ou minuto faltando).
  - **Métricas só da dinâmica:** `tauMinutos`, `minutosAquecimento`, `limiteDescontinuidade` e `passoAtual`.
- **Carregador** (`PredictionContextLoader`): lê `TauMinutos`, `SentidoDescontinuidade` e `MultiplicadorDescontinuidade` e calcula o limite (multiplicador da linha ou da chave × `Sigma1Minuto`).
  - Linha dinâmica incoerente (sentido sem τ, sentido inválido, τ fora de [1, 2000], multiplicador sem sentido) ⇒ só ela fica de fora, com log.
  - **Banco com a T45 e sem a T46:** a consulta falha no banco (`DbException`) e cai na leitura da T45, com as relações estáticas e as outras regras da tag preservadas (teste).
- **Séries** (`SeriesRegrasService`): com τ, o trecho das entradas e da condição inclui o aquecimento + 1 min.
- **Replay:** a recusa provisória da T46.1 saiu; relações dinâmicas são gravadas e avaliadas. README §2.7.
- **Aceite:**
  - **sem τ:** `Compare-Replay` **0 em 12** (`dados/rc2_rodadas/20261126_150627`) e com `-HistoricoCausal` **0 em 12** (`20261126_151028`). **Medições da T45 idênticas:** as 6 janelas da `r20b` e a `p2b`, reexecutadas pelas linhas gravadas, com **CSV igual byte a byte em 7 de 7** (`dados/27_2/t46_2/regressao_t45.out`);
  - **reprodução da conferência em Python:** replay só com a TAG34–37, as 4 relações de temperatura num arquivo de teste (`dados/27_2/t46_2/regras_teste_T46_2.json`: `TAG27^2`/`TAG28^2`, coef = b/100, intercepto, τ, σ1 do passo e tolerância do `aprendido_P1P2.json`, `queda`, 8) e as mesmas 7 janelas. Alarme da relação igual à coluna `modelo` do `medir_queda_minutos.csv` em **12.108 de 12.108 minutos-tag (0 diferenças; 104 alarmes nos dois)** (`comparar.out`);
  - **suíte completa 2274/2274** (19 testes novos em `RelacaoDinamicaDetectorTests`; o teste do replay que esperava a recusa passou a conferir a aceitação);
  - busca de `"TAGnn"` = 0; `ia_config.db*` com o mesmo SHA-256 antes e depois.
- **Mutações temporárias**, com o arquivo restaurado e conferido (`cmp`): sentido ignorado ⇒ 2 falham; descontinuidade sem recomeço do previsto ⇒ 1 falha.
- **Ainda não feito (E3, 27/11 à tarde):** as 4 relações no `config/regras/regras_PK2.json` e a medição com o placar, junto com os dados da validação cega (46.V).
- **Rollback:** reverter o commit "T46.2" volta ao estado da T46.1 (cadastro aceito; replay recusa relações dinâmicas; detector só estático). Relação sem τ não muda em nada em nenhum dos dois.

#### 46.4 (E4) Relação dinâmica na API: o que foi feito (2026-11-26; commit "T46.4: relação dinâmica na API", sem push)

Feita antes da validação cega, por pedido da responsável (26/11). Só dá a capacidade: **ligar ao vivo continua dependendo da validação cega de 27/11 (46.V)** e da 45.7 com a migration T46 no `ia_config.db`. **[27/11] Decisão D3: SIM** (ver "46.V Resultado"); continua dependendo da 45.7 com a migration T46.

- **Pedido do `POST simular`:** campos opcionais `tauMinutos` (fixo, do pedido; sem calibração do τ), `sentidoDescontinuidade` (`queda`/`subida`/`ambos`; espaços e caixa ignorados) e `multiplicadorDescontinuidade`; entradas com expoente opcional (`"tag^p"`).
  - Validação pela regra da linha (T46.1), antes de qualquer busca: τ em [1, 2000], sentido só com τ, multiplicador > 0 e só com sentido, expoente em [0,5; 3] ⇒ `cadastro_invalido`.
  - A mesma tag com o mesmo expoente ⇒ `tag_repetida`. A mesma tag com expoentes diferentes é aceita (decisão (a)). Sem `^`, mensagens e contas como antes.
- **Calibração (`CalibracaoRelacaoTags`):**
  - **Sem τ:** a conta da 45.3, com o termo `entrada^p` no lugar da entrada (expoente 1 = a própria série; o teste do CSV da 45.3 continua passando).
  - **Com τ** (o `aprender.py` da conferência): malha aberta; o previsto começa no real no 1º minuto válido e recomeça depois de minuto não válido (tag faltando, fora da condição ou fora do domínio). Com τ fixo, intercepto e coeficientes por mínimos quadrados lineares sobre os filtros de 1ª ordem de 1 e de cada `entrada^p`.
  - `Sigma1Minuto` = σ robusto do passo de 1 min `[y(m) − y(m−1)] − [Eq(m) − y(m−1)] / τ` (o do `medir_queda.py`); limite = multiplicador (do pedido ou da chave, 8) × σ.
  - Série, desvios, tolerância (6 σ das médias de 10 min) e folga: o previsto simulado como no detector, com recomeço no real nas descontinuidades do sentido pedido. **Limitação:** os 10 min de bloqueio depois da descontinuidade não aparecem na série (só o recomeço).
- **Resposta da prévia:** no `candidato`, `tauMinutos`, `sentidoDescontinuidade`, `multiplicadorDescontinuidade` e `limiteDescontinuidade`, e `expoente` em cada coeficiente; na `serie`, `passo` e `descontinuidade`; e a lista `descontinuidades` (`dataHora`, `passo`). **Todos omitidos quando nulos:** uma prévia sem os campos novos tem o mesmo JSON da 45.3 (teste com a lista exata das propriedades).
- **Aplicar e versões:** o aplicar grava as 3 colunas (relação nova e recalibração); as versões e o voltar já as copiavam (T46.1). Teste: dinâmica → recalibrada como estática (a versão guarda τ, sentido e multiplicador) → voltar (a dinâmica volta inteira).
- **Aceite da E4** (`RelacaoDinamicaCsvTests`, com o histórico falso servindo o `cp300_09a13nov.csv` e o τ do `aprendido_P2.json`, período P2): intercepto = a, coeficiente = b/100 (o script usa A = valor/10 e o cadastro, `tag^2`) e tolerância iguais aos do script nas 4 tags, com **diferença relativa máxima de 1,9e-13** (limite 1e-6). As tags vêm do próprio JSON; o teste é ignorado sem a pasta `dados/`.
- **Testes novos: 20** (`RelacaoDinamicaApiTests` com dados sintéticos e o teste do CSV): estática sem mudança no JSON; expoente na estática contra mínimos quadrados de 1 variável; com τ contra o ajuste da conferência reimplementado no teste (≤ 1e-9) e o modelo gerador recuperado; σ do passo; descontinuidade em cada sentido (queda, subida, ambos) com o previsto recomeçando no real; multiplicador do pedido; dois expoentes da mesma tag; 8 pedidos inválidos sem buscar no Bridge; repetição; aplicar, versão e voltar. Auxiliares do teste do CSV da 45.3 (`LerCsv`, `Caminho`, `Raiz`) passaram a `internal`. Mutação temporária, com o arquivo restaurado e conferido com `cmp`: recalibração sem copiar o τ ⇒ 1 falha.
- **Execução (Release):** **suíte completa 2311/2311** (2291 + 20); `Compare-Replay.ps1 -Configuracao Release` **0 diferenças em 12** (`dados/rc2_rodadas/20261126_160720`) e com `-HistoricoCausal` **0 em 12** (`20261126_161109`); busca de `"TAGnn"` em `Services`, `src`, `Controllers`, `Models`, `Configuration`, `Data`, `DTOs` e `Migrations` = **0**.
- Detecção sem mudança (nenhum arquivo do detector, do carregador ou do replay mudou); nenhuma chave nova; banco real intocado.
- **Rollback:** reverter o commit "T46.4" (sem migration nem configuração nova).

#### 46.3a (E3, parte 1) Relações de temperatura no cadastro do PK2 e medição nas janelas conhecidas (2026-11-26; commit "T46.3a", sem push; `dados/27_2/t46_3a/resumo.md`)

A parte 2 (dados da validação cega, 46.V) é em 27/11. Nada foi ajustado.

- **Cadastro:** 4 relações dinâmicas acrescentadas à `relacoesTags` do `config/regras/regras_PK2.json` (SHA-256 com LF `e728ce2e…20cbd5`): TAG34/TAG36 ← TAG27², TAG35/TAG37 ← TAG28², com τ, coeficientes (b/100), σ1, tolerância e descontinuidade por queda (× 8) da conferência (`aprendido_P1P2.json`, `medir_queda.py`; os mesmos valores do teste da T46.2), e a origem na `observacao`.
  - Versão anterior em `dados/27_2/t46_3a/regras_PK2_antes_T46_3a.json` (`c8b70db5…552001`, a da T45.5). `config/regras/README.md` atualizado.
  - Só para o replay: o `cadastrar-regras` continua recusando a seção; ao vivo, só pela API e depois da 46.V.
- **Método (o da T45):** as linhas gravadas da `r20b` (6 janelas) e da `p2b`, trocando só a saída e o `--regras`; todas as regras ligadas, com regime combinado e histórico causal; placar e `placar-comparar` contra a base.
  - A 1ª tentativa foi recusada pelo próprio cadastro (`observacao` > 500 caracteres; nenhum CSV gerado). O texto foi encurtado sem mudar valores, e a medição rodou uma vez.
- **Resultado:**
  - **08:** preset 2 **detectada às +12 (19:36, TAG35)**, antes não detectada; preset 2b **não detectada** (0 alarmes, como na conferência).
  - **09:** **não detectada.** A relação da TAG36 alarma desde 16:04, dentro da falha 10 e 4 min antes da 09 (16:08), e a P21 exclui a TAG36. São 74 min dentro da falha 10 (coincidências do preset 6: 7 → 81); a 10 continua em +7 pela TAG29.
  - **Falsos fora a mais: 2, os dois (a) cauda com dado anormal** (TAG35 18/11 20:04 e TAG36 11/11 17:18, 1 min depois do fim da falha); **(b) reinício 0; (c) outro 0.** Totais: 09–13/11 **358 → 359**, preset 2 **58 → 59**, 2b **47 → 47**.
  - Decisão 9: TAG35 (preset 2) e TAG36 (09–13/11) recusadas só pelo minuto de cauda.
  - **Outras detecções sem mudança:** mesmos eventos, horários e tags; 0 minutos perdidos; 0 ganhos fora da TAG34–37; linhas dos outros detectores idênticas em todas as janelas.
  - Alarmes da relação = coluna `modelo` da conferência nas 7 janelas (29, 0, 0, 0, 75, 0, 0).
- **Testes:** os que leem o arquivo versionado e o replay (`RotulosEstados`, `Cp300OfflineReplay`, `RelacaoDinamica`, `RegrasTag`): **389/389**. Nenhum código mudou.
- **Rollback:** reverter o commit "T46.3a" (volta o arquivo da T45.5).

#### 46.V Validação cega com injeção manual (27/11; protocolo e script gravados em 26/11, antes do dado)

- **Objetivo:** validar sem conhecer os resultados o modelo com corrente e a regra de queda, já fixados (`medir_queda.py`, hash de 26/11 em `queda.sha256`), com uma injeção manual da 09 e uma da 08.
- **Script:** `dados/27_2/temperatura_carga/validar_cega.py` (SHA-256 em `validar.sha256`, gravado em 26/11 com `regra.py`, `aprendido_P1P2.json`, a regra de alarme e `medir_queda.py`).
  - Funções copiadas da `medir_queda.py`. **Controle:** reproduz o `medir_queda_minutos.csv` do preset 2, com 0 diferenças em 1.812 minutos-tag (`validar_controle.out`).
  - Lê os eventos dos 3 slots (TAG61/65/69, alvo TAG62/66/70), porque a injeção manual ocupa o primeiro slot livre (`SIM_ANOMALIAS_CP300.c`, MAQUINA_14).
  - Ensaio do caminho do aceite no preset 2, com dado conhecido (não é validação): 08 SIM, TAG35 +12 (`validar_ensaio_preset2.out`).
- **Aceite (fixado em 26/11):**
  - 09 detectada na temperatura do mancal da bomba alvo (TAG36/TAG37), ≥ 3 min seguidos, P21;
  - 08 detectada na temperatura do enrolamento da bomba alvo (TAG34/TAG35);
  - falsos (b) = (c) = 0 das 09:00 ao fim do CSV; (a) como ressalva;
  - evento **não avaliável** (repetir) se a bomba alvo operar menos da metade da falha ou se houver reinício de preset na falha ou nos 60 min antes;
  - alarmes dentro da 05 e da 11 são relatados, não são falsos (a 05 conta na temperatura do enrolamento).
- **Tabela de injeção** (`SIM_ANOMALIAS_CP300.c`: MAQUINA_14 e slots 28–30; parâmetros iguais aos dos presets: 08 = preset 2, `SCN[108..114]`; 09 = preset 6, `SCN[24..30]`, com a duração do placar):

  | Registro (tag) | Campo | **09** às ~11:50 | **08** às ~13:30 |
  |---|---|---|---|
  | W03 (MFC) | código | **9** | **8** |
  | W04 (MFT) | alvo (0 = principal no instante; 1 = B-01; 2 = B-02) | **0** | **0** |
  | W05 (MFI) | intensidade (‰) | **1000** | **1000** |
  | W06 (MFM) | modo (0 súbita, 1 linear, 2 acelerada, 3 intermitente) | **2** | **0** |
  | W07 (MFR) | rampa (s) | **2400** | **0** |
  | W08 (MFD) | duração total (s; 0 = até cancelar) | **4200** (70 min: 40 de rampa + 30 plena) | **2400** (40 min) |
  | W09 (MFX) | comando (1 = injetar; o CLP zera) | **1**, por último | **1**, por último |
  | — | fim previsto | ~13:00 | ~14:10 |

  - **Antes de cada injeção:**
    - a bomba principal está Operando (TAG42 ou TAG43 = 2); anotar qual é;
    - a 05 e a 11 já terminaram (TAG73 = 0), ou pelo menos um slot está livre. Com os 3 ocupados, o slot C é sobrescrito;
    - não carregar preset nem cenário no dia (reinício térmico; caso da 09 em 26/11).
  - **Não usar** W09 = 2 (cancela todas) nem 3 (recupera todas).
  - Escrever W03–W08 e, por último, W09 = 1. Conferir o código no slot (TAG61, TAG65 ou TAG69) e a TAG73 = 1.
  - **Sobre as falhas:**
    - a 09 é acelerada (severidade = 1000·(t/2400)²); com dano > 50 %, sobe a vibração [código];
    - a 08 corta até 80 % da refrigeração; pode desarmar o motor a 150 °C (no preset 2 chegou a 141,7 °C sem desarmar);
    - na 09 do preset 6, a B-01 operou 50 de 70 min.
  - **Entre a 09 e a 08:** 30 min de folga. A 09 não aquece o enrolamento [código: só o `FSV[8]` entra no `ZAB`], então a P21 da 08 não é afetada. A cauda da 09 no mancal entra como (a).
- **Acréscimo (26/11, decisão da responsável): injeção da 12 às ~15:30, só para coleta.** Não há regra a validar: o detector de ritmo não passou e a 12 está encerrada para a demo. É dado novo para o pós-demo. Parâmetros iguais aos do preset 2 (`SCN[132..139]`), do código do simulador (`dados/27_2/ritmo12/resumo.md`):

  | Registro (tag) | Campo | **12** às ~15:30 |
  |---|---|---|
  | W03 (MFC) | código | **12** |
  | W04 (MFT) | alvo | **0** (não é falha de bomba; o slot usa o `FSV[12]` comum) |
  | W05 (MFI) | intensidade (‰) | **700** (consumo ±17,5 %, onda triangular de 6 min) |
  | W06 (MFM) | modo | **0** (súbita) |
  | W07 (MFR) | rampa (s) | **0** |
  | W08 (MFD) | duração total (s) | **1800** (30 min; no fim, recuperação imediata) |
  | W09 (MFX) | comando | **1**, por último |
  | — | horário e fim previsto | ~15:30 → ~16:00. Âncora: fim real da 08 (TAG73 = 0) + ≥ 40 min |

  - **Antes:** TAG73 = 0 ou um slot livre; nenhum preset ou cenário carregado no dia; anotar a bomba principal.
  - **Na validação da 46.V:** o período avaliado do `validar_cega.py` (das 09:00 ao fim do CSV, fixado em 26/11) passa a incluir a 12. O script não muda (hash mantido).
    - Alarmes da regra de temperatura **dentro** da 12 são relatados, não são falsos.
    - Depois do fim dela, contam como falsos (a)/(b)/(c), como em qualquer outro minuto: é um teste a mais de falsos com a corrente oscilando.
- **Depois:**
  - **exportar o CSV com todas as tags TAG22–TAG46 e TAG61–TAG78**, de 26/11 09:00 (24 h antes da primeira injeção do dia, a 05) até ≥ 30 min depois do fim da 12, no formato `ClienteId,TagName,DataHora,Valor`.
    - ~~Antes estavam só TAG27/28, TAG34–37, TAG42/43 e TAG61–73, até 30 min depois do fim da 08.~~
    - A cauda depois da 12 importa: os falsos da concordância apareceram 6 min depois do fim dela.
  - `sha256sum -c validar.sha256` e então `python -I validar_cega.py <csv>` (`comandos.txt`).

#### 46.V Resultado (27/11; duas medições com o script único, nada ajustado)

- **Como foi medido:** `dados/27_2/injecoes_2711/rodar_injecoes_2711.py`, gravado em 27/11 antes do CSV. Todos os hashes conferiram (`injecoes_2711.sha256`, `validar.sha256` e as entradas fixas do replay), e o `git status` estava limpo nas duas rodadas. É replay offline (`--no-build`) mais o `validar_cega.py`, sem Bridge, PSi4, CLP ou banco.
  - **1ª medição** `saida_20261127_152731`: `dados/cp300_2711.csv` (SHA-256 `e308378d…650c5f60`, até 15:22), HEAD `48a0129`. Tem 05, 09, 11, 08 (B-02) e 12.
  - **2ª medição** `saida_20261127_165653`: `dados/cp300_2711b.csv` (SHA-256 `2b465a3f…6294a1a`, até 16:53), HEAD `6e0c3ba`. É o mesmo dia, com a **08 repetida às 15:45 na B-01**.
- **Gabarito:**
  - Período D2 OK: 0 min com TAG73 = 1, e 2 min sem TAG73.
  - Sem preset nem cenário no dia, e sem reinício térmico.
  - Os horários saíram do plano (só relato): 09 às 11:33, 11 às 12:13, 08 às 12:46 e 15:45, 12 às 14:24.
  - Houve duas sobreposições: 09 com 11 e 11 com 08 (B-02).
- **Placar por evento** (`c27` = configuração completa, com as 4 relações de temperatura da T46.3a; `b27` = base antes da T46.3a). Os mapas `m2711` e `atual` dão os mesmos eventos:

  | Falha | Janela | Alvo (operando) | `c27` | `b27` |
  |---|---|---|---|---|
  | 05 | 10:54–11:23 | B-01 (parada, TAG42 = 0) | não | não |
  | 09 | 11:33–12:42 | B-02 (70/70 min) | **+29** (12:02, TAG30), 41 min seguidos, 558 ‰ (fase 2) | +29 (igual) |
  | 11 | 12:13–14:12 | principal B-02 | **+16** (12:29, TAG26 e TAG22), 35 min seguidos; é o minuto em que a válvula tentou abrir (TAG45 = 1) | +16 (igual) |
  | 08 | 12:46–13:25 | B-02 (14/40 min) | **+28** (13:14, TAG35), 12 min seguidos | não |
  | 12 (só coleta) | 14:24–14:53 | principal B-02 | não (sinal breve às 14:41) | não |
  | 08 | 15:45–16:24 | B-01 (11/40 min) | **+4** (15:49, TAG34), 36 min seguidos; **a bomba desarmou às 15:56** (TAG42 = 4): 7 min depois, com a calibração da validação (P1+P2), que é a do `c27`; na configuração da demo (treino D2), 3 min (ver "D3 com treino D2" abaixo) | não |

- **`validar_cega.py` (aceite fixado em 26/11):**
  - **09: SIM**, TAG37 às +38 (12:11), com a bomba alvo operando 70/70 min. Igual nas duas medições.
  - **08: não avaliável.** Na 1ª medição, a bomba alvo operou 14/40 min (B-02). Na 2ª, 11/40 (B-01): a própria falha desarma a bomba. A regra alarma nas duas janelas: TAG35 +28 e TAG34 +4.
  - **Falsos:** (b) = 0 e (c) = 0 nas duas medições. (a) = 0 na 1ª e 29 na 2ª.
  - O `VEREDITO` impresso é "NAO PASSA" nas duas. É efeito do problema abaixo, não uma reprovação.
- **Os 29 min depois das 16:24 (classe a):** da 16:25 às 16:53 (fim do CSV), a B-01 continuou em Falha (TAG42 = 4 desde 15:56).
  - A relação da TAG34 alarma nesses 29 min; o `validar_cega.py` os classifica como (a), cauda com dado anormal.
  - No placar, são 29 falsos fora na TAG34 (só no `c27`) e 29 na TAG42, pelo estado Falha (nas duas configurações).
  - **Falsos fora no placar:** 1ª medição 24 (`c27`) e 24 (`b27`); 2ª medição **82** e **53**. A única tag que difere entre `c27` e `b27` é a TAG34 (29 e 0).
- **Problema do `validar_cega.py` (para depois da demo; o script não muda agora, para manter o hash de 26/11):** **[código]**
  - (1) "NAO AVALIAVEL" começa com "NAO ", e o veredito procura justamente esse prefixo, então um evento não avaliável sai como "NAO PASSA".
  - (2) O resultado é guardado por código de falha e sobrescrito a cada evento, então **só a última ocorrência** de cada código entra no aceite. A 08 das 12:46 não aparece na 2ª medição.
  - **Correção proposta, pós-demo e com aprovação própria:** testar "NAO " sem "NAO AVALIAVEL" e listar o aceite por evento. Depois, gravar um hash novo e reproduzir as duas medições.
- **Perguntas para a equipe (automação/CLP e simulador):**
  - Quais são os **limites de alarme de processo do CLP** (alto e muito alto) de **vibração**, **corrente** e **temperatura** (enrolamento e mancal)? Servem para conferir a frase "dentro da faixa" do `Docs/DEMO_COBERTURA_22.md`, que hoje usa a escala de fábrica.
  - **Como resetar uma bomba em Falha no simulador?** A B-01 ficou em Falha desde 15:56 até o fim do CSV, e isso gera os 29 min de cauda acima. Também impede repetir a injeção na mesma bomba.
- **Decisão D3 da responsável (27/11): SIM.** As 4 relações de temperatura (TAG34–TAG37) entram na demo. São aplicadas no **passo A8** do `Docs/ROTEIRO_T43_T46.md`, pela API ou pela tela, e não pelo arquivo de regras.
  - **Motivo:** a 09 passou na validação cega (TAG37 +38); na 08, na configuração da demo (treino D2), o aviso veio 3 min antes do desarme; com a calibração da validação (P1+P2), 7 min; 0 falsos das classes (b) e (c).
  - **D3 com treino D2 (decisão da responsável, 30/11): mantém o D2**, fixado em 26/11. Escolher o período pelo resultado da 08 seria ajuste depois do dado.
    - **Conferência de sanidade de 30/11** (offline, dados já conhecidos, **não é validação cega**; `dados/27_2/d3_recalibracao/`): calibração pelo próprio código da API, como no A8. 09: +36 pela TAG37 (P1+P2: +38). 08 na B-01: +8 pela TAG34 (P1+P2: +4). Falsos a/b/c: 27/11 26/0/0 (P1+P2: 29/0/0); 09–13/11 1/0/0 nos dois.
    - **Prévias:** as 4 com R² abaixo de 0,9 (0,703 a 0,878), ou seja, aviso `r2_baixo` (aviso, não bloqueio); sem descontinuidade no período.
    - **Para depois da demo:** com o D2, a tolerância sobe **81 % na TAG34** (182,0 → 328,9) e **52 % na TAG36** (99,4 → 150,7). Investigar por que a dispersão é maior nesse período (causa não investigada).
    - **Observação:** no preset 6, a TAG36 passa a alarmar em **+67** da falha 10 (16:35) com o D2, em vez de +36 (16:04).
  - Continua dependendo da 45.7, com a migration T46 no `ia_config.db`, e das TAG34–TAG37 monitoradas com perfil (D1).
- **05 repetida em 30/11, na B-01 (11:00–11:29, 700 ‰): inconclusiva.** Replay offline, `saida_20261130_121220` (`dados/cp300_3011.csv`, SHA-256 `4f0e5599…58ebe`, HEAD `4bda541`).
  - **Placar:** não detectada no `c27` nem no `b27`, nos dois mapas; 0 minutos-tag atribuídos e 105 coincidências. A B-01 ficou em Operando (TAG42 = 2) nos 30 min.
  - **Por que é inconclusiva:** a B-01 foi rearmada às **10:49**, 11 min antes da injeção (estava em Falha até 10:48).
    - A **TAG27** (4 alarmes, 10:56–10:59) e a **TAG29** (5, 10:55–10:59) já alarmavam antes e ficaram excluídas pela P21, assim como a TAG42 (9, pelo estado Falha até 10:48, só no mapa `m2711`, como a TAG29).
    - A TAG27 alarmou nos 30 min da injeção, mas esses alarmes não podem ser atribuídos à 05.
    - A **TAG34 subiu de 254 (10:49) a 665 (11:29)**: aquecimento da bomba, que já estava em andamento antes da injeção (463 às 10:59). Sem alarme na TAG33, na TAG34 e na TAG36.
  - **30 min depois (11:30–11:59):** 72 minutos-tag de alarme com TAG73 = 0 (TAG27 24, TAG26 17, TAG29 15, TAG32 10, TAG31 6), iguais no `c27` e no `b27`. `validar_cega`: falsos a/b/c 0/0/0 (só as relações da TAG34–TAG37) e veredito não avaliável (sem 08 e 09 no período).
  - **A fazer:** repetir a 05 com a planta estável há **≥ 2 h** (nenhuma bomba ligada ou rearmada). **Repetida na B-02, abaixo, com ciclo de bomba durante a falha; nova rodada sem troca de bomba fica em aberto.**
- **05 repetida em 30/11, na B-02 (15:19–15:48, 700 ‰, W04 = 2): detectada, com ressalva.** Replay offline, `dados/27_2/injecoes_3011/saida_20261130_162440` (script e comando com hash em `injecoes_3011.sha256`, gravados às 15:06, antes da injeção; `dados/cp300_3011_05.csv`, SHA-256 `57a3cf79…336ff5a`; HEAD `0c585ea`, `git status` limpo, DLL Release `514c3fae…17400e`). Replay só de 30/11 14:30 a 16:20, com CSV desde 29/11 14:00: **~25 s por replay** (27 s no `b27` e 23 s no `c27`).
  - **Placar:** detectada nas 4 combinações (`b27`/`c27` × `m2711`/`atual`): **TAG28 às 15:39 (+20)**, 10 min seguidos, confirmada às 15:41; sinal breve da TAG33 às 15:34 (+15); sem exclusões da P21; 3 falsos fora (TAG26 14:47, TAG28 e TAG29). `b27` e `c27` iguais, então as regras novas não mudam o resultado. Atribuídos / coincidências: 21 / 15 (`m2711`) e 13 / 23 (`atual`).
  - **Ressalva:** a B-01 ligou às 15:41 (ciclo do nível), logo após o 1º alarme. **[Confirmado no dado]** TAG42 = 0 às 15:40 e 2 às 15:41; só 2 dos 10 min da TAG28 (15:39 e 15:40) são anteriores, e o critério de 3 min seguidos se completa no mesmo minuto em que a B-01 entra. A corrente da B-02 cai de 346 (15:40) para 232 (15:41).
  - **[Dado]** A janela móvel de 24 h do baseline por regime (29/11 14:30 → 30/11 14:30) tem a B-01 em Falha em 1.218 de 1.440 min e a 05 das 11:00. Efeito não testado.
  - **Ao vivo** (API na cópia `ensaio`, com as 7 relações no treino D2, ver 45.7): TAG28 desde 15:39 e TAG33 às 15:34, 15:39 e 15:40, como no replay. Diferenças não investigadas: TAG25 com 14 min no replay (15:27–15:40, pelos detectores da média) e nenhum ao vivo; TAG26 (15:20 e 15:39), TAG29 (15:41) e TAG27, TAG31 e TAG32 (15:50) só ao vivo, e a TAG29 às 15:50 só no replay.
  - **Situação sobre 24 (30/11): 18 detectadas, 1 parcial (07), 1 em estudo (12), 4 dependem de terceiros (02, 06, 22, 31).**

#### 46.F02 Falha 02 com a relação dinâmica (26/11; conferência em Python; não passou)

- **Pedido:** "a conferência da 02 com a relação com τ, como combinado". O combinado não estava registrado; interpretado como as 10 relações da 45.C com o modelo de 1ª ordem. Regra fixada antes (`dados/27_2/relacao_tau/`, `regra.sha256`), medida uma vez.
- **Resultado:**
  - τ aprendido = **1 min (estático) em 8 de 10 relações**; 1,5 min nas linhas "ambas" (RMS cai à metade);
  - a 02 fica igual à 45.C (pico de 1,08 × tolerância, 9 de 12 min aplicáveis, sem confirmação);
  - **0 falsos a mais** em 09–13/11 e nos presets 2/2b;
  - controle com τ = 1 bate com a 45.C. As 3 linhas "só B-02" diferem até 1,1 % na tolerância porque a 45.C incluiu o minuto final do treino.
- **[Confirmado no dado]** Vazão e frequência respondem dentro do minuto; o τ não ajuda a 02. O limite continua sendo a falha curta e a aplicabilidade só com a B-01 sozinha.
- **Decisão da responsável (26/11):** 02 com τ **não aprovada**. A 02 fica como **"depende de terceiros: curva da bomba do fabricante"**.
- **Muda a detecção:** só depois de implementada e aprovada, com a chave ligada.

---

*Tarefas RC-0 a RC-12 acrescentadas em 2026-11-12: implementação do item 12 (Opção A, regime combinado com 3 componentes). O detalhe de cada uma (objetivo, arquivos, aceite) está em `PLANO_REGIME_COMBINADO.md` §6. Cada tarefa cabe numa sessão e exige aprovação própria.*

**Regra comum:** tudo fica atrás da chave `AnomalyDetection:RegimeCombinado:Habilitado`, **desligada por padrão**. Com ela desligada, o replay tem de sair **idêntico byte a byte** ao atual (verificado pela RC-2 a cada tarefa de código). Só a RC-12 muda a detecção. **Rollback:** desligar a chave; depois `Ativo = false` por tag.

| # | Tarefa | Arquivos principais | Aceite resumido | Depende de | Muda comportamento |
|---|---|---|---|---|---|
| RC-0 | ✅ **Concluída com ressalva (2026-11-13).** CSV `dados/cp300_09a13nov.csv` (09/11 12:30 → 13/11 07:59; trecho comum com o de 10–11/11 idêntico). **Tupla pura = `RB0xS` nos 5.474 minutos** (mesma partição, 0 minutos diferentes; (0,0,·) nunca ocorre) ⇒ tupla pura confirmada, sem ajuste de mapa. Replays (12): preset 1 idêntico à etapa 0; preset 6 idêntico + minuto 17:40 sem alarme; madrugada `combs`: **B-01 = 30** (meta ≤ 30), total 198 → 74, B-02 32 → 0. **Ressalva:** 9 minutos-tag da B-01 ainda caem no `Global` (00:43–00:45). Causa: a classe "B-01 parada + 380" tinha 27–29 pontos na janela de 24 h (mínimo 30), por causa da alternância das bombas entre as noites. Aceita pela responsável; recontar na RC-11; nenhum limiar alterado. Referência da RC-2 regenerada com as 6 execuções `rc0_*` (`rec`/`combs`): 12 execuções, **0 diferenças**. Ver `PLANO_REGIME_COMBINADO.md` §5.7 | nenhum do repo; exportação pela equipe, com autorização (Bridge). `Compare-Replay.ps1`: entrada por execução + execuções RC-0 (aprovado) | B-01 madrugada ≤ 30 sem fallback da 1ª noite; tupla = `RB0xS` minuto a minuto (ou diferenças listadas) | — | não |
| RC-1 | ✅ **Concluída (2026-11-12).** Análise do atraso da detecção confirmada da TAG29 (§5.6, itens 2 e 3). Causa: com o regime, mediana e MAD sobem (139/18 → 164–171/23,5), o limite de "fora" passa de 232 para 285–293 e a Persistência fica em 0 até 15:39; o MAD sai da saturação. O desenho da Opção A não muda. **Decisão (a), 2026-11-12:** atraso de 3 min aceito; o critério da RC-11 passou a ser "até 15:37" (§5.6.2). Ver `PLANO_REGIME_COMBINADO.md` §5.6.1 | só leitura de `dados/e0_preset6_*.csv` e dos detectores | tabela por detector e minuto `rec` × `combs`; hipótese confirmada ou descartada | — | não |
| RC-2 | ✅ **Concluída (2026-11-12).** Referência congelada e regressão byte a byte. `Compare-Replay.ps1 -Gerar` gravou `dados/rc2_referencia/` (manifesto + 6 execuções `sem`/`rec` de preset 1, madrugada e preset 6; idênticas às `e0_*`). Duas rodadas de comparação: **0 diferenças** (CSV por SHA-256, log por linha). Teste golden `Golden_BombasComRegime_SaidaIdenticaAReferencia` verde; testes da ferramenta 32/32. Execuções da RC-0 incluídas em 2026-11-13 (12 execuções; 0 diferenças). Ver `PLANO_REGIME_COMBINADO.md` §6.3, RC-2 | `tools/Cp300OfflineReplay/Compare-Replay.ps1` (novo), `Cp300OfflineReplayTests.cs`, `IAApi.Tests/Cp300Replay/Golden/` | 0 diferenças em duas rodadas no código atual; teste golden verde | — | não |
| RC-3 | ✅ **Concluída (2026-11-13).** Resolver com dois ponteiros: dentro do laço, `FindCausalRegimePoint` deu lugar a um ponteiro que só avança (O(n + m)); o ponto atual continua com a busca linear; testes de idade num helper comum. Equivalência com a implementação linear anterior (oráculo copiado no teste): 3000 cenários aleatórios com semente fixa + 5 casos de timestamps repetidos, mesmos `Applied`, `Reason`, contagens e mesmos objetos selecionados; teste com mutação (`<=`→`<`) falha. Testes relacionados 128/128; `Compare-Replay.ps1`: **0 diferenças** em 6 execuções. Custo do preset 6 dentro do ruído (`rec` 17,7 s → 16,3–17,8 s). Ver `PLANO_REGIME_COMBINADO.md` §6.3, RC-3 | `OperationalRegimeHistoryResolver.cs` + testes | igual ao oráculo linear em séries aleatórias; RC-2 com 0 diferenças; custo medido | RC-2 | não (provado) |
| RC-4 | ✅ **Concluída (2026-11-13).** Decisões de §6.2 fechadas: (a) `TagRegime` + coluna `MapaEstados`; tupla pura com mapa configurável (conferir na RC-0); fora do mapa passa sem mudança e vai ao relatório; comparação e formato da chave conforme a recomendação. Classes novas e isoladas: `RegimeCombinadoOptions` (`AnomalyDetection:RegimeCombinado:Habilitado`, padrão `false`, registrada na DI, `appsettings.json` sem mudança), `OperationalRegimeStateMap` (parse `2:2;*:0`, tolerância, `*`, `OutOfMap`) e `OperationalRegimeKey` (`TAG42=2\|TAG43=0\|TAG46=380`, invariante). Nada as chama ainda. 65 testes novos; relacionados 205/205; `Compare-Replay.ps1`: **0 diferenças** em 6 execuções. Ver `PLANO_REGIME_COMBINADO.md` §6.2 e §6.3, RC-4 | `RegimeCombinadoOptions.cs`, `OperationalRegimeStateMap.cs`, `OperationalRegimeKey.cs` (novos), DI | unitários de parse, chave e opções (padrão `false`); RC-2 com 0 diferenças | RC-0 | não |
| RC-5 | ✅ **Concluída (2026-11-13).** Entidade `TagRegimeComponenteIa` (componentes 2..N; tabela `TagsRegimesComponentesIa`, FK para `TagsRegimesOperacionaisIa` com cascata, índice único (`ConfiguracaoId`, `Ordem`), `CHECK Ordem >= 2`) e coluna nula `MapaEstados` em `TagsRegimesOperacionaisIa`; migration `20261113160248_RC5_AddTagRegimeComponente` + snapshot. Nada lê as tabelas novas. **Migration não aplicada em nenhum banco real** (nem `ia_config.db` local, hash conferido antes/depois, nem PK2). 7 testes novos em SQLite em memória (`Up` da cadeia inteira, restrições, cascata, `Down` preservando a configuração, `Up` de novo, `EnsureCreated`, modelo = snapshot); relacionados 212/212; `Compare-Replay.ps1`: **0 diferenças** em 6 execuções. Ver `PLANO_REGIME_COMBINADO.md` §6.3, RC-5 | `Models/`, `Data/AppDbContext.cs`, `Migrations/` | `Up`/`Down` em SQLite vazio; testes atuais verdes; **não** aplicar no PK2 | RC-4 | não |
| RC-6 | ✅ **Concluída (2026-11-13).** Sobrecarga `Resolve(configuração, componentes 2..N, alvo, séries 1..N, instante)` com um ponteiro por componente, ponto descartado se faltar qualquer componente, estado atual exige todos; `CurrentRegimeKey` na resolução (nula no caminho atual). **Decisões de 13/11/2026:** (1) lag e tolerância de alinhamento da configuração valem para todos os componentes (aprovado); (2) comparação: os dois lados mapeados (entrada ou `*`) ⇒ exato; algum lado fora do mapa sem `*` (ou componente sem mapa) ⇒ `\|Δ\| ≤ ToleranciaEstado`. Assinatura atual sem mudança e sem delegação; nada no runtime chama a sobrecarga. Equivalência: 1 componente sem mapa = oráculo linear da RC-3 em 3000 cenários + timestamps repetidos; N componentes = oráculo de tupla em 3000 cenários; mutações (`<=`→`<` no ponteiro: 16 testes falham; fora do mapa exato: 3 falham). Relacionados 250/250; `Compare-Replay.ps1`: **0 diferenças** em 6 execuções. Ver `PLANO_REGIME_COMBINADO.md` §6.2 e §6.3, RC-6 | `OperationalRegimeHistoryResolver.cs` + testes | unitários de §3.2; 1 componente = caminho atual; RC-2 com 0 diferenças | RC-3, RC-4 | não (provado) |
| RC-7 | ✅ **Concluída (2026-11-13).** Bloqueio de rótulos por cliente (item 11), válido para todos os componentes. Lista em `AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente` (`OperationalRegimeForbiddenTagsOptions`, vazia por padrão; `appsettings.json` não mudou). O provider recusa a `TagRegime` da lista antes de consultar o histórico, com motivo e linha `BASELINE POR REGIME RECUSADO`. Testes do provider e relacionados 122/122; `Compare-Replay.ps1`: **0 diferenças** em 6 execuções. Ver `PLANO_REGIME_COMBINADO.md` §6.3, RC-7 | `OperationalRegimeBaselineProvider.cs` + testes | TAG73 recusada com a lista; lista vazia = idêntico | — | não (lista vazia por padrão) |
| RC-8 | ✅ **Concluída (2026-11-13).** Service e provider com componentes, atrás da chave `AnomalyDetection:RegimeCombinado:Habilitado` (desligada). **Provider:** com a chave desligada, a tabela de componentes não é lida (teste com a tabela apagada) e `MapaEstados` é ignorado. Com a chave ligada e componentes cadastrados, ele carrega os componentes por `Ordem` e recusa, antes de qualquer consulta, componente da lista da RC-7 ou com `TagRegime` vazia. Depois faz uma consulta por componente na mesma janela; falha em qualquer consulta ⇒ fallback global. Com a chave ligada e sem componentes, segue o caminho atual. **Service:** sobrecarga com a lista de séries, que delega ao resolver da RC-6; a assinatura atual não muda (trecho comum extraído). **Resolução:** `OperationalRegimeBaselineResolution.CurrentRegimeKey`, nula no caminho atual. 20 testes novos (provider 14, service 6), incluindo injeção de dependências pela seção. Mutação da chave (sempre ligada / sempre desligada): 6 e 8 testes falham. Relacionados 314/314; `Compare-Replay.ps1`: **0 diferenças em 12 execuções**, sem e com `-HistoricoCausal`; suíte completa **987/987**. Ver `PLANO_REGIME_COMBINADO.md` §6.3, RC-8 | `OperationalRegimeBaselineProvider.cs`, `OperationalRegimeBaselineService.cs` + testes | chave desligada com componentes = sem componentes, sem consulta extra; ligada: 3 consultas e fallback em falha | RC-5, RC-6, RC-7 | só com a chave |
| RC-9 | ✅ **Concluída (2026-11-13).** `BaselineDiagnostic.RegimeKey` (parâmetro opcional no fim do construtor; espaços ⇒ nula) com `[JsonIgnore(WhenWritingNull)]` na propriedade. Assim ela fica fora do JSON quando nula nos dois pontos de serialização levantados: o exportador JSONL (`JsonIgnoreCondition.Never`) e o endpoint `GET /intelligence-lab/diagnostics/{id}` (padrão web do `AddControllers`). A cópia do `InMemoryDiagnosticCollector` só repassa o objeto. `PrepararAsync` preenche a chave só com o regime aplicado (vinda da RC-8); a linha `BASELINE POR REGIME APLICADO` ganha `Chave=…` só quando ela existe. Não entra em nenhuma decisão. 12 testes novos: JSON do baseline sem chave igual ao literal do contrato anterior, no JSONL e no padrão web; com chave, `regimeKey` no fim; preparação de ponta a ponta com a chave desligada (sem chave no diagnóstico, no JSON e no log) e ligada; regime não aplicado sem chave. Mutação (sem o `JsonIgnore`): 3 testes falham. Relacionados 505/505; `Compare-Replay.ps1`: **0 diferenças em 12 execuções**, sem e com `-HistoricoCausal`; suíte completa **999/999**. Ver `PLANO_REGIME_COMBINADO.md` §6.3, RC-9 | `DiagnosticContracts.cs`, `PredictionDetectionPreparationService.cs` | JSON e log iguais com a chave desligada; RC-2 com 0 diferenças | RC-8 | só com a chave (observabilidade) |
| RC-10 | ✅ **Concluída (2026-11-13).** Replay com `--regime-combinado` (liga `RegimeCombinado:Habilitado` só no provider do replay, com TAG60–TAG81 na lista de tags proibidas do cliente), `--regime TAG27=TAG42+TAG43+TAG46` (componente 1 na linha principal com `MapaEstados`; 2..N em `TagsRegimesComponentesIa`) e `--regime-mapa "TAG42=2:2;*:0"`. Sem a opção, `+` e `--regime-mapa` são recusados (código 2) e o provider é construído como antes. Recusa TAG60–TAG81 em qualquer componente, componente ausente do CSV, repetido ou igual à tag analisada, e mapa inválido ou de tag que não é componente. Coluna `chave_regime` (de `BaselineEfetivo.RegimeKey`) só com a opção; no log, cobertura por chave no treino e na primeira janela móvel, com valores fora do mapa. 11 testes novos (parse, rótulo nas posições 1–3, recusas, 1 componente = golden RC-2 + coluna vazia, golden novo `replay_bombas_regime_combinado.csv` sem/com `HistoricoCausal`, cobertura no log). Mutação (coluna sempre vazia): os 2 goldens novos falham. Ferramenta 44/44; `Compare-Replay.ps1`: **0 diferenças em 12 execuções**, sem e com `-HistoricoCausal`; suíte completa **1010/1010**. Ver `PLANO_REGIME_COMBINADO.md` §6.3, RC-10 | `tools/Cp300OfflineReplay/` + testes | `tools/Cp300OfflineReplay/` + testes | sem a opção, saída idêntica; TAG60–81 recusada em qualquer componente | RC-8, RC-9 | não (ferramenta) |
| RC-11 | ⚠️ **Aprovada com ressalvas (2026-11-16).** ✅ **Decisão da responsável (2026-11-16): 3 componentes** (estado da própria bomba, estado da outra bomba e TAG46), com os mapas de §6.2 (`PLANO_REGIME_COMBINADO.md` §7.9). Replay com `--regime-combinado --historico-causal` sobre `dados/cp300_09a13nov.csv` em 5 cenários (preset 1, madrugada de 11/11, preset 6, 18 h normais de 12/11 e preset 3 de 13/11), com 3 componentes (`combr`) e 2 componentes (`comb2r`): 10 execuções, 0 erros e 0 divergências.<br>**(1)** `Compare-Replay.ps1`: 0 diferenças em 12 execuções, sem e com `-HistoricoCausal`.<br>**(2)** Equivalência: 0 linhas diferentes em 8 comparações (`rc0_*_combs`/`comb`, `p3_combs`, `p3b_combs`).<br>**(3)** Metas de §3.1 atendidas: B-01 no preset 1 = 4; B-01 na madrugada = **30 (no limite)**; B-02 no failover = 0; TAG29 com 1º alarme às 15:32 e 0 antes da falha. **Fallbacks por poucos pontos: 174 minutos-tag nas bombas (72 com alarme)**, sempre na 1ª noite com 380 depois de um rodízio: 11/11 00:43–00:45 (9, B-01) e 13/11 00:47–01:12 (63, B-02; classe com 14–29 pontos). Mais 12 na TAG26 (transição da válvula). Foram para o item 24.<br>**(4)** TAG29 às 15:33/15:34: chave `TAG42=2\|TAG43=0\|TAG46=450`, média 169,9/170,1, desvio 27,4/27,7, 434/435 pontos, `OperationalRegime`; **confirmada às 15:37 (no limite)**.<br>**(5)** Custo do preset 6 em Release: 15,2 s com a chave desligada (`combs`) contra 16,4 s ligada (`combr`), +8 %, dentro da variação. I/O (3 consultas por tag) não medido.<br>**Com × sem set-point:** total 830 × 1.028; preset 3 com 5 × 4 de 7 falhas e 37 × 62 falsos; sem set-point falham B-01 no preset 1 (6) e B-02 no failover (40). Nas madrugadas, cada um ganha numa: 11/11 74 × 58; 13/11 113 × 110, com a B-01 16 × 78. Recomendação: 3 componentes. Ver `PLANO_REGIME_COMBINADO.md` §7.<br>**Escopo original:** Equivalência com a etapa 0, metas de §3.1, critério da TAG29 e custo. **Acrescentado em 2026-11-13 (saída da RC-0): antes de decidir os componentes, comparar o regime combinado com e sem set-point.** São 2 componentes (própria bomba e outra bomba, equivale a `comb`) contra 3 (mais TAG46, equivale a `combs`), de dia (preset 1 e preset 6) e de madrugada, nos CSVs de 10–11/11 e de 09–13/11. Medir: alarmes da B-01 e da B-02, falsos fora da falha, failover do preset 6, TAG29 e `origem_baseline = Global`. **Motivo:** com a noite anterior, `comb` teve menos alarmes na madrugada (58 contra 74; B-01 0 contra 30). Mas o set-point ainda foi necessário para a B-02 no failover do preset 6 (40 → 0) (`PLANO_REGIME_COMBINADO.md` §5.7.4). A escolha não exige código: a RC-10 aceita N componentes. Os fallbacks por poucos pontos que sobrarem vão para o item 24 | nenhum código; resultado em `PLANO_REGIME_COMBINADO.md` §7 | regressão byte a byte; mesmas decisões que `e0_*_combs` (3 componentes) e `e0_*_comb` (2 componentes); **TAG29 com detecção confirmada até 15:37 no preset 6** (decisão (a), §5.6.2); se depois, documentar a causa e parar; **tabela com e sem set-point (dia e madrugada) e decisão dos componentes registrada pela responsável antes da RC-12** | RC-0, RC-1, RC-10 | não |
| RC-12 | ⚠️ **Aceita com ressalvas (2026-11-23, decisão da responsável); o regime continua ligado por padrão (Development).** Ensaio no preset 5 em 19/11 (sessão B) e análise na sessão C (23/11); **falsos medidos com o preset 2 nas 24 h**; validação no simulador. Detalhe em `PLANO_REGIME_COMBINADO.md` §8.<br>- **Ensaio:** `$T0` = 19/11 13:12, cortado às 17:00. A API parou de avaliar às **16:37:44** (Bridge travado; caiu às 16:50:40; conexão recusada até 17:13). TAG73 = 1 em 235 min nas 24 h antes do `$T0`.<br>- **(2)** ciclo médio de **14,4 s** ❌ (7,0 s às 12h; 24,2 s às 16h); idade p95 de 1,09 min ✅; intervalo por tag de 1,25 min ✅; **20** buscas de regime por ciclo (18 + TAG24 + TAG26). **(3)** Dump 1.976 de 1.976 ✅. **(4)** regime e chave em 99 de 99 leituras por bomba na janela estável 1 ✅; fallbacks só nos transitórios (TAG24 com TAG46 = 500; bombas na parada; TAG26 com TAG45 = 3). **(5)** 45 falsos em 138 min = **19,6/h** e **26,9 %** dos 167 sem regime ❌; TAG23 (sem regime) com 17 dos 45. **(6)** origem e chave **97,93 %** ❌, decisão **99,19 %** ✅, \|Δnota\| ≤ 1 **97,77 %** ✅; 72 de 74 divergências no minuto da troca de estado (**tarefa 41**).<br>- **Lentidão à tarde:** falta de memória no PC (7,7 GB; 3 avisos do Windows), com contribuição do Dump [inferência].<br>- **Pendências:** TAG23 sem regime (principal fonte de falsos estáveis); medir o preset 2 de novo com 24 h de histórico; exportar as anomalias da API do ensaio; o Dump reescreve o JSON inteiro a cada passada.<br>- **Lições para a demo:** PC com pouca RAM; Bridge e API em janelas próprias, fora do VS Code; sem o Dump; fechar programas pesados.<br>- **Retreino na demo:** só a TAG29 (a TAG27 foi recusada no preset 2).<br>~~⏳ **NÃO aprovada (2026-11-16).**~~ **[Histórico]** Por decisão da responsável, fica para **depois da tarefa 6** (cadência do ciclo) e **da tarefa 27** (retreino do perfil do PK2). Será feita numa **sessão acompanhada**, junto com a ativação da chave `AnomalyDetection:HistoricoCausal` (tarefa 25). Componentes: os 3 decididos na RC-11 (`PLANO_REGIME_COMBINADO.md` §7.9).<br>**[17/11, segunda rodada, decisão da responsável]:** a RC-12 **deixa de depender da 6.1–6.3** (pausadas). Da tarefa 6, o pré-requisito passa a ser a **6.0b (feita)**, com o **`HistoricoCausal` ligado** na sessão (e o reuso do histórico, em Development). Isso substitui o pré-requisito "tarefa 6" do `PLANO_REGIME_COMBINADO.md` §7.9. Ensaio antes da demo (37-D8); ativação na demo só se o ensaio passar. **Atenção [inferência, não medido]:** as 3 consultas do regime por tag de bomba são síncronas [código]; com ~4 s por requisição, o ciclo do PK2 pode ir de ~61 s para ~140 s (~3,5 min por tag). Medir no ensaio (`PLANO_PRODUTO.md` §9.3). **Preparação recomendada: tarefa 38** (18 → 3 requisições por ciclo, buscando cada tag de regime uma vez por ciclo e por cliente). Pré-requisitos revistos também em `PLANO_REGIME_COMBINADO.md` §7.9.1.<br>**[17/11, diagnóstico do Bridge, P46]:** o custo de ~4 s de cada uma dessas consultas vem, provavelmente, do próprio Bridge (conexão nova, chamada de teste e catálogo completo a cada requisição). Proposta na **tarefa 39** (custo de cada requisição), complementar à 38 (número de requisições). Não é pré-requisito da RC-12 sem decisão da responsável.<br>**[17/11, proposta da tarefa 37, não aprovada]:** o cadastro dos componentes e mapas passaria a ser feito pela tela do IAFront (37-D5 a D7, sempre salvo inativo), e não direto no banco. A RC-12 fica só com a ativação. **Atenção [código]:** uma linha com `Ativo = true` e a chave desligada aplica só o componente 1, sem mapa.<br>**[18/11] Plano aprovado (decisões D1–D8) e sessão A feita, sem commit:**<br>- **Cadastro:** carga única com `cadastrar-regimes` (`tools/Cp300OfflineReplay/README.md` §2.6), nas tabelas de sempre; **a D5 passa a editar as mesmas linhas**. Gravado com `Ativo = 1` e a IAApi parada (D3); `combr` completa, 8 linhas (D2).<br>- **Chaves:** `HistoricoCausal`, `RegimeCombinado` e a lista TAG60–TAG81 do PK2 (grafias `PK2.TAGnn` e `TAGnn`) ligadas por padrão **só em Development** (`appsettings.Development.json`); o `Start-IAApiComLog.ps1` segue o appsettings e ganhou `-SemHistoricoCausal`/`-SemRegimeCombinado` (D4).<br>- **Aceite (D7):** ensaio ao vivo no preset 5 + equivalência API × replay, com os critérios e as tolerâncias do roteiro (D6). O aceite original nos presets 1 e 6 fica substituído.<br>- **Rollback revisto:** `cadastrar-regimes --desativar` com a API parada. Desligar a chave não basta (teste `Provider_ChaveDesligada_ComAsLinhasAtivas_AplicaSoOComponente1`).<br>- **Sessão B:** `Docs/ROTEIRO_RC12.md`.<br>Ativação no ambiente de teste do PK2 | banco e configuração do PK2 | `RegimeKey` no diagnóstico durante presets 1 e 6; alarmes na ordem do replay; tempo de ciclo com 3 consultas por tag de bomba; validação no simulador, não em planta | RC-11 + ~~tarefas 6,~~ **6.0b (feita) + `HistoricoCausal` ligado (25)** + 27 e **35** (P43: banco com a migration RC-5; **35.1 e 35.2 feitas em 17/11**) + ensaio da 37-D8 + aprovação | **sim** |
