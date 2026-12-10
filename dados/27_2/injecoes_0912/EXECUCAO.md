# Log de execução: injeções IA × CLP (injecoes_0912)

Registro cronológico da campanha. **Não faz parte do pré-registro**: não entra no `injecoes_0912.sha256`, e o `PREREGISTRO.md` não muda. Os horários são do relógio do PC (08/12/2026). As anotações feitas no simulador são da responsável.

## 08/12/2026, 15:32: antes da 10 (checklist; leituras feitas só lendo, às 15:28)

As leituras foram feitas no Bridge (`GET /valor-atual`, dataHora 15:28; `GET /historico`) e na API (`GET /api/anomalias`, 15:28:35). A API está no ar desde 15:18:12 (log `dados/logs/iaapi_20261208_151812.log`). Nada foi escrito no simulador.

- **Item 2 — desvio.** W73 (TAG74) = 2 com TAG76 = 3 (Concluído), no passo 15 (TAG75), desde 07/12 15:00. A situação é tratada como "nenhum preset rodando". O simulador não foi alterado. Decisão da responsável, 08/12.
- **Item 5 — referência do set-point.** A referência é o set-point na 1ª injeção da campanha (a 10, em 08/12): **380** (TAG46 = 380 desde 13:47). Vale também para 09/12. Decisão da responsável, 08/12.
- **Item 4 — observação.** A B-02 está em partida fria desde 15:11: rodízio, com TAG43 indo de 0 para 2 e TAG44 de 1 para 2. A TAG37 (mancal da B-02) ainda sobe: 26,1 °C às 15:22 e 27,1 °C às 15:28. O texto do item está atendido (B-02 em Operando há 17 min às 15:28, sem estado 4 nos 60 min).
- **Outros itens às 15:28:**
  - TAG73, TAG61, TAG65 e TAG69 = 0.
  - TAG48 = 0 e TAG49 = 0. O alarme 04 apareceu às 15:04 e saiu às 15:15, no ciclo de 100 min.
  - TAG42 = 0, TAG43 = 2, TAG44 = 2.
  - TAG34 32,4 °C, TAG35 32,3 °C, TAG36 25,3 °C, TAG37 27,1 °C.
  - Nenhuma anomalia da IA desde 15:08 (170 leituras).
  - Ficam com a responsável, no simulador: W94, ED2, tecla OK, rearme automático e os valores de W03–W08.

## 08/12/2026, 15:34: correção da entrada das 15:32 (item 5)

- **Fica anulada** a frase "Vale também para 09/12" do item 5 da entrada das 15:32. A entrada original não foi apagada.
- **O item 5 vale por dia:** a referência é o set-point na 1ª injeção de cada dia. Em 08/12 ela é **380**.
- **Em 09/12:** nenhuma injeção, contando a janela do CLP dela (fim + 60 min), pode atravessar as trocas diárias de set-point, por volta das **13:46** e das **18:47**. Esses horários vêm do histórico da TAG46: em 07/12 e 08/12, 450 → 380 às 13:46–13:47; em 07/12, 380 → 450 às 18:46–18:47. Decisão da responsável, 08/12.

## 08/12/2026, 15:58: falha 10 injetada

- **Anotação da responsável:** falha 10, **W09 = 1 às 15:50** de 08/12. Os valores W03–W08 foram conferidos na tela.
- **Confirmação pelo Bridge** (`GET /historico`, lido às 15:57): TAG61 = 0 até 15:50. **1º minuto com TAG61 = 10: 15:51** (início oficial). Nesse minuto: TAG62 = 2 (alvo B-02), TAG64 = 2 (Rampa), TAG73 = 1 e TAG63 = 0.
  - A severidade (TAG63) sobe ~22,5 ‰ por minuto: 23, 45, 68, 90, 113, 135 de 15:52 a 15:57. Isso dá 900 ‰ em 40 min, de acordo com W05 = 900, W06 = 1 e W07 = 2400.
  - TAG43 = 2 e TAG44 = 2 em todo o período lido.
  - Só foram lidas as tags do gabarito e das bombas. Nenhum dado da IA foi olhado.
- **Horários previstos** (W08 = 2400 s a partir de ~15:50; o fim oficial é o último minuto com TAG61 = 10, a confirmar):
  - fim por volta das **16:30**, quando TAG61 volta a 0, por volta das 16:31;
  - janela da IA até ~16:40;
  - alarme 04 do ciclo de 100 min por volta das 16:44, que aparece na sequência mas não conta;
  - janela do CLP até ~**17:30**;
  - a demo e a API ficam no ar pelo menos até 17:31.
- **Comando da medição de 08/12** (só depois da última injeção de 09/12; horas a ajustar pelo fim confirmado): `python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py dados/logs/iaapi_20261208_151812.log 2026-12-08T15:21 2026-12-08T17:31`

## 08/12/2026, 16:35: fim da falha 10 confirmado

- **Fim oficial: 16:30**, o último minuto com TAG61 = 10, conferido no Bridge (`GET /historico`, lido às 16:32:55). Às 16:31, TAG61, TAG62, TAG63, TAG64 e TAG73 já estavam em 0.
- **Duração:** de 15:51 a 16:30, 40 minutos com código, de acordo com W08 = 2400 s.
- **Severidade máxima registrada: 878 ‰** (TAG63 às 16:30). A rampa termina em 900 ‰ (W05), mas a amostragem de 1 por minuto não pegou esse valor.
- **Janelas a partir do fim:** a da IA vai até 16:40 (fim + 10, lida no log da API). A do CLP vai até 17:30 (fim + 60, lida no Bridge, independente da API).
- **Parada da demo combinada para 16:42** (fim + 12). A hora real fica com a responsável.

## 08/12/2026, 16:37: mudança de plano: a demo não para às 16:42

- **Decisão da responsável:** a demo fica no ar **até ~17:25** para tirar prints da detecção da 10 (plano B da demo). Nenhuma configuração da IA é mexida. A parada combinada para 16:42 fica sem efeito. A hora real da parada será anotada depois.
- **O comando da medição de 08/12 continua com 17:31 no fim** (início + fim da falha + 60), como no PREREGISTRO.
- **A classificar pela responsável:** o PREREGISTRO diz "Medição (só depois da última injeção e da janela dela; nenhuma olhada parcial)" e "Nenhum desvio é decidido olhando resultados parciais". Os prints mostram o resultado da IA na 10 antes das injeções de 09/12. Fica registrado como fato; se é desvio, a responsável decide.

## 08/12/2026, 16:46: demo parada; API fora do ar até 17:31; hash do log

- **Sem prints hoje, nenhuma olhada parcial** (decisão da responsável). A pendência "a classificar" da entrada das 16:37 se encerra: os prints não foram tirados e não houve desvio. Os prints do plano B ficam para 09/12, depois da última injeção e da janela dela.
- **Demo parada às 16:45** (anotação da responsável), e não às ~17:25 como dizia a entrada das 16:37.
  - Conferido às 16:46: a API não responde na 5145, não há processo IAApi rodando e o Bridge continua no ar.
  - A última linha do log é de 16:44:32, o fim do ciclo de predição das 20 tags.
- **API fora do ar de 16:45 até 17:31, sem injeção em andamento.**
  - A 10 terminou às 16:30, e a janela da IA (fim + 10 = 16:40) foi coberta pelo log.
  - A janela do CLP (até 17:30) é lida no Bridge, que ficou no ar.
  - Só a contagem "alarmes da IA fora das janelas" fica sem leituras da API entre 16:45 e 17:31.
- **Correção da entrada das 15:58:** a frase "a demo e a API ficam no ar pelo menos até 17:31" era **recomendação do Claude, não regra do PREREGISTRO**. O PREREGISTRO só proíbe reiniciar a API entre a 1ª e a última injeção do dia, e pede para registrar quando a API cai. A entrada original fica como está.
- **O comando da medição de 08/12 continua com 17:31** (decisão da responsável): `python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py dados/logs/iaapi_20261208_151812.log 2026-12-08T15:21 2026-12-08T17:31`
- **SHA-256 do log, com a API parada** (calculado às 16:46):
  - `dados/logs/iaapi_20261208_151812.log` (5.701.859 bytes, última gravação às 16:44:32): `1a7b8cac94153907647222cf72ce57edfad35b4ae119de666ef1195cad26cdd6`
  - `dados/logs/iaapi_20261208_151812.err.log` (0 bytes): `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`

## 08/12/2026, 17:02: 2ª revisão do PREREGISTRO e agenda de 09/12 (plano, não regra)

- **PREREGISTRO revisado** com as decisões da responsável, tomadas sem olhar resultado da IA:
  1. campanha até 11/12, na ordem fixa;
  2. regra do set-point: fim + 60 antes da próxima troca;
  3. item 5 por dia;
  4. novo item 8 do checklist (rodízio: última troca da TAG44 + 4 h).
- **Novo hash do PREREGISTRO:** `c865800e1f3f7f5e31d18c670f6fb76b75a81993273805fb2d426088148a1c29`. Os outros 8 arquivos do `.sha256` não mudaram.
- **Premissas da agenda (do histórico da TAG46 e da TAG44, a conferir no Bridge às 10:30 de 09/12):**
  - set-point 450 → 380 às ~13:46 e de volta a 450 às ~18:47;
  - pela regra do set-point, a última injeção de 40 min começa até **17:06** (a 05 até 17:16);
  - rodízio a cada 4 h de operação, com o último em 08/12 às 15:11. Sem desarme, a projeção é ~11:1x e ~15:1x em 09/12, mas o intervalo real tem variado de 4,0 a 7 h, e um desarme muda a principal;
  - a responsável sai às 17:30.
- **Agenda de 09/12:**

  | Hora | Passo |
  |---|---|
  | 10:30 | Conferir no Bridge a TAG46 de 08/12 (trocas), a última troca da TAG44 e a demo parada |
  | ~10:40 | Backup de `ia_config.db`, `-wal` e `-shm` (`dados/demo_0712/banco/`) |
  | ~10:50 | T48, só ela, com autorização (dotnet-ef 10.0.9 disponível) |
  | ~11:00 | `Subir-Demo` → API no ar ~11:05; ~11:10 prévia e aplicação da reimportação da `comparacaoClp` |
  | 11:30–13:46 | Condições de início do dia (buracos ≤ 5 min, 7 carimbos, hashes, memória) |
  | 13:46 | Troca de set-point para 380 (a referência do dia vira o valor na 1ª injeção) |
  | ~14:06 | Checklist e **08** → fim ~14:46; janela do CLP até ~15:46. Desarme esperado: rearme depois de ~14:46 |
  | ~15:51 | Checklist (rearme + 60 min; item 6, temperaturas) e **03** → fim ~16:31; janela até ~17:31. Desarme esperado |
  | ~16:43 | Pode parar a demo (fim + 12); a janela do CLP é lida no Bridge |

- **Cabem 2 em 09/12: a 08 e a 03.**
  - A 03 ainda cabe se atrasar até 17:06, por exemplo se o item 6 segurar até 60 min. Mas depois das ~16:18 o fim + 12 passa das 17:30 da saída.
  - A 09 não cabe: depois de um desarme da 03, ela começaria ≥ 17:31, e o fim + 60 passaria das 18:47.
- **Projeção para o resto, no mesmo padrão de tarde:**
  - **10/12:** 09 (~14:06) e 04 (~15:20 a 16:20, conforme o item 6 depois da 09). A 05 só se começar até 17:16.
  - **11/12:** a 05, se não couber em 10/12.
  - Nada vira "não injetada" se não houver atrasos fora do previsto.

## 08/12/2026, 17:05: 3ª revisão do PREREGISTRO (item 8, rodízio atrasado)

- **Decisão da responsável:** o item 8 passa a ser "Não começar se a última troca da TAG44 + 4 h for anterior ao fim da injeção + 10 min — inclusive quando esse horário já passou sem rodízio. Nesse caso, esperar o rodízio acontecer e a nova principal estar em Operando há pelo menos 10 min (item 4) antes de começar."
- **Conferido no código do simulador:** quando a principal falha ou para, a reserva assume, a TAG44 troca e o contador de 4 h recomeça (`ESTADO 25`, `RTH = 0`). Um desarme também vale como "última troca".
- **Novo hash do PREREGISTRO:** `1813f6cd5f43a17959bc9080959ac55f0a618cf9cf19e148feaf18457f871e15`. Os outros 8 arquivos não mudaram.
- **Efeito na agenda de 09/12 (plano):**
  - a 08 às ~14:06 (fim + 10 = 14:56) só começa se a última troca da TAG44 for **≥ 10:56**;
  - a 03 às ~15:51 (fim + 10 = 16:41) só começa se a última troca for **≥ 12:41**;
  - um desarme da 08 na principal troca a TAG44 e atende essa condição;
  - se o rodízio atrasar, a injeção espera o rodízio + 10 min, dentro do limite das 17:06 da regra do set-point.

## 09/12/2026, 11:02: leituras do início do dia (A), só leitura, antes do backup e da T48

Leituras feitas pelo Claude entre 10:57 e 11:01, só com `GET /historico` no Bridge (`localhost:5001`), processos e portas locais. Nada foi escrito no simulador, no Bridge ou no banco.

- **Hashes:** os 9 arquivos de `injecoes_0912.sha256` conferem (`sha256sum -c`, 10:58). O PREREGISTRO está em `1813f6cd5f43a17959bc9080959ac55f0a618cf9cf19e148feaf18457f871e15`. O log de 08/12 continua com o hash das 16:46 de 08/12 (`1a7b8cac…26cdd6`; `.err.log` com 0 bytes).
- **A1. Janela do CLP da 10 (08/12 16:30–17:31):** 62 de 62 minutos em 52 tags, sem buraco. As tags são as 20 monitoradas (TAG22–TAG37, TAG40, TAG42, TAG43, TAG45), TAG38–TAG51 e TAG60–TAG81.
- **A1. Últimas 24 h (de 08/12 10:59 a 09/12 10:59, em 2 pedaços de 12 h):** 1440 de 1440 minutos nas mesmas 52 tags. O maior intervalo entre pontos é de 1 min, ou seja, **o PSi4 gravou sem buraco**. Condição 1 do dia: ok (≤ 5 min).
  - **Observação sobre a consulta:** numa consulta única de 24 h (`inicio/fim` ou `horas=24`), o Bridge devolve 1439 pontos e falta sempre 1 minuto, o que dá um "buraco" de 2 min. Esse minuto muda com a janela: com início 10:58:59 faltou o 03:39, com início 11:00 faltou o 03:40. Em consultas curtas os dois minutos aparecem. É um artefato da consulta longa, não falta de gravação. Isso provavelmente explica também o "só falta 08/12 03:42" de 08/12 [hipótese, não testada]. Pela consulta única de 24 h, o maior buraco seria 2 min, e a condição 1 passa do mesmo jeito.
- **A2. TAG46 (set-point):**
  - **Ontem à noite:** 380 → 438 às 18:46 → **450 às 18:47** de 08/12.
  - **Hoje até 11:00:** nenhuma troca; 450 desde 08/12 18:47.
  - **Padrão:** é o mesmo em 07/12 e 08/12. A ida para 380 começa às 13:46 e completa às **13:47**, com 1 minuto intermediário (392 em 08/12). A volta para 450 começa às 18:46 e completa às **18:47** (438 no meio).
  - **Antes do buraco do PSi4 de 06/12** (de 03/12 a 06/12), as trocas eram às **00:00–00:02 (→ 380) e 05:00–05:02 (→ 450)**: também 5 h em 380, mas em outro horário. Depois da volta em 07/12 11:00, o horário andou exatamente +13 h 46 min. **Hipótese (a validar):** é o timer diário do simulador com o relógio deslocado desde o reinício de 07/12. Se o simulador reiniciar, os horários podem mudar. Por isso a troca das ~13:46 de hoje só fica confirmada quando acontecer.
- **A3. TAG44 (principal):**
  - **Última troca: 09/12 09:31** (1 → 2).
  - **Como foi:** a B-01 parou (TAG42 2 → 0 às 09:31) e a B-02 seguiu em Operando (TAG43 = 2 desde 06:36). Não foi desarme: nenhum estado 4 em TAG42 ou TAG43 desde 08/12 15:00.
  - **Intervalos desde 07/12:** 4 h 00 a 4 h 16 na maioria, mas **5 h 12** (07/12 17:25 → 22:37) e **6 h 03** (09/12 03:28 → 09:31). As trocas de 08/12 foram às 02:51, 07:06, 11:11, 15:11, 19:11 e 23:12; as de 09/12, às 03:28 e 09:31.
  - **Próxima prevista (+4 h): ~13:31**, podendo atrasar, como na última.
  - **Estado às 11:00:** TAG42 = 0 (B-01 parada desde 10:45), TAG43 = 2 (B-02 em Operando desde 06:36), TAG44 = 2.
  - Durante a noite houve várias partidas e paradas das duas bombas (0 ↔ 2, e 3 de passagem), sem nenhum 4.
- **A3. Item 8 para a 08 às ~14:06 (fim + 10 = 14:56): NÃO passa com a última troca de 09:31.**
  - 09:31 é anterior a 10:56; 09:31 + 4 h = 13:31, antes de 14:56.
  - Pelo item 8, a 08 só começa depois do próximo rodízio, com a nova principal em Operando há pelo menos 10 min.
  - Se o rodízio vier às ~13:31, a nova última troca permite o início até ~16:41 (troca + 4 h − 50 min). Pela regra do set-point, o início continua limitado a 17:06, e na prática fica depois das 13:47.
  - Se o rodízio atrasar como o último (~6 h, ~15:31), a 08 fica para ~15:41 ou depois, e a 03 provavelmente não cabe em 09/12. Isso é plano, não regra.
- **A4. Demo parada:** ok.
  - Não há processo IAApi nem LiveMonitor rodando. A porta 5145 não responde. O último log da IAApi é o de 08/12 (última gravação às 16:44:32).
  - O Bridge está no ar desde **09/12 10:55:46** (`PowerServerCurrentTagsPropGet.exe`, aberto por `dotnet run` num terminal do VS Code, e não em janela própria do PowerShell como recomenda a RC-12). Fica registrado como observação.
- **Banco da demo antes do backup** (só a listagem): `ia_config.db` com 4.452.352 bytes (08/12 16:40:38), `-wal` com 4.144.752 (08/12 16:44:32), `-shm` com 32.768 (08/12 15:18:13).
- **Status:** A1, A2 e A4 ok. **A3 fora do plano** (a 08 às ~14:06 não passa no item 8). Pela instrução da responsável, **o backup e a T48 não foram feitos**: aguardam a decisão dela.

## 09/12/2026, 11:08: item 8 aplicado à 08; backup e T48 (B) feitos

- **Decisão da responsável (~11:04): a 08 segue o item 8.** Ela espera o próximo rodízio da TAG44 e a nova principal em Operando há pelo menos 10 min. **É aplicação da regra do item 8 (3ª revisão), não é desvio.** O horário da 08 deixa de ser ~14:06 e passa a depender do rodízio, com os limites da regra do set-point (começar depois da troca das ~13:47 e no máximo às 17:06).
- **Autorização da responsável para o B:** backup, depois só a T48, depois as conferências. A API e o LiveMonitor estavam parados (conferido de novo antes do backup e antes da T48), e a porta 5145 estava livre.
- **Backup (11:05:21)** em `..\backup_ia_config_2026-12-09_T48_demo0712\`, fora do repositório, no padrão D3c, com `SHA256SUMS.txt`.
  - A origem foi lida antes e depois da cópia, e a cópia tem o mesmo hash. Os três arquivos são de 08/12, sem gravação desde 16:44:32.

  | Arquivo | Bytes | SHA-256 |
  |---|---|---|
  | `ia_config.db` | 4.452.352 | `E9B535F62F76BEF5DD32A10B0EE4346A2A3E42BC6646E2939255C168CB32594F` |
  | `ia_config.db-wal` | 4.144.752 | `959BDF928DE1D8E07AB7693CC23AE5E23060C53DD68633D1EEFB651EC58DF5EC` |
  | `ia_config.db-shm` | 32.768 | `1CC7FB31E19B4DFAD210A369DABA688A48273EE13A821696638E7069F6FEA3C0` |

- **Linha de base antes da T48**, numa cópia temporária do backup fora do repositório (apagada depois), sem abrir o banco da demo nem o backup:
  - 41 migrations, a última é a `T47_DetalheTecnico`;
  - `ComparacoesClpIa` não existe;
  - `integrity_check` ok;
  - `AnomaliasDetectadas`: **5200 com `DataDeteccao` em 08/12**, 9920 no total, 0 em 09/12;
  - `AnomaliasDetalhesTecnicosIa`: 259.
- **T48 (11:05:47 a 11:05:54).** Comando, da raiz do repositório, com o build de 08/12 15:18 (o mesmo que rodou a API, que já contém a T48):

  `dotnet ef database update 20261207120000_T48_ComparacaoClp --no-build --connection "Data Source=<raiz>\dados\demo_0712\banco\ia_config.db"`

  - **Por que a conexão explícita:** a factory de design (`Data/AppDbContextFactory.cs`) fixa `Data Source=ia_config.db`, um caminho relativo ao diretório de trabalho. Sem `--connection`, o comando iria para o `ia_config.db` da raiz.
  - **Saída:** `Applying migration '20261207120000_T48_ComparacaoClp'. Done.`, exit 0. Apareceu também o aviso NU1903, já conhecido, do pacote `SQLitePCLRaw.lib.e_sqlite3` 2.1.11. Não tem relação com a T48.
  - **O banco da raiz não foi tocado:** tamanhos e datas iguais antes e depois (última gravação em 19/11).
  - **Ao fechar, o EF consolidou o `-wal` no `.db`**, o comportamento normal do SQLite. Agora há só o `ia_config.db` (4.497.408 bytes, 11:05:54). Os hashes do banco da demo mudaram por isso. Para voltar ao estado anterior, é preciso restaurar os 3 arquivos do backup juntos.
- **Conferência depois da T48** (banco da demo, só `SELECT`, contagens e nomes, sem abrir conteúdo):
  - 42 migrations, a última é a `T48_ComparacaoClp`;
  - a tabela **`ComparacoesClpIa` existe**, com 0 linhas e o índice `IX_ComparacoesClpIa_ClienteId`;
  - `integrity_check` ok; `journal_mode` continua `wal`;
  - **anomalias de 08/12: 5200** (9920 no total, 259 detalhes técnicos), iguais à linha de base.
- **Rollback, se for preciso:** com a API parada, há dois caminhos.
  - Restaurar os 3 arquivos do backup, conferindo o `SHA256SUMS.txt` antes de abrir.
  - Ou rodar `dotnet ef database update 20261201171028_T47_DetalheTecnico --no-build --connection "Data Source=<banco da demo>"`, que apaga só a tabela, hoje vazia.
- **Próximo passo, com a responsável:** fechar o Bridge do terminal do VS Code e reabrir numa janela própria do PowerShell (RC-12), antes do `Subir-Demo`. O comando foi passado a ela.

## 09/12/2026, 11:13: demo no ar; conferências de subida (só leitura)

A subida foi feita pela responsável (~11:08 a 11:10), com o `Subir-Demo`. As conferências, feitas pelo Claude entre 11:10:46 e 11:12:12, foram só leitura: processos, arquivos, o log e dois GET da API que só leem o banco.

- **Hora em que a API ficou no ar: 09/12 11:09:46.**
  - O processo começou às 11:09:46,35. O log registra `Now listening on: http://localhost:5145` e `Application started` às 11:09:46. O registro do `Subir-Demo` (`dados/logs/iaapi_20261209_110946.config.json`) tem `InicioProcesso` 11:09:46,3497.
  - **Aquecimento (condição 2): 30 min vencem às 11:39:46.** Nenhuma injeção antes de ~11:40, o que não afeta o plano: a 08 espera o rodízio e a troca de set-point.
  - **Log do dia:** `dados/logs/iaapi_20261209_110946.log` (`.err.log` com 0 bytes).
- **1. Processo da API:** PID **17636** escuta na 5145 (`dotnet.exe`, `bin\Debug\net10.0\IAApi.dll`), criado às **11:09:46,349**, e **o pai é o PID 2968, a janela desta subida**.
  - A janela 2968 (`powershell.exe -NoExit -NoProfile -EncodedCommand`, 11:08:55) veio de um PowerShell aberto fora do VS Code (PID 3576, filho do `explorer.exe`, 11:08:11).
  - **Bridge (RC-12):** PID 18564 (`PowerServerCurrentTagsPropGet.exe`), criado às **11:08:46**, numa janela própria do PowerShell (PID 27228), filha do mesmo PowerShell 3576. O Bridge aberto no VS Code às 10:55 foi fechado.
  - Não há LiveMonitor rodando.
- **2. Banco da demo sendo escrito depois das 11:10:** sim.
  - O registro do `Subir-Demo` aponta para `dados\demo_0712\banco\ia_config.db` (`BancoCopia = True`, ambiente Development).
  - `ia_config.db-wal` cresce: 366.712 bytes às 11:11:11 e 383.192 às 11:12:12. O `-shm` foi criado às 11:09:47.
  - O `ia_config.db` continua com a data da T48 (4.497.408 bytes, 11:05:54); a escrita vai para o `-wal`.
- **3. `GET /api/regras-tags/PK2` (11:12:06, HTTP 200): 20 tags**, como esperado: TAG22–TAG37, TAG40, TAG42, TAG43 e TAG45.
  - **Relações**, por `GET /api/relacoes-tags/PK2` (HTTP 200): 8 cadastradas.
    - **Ativas:** 1–4 (TAG34–TAG37) e **5, 7, 8 (TAG25)**.
    - **Inativa:** **6 (TAG25)**.
  - As datas de calibração são as mesmas do PREREGISTRO: 5 às 07/12 15:08, 8 às 15:07, 7 às 15:01, 6 às 15:05; 1–4 em 02/12.
  - Os 7 carimbos (condição 5) ainda não foram conferidos.
- **4. Memória física livre:** **751 MB** de 7.879 MB às 11:10:46. Available MBytes: 729, 750 e 733 em 3 amostras de 1 s.
  - **Paginação alta:** 6.652, 8.754 e 5.962 páginas/s, logo depois da subida. No fechamento de 08/12 eram 417 MB livres e 869 páginas/s.
  - Fica registrado e volta a ser medido nas condições do dia (condição 4), antes da 08.

## 09/12/2026, 11:17: expectativa da prévia da reimportação (antes de abrir a prévia)

Esta expectativa foi tirada do código (`Services/ImportacaoTecnica/ImportacaoTecnicaService.cs`, `ItemTecnico.cs`), do arquivo e do banco da demo, lido só para leitura (`sqlite mode=ro`) e por `GET /api/regras-tags/PK2`. **A `/simular` não foi chamada pelo Claude:** a prévia é vista primeiro pela responsável.

- **Arquivo a importar:** `config\regras\tecnica_PK2_demo.json`, na raiz do repositório (`C:\Users\Laura Marrari\Documents\IA MARRARI\IAApi_RECUPERADO\config\regras\tecnica_PK2_demo.json`).
  - 18.981 bytes, de 08/12 14:34, último commit `0ee1b77`.
  - **SHA-256 `5ae81444306a51cb79075911860e05c287b7bb6659bca5d74a52c13a521eee3b`**, igual ao do `injecoes_0912.sha256`.
- **O que mudou no arquivo desde o que está no banco:** só a seção `comparacaoClp` foi acrescentada (diff `2ef7e7b..0ee1b77`). As outras 8 seções (tiposTag 4, equipamentosTag 20, regimes 8, contadorVida 1, estadoEquipamento 3, faixaValida 16, somenteEvidenciaIndependente 4, balancoMassa 1) são as mesmas da importação aplicada no banco da demo em 02/12, às 15:33.
- **O banco hoje bate com essas 8 seções:** 237 campos iguais.
  - A única diferença de texto é o prefixo em `fluxos` do balanço: `TAG26=+1;TAG25=-1` no arquivo e `PK2.TAG26=+1;PK2.TAG25=-1` no banco. O serviço põe o prefixo antes de comparar, então não aparece como mudança.
  - Nenhuma tabela técnica foi alterada depois de 02/12 15:33. As relações foram alteradas em 07/12, mas a importação não toca nelas.
- **Prévia esperada:**
  - **Resumo:** **31 entram, 0 mudam, 0 saem, 57 iguais, 0 ignoradas.** Os 31 são todos da `comparacaoClp`: 1 configuração (TAG48/TAG49, par 60/10/10 min), 19 códigos (01–19) e 11 limites (TAG22, 23, 24, 27, 28, 29, 30, 34, 35, 36, 37).
  - **Lista por tag:** 31 grupos, todos "entra":
    - `PK2.TAG48`, a configuração;
    - "Código 01 do CLP" … "Código 19 do CLP";
    - as 11 tags dos limites.

    As 11 tags dos limites aparecem **só com o item da comparação com o CLP**, nada de faixa, regime ou relação.
  - **Equipamentos criados:** 0.
  - **Erros:** 0; pode aplicar.
  - **Avisos: 1**, `secao_ausente` (Valor congelado: o arquivo não tem a seção, e o que existe, hoje 0 linhas, fica como está).
  - **Avisos que não devem aparecer:**
    - `detector_desligado`: os 4 detectores com regra estão ligados para o PK2, conferido na `regras-tags`;
    - `tag_sem_perfil`: as 20 tags têm perfil;
    - `tipo_muda_deteccao`, `equipamento_sera_criado`, `mapa_ignorado`, `relacoes_ignoradas` (o arquivo não tem relações) e `tag_proibida`/`tag_nao_cadastrada`.
  - `unidade_indisponivel` só aparece se o Bridge não responder.
- **Nada de relações, regras, faixas, regimes, perfis ou limites muda; só entra a `comparacaoClp`.**
  - Pelo código, a gravação só mexe em itens que entram, mudam ou saem. Com 0 muda e 0 sai, só é criada a linha do PK2 em `ComparacoesClpIa`.
  - As relações (`TagsRelacoesIa`) não são lidas para gravar.
  - A seção "avaliada só pelas regras" regrava os mesmos valores (TAG34–TAG37) e não muda nada.
  - **Se a prévia mostrar qualquer "muda" ou "sai", ou um "entra" fora da comparação com o CLP: não aplicar** (PREREGISTRO).
- **Retrato do banco antes da aplicação** (11:15:44, hash do conteúdo de cada tabela, só leitura), para conferir depois:
  - **Contagem de linhas:** TagsContextoIa 20, EquipamentosIa 3, regimes 8 + 12 componentes, contador 1, estados 3, faixas 16, congelados 0, balanço 1, TagsIaConfig 20, **TagsRelacoesIa 8**, PerfisIa 20, PerfisVersoesIa 0, **ComparacoesClpIa 0**.
  - Os hashes ficam com o Claude, no arquivo temporário da sessão.

## 09/12/2026, 11:31: reimportação aplicada; retrato, 7 carimbos e condições do dia

A reimportação foi aplicada pela tela pela responsável. Ela anotou **11:27**, mas a linha gravada tem `DataAtualizacao` **11:23:45,51** (relógio do PC, a hora da aplicação no serviço). Ficam as duas horas. As conferências abaixo foram feitas pelo Claude entre 11:27 e 11:30, só leitura: `sqlite mode=ro`, GET da API e do Bridge, processos.

- **Retrato antes (11:15:44) × depois (11:27:24):** **só a `ComparacoesClpIa` mudou**, de 0 para 1 linha (Id 1, PK2).
  - As outras 13 tabelas estão com o mesmo número de linhas e o mesmo hash de conteúdo: TagsContextoIa, EquipamentosIa, regimes e componentes, contador, estados, faixas, congelados, balanço, TagsIaConfig, **TagsRelacoesIa**, **PerfisIa** e PerfisVersoesIa.
  - **Nada de relações, regras, faixas, regimes ou perfis mudou**, como previsto às 11:17.
  - O conteúdo gravado tem TAG48/TAG49, o par 60/10/10 min, 19 códigos e 11 limites, como o arquivo.
  - A responsável não registrou aqui o resumo que a prévia mostrou (31 entram / 1 aviso?). Fica para ela anotar.
- **Condição 5, os 7 carimbos:** `GET /api/relacoes-tags/PK2/{id}`. **Os 7 batem com os do `aovivo_0812`** (16 primeiros caracteres), e os 7 estão ativos.
  - **1** `1ebd4becf0166d65`, **2** `5161580490445f26`, **3** `47be0a15c370e9cc`, **4** `34b7ff7382334224`;
  - **5** `45529ad6fc9d4bae`, **7** `07785e44ea575901`, **8** `6272ac44fdd36139`.
- **Condição 5, hashes:** os 9 do `injecoes_0912.sha256` estão OK (11:28). `git status` mostra só o `global.json` modificado, como no PREREGISTRO.
- **Condição 1, histórico bruto das últimas 24 h** (de 08/12 11:27 a 09/12 11:27, Bridge, 52 tags):
  - O maior intervalo entre pontos válidos é de **2 min, ≤ 5 min: ok.**
  - **Achado:** o minuto **09/12 11:17** veio com `valor = "NaN"` **nas 52 tags**. É o único minuto sem valor válido nas 24 h; os 935 outros pontos de 11:10 a 11:28 estão normais.
    - Nas consultas curtas (≤ ~20 min), o Bridge devolve o ponto com `NaN`. Nas de 2 h, 12 h ou 24 h, ele tira o ponto da resposta, e aparece um intervalo de 2 min.
    - A causa não foi conferida. Às 11:17 a API e o Bridge já estavam no ar (Bridge desde 11:08:46, API desde 11:09:46).
    - Fica registrado como fato. O efeito na IA (o minuto entra na janela de 24 h do histórico) não foi avaliado.
  - **Correção da entrada das 11:02:** lá o minuto que faltava na consulta única de 24 h (03:39/03:40) foi chamado de artefato da consulta longa. Isso se confirma: 03:39 e 03:40 têm valores válidos (TAG22 742 e 743). É um caso diferente do 11:17, que é `NaN` na origem.
- **Condição 2, aquecimento:** a API continua no ar no **mesmo processo** (PID 17636, criado às 11:09:46,349, pai 2968), sem reinício.
  - **30 min às 11:39:46**: a condição ainda não vale às 11:30, mas não segura nada, porque a 08 espera o rodízio.
  - `iaapi_20261209_110946.err.log` está com 0 bytes.
- **Condição 4, sem carga extra (11:28):** nenhum build, replay, `python`, testhost, LiveMonitor, DB Browser ou Dump rodando. Só um `dotnet`, o da API.
  - **Memória física livre: 745 MB** de 7.879 MB.
  - **Available MBytes:** 730, 720, 684, 678 e 683.
  - **Páginas/s:** 3.425, 17.618, 6.539, 486 e 186 (5 amostras de 2 s), com picos altos que caem.
  - **Maiores consumidores:** Chrome (~1,2 GB em 4 processos), VS Code 236 MB, Defender 213 MB, a API 167 MB.
  - Registrado; o PREREGISTRO não fixa limite. Sugestão (não regra): fechar abas do Chrome antes da 08.
- **Condição 3:** não se aplica a partir de 09/12 (PREREGISTRO).
- **Status das condições do dia às 11:30:**
  - 1, 4 e 5 ok;
  - 2 ok a partir de 11:39:46;
  - a 08 segue esperando o rodízio da TAG44 (previsto ~13:31, a confirmar) + 10 min, e começa depois da troca de set-point das ~13:47.

## 09/12/2026, 11:31: hora da reimportação e resumo da prévia (anotação da responsável)

- **A hora oficial da aplicação é 11:23:45**, o registro do banco (`ComparacoesClpIa.DataAtualizacao` 11:23:45,51). Fica sem efeito o "11:27" da entrada das 11:31. Decisão da responsável.
- **Prévia vista pela responsável:** **31 entram, 0 mudam, 0 saem.** É o que a expectativa das 11:17 previa.
  - **Avisos:** a responsável não lembra; ficam **não registrados**. A expectativa era 1 (`secao_ausente`, Valor congelado).
  - O retrato depois da aplicação mostra que nada além da `comparacaoClp` foi gravado. Um aviso diferente, se houve, não mudou o banco.
- **Próxima conferência combinada: 13:25**, só leitura. O Claude confere:
  - a hora real do rodízio da TAG44 e da troca de set-point da TAG46;
  - minutos `NaN` desde 11:17;
  - a memória livre;
  - a hora mínima para a 08 (item 8 + regra do set-point) e se a 03 ainda cabe em 09/12.

## 09/12/2026, 13:31: conferência das 13:25 (só leitura)

Leituras no Bridge às 13:29:24 e às 13:30:45. Memória às 13:29:48–13:30:11. O hash do PREREGISTRO foi conferido de novo e está igual (1813f6cd…).

- **Rodízio da TAG44: ainda não aconteceu.** TAG44 = 2 às 13:30. A última troca é de 09:31 (1→2).
  - Previsto para ~13:31. Pelo histórico desde 07/12, os intervalos ficam entre 4 h 00 e 4 h 16, ou seja, até ~13:47. Já houve casos de 5 h 12 e 6 h 03, o que daria ~14:43 e ~15:34.
  - **Bombas às 13:30:** TAG43 = 2 (bomba 2 em Operando, sem trocas desde 09:00) e TAG42 = 0 (bomba 1 parada desde 10:45). TAG42 e TAG43 não passaram por 4 (Falha) desde 09:00.
- **Troca de set-point da TAG46: ainda não aconteceu.** TAG46 = 450 às 13:30. A troca esperada é para 380, às ~13:46/13:47.
- **NaN:** de 11:10 a 13:29, nas 52 tags, em pedaços de 15 min, **só às 11:17**. Nenhum outro minuto `NaN` ou sem ponto.
- **TAG48 = 4 e TAG49 = 1**, sem trocas desde 09:00.
- **Processos:** a API continua no PID 17636, criado às 11:09:46, sem reinício. O Bridge continua no PID 18564, criado às 11:08:46.
- **Memória:**
  - **Livre: 768 MB** de 7.879 MB.
  - **Available MBytes:** 820, 827, 814, 772 e 860.
  - **Páginas/s:** 443, 2.148, 698, 6.929 e 8.789 (5 amostras de 2 s).
  - A API usa 108 MB de working set.
  - Igual às 11:28, sem piora.
- **Hora mínima para a 08** = a mais tarde entre:
  - **(a)** o rodízio + 10 min com a nova principal em Operando (item 8, com o item 4);
  - **(b)** a troca de set-point das ~13:46/47. Começando antes dela, o fim + 60 passaria da troca (regra do set-point).
  - Se o rodízio for às ~13:31 e a nova principal entrar em Operando logo depois, (a) dá ~13:41 e vale (b): **início a partir de ~13:48**, depois que o Bridge mostrar a TAG46 = 380.
  - Se o rodízio atrasar além de ~13:37, vale (a).
  - **Limite superior da 08:** o que vier primeiro entre o rodízio + 3 h 10 (item 8) e 17:06 (regra do set-point, troca das ~18:46).
  - **Item 5:** começando depois das ~13:47, a referência do dia passa a ser **380**, e a 03 também precisa começar com 380.
- **A 03 cabe hoje?** Sim, se a 08 começar até ~15:28 e não houver desarme. Conta, com a 08 às 13:48 (fim às 14:28):
  - **Início mais cedo da 03:** 14:58 (fim + 30 e checklist completo).
  - **Início mais tarde da 03:** ~16:38. É o que vier primeiro entre:
    - a responsável sair às 17:30 com a demo até o fim + 12: início até 16:38;
    - a regra do set-point: até 17:06;
    - o item 8: até o rodízio + 3 h 10, ~16:41 se o rodízio for às 13:31. Um desarme troca a TAG44 e empurra esse limite.
  - **Se a 08 desarmar:** a 03 só começa 60 min depois do rearme, e o rearme só depois que o slot zerar. Com o rearme logo depois das 14:28, a 03 fica para ≥ ~15:28. Cabe.
  - **Item 6 (TAG34–37 de volta à faixa):** o tempo de volta depois da 08 não é conhecido. Se o checklist não fechar em 60 min, o PREREGISTRO manda injetar assim mesmo e registrar. No pior caso, a 03 sai às ~15:58. Cabe.
  - **Não cabe** se o rodízio atrasar muito (como os de 5 h 12 e 6 h 03) e a 08 começar depois das ~15:28. Nesse caso, a 03 passa para 10/12 (ordem fixa).
- **Pendente:** ler de novo no Bridge, depois das ~13:50, a hora real do rodízio e da troca do set-point, e conferir a nova principal em Operando. Só aí a hora mínima da 08 fica fechada.

## 09/12/2026, 14:02: checklist da 08 (leituras feitas só lendo, às 13:59–14:01)

Leituras: Bridge (`GET /historico`, em pedaços de 15 min) às 13:59:17, 14:01:15 e 14:01:45. API (`GET /api/anomalias?desde=13:41`) às 14:01:15, e só foram olhadas a TAG34 e a TAG35. Nada foi escrito no simulador.

- **Hora real dos eventos:**
  - **rodízio da TAG44 às 13:31** (2→1). No mesmo minuto, TAG42 foi de 0 para 2 e TAG43 de 2 para 0;
  - **set-point às 13:46** (450→392) **e 13:47** (392→380), como previsto.
- **Bomba alvo da 08: B-01**, a nova principal (TAG44 = 1). Está em Operando (TAG42 = 2) desde 13:31, **há 30 min às 14:01**. A B-02 está parada (TAG43 = 0).
- **Item 1:** TAG73 = 0 e TAG61, TAG65 e TAG69 = 0 durante os 60 min (13:01–14:01).
- **Item 2:** TAG74 = 2, TAG75 = 15 e TAG76 = 3 (Concluído). A situação é a mesma de 08/12, tratada como "nenhum preset rodando" (decisão de 08/12).
- **Item 3, alerta:** **TAG48 foi de 4 para 0 e TAG49 de 1 para 0 às 14:01.**
  - Histórico desde 08/12 12:00: o alarme 04 aparece a cada ~100 min e some sozinho em 11 min (13:24–13:35, 15:04–15:15, 16:44–16:55, 18:24–18:35).
  - A última vez, porém, ele entrou em **08/12 20:01** e ficou **18 h** ativo, até as 14:01 de hoje.
  - O Bridge não mostra se a saída foi automática ou um W94 = 1 / "Desliga Alarme". **A responsável precisa conferir.**
  - Se houve W94 = 1, os itens 3 e 4 mandam esperar 60 min, até ~15:01.
- **Item 4:** TAG42 e TAG43 só tiveram os valores 0 e 2 nos últimos 60 min, sem 4 (Falha). A B-01 está em Operando há ≥ 10 min. W94, ED2, tecla OK e rearme do inversor ficam com a responsável.
- **Item 5:** TAG46 = 380 desde 13:47. A 08 é a 1ª injeção do dia, então **a referência de 09/12 é 380**.
- **Item 6, TAG34–37** (°C × 10). Comparação com a hora antes da 10 (08/12 14:51–15:50), quando a B-01 operou até o rodízio das 15:11, e com os valores anotados às 15:28 de 08/12:
  - TAG34 (enrolamento da B-01): **39,7** às 14:01. Faixa antes da 10: 27,3–39,4. Às 15:28: 32,4. Estável em 39,3–39,8 desde 13:53. **0,3 acima do máximo.**
  - TAG35 (enrolamento da B-02): **34,5**, caindo (bomba parada). Faixa: 20,9–35,2. Às 15:28: 32,3. **Dentro.**
  - TAG36 (mancal da B-01): **29,7**. Faixa: 23,0–28,8. Às 15:28: 25,3. Estável em 29,5–30,0 desde 13:47. **0,9 acima do máximo.**
  - TAG37 (mancal da B-02): **25,6**, caindo. Faixa: 21,5–27,5. Às 15:28: 27,1. **Dentro.**
  - Os valores das 15:28 são da B-01 parada havia 17 min. Não comparam direto com a B-01 em operação agora.
  - O PREREGISTRO não fixa a faixa em números. **A decisão do item 6 é da responsável.**
- **Item 7:** de 13:41 a 14:01, TAG34 teve 17 registros com 0 anomalias, e TAG35 também 17 registros com 0 anomalias. Nenhuma outra tag foi olhada.
- **Item 8:** a última troca foi às 13:31, e **13:31 + 4 h − 50 min = 16:41**. Qualquer início até 16:41 passa.
  - A regra do set-point (troca às ~18:46) dá início até 17:06. O limite que vale é **16:41**.
- **Item 9, valores para a 08 na B-01:**
  - **W03 = 8**, **W04 = 1**, **W05 = 1000**, **W06 = 0** (súbita), **W07 = 0**, **W08 = 2400**. Depois, W09 = 1.
  - O PREREGISTRO deixa a W07 em "—". No código do simulador (`SIM_ANOMALIAS_CP300.c`, slot A, ESTADO 20), o modo 0 pula a rampa (`MDA==0 → ESTADO 25`). A W07 não tem efeito; 0 é o valor neutro.
  - O código 8 com o alvo 1 vira `FSV[8]` na B-01 (ESTADO 5).
- **Espaçamento:** não se aplica (1ª injeção do dia).
- **Hora mínima da 08:**
  - **sem W94: já liberada** (o rodízio + 10 min deu 13:41; o set-point trocou às 13:47), dependendo só do item 6;
  - **com W94 às ~14:01: 15:01**.
- **A 03 em 09/12, com a 08 às 15:01:** a 08 termina às 15:41, e a 03 só pode começar a partir de 16:11. O início mais tarde é ~16:38 (saída às 17:30, com a demo até o fim + 12), então a 03 cabe com folga de 27 min. Não cabe se a 08 desarmar (rearme + 60 depois de 15:41 dá ≥ 16:41) nem se o item 6 atrasar.

## 09/12/2026, 14:04: decisões da responsável sobre o checklist da 08 (antes da injeção)

- **Item 2, desvio:** é o mesmo de 08/12. W73 (TAG74) = 2 com TAG76 = 3 (Concluído), no passo 15 (TAG75), e a situação é tratada como "nenhum preset rodando". O simulador não foi alterado. Decisão da responsável, 09/12.
- **Item 5:** a referência do dia 09/12 é **380** (TAG46 = 380 desde 13:47). A 08 é a 1ª injeção do dia. Decisão da responsável, 09/12.
- **Item 6, aceito com desvio registrado:**
  - A 10 foi na B-02. A B-01 está em operação há 30 min, com TAG34 estável desde 13:53 e TAG36 estável desde 13:47.
  - Os valores são temperatura de operação, não resíduo de injeção anterior.
  - Desvio de **0,3 °C (TAG34)** e **0,9 °C (TAG36)** sobre a faixa de 08/12 (14:51–15:50), registrado com este motivo.
  - Decisão da responsável, 09/12.
- **Item 3: pendente.** A responsável mandou as duas opções ("não houve W94, saiu sozinho" **ou** "não sei, esperar até 15:01") sem escolher uma. Até ela escolher, o item 3 fica sem registro.

## 09/12/2026, 14:05: item 3 da 08 (decisão da responsável)

- **Item 3:** não houve W94 às 14:01, e ninguém mexeu no simulador. Decisão e anotação da responsável, 09/12.
  - O alarme 04 saiu sozinho: entrou em 08/12 20:01 e saiu em 09/12 14:01, 18 h exatas (TAG48 4→0 e TAG49 1→0, conferido no Bridge).
  - Isto fecha a pendência do item 3 da entrada das 14:04.
- **Checklist da 08:** todos os itens estão registrados.
  - Itens 2 e 6 com desvio, registrados na entrada das 14:04.
  - Item 9 (W03–W08 e W09 = 1) fica com a responsável.
  - **Limite de início pelo item 8: 16:41.**

## 09/12/2026, 14:13: falha 08 injetada

- **Anotação da responsável:** falha 08, **W09 = 1 às 14:12** de 09/12. Na B-01: W03 = 8, W04 = 1, W05 = 1000, W06 = 0, W07 = 0, W08 = 2400.
- **Confirmação pelo Bridge** (`GET /historico` de 14:08 em diante, lido às 14:13:04):
  - TAG61 = 0 até 14:12. **O 1º minuto com TAG61 = 8 é 14:13: início oficial.**
  - Nesse minuto: TAG62 = 1 (alvo B-01), **TAG63 = 1000** desde o 1º minuto, TAG64 = 3 (Plena, sem rampa, de acordo com W06 = 0), TAG73 = 1. TAG65 e TAG69 = 0.
  - TAG42 = 2, TAG43 = 0, TAG44 = 1 e TAG46 = 380 de 14:08 a 14:13.
  - Só foram lidas as tags do gabarito e das bombas. Nenhum dado da IA foi olhado.
- **Regras na hora do início:**
  - item 8: 14:13 ≤ 16:41, ok;
  - set-point: o fim + 60 (~15:52) cai antes da troca das ~18:46, ok.
- **Horários previstos** (W08 = 2400 s a partir de ~14:12, mesmo padrão da 10; o fim oficial é o último minuto com TAG61 = 8, a confirmar):
  - **fim por volta das 14:52**, com TAG61 = 0 por volta das 14:53;
  - **janela da IA até ~15:02** (fim + 10);
  - **janela do CLP até ~15:52** (fim + 60);
  - **03 a partir de ~15:22** (fim + 30 e checklist completo), se não houver desarme. Se houver, a 03 só começa 60 min depois do rearme, e o rearme só depois que o slot zerar.
- **Expectativa do CLP pelo mecanismo** (PREREGISTRO, não é critério): alarme de temperatura do enrolamento e desarme.

## 09/12/2026, 14:58: fim da falha 08 confirmado; sem desarme

- **Fim oficial: 14:52**, o último minuto com TAG61 = 8. Conferido no Bridge (`GET /historico` de 14:12 a 14:58, em pedaços de 15 min, lido às 14:58:30).
  - Às 14:53, TAG61, TAG62, TAG63, TAG64 e TAG73 já estavam em 0. Nenhum minuto faltando nem `NaN` de 14:12 a 14:58.
- **Duração:** de 14:13 a 14:52, 40 minutos com código, de acordo com W08 = 2400 s.
  - TAG62 = 1, TAG63 = 1000 e TAG64 = 3 (Plena) em todos os minutos. TAG65 e TAG69 = 0.
- **A B-01 não desarmou.** TAG42 = 2 (Operando) em todos os minutos de 14:12 a 14:58, sem estado 4.
  - TAG43 = 0, TAG44 = 1 e TAG46 = 380 em todo o período.
  - **Não há rearme a fazer.** As regras de rearme (slot zerado e a seguinte só 60 min depois) não se aplicam.
- **TAG48/TAG49:** TAG48 = 4 e TAG49 = 1 de **14:24 a 14:34**; 0 antes e depois.
  - O código 04 é "Salvar dados no PC (fim de memória do CLP)", `processo: false` no arquivo técnico.
  - Durou 11 min, como no ciclo de 08/12. Fica registrado como fato; a comparação IA × CLP é feita pelo script.
- Só foram lidas as tags do gabarito, das bombas, do set-point e do CLP (TAG48/49). Nenhum dado da IA foi olhado.
- **Janelas a partir do fim:**
  - a da IA vai até **15:02** (fim + 10);
  - a do CLP vai até **15:52** (fim + 60).
- **Para a 03:**
  - **início a partir de 15:22** (fim + 30 e checklist completo, incluindo o item 6: TAG34–37 de volta à faixa, já que a 03 vem depois da 08);
  - limite pelo item 8: 16:41 (última troca da TAG44 às 13:31);
  - limite pela regra do set-point: 17:06;
  - **limite pela saída da responsável às 17:30** (demo até o fim + 12): **16:38**.

## 09/12/2026, 15:11: checklist da 03 (leituras feitas só lendo, às 15:10–15:11)

Leituras: Bridge (`GET /historico`, em pedaços de 15 min, janela 14:10–15:10) às 15:10:42. API (`GET /api/anomalias?desde=14:50`) às 15:10:42, só as tags da 03, e às 15:11:07, só a hora da anomalia da TAG31. Nada foi escrito no simulador.

- **Bombas:**
  - **só a B-01 opera:** TAG42 = 2 nos 60 min; TAG43 = 0 (B-02 parada) nos 60 min; TAG44 = 1;
  - a cavitação da 03 pega só a B-01. A corrente, a vibração e a frequência da B-02 (TAG28, TAG30, TAG32) não sentem, porque ela não está girando.
- **Item 1:** TAG73 = 0, TAG61 = 0, TAG65 = 0 e TAG69 = 0 agora. Nos 60 min, TAG61 = 8 e TAG73 = 1 só durante a 08 (14:13–14:52); às 14:53 voltaram a 0.
- **Item 2:** TAG74 = 2, TAG75 = 15 e TAG76 = 3. É o mesmo desvio de 08/12 (preset concluído).
- **Item 3:** TAG48 e TAG49 = 0 agora. Nos 60 min, o código 04 (Salvar dados no PC, `processo: false`) ficou de 14:24 a 14:35 (11 min).
- **Item 4:** TAG42 e TAG43 sem estado 4 nos 60 min. A B-01 está em Operando desde 13:31.
- **Item 5:** TAG46 = 380 nos 60 min, igual à referência do dia (380).
- **Item 6, TAG34–37** (°C), às 15:10:
  - **O que o texto manda:** "de volta à faixa de antes da **1ª injeção**". A 2ª revisão passou só o item 5 para "por dia", e o item 6 não mudou. Lido ao pé da letra, a referência é **a faixa de antes da 10** (08/12 14:51–15:50).
  - **TAG34** (enrolamento da B-01): **59,5, caindo** (107,5 no fim da 08; 78,2 às 15:01; 70,6 às 15:04; 64,7 às 15:07; 59,5 às 15:10).
    - Antes da 10: 27,3–39,4. Antes da 08 (13:12–14:12): 23,4–39,8, com o trecho estável de 13:53–14:12 em 39,3–39,8.
    - **Fora das duas.** O excesso sobre 39,7 cai ~20 % a cada 3 min (constante de ~13 min).
    - **Estimativa, não leitura:** fica a 0,5 °C do patamar por volta das ~16:00 e entra em ≤ 39,8 por volta das ~16:20.
    - O patamar em operação (39,3–39,8) já fica um pouco acima do máximo de antes da 10 (39,4). É o mesmo desvio aceito na 08.
  - **TAG35** (enrolamento da B-02, parada): **23,5, caindo**. Antes da 10: 20,9–35,2 (**dentro**). Antes da 08: 31,5–48,4 (abaixo, por estar esfriando parada).
  - **TAG36** (mancal da B-01): **28,3, estável**, entre 28,3 e 28,9 nos últimos 30 min. Antes da 10: 23,0–28,8 (**dentro**). Antes da 08: 22,9–30,0 (**dentro**).
  - **TAG37** (mancal da B-02, parada): **21,9, caindo**. Antes da 10: 21,5–27,5 (**dentro**). Antes da 08: 24,7–32,4 (abaixo, esfriando).
- **Item 7:** tags da 03 (TAG23, TAG24, TAG27–TAG32), de 14:50 a 15:10, 17 registros cada.
  - **TAG31: 1 anomalia, detectada às 15:10:24**, depois da janela da IA da 08 (até 15:02). Só a hora foi lida; valor e score não foram olhados.
  - As outras 7 tags: 0 anomalias.
  - **O item 7 só fecha às ~15:31**, se não aparecer outra anomalia nessas tags.
- **Item 8:** a última troca da TAG44 foi às 13:31. **Início até 16:41** (13:31 + 4 h − 50 min). O próximo rodízio é previsto para ~17:31.
- **Item 9, valores para a 03:**
  - **W03 = 3**, **W04 = 0** (falha da estação; o simulador usa a principal no instante, a B-01), **W05 = 900**, **W06 = 1** (linear), **W07 = 1800**, **W08 = 2400**. Depois, W09 = 1.
- **Hora mínima da 03:**
  - espaçamento: 15:22;
  - item 7: ~15:31;
  - item 6: TAG34 só volta à faixa por volta de ~16:00–16:20 (estimativa). Se o checklist não fechar em 60 min (15:22 + 60 = **16:22**), o PREREGISTRO manda injetar assim mesmo e registrar o item que faltou.
- **Limite:** **16:38**, pela saída da responsável às 17:30 com a demo até o fim + 12. O item 8 dá 16:41 e o set-point dá 17:06.

## 09/12/2026, 15:20: decisão da responsável sobre o item 6 da 03 (antes de qualquer nova leitura)

- **Item 6 não aceito com desvio agora.** A TAG34 em 59,5 °C (15:10) é resíduo da 08 e pode fazer o CLP desarmar por temperatura em vez de por cavitação. Decisão da responsável, 09/12.
- **Critério de início da 03:** as duas condições ao mesmo tempo:
  - **TAG34 ≤ 39,8 °C**, a temperatura de operação estável da B-01 (13:53–14:12: 39,3–39,8), mesma referência aceita na 08;
  - **item 7 fechado**: 20 min sem anomalia nas tags da 03 (TAG23, TAG24, TAG27–TAG32).
- **Se o critério não fechar:** vale a regra dos 60 min do PREREGISTRO. A 03 é injetada às **16:22** (15:22 + 60), e o item 6 fica registrado como **não cumprido**, com o valor da TAG34 no momento.
  - 16:22 cabe nos limites do dia: 16:38 pela saída da responsável, 16:41 pelo item 8 e 17:06 pelo set-point.
- **Leituras combinadas:**
  - às 15:32, reler o item 7;
  - depois, a cada leitura pedida, informar só a TAG34 e se o critério fechou.

## 09/12/2026, 15:32: releitura do item 7 e TAG34 para a 03 (lida às 15:32:22)

- **TAG34: 42,4 °C às 15:32**, caindo: 45,0 às 15:26, 43,8 às 15:28, 43,0 às 15:30, 42,4 às 15:32. Ainda acima de 39,8.
- **Item 7: não fechou.** Nas tags da 03, de 15:12 a 15:32, houve 128 registros e 3 anomalias, todas na **TAG23**: 15:12:45, 15:13:56 e 15:15:06.
  - Desde 15:10 há também a da TAG31 (15:10:24, já registrada) e uma na TAG23 às 15:11:29.
  - Só tag e hora foram lidas; valor e score não foram olhados.
  - A última foi às 15:15:06. **O item 7 fecha às 15:35:06**, se não aparecer outra.
- **Critério da 03: não fechou** (TAG34 > 39,8 e item 7 aberto).

## 09/12/2026, 15:55: TAG34 e critério da 03 (lida às 15:55:06)

- **TAG34: 38,3 °C às 15:55.** O primeiro minuto ≤ 39,8 foi **15:44** (39,6). Depois disso ficou sempre abaixo: 38,8 às 15:49, 38,6 às 15:52 e 38,3 às 15:55.
- **Item 7: fechado às 15:35:06** (20 min depois da última anomalia, a da TAG23 às 15:15:06). De 15:35 a 15:55: 131 registros nas tags da 03, 0 anomalias.
- **Critério da 03: fechou às 15:44** (TAG34 ≤ 39,8 e item 7 fechado). Vale às 15:55.
  - Os outros itens do checklist (1–5 e 9) ficam com a responsável no simulador, como na entrada das 15:11.
  - Limite de início: 16:38.

## 09/12/2026, 15:59: falha 03 injetada; código 3 em dois slots (A e B)

- **Anotação da responsável:** falha 03, **W09 = 1 às 15:57** de 09/12. W03 = 3, W04 = 0, W05 = 900, W06 = 1, W07 = 1800, W08 = 2400.
- **Confirmação pelo Bridge** (`GET /historico` de 15:54 em diante, lido às 15:58:09 e 15:58:35): TAG61 = 0 até 15:57. **O 1º minuto com TAG61 = 3 é 15:58: início oficial.**
  - Slot A no minuto 15:58: TAG61 = 3, TAG62 = 0 (alvo 0, falha da estação), TAG63 = 19 ‰, TAG64 = 2 (Rampa). TAG73 = 1.
  - **Fato novo: o slot B também tem o código 3 no mesmo minuto.** TAG65 = 3, TAG66 = 0, TAG67 = 17 ‰, TAG68 = 2 (Rampa). O slot C está vazio (TAG69 = 0).
    - A severidade do B é 2 ‰ menor. Na rampa de 0,5 ‰/s, isso quer dizer que o B entrou ~4 s depois do A.
  - Bombas no início: TAG42 = 2 (B-01 em Operando), TAG43 = 0, **TAG44 = 1**, de modo que o alvo 0 vira a B-01. TAG46 = 380; TAG48 = 0 e TAG49 = 0.
  - Só foram lidas as tags do gabarito, das bombas e do CLP. Nenhum dado da IA foi olhado.
- **O que o código diz sobre dois slots** (`Docs/Simulador/SIM_ANOMALIAS_CP300.c`, só leitura):
  - Cada W09 = 1 com W03 > 0 põe a falha no 1º slot livre e zera o W09 (MAQUINA do comando manual, ESTADO 10).
  - Dois slots com o código 3 quer dizer que **o comando de injetar entrou duas vezes**. A causa não foi conferida.
  - Na física, os slots se combinam pelo **máximo** (`FSV[FIA]=(SVA>FSV[FIA]?SVA:FSV[FIA])`, linha 4525), não pela soma. A FSV[3] segue o maior dos dois, que é o A, ~4 s à frente. **O efeito no processo é igual ao de uma injeção só**, com o fim do B uns segundos depois.
- **Efeito na medição** (`medir_injecoes_0912.py`, só leitura):
  - O script monta uma injeção por slot. **A 03 vai sair duas vezes no relato** (slot A e slot B), com o mesmo início.
  - O corte da janela do CLP usa só início estritamente posterior (`x["ini"] > e["ini"]`). Por isso uma injeção não corta a janela da outra.
  - **A classificar pela responsável** (lista de desvios: "parâmetro diferente da tabela" ou outro). O registro no `Docs/BACKLOG.md`, tarefa 41, depende da decisão dela.
- **Horários previstos** (W08 = 2400 s; o fim oficial é o último minuto com código 3 num slot, a confirmar):
  - **fim por volta das 16:37** (slot A), talvez 16:38 no slot B;
  - **janela da IA até ~16:47** (fim + 10);
  - **janela do CLP até ~17:37** (fim + 60).

## 09/12/2026, 16:00: rearme depois da 03 (leitura do PREREGISTRO pelo Claude; não é decisão)

- **O que o PREREGISTRO diz:**
  - **Fim sem cancelar:** W09 = 2 é proibido. A falha roda a W08 inteira, mesmo com desarme.
  - **Rearme:** só depois que o slot zerar (TAG61/65/69 = 0; hoje, **os slots A e B**). O horário fica registrado, e a injeção seguinte só começa 60 min depois do rearme.
  - **Rearme é desvio:** vai para o `Docs/BACKLOG.md`, tarefa 41, com horário e motivo.
  - **Forma do rearme:** o texto não escolhe uma. O item 4 só lista as formas que contam (W94 = 1, ED2, tecla OK, rearme automático do inversor).
    - No código, ED2, W94 = 1 e a tecla OK levam ao mesmo estado ("Desliga Alarme", MAQUINA_21 ESTADO 5), que dispara o RSTQ.
    - O item 3 diz que o "Desliga Alarme" também limpa a lista de alarmes do CLP.
  - **Nada sobre a última injeção do dia, nem sobre parar a demo.** O PREREGISTRO só proíbe reiniciar a API entre a 1ª e a última injeção e pede para registrar quando ela cai. O fim + 12 de 08/12 foi combinado na hora, não é regra.
- **A ideia da responsável** (rearmar depois do fim + 10 e então parar a demo) **é compatível com o texto.**
  - Os slots já terão zerado no fim.
  - Não há injeção seguinte hoje. A seguinte (a 09, em 10/12) fica a muito mais de 60 min.
- **Rearme dentro da janela do CLP (fim + 60):**
  - **Não muda o CLP nem o desarme da medição.** Os dois são o 1º minuto em [início, fim + 60], e um desarme já mostra a bomba em 4 antes do rearme.
  - **Muda só a sequência de TAG48/TAG49**, que é relatada: o "Desliga Alarme" e a partida fria depois do rearme podem aparecer nela.
  - Para a sequência sair limpa, só rearmando depois do fim + 60 (~17:37), depois da saída da responsável. Rearmar em 10/12 cedo obriga a esperar 60 min antes da 09 (item 4).
- **Horários previstos:**
  - fim ~16:37 (talvez 16:38 pelo slot B);
  - janela da IA até ~16:47;
  - janela do CLP até ~17:37;
  - rearme, se houver desarme, a partir de ~16:48;
  - parada da demo depois do rearme, ~16:50.
  - O simulador e o PSi4 seguem gravando até 17:37 para a janela do CLP; a API não é necessária para isso.

## 09/12/2026, 16:01: slot duplo da 03 é desvio; decisão de contagem; rearme previsto (decisões da responsável)

Decisões tomadas **antes de qualquer resultado** (nenhum dado da IA da 03 foi olhado).

- **Classificação:** o slot duplo da 03 é **desvio**. Causa, pela responsável: **W09 = 1 foi escrito duas vezes.**
- **Decisão de contagem:**
  - a 03 conta como **uma** injeção;
  - **vale o slot A** (início oficial 15:58; o fim oficial é o último minuto com TAG61 = 3);
  - o **slot B é duplicado** e não entra no placar como segunda injeção.
  - O script congelado vai listar a linha do slot B, e ela fica fora do placar por esta decisão.
- **Rearme: desvio previsto.** Se houver desarme na 03:
  - **W94 = 1 depois de 16:48** (fim + 10 da IA), com os slots A e B zerados;
  - a responsável anota a hora;
  - **a demo para logo em seguida.**
- **Registro no `Docs/BACKLOG.md`, tarefa 41:** feito pelo Claude a pedido da responsável (os dois itens de 09/12).
- **Próxima leitura combinada:** às ~16:40, a responsável pede a confirmação do fim e se houve desarme.

## 09/12/2026, 16:02: desvios da campanha levados ao BACKLOG (tarefa 41), sem commit

- **Acrescentados ao `Docs/BACKLOG.md`, tarefa 41,** a pedido da responsável:
  - **08:** item 2 (preset concluído); item 6 aceito com desvio (TAG34 +0,3 e TAG36 +0,9 °C sobre a faixa de antes da 10, com o motivo);
  - **03:** item 2 (preset concluído); item 6 com o critério próprio decidido às 15:20 (TAG34 ≤ 39,8 e item 7 fechado), que fechou às 15:44.
- **A 10, item 2, já estava no BACKLOG** (linha da falha 10 de 08/12) e não foi repetida.
- **Fato novo, lido no Bridge (TAG34–37 de 15:55 a 15:58):** às 15:57, último minuto antes da 03:
  - TAG34 = 38,1 e TAG36 = 27,9, dentro da faixa de antes da 10;
  - **TAG35 = 20,8 e TAG37 = 21,2** (B-02 parada, esfriando), 0,1 e 0,3 °C **abaixo** do mínimo de antes da 10 (20,9 e 21,5);
  - o critério das 15:20 olhava só a TAG34. Fica registrado no BACKLOG como fato; a classificação é da responsável.
- **Nenhum commit agora.** A responsável faz um commit único no fim do dia, depois de parar a demo.

## 09/12/2026, 16:04: B-02 às 15:57 classificada; commit do fim do dia (decisões da responsável)

- **TAG35 = 20,8 e TAG37 = 21,2 às 15:57** (0,1 e 0,3 °C abaixo do mínimo de antes da 10): **desvio sem efeito**.
  - A bomba estava parada e esfriando; o item 6 trata de calor residual, não de temperatura abaixo da faixa.
  - Registrado também no `Docs/BACKLOG.md`, tarefa 41.
- **Commit único no fim do dia**, depois de parar a demo, feito pela responsável:
  - `Docs/BACKLOG.md`;
  - com `git add -f` (a pasta `dados/` está no `.gitignore`): os 5 arquivos de texto da campanha (`PREREGISTRO.md`, `EXECUCAO.md`, `medir_injecoes_0912.py`, `placar_mapa_0912.json`, `injecoes_0912.sha256`);
  - **fora do commit:** `global.json`, dados brutos e logs;
  - a lista exata é mostrada à responsável antes do commit.

## 09/12/2026, 16:08: desvio, olhada parcial na tela IA × CLP durante a 03 (anotação da responsável)

- **Fato:** às **~16:0x**, a responsável abriu a tela IA × CLP **durante a 03** (início 15:58, fim previsto ~16:37). Viu **registros da IA e nenhum do CLP**. Olhada parcial, sem intenção.
- **Hora exata:** não registrada. A API não grava no log os acessos a `api/comparacao-clp` (conferido às 16:08, buscando só a rota no `iaapi_20261209_110946.log`). Fica "~16:0x", até a responsável informar o minuto.
- **Alcance (decisão da responsável):** nenhuma decisão foi ou será tomada com base nisso. As regras de hoje e de amanhã já estão fixadas.
- **Ordem no tempo, só como fato:** as decisões de 09/12 depois das 16:00 foram registradas às 16:01 (slot duplo da 03 e rearme previsto), 16:02 (desvios levados ao BACKLOG) e 16:04 (B-02 às 15:57 sem efeito). Sem o minuto da olhada, não dá para dizer se ela veio antes ou depois de cada uma.
  - A decisão sobre o slot duplo foi dada como "antes de qualquer resultado".
- **Registrado também no `Docs/BACKLOG.md`, tarefa 41.**

## 09/12/2026, 16:12: hora da olhada parcial e alcance das decisões (anotação da responsável)

- **Hora da olhada parcial:** **entre 15:58 e 16:07**.
  - 15:58 é o início da 03; 16:07 é quando a responsável comentou no chat que estava vendo a tela. Ela não sabe o minuto exato.
  - Substitui o "~16:0x" da entrada das 16:08, que fica como está.
- **Decisões das 16:01** (slot duplo e rearme previsto), **16:02** (desvios no BACKLOG) **e 16:04** (B-02 às 15:57 sem efeito):
  - a responsável as propôs com base nas regras;
  - **nenhuma depende do que aparece na tela IA × CLP**;
  - anotação da responsável.
- O `Docs/BACKLOG.md`, tarefa 41, foi atualizado com o intervalo e esta anotação.

## 09/12/2026, 16:40: fim da falha 03 confirmado; sem desarme

- **Fim oficial: 16:37**, o último minuto com TAG61 = 3 (slot A, que vale pela decisão das 16:01). Conferido no Bridge (`GET /historico` de 15:57 a 16:40, em pedaços de 15 min, lido às 16:40:07).
  - O slot B também terminou às 16:37 (TAG65 = 3 até 16:37).
  - Às 16:38, TAG61, TAG62, TAG63, TAG64, TAG65, TAG67, TAG68 e TAG73 já estavam em 0. TAG69 = 0 em todo o período.
  - Nenhum minuto faltando nem `NaN`.
- **Duração:** de 15:58 a 16:37, 40 minutos com código, de acordo com W08 = 2400 s.
  - Rampa linear de ~30 ‰ por minuto (TAG63: 19 às 15:58, 499 às 16:14, 889 às 16:27).
  - **900 ‰ e fase 3 (Plena) a partir de 16:28** (W07 = 1800 s), até 16:37.
  - O slot B ficou 2 ‰ atrás do A durante a rampa, e os dois chegaram a 900 às 16:28.
- **Não houve desarme.** TAG42 = 2 (B-01 em Operando) em todos os minutos de 15:57 a 16:40; TAG43 = 0; TAG44 = 1; TAG46 = 380.
  - **O rearme previsto (W94 = 1 depois de 16:48) não acontece.** O desvio previsto às 16:01 fica sem efeito.
- **TAG48/TAG49:** TAG48 = 4 e TAG49 = 1 de **16:04 a 16:14**; 0 antes e depois.
  - É o código 04 ("Salvar dados no PC", `processo: false`), 100 min depois do anterior (14:24). Próximo ciclo previsto às ~17:44, depois da janela do CLP.
  - Fica registrado como fato; a comparação é feita pelo script.
- Só foram lidas as tags do gabarito, das bombas, do set-point e do CLP. Nenhum dado da IA foi olhado.
- **Janelas a partir do fim:**
  - a da IA vai até **16:47** (fim + 10);
  - a do CLP vai até **17:37** (fim + 60), lida no Bridge, independente da API.
- **A 03 é a última injeção de 09/12.** A demo pode parar depois de 16:47; a hora real é anotada pela responsável.
- **Comando da medição de 09/12**, pelo PREREGISTRO: só depois da última injeção da campanha e da janela dela. Início = 1ª injeção do dia (14:13) − 30; fim = última (16:37) + 60.
  - `python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py dados/logs/iaapi_20261209_110946.log 2026-12-09T13:43 2026-12-09T17:37`

## 09/12/2026, 16:49: demo parada; hash do log de 09/12

- **Demo parada às 16:48** (anotação da responsável), depois do fim da janela da IA da 03 (16:47).
- **Conferido às 16:48:57–16:49:08:**
  - a API não responde na 5145 ("Unable to connect");
  - nada escuta na 5145 e não há processo `dotnet` rodando (o PID 17636 não existe mais).
  - A última linha do log é de **16:48:08**: o fim do ciclo de predição das 20 tags ("20/20 tags em 11126 ms").
- **API no ar de 11:09:46 a ~16:48, no mesmo processo (PID 17636), sem reinício durante as injeções** (08: 14:13–14:52; 03: 15:58–16:37).
- **O Bridge também não está no ar:** nada escuta na 5001, e o PID 18564 não existe mais.
  - A janela do CLP da 03 (até 17:37) depende do simulador e do PSi4 continuarem gravando, não do Bridge. O Bridge só é preciso para ler depois.
  - **Não foi possível conferir daqui se o PSi4 segue gravando.** Na medição, o histórico de 16:48–17:37 é conferido no Bridge antes de rodar o script.
- **SHA-256 do log, com a API parada** (calculado às 16:49:03):
  - `dados/logs/iaapi_20261209_110946.log` (22.879.950 bytes, última gravação às 16:48:08): `d217af04909bbabe2a3c595ce8c36a74a7b2a211f5f289361fb559a22485f5fd`
  - `dados/logs/iaapi_20261209_110946.err.log` (0 bytes): `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`
  - `dados/logs/iaapi_20261209_110946.config.json` (1.816 bytes): `2dd5a4a5fb6b2ee1ee37ab6d25c49f9d143896b12b2150dc395b158f5f5a6459`
- **Comando da medição de 09/12** (sem mudança): `python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py dados/logs/iaapi_20261209_110946.log 2026-12-09T13:43 2026-12-09T17:37`, só depois da última injeção da campanha e da janela dela.
- **Commit do fim do dia:** a lista exata vai para a responsável antes do commit.

## 10/12/2026, 10:43: 4ª revisão do PREREGISTRO (item 6 em números), antes de qualquer leitura de 10/12

- **Decisão da responsável:** o item 6 do checklist passa a ter critério em números (texto no PREREGISTRO). A proposta foi feita pelo Claude e aprovada com dois ajustes da responsável:
  - em outro regime (duas bombas em Operando ou set-point ≠ 380), o item 6 não bloqueia e fica "não avaliável", com os 4 valores e o regime;
  - a limitação da variação a 380 fica escrita no item.
- **Nenhuma temperatura de 10/12 foi lida** antes desta revisão. O Bridge estava fora do ar (porta 5001 sem resposta) e não foi consultado.
- **Dados usados, só de antes da 1ª injeção** (08/12 antes da 10, 15:51; 09/12 antes da 08, 14:13):
  - a série minuto a minuto de 08/12, 00:00–10:39 (639 min; TAG34–37, TAG42, TAG43). São leituras do Bridge salvas por uma sessão de 08/12 fora do repositório, filtradas por um script com corte rígido antes de cada início;
  - os resumos das janelas de 08/12 à tarde e de 09/12 antes da 08, das entradas de 09/12 às 14:02 e às 15:11 deste arquivo.
  - **Não foram usados:** nenhum dado de 10/12; nenhum log ou anomalia da API; nenhuma temperatura de depois de uma injeção (por exemplo, a constante de esfriamento de ~13 min, que vem de depois da 08).
- **Achado (série de 08/12):** o patamar depende do regime.
  - Set-point 450, duas bombas em paralelo, 07:22–10:39, depois de 60 min: TAG34 50,3–54,6 e TAG36 34,3–36,4.
  - Set-point 380, só a B-01, 09/12 13:53–14:12: TAG34 39,3–39,8 e TAG36 29,5–30,0.
  - Por isso o patamar vem do set-point 380, o das injeções (item 5). A manhã de 08/12 serve só para medir a variação natural.
- **Números e fonte de cada um:**

  | Número | Valor | Fonte |
  |---|---|---|
  | Patamar do enrolamento | 39,8 °C | 09/12, 13:53–14:12: TAG34 entre 39,3 e 39,8, com a B-01 em Operando desde 13:31 e set-point 380 desde 13:47 (entradas de 09/12 às 14:02 e às 15:11). Em 08/12, o máximo foi 39,4 em 14:51–15:50, com a B-01 operando até 15:11 (entrada das 14:02). Usado o maior. |
  | Patamar do mancal | 30,0 °C | 09/12: TAG36 entre 29,5 e 30,0 desde 13:47 (entrada das 14:02). Em 08/12, o máximo foi 28,8. Usado o maior. |
  | B-02 com o patamar da B-01 | proxy | Não há B-02 estável em 380 antes das injeções: em 08/12 ela teve partida fria às 15:11, e a TAG37 ainda subia às 15:28. As duas bombas se comportam igual no mesmo regime (série de 08/12 de manhã, em paralelo): TAG34 50,3–54,6 contra TAG35 50,2–54,8; TAG36 34,3–36,4 contra TAG37 34,2–36,4. |
  | Tolerância | +1,0 °C | Cobre a diferença entre os dois dias: 0,4 no enrolamento e 1,2 no mancal, esta já absorvida porque o patamar usa o maior valor. É bem menor que o calor das falhas pelo mecanismo, na tabela do PREREGISTRO: a 10 põe ~+6 °C no mancal e a 09 põe +65 °C. |
  | Limites | 40,8 / 31,0 °C | Patamar + tolerância: TAG34/35 ≤ 40,8 e TAG36/37 ≤ 31,0. |
  | Variação máxima em 10 min | 1,0 °C | A 380 (09/12), faixa de 0,5 em 19 min: um limite pelo resumo, não uma medida minuto a minuto. Na série de 08/12 de manhã, em corridas longas, o mancal variou até 0,9 em 10 min (TAG36 depois de 30 min, TAG37 depois de 60 min). O enrolamento chegou a 1,8, mas em paralelo a 450. Na partida fria das 07:22 (B-01), a variação ficou ≤ 1,0 em +36 min na TAG34 e em +22 min na TAG36, dentro dos 60 min. |

- **Escolha registrada:** a bomba parada tem o mesmo teto da bomba em operação (40,8 / 31,0), sem limite inferior e sem exigência de estabilidade. Uma bomba parada mais quente que o patamar de operação ainda guarda calor residual.
- **Alcance:** toda injeção a partir da 08, ou seja, a 09, a 04 e a 05. O texto anterior já valia para "qualquer falha depois de 08 ou 09".
- **Novo hash do PREREGISTRO:** `56ccbb3e6b41b8c37f5ee7c91b22b6e50d4159af5589b2868bc31ca5cfd0e6e4`. Os outros 8 arquivos do `injecoes_0912.sha256` foram conferidos às 10:43 e não mudaram.

## 10/12/2026, 10:52: demo no ar; conferências do início do dia (só leitura)

Leituras feitas pelo Claude entre 10:49:34 e 10:50:54: processos, arquivos, as linhas de subida do log, `GET /api/regras-tags/PK2` e `GET /historico` no Bridge. Nenhum valor de TAG34–37 de 10/12 foi lido ou impresso. Nada foi escrito no simulador, no Bridge ou no banco.

- **Hora oficial em que a API subiu: 10:47:32** (decisão da responsável). É a hora de "Now listening on: http://localhost:5145" e de "Application started" no log.
  - O processo foi criado às 10:47:31,378. O `dados/logs/iaapi_20261210_104731.config.json` tem `InicioProcesso` às 10:47:31,378.
  - **Aquecimento (condição 2): 30 min vencem às 11:17:32.**
  - **Log do dia:** `dados/logs/iaapi_20261210_104731.log` (`.err.log` com 0 bytes).
- **Processo da API:** PID **14300** escuta na 5145 (`dotnet.exe`, `bin\Debug\net10.0\IAApi.dll`), criado às 10:47:31.
  - O pai é o PID **5196**, a janela `powershell.exe -NoExit -NoProfile -EncodedCommand` aberta às 10:46:48.
  - Essa janela veio do PowerShell 24104 (10:45:28), aberto fora do VS Code, pelo `explorer.exe`. É desta subida.
- **Bridge (RC-12):** PID 26372 (`PowerServerCurrentTagsPropGet.exe`), criado às 10:46:39, numa janela própria do PowerShell (PID 21840), filha do mesmo 24104.
  - A porta 5001 aparece com o PID 4 (System), o padrão do http.sys.
  - Não há LiveMonitor nem outro `dotnet` ou `python` rodando.
- **Banco da demo:** o registro da subida aponta `dados\demo_0712\banco\ia_config.db`, com `BancoCopia = true` e ambiente Development.
  - O `-wal` (4.144.752 bytes) foi gravado às 10:48:59 e às 10:50:13, junto com o log: **está sendo escrito**.
  - O `ia_config.db` continua com a data de 09/12 16:36:57.
- **`GET /api/regras-tags/PK2`:** HTTP 200, **20 tags** (TAG22–TAG37, TAG40, TAG42, TAG43, TAG45).
  - A resposta ficou alguns segundos em `dados/logs/regras.tmp` e foi apagada.
- **(a) Janela do CLP da 03 (09/12 16:37–17:37): completa.** São 61 de 61 minutos nas 52 tags, sem minuto faltando, sem `NaN` e sem ponto fora da grade (pedaços de 30 min). O PSi4 gravou mesmo com o Bridge fora do ar depois de 16:48.
- **(b) Condição 1, últimas 24 h (09/12 10:50 a 10/12 10:50, 2 pedaços de 12 h): ok.**
  - O maior intervalo é de **2 min (≤ 5 min)**, nas 52 tags, com 1439 pontos válidos de 1440.
  - O único intervalo é o minuto **09/12 11:17**, já registrado em 09/12.
  - **Diferença:** em 09/12, a consulta curta devolvia esse minuto com `NaN`. Hoje, numa consulta de 15 min (11:10–11:25), o Bridge não devolve ponto nenhum para ele. O fato é o mesmo (sem valor válido), mas a forma mudou. A causa não foi conferida.
  - Desde 09/12 13:00, TAG42 e TAG43 não passaram por 4 (Falha). TAG61, TAG65, TAG69 e TAG73 estão em 0 desde 09/12 16:38.
- **(c) TAG44 (principal): última troca às 10/12 09:40** (2 → 1).
  - A principal é a **B-01**, em Operando (TAG42 = 2) desde 06:24.
  - Trocas desde a 03: 09/12 às 17:31 e 22:53; 10/12 às 02:55 e 09:40. Os intervalos foram de 4 h 00, 5 h 22, 4 h 02 e **6 h 45**.
  - A B-02 está parada (TAG43 = 0) desde 10:46. Houve várias partidas e paradas durante a noite e de manhã (incluindo 3 de passagem às 10:26), sem nenhum 4.
  - **Próximo rodízio previsto: ~13:40**, podendo atrasar.
- **(c) TAG46 (set-point) = 450.** A última troca foi em 09/12 às 18:46–18:47 (380 → 438 → 450). A troca para 380 de hoje é prevista para ~13:46/13:47, pelo padrão de 07 a 09/12. Só fica confirmada quando acontecer.
- **TAG48 e TAG49 = 0.** O alarme 04 segue o ciclo de 100 min. O último foi das 10:24 às 10:35; os próximos são previstos para ~12:04 e ~13:44.
- **Decisão da responsável (10/12):** as injeções de hoje ficam **depois da troca de set-point para 380 e do próximo rodízio da TAG44 + 10 min** (nova principal em Operando), como em 09/12. **Nada antes das 13:46.**
  - **Na conta, não como regra:** o item 8 sem novo rodízio daria início até 12:50 (09:40 + 4 h − 50 min). Com a decisão, a 09 começa a partir de ~13:50 se o rodízio vier às ~13:40, ou do rodízio + 10 min se ele atrasar.

## 10/12/2026, 13:57: checklist da 09 (leituras feitas só lendo, às 13:53) e decisões da responsável

Leituras: Bridge (`GET /historico`, em pedaços de 15 min, janela 12:53–13:53) às 13:53:42 e 13:53:46. API (`GET /api/anomalias?desde=13:33`) às 13:53:46, só a TAG37 e a TAG30. Nada foi escrito no simulador.

- **Eventos do dia:**
  - **rodízio da TAG44 às 13:40** (1→2). No mesmo minuto, TAG42 foi de 2 para 0 e TAG43 de 0 para 2;
  - **set-point às 13:46** (450→392) **e 13:47** (392→380), como previsto.
- **Bomba alvo da 09: B-02**, a nova principal (TAG44 = 2), em Operando (TAG43 = 2) desde 13:40, há 13 min às 13:53. A B-01 está parada (TAG42 = 0) desde 13:40.
- **Item 1:** TAG73 = 0 e TAG61, TAG65 e TAG69 = 0 nos 60 min, sem `NaN`.
- **Item 2:** TAG74 = 2, TAG75 = 15 e TAG76 = 3 nos 60 min.
- **Item 3:** **TAG48 = 4 e TAG49 = 1 desde 13:44.** É o código 04 do ciclo de 100 min (previsto para ~13:44), com saída esperada por volta de 13:55. Antes, 0 nos 60 min.
- **Item 4:** TAG42 e TAG43 só com 0 e 2 nos 60 min, sem 4 (Falha). A B-02 está em Operando há ≥ 10 min desde 13:50. W94, ED2, tecla OK e rearme do inversor ficam com a responsável.
- **Item 5:** TAG46 = 380 desde 13:47. A 09 é a 1ª injeção do dia, então **a referência de 10/12 é 380**.
- **Item 6** (4ª revisão), às 13:53. O regime é avaliável: só a B-02 em Operando, set-point 380.

  | Bomba | Estado | Tag | Valor | Últimos 10 min (13:44–13:53) | Critério | Resultado |
  |---|---|---|---|---|---|---|
  | B-01 | parada (TAG42 = 0) | TAG34 | 39,3 °C, caindo | — | ≤ 40,8 | ok |
  | B-01 | parada | TAG36 | 28,2 °C, caindo | — | ≤ 31,0 | ok |
  | B-02 | Operando (TAG43 = 2) | TAG35 | 34,2 °C, subindo | mín 29,0, máx 34,2 (variação 5,2) | variação ≤ 1,0 e ≤ 40,8 | **não fecha (estabilidade)** |
  | B-02 | Operando | TAG37 | 28,2 °C, subindo | mín 26,0, máx 28,2 (variação 2,2) | variação ≤ 1,0 e ≤ 31,0 | **não fecha (estabilidade)** |

  - Causa: partida da B-02 às 13:40, não calor residual de falha.
  - **Estimativa, não leitura:** pela partida fria da B-01 em 08/12 (set-point 450), a estabilidade viria por volta de 14:15–14:20.
- **Item 7:** de 13:33 a 13:53, **TAG37** com 16 registros e 0 anomalias e **TAG30** com 16 registros e 0 anomalias (tags da 09 na B-02). Nenhuma outra tag foi olhada.
- **Item 8:** a última troca da TAG44 foi às 13:40. **Início até 16:50** (13:40 + 4 h − 50 min).
  - A regra do set-point (troca às ~18:46) dá início até 17:06. O limite que vale é **16:50**.
- **Item 9, valores para a 09 na B-02:**
  - **W03 = 9**, **W04 = 2**, **W05 = 1000**, **W06 = 2** (acelerada), **W07 = 2400**, **W08 = 2400**. Depois, W09 = 1, uma vez só.
  - No código do simulador (`SIM_ANOMALIAS_CP300.c`, linhas 61 e 4757), o modo 2 é a rampa acelerada: a severidade cresce com o quadrado do tempo e, com W07 = W08, só chega a 1000 ‰ no fim.
  - Depois da W09 = 1, conferir no Bridge que o código 9 está só no slot A (TAG65 = 0), por causa do slot duplo da 03 em 09/12.
- **Espaçamento:** não se aplica (1ª injeção do dia).
- **Decisões da responsável (10/12):**
  - **Item 2:** é o mesmo desvio de 08 e 09/12. Preset concluído é tratado como "nenhum preset rodando".
  - **Item 6:** aguardar a B-02 estabilizar (partida às 13:40).
    - **A regra dos 60 min conta a partir de 13:50** (rodízio + 10 min).
    - Se o item 6 não fechar até **14:50**, a 09 é injetada às 14:50 e o item 6 fica registrado como **não cumprido**, com os valores do momento.
  - **Próxima leitura às ~14:15:** item 6 (TAG34–37, faixa dos últimos 10 min) e itens 1, 3, 4 e 7.

## 10/12/2026, 14:20: item 6 da 09 fechado (leituras feitas só lendo, de 14:05 a 14:20)

Leituras: Bridge (`GET /historico`, em pedaços de 15 min) às 14:05:02, 14:05:31, 14:10:32, 14:15:25, 14:15:32, 14:20:33 e 14:20:39. API (`GET /api/anomalias`) às 14:05:02 e 14:20:39, só a TAG37 e a TAG30. Nada foi escrito no simulador.

- **Item 6, evolução** (regime avaliável o tempo todo: só a B-02 em Operando, set-point 380):

  | Minuto | TAG34 (B-01 parada) | TAG36 (B-01 parada) | TAG35 (B-02 em Operando), faixa de 10 min | TAG37 (B-02 em Operando), faixa de 10 min | Item 6 |
  |---|---|---|---|---|---|
  | 14:05 | 35,1 | 26,0 | 37,4 (35,0–37,4; var 2,4) | 28,9 (28,3–28,9; var 0,6) | não fecha (TAG35) |
  | 14:10 | 33,8 | 25,5 | 38,5 (36,3–38,5; var 2,2) | 28,9 (28,6–29,1; var 0,5) | não fecha (TAG35) |
  | 14:15 | 32,4 | 24,7 | 39,0 (37,7–39,0; var 1,3) | 29,3 (28,9–29,3; var 0,4) | não fecha (TAG35) |
  | **14:20** | **31,1** | **24,5** | **39,1 (38,5–39,1; var 0,6)** | **29,1 (28,9–29,3; var 0,4)** | **fechou** |

- **O item 6 fechou às 14:20**, 40 min depois da partida da B-02 (13:40), dentro da regra dos 60 min (13:50 + 60 = 14:50).
- **Itens 1, 3, 4 e 7, lidos às 14:20:39** (janela de 60 min 13:20–14:20):
  - item 1: TAG73, TAG61, TAG65 e TAG69 = 0, sem `NaN`;
  - item 3: TAG48 = 0 e TAG49 = 0. O código 04 apareceu de 13:44 a 13:55 e saiu sozinho;
  - item 4: TAG42 e TAG43 sem 4. A B-02 está em Operando desde 13:40; TAG44 = 2;
  - item 7: de 14:00 a 14:20, TAG37 com 16 registros e TAG30 com 16 registros, 0 anomalias;
  - também: TAG46 = 380, e TAG74/75/76 = 2/15/3 (o desvio do item 2, já decidido).

## 10/12/2026, 14:25: falha 09 injetada

- **Anotação da responsável:** falha 09, **W09 = 1 às 14:24** de 10/12. Valores do item 9: W03 = 9, W04 = 2, W05 = 1000, W06 = 2, W07 = 2400, W08 = 2400.
- **Confirmação pelo Bridge** (`GET /historico` de 14:20 em diante, lido às 14:25:04): TAG61 = 0 até 14:24. **O 1º minuto com TAG61 = 9 é 14:25: início oficial.**
  - Slot A em 14:25: TAG61 = 9, TAG62 = 2 (alvo B-02), TAG63 = 0 ‰, TAG64 = 2 (Rampa). TAG73 = 1.
    - Severidade 0 no 1º minuto é o esperado na rampa acelerada: 1000 × (t/2400)², que em 1 min é ~0,2 ‰.
  - **Só o slot A recebeu o código 9.** TAG65–TAG68 = 0 e TAG69 = 0 em 14:25.
  - Bombas no início: TAG42 = 0, TAG43 = 2 (B-02 em Operando), TAG44 = 2, TAG46 = 380, TAG48 = 0, TAG49 = 0.
  - Só foram lidas as tags do gabarito, das bombas e do CLP. Nenhum dado da IA foi olhado.
- **Regras na hora do início:**
  - item 8: 14:25 ≤ 16:50, ok;
  - set-point: o fim + 60 (~16:04) cai antes da troca das ~18:46, ok.
- **Horários previstos** (W08 = 2400 s; o fim oficial é o último minuto com TAG61 = 9, a confirmar):
  - **fim por volta das 15:04**, com TAG61 = 0 por volta das 15:05;
  - **janela da IA até ~15:14** (fim + 10);
  - **janela do CLP até ~16:04** (fim + 60).

## 10/12/2026, 14:26: regra dos 60 min para a 04 (decisão da responsável)

- **Para a 04, a regra dos 60 min conta a partir de 15:34** (fim previsto da 09, ~15:04, + 30 min de espaçamento). Decisão da responsável, 10/12.
- **Se o checklist não fechar, a 04 é injetada às 16:34**, e os itens pendentes ficam registrados com os valores do momento.
  - 16:34 cabe nos limites do dia: 16:38 pela 5ª revisão, 16:50 pelo item 8 e 17:06 pelo set-point.
  - Se o fim oficial da 09 não for 15:04, os horários acompanham o fim real (fim + 30 e fim + 90), sempre com início até 16:38.

## 10/12/2026, 15:05: fim da falha 09 confirmado; sem desarme

- **Fim oficial: 15:04**, o último minuto com TAG61 = 9. Conferido no Bridge (`GET /historico` de 14:24 a 15:05, em pedaços de 15 min, lido às 15:05:09).
  - Às 15:05, TAG61, TAG62, TAG63, TAG64 e TAG73 já estavam em 0. TAG65 e TAG69 = 0 o tempo todo (só o slot A foi usado).
  - Nenhum minuto faltando nem `NaN` (42 minutos, 14:24–15:05).
- **Duração:** de 14:25 a 15:04, 40 minutos com código, de acordo com W08 = 2400 s.
  - Rampa acelerada (W06 = 2, W07 = 2400 s), a severidade crescendo com o quadrado do tempo. TAG63: 18 às 14:30, 148 às 14:40, 403 às 14:50, 783 às 15:00 e **971 às 15:04**, o último minuto.
  - TAG64 = 2 (Rampa) do início ao fim. Como W07 = W08, a fase Plena não apareceu em nenhum minuto.
- **Não houve desarme.** TAG43 = 2 (B-02 em Operando) em todos os minutos de 14:24 a 15:05; TAG42 = 0; TAG44 = 2; TAG46 = 380. Nenhum estado 4.
- **TAG48 e TAG49 = 0 em todos os minutos de 14:24 a 15:05.** O próximo ciclo do código 04 é previsto para ~15:24–15:35 (100 min depois de 13:44). Fica registrado como fato; a comparação é feita pelo script.
- Só foram lidas as tags do gabarito, das bombas, do set-point e do CLP. Nenhum dado da IA foi olhado.
- **Janelas a partir do fim:**
  - a da IA vai até **15:14** (fim + 10);
  - a do CLP vai até **16:04** (fim + 60).
- **04 (decisão de 14:26, sem mudança, porque o fim foi às 15:04 como previsto):** começar a partir de **15:34** com o checklist completo; injetar às **16:34** se o checklist não fechar; limite de início **16:38**. O checklist começa depois de 15:14, o fim da janela da IA da 09.

## 10/12/2026, 15:44: checklist da 04 (leituras feitas só lendo, de 15:19 a 15:44); item 6 fechado às 15:44

Leituras: Bridge (`GET /historico`, em pedaços de 15 min) às 15:19:20, 15:19:39, 15:24:43, 15:29:44, 15:34:35, 15:34:44, 15:35:18, 15:39:45, 15:42:25, 15:44:46 e 15:44:57. API (`GET /api/anomalias`) às 15:34:35 e 15:44:57, só as 6 tags da 04 com alvo na B-02. Nada foi escrito no simulador.

- **Bomba alvo da 04: B-02**, em Operando (TAG43 = 2) desde 13:40; B-01 parada (TAG42 = 0); TAG44 = 2. Nenhuma troca de estado de 13:40 até 15:44.
- **Item 1:** TAG61 = 9 e TAG73 = 1 só durante a 09 (14:25–15:04); 0 desde 15:05. TAG65 e TAG69 = 0 o tempo todo. Sem `NaN`.
- **Item 2:** TAG74 = 2, TAG75 = 15 e TAG76 = 3. É o mesmo desvio, já decidido de manhã (entrada das 13:57).
- **Item 3:** o código 04 ficou de **15:24 a 15:35** (TAG48 = 4, TAG49 = 1) e saiu sozinho, 100 min depois do anterior (13:44). TAG48 = 0 e TAG49 = 0 às 15:44.
- **Item 4:** TAG42 e TAG43 sem 4 nos 60 min (14:44–15:44). A B-02 está em Operando desde 13:40.
- **Item 5:** TAG46 = 380, igual à referência do dia.
- **Item 6** (regime avaliável o tempo todo: só a B-02 em Operando, set-point 380). A TAG37 teve o pico de **54,7 °C às 15:04–15:05**, no fim da 09, e esfriou a partir daí.

  | Minuto | TAG34 (B-01 parada) | TAG36 (B-01 parada) | TAG35 (B-02 em Operando), faixa de 10 min | TAG37 (B-02 em Operando), faixa de 10 min | Item 6 |
  |---|---|---|---|---|---|
  | 15:19 | 23,1 | 21,7 | 38,2 (38,0–38,4; var 0,4) | 34,9 (34,9–44,3; var 9,4) | não fecha (TAG37) |
  | 15:24 | 22,8 | 21,9 | 38,2 (38,0–38,4; var 0,4) | 32,2 (32,2–38,1; var 5,9) | não fecha (TAG37) |
  | 15:29 | 22,6 | 21,5 | 37,8 (37,7–38,2; var 0,5) | 30,5 (30,5–34,2; var 3,7) | não fecha (TAG37, estabilidade) |
  | 15:34 | 22,2 | 21,4 | 37,8 (37,6–38,1; var 0,5) | 29,5 (29,5–31,9; var 2,4) | não fecha (TAG37, estabilidade) |
  | 15:39 | 22,0 | 21,6 | 37,6 (37,6–37,8; var 0,2) | 29,1 (29,1–30,2; var 1,1) | não fecha (TAG37, estabilidade) |
  | 15:42 | 21,7 | 21,4 | 37,5 (37,5–37,8; var 0,3) | 28,7 (28,7–29,8; var 1,1) | não fecha (TAG37, estabilidade) |
  | **15:44** | **21,8** | **21,4** | **37,2 (37,2–37,8; var 0,6)** | **28,6 (28,6–29,4; var 0,8)** | **fechou** |

  - **O item 6 fechou às 15:44**, 40 min depois do fim da 09, dentro da regra dos 60 min (15:34 + 60 = 16:34; decisão das 14:26).
- **Item 7** (tags da 04 com alvo na B-02: TAG32, TAG28, TAG33, TAG27, TAG29, TAG31):
  - **lido às 15:34:35** (desde 15:14:00): 16 registros em cada tag, 0 anomalias. **Sobreposição de 1 minuto:** o filtro começou em 15:14:00, e o minuto 15:14 é o último da janela da IA da 09 (fim + 10). A leitura mostra que essas 6 tags não tiveram alarme da IA nesse minuto. Nenhuma decisão depende disso;
  - **relido às 15:44:57** (desde 15:24:00, fora da janela da 09): de 16 a 17 registros em cada tag, 0 anomalias. **Fechado.**
  - Valores do processo no Bridge, 15:14–15:34 (pedido da responsável; não é critério do item 7): TAG32 339–346, TAG28 138–148, TAG33 37–41, TAG27 0–5, TAG29 17–36, TAG31 0. Sem degrau nem tendência; 21 minutos por tag, sem `NaN`.
- **Item 8:** a última troca da TAG44 foi às 13:40. O item 8 dá início até 16:50; a 5ª revisão dá **16:38**. O próximo rodízio é previsto para ~17:40.
- **Espaçamento:** fim da 09 (15:04) + 30 = 15:34. Cumprido.
- **Item 9, valores para a 04 na B-02:** **W03 = 4**, **W04 = 2**, **W05 = 700**, **W06 = 1** (linear), **W07 = 2400**, **W08 = 2400**. Depois, W09 = 1, uma vez só.

## 10/12/2026, 15:48: falha 04 injetada; última injeção da campanha

- **Anotação da responsável:** falha 04, **W09 = 1 às ~15:46** de 10/12. Valores do item 9: W03 = 4, W04 = 2, W05 = 700, W06 = 1, W07 = 2400, W08 = 2400.
- **Confirmação pelo Bridge** (`GET /historico` de 15:42 em diante, lido às 15:48:08): TAG61 = 0 até 15:47. **O 1º minuto com TAG61 = 4 é 15:48: início oficial.**
  - Slot A em 15:48: TAG61 = 4, TAG62 = 2 (alvo B-02), TAG63 = 7 ‰, TAG64 = 2 (Rampa). TAG73 = 1.
  - **Hora do W09 pelo Bridge:** o Bridge não grava a hora do W09. Na rampa linear de 700 ‰ em 2400 s (~0,29 ‰/s), 7 ‰ equivale a ~24 s de falha. A entrada, portanto, foi entre a leitura de 15:47 (TAG61 = 0) e a de 15:48. A diferença para a anotação (~15:46) não foi resolvida; o início oficial é o do Bridge.
  - **Só o slot A recebeu o código 4.** TAG65–TAG68 = 0 e TAG69 = 0 em 15:48.
  - Bombas no início: TAG42 = 0, TAG43 = 2 (B-02 em Operando), TAG44 = 2, TAG46 = 380.
  - **Fato novo: TAG48 = 4 e TAG49 = 1 já em 15:48**, o mesmo minuto do início. O código 04 tinha saído às 15:35, 13 min antes, e pelo ciclo de 100 min só voltaria às ~17:04. A causa não foi conferida. Fica registrado como fato; a comparação é feita pelo script.
  - Só foram lidas as tags do gabarito, das bombas, do set-point e do CLP. Nenhum dado da IA foi olhado.
- **Regras na hora do início:**
  - 5ª revisão: 15:48 ≤ 16:38, ok;
  - item 8: 15:48 ≤ 16:50, ok;
  - set-point: o fim + 60 (~17:27) cai antes da troca das ~18:46, ok.
- **Horários previstos** (W08 = 2400 s; o fim oficial é o último minuto com TAG61 = 4, a confirmar):
  - **fim por volta das 16:27**, com TAG61 = 0 por volta das 16:28;
  - **janela da IA até ~16:37** (fim + 10);
  - **janela do CLP até ~17:27** (fim + 60). O rodízio previsto (~17:40) fica depois.
- **A 04 é a última injeção da campanha** (5ª revisão). A 05 fica como "não injetada" por motivo de agenda.

## 10/12/2026, 16:29: fim da falha 04 confirmado; sem desarme

- **Fim oficial: 16:27**, o último minuto com TAG61 = 4 (slot A). Conferido no Bridge (`GET /historico` de 15:47 a 16:28, em pedaços de 15 min, lido às 16:28:38).
  - **Às 16:28, TAG61 = 0**, assim como TAG62, TAG63, TAG64 e TAG73. TAG65 e TAG69 = 0 o tempo todo (só o slot A foi usado).
  - Nenhum minuto faltando nem `NaN` (42 minutos, 15:47–16:28).
- **Duração:** de 15:48 a 16:27, 40 minutos com código, de acordo com W08 = 2400 s.
  - Rampa linear (W06 = 1, W07 = 2400 s), ~17,5 ‰ por minuto. TAG63: 42 às 15:50, 217 às 16:00, 392 às 16:10, 567 às 16:20 e **690 às 16:27**, a severidade final no último minuto.
  - TAG64 = 2 (Rampa) do início ao fim. Como W07 = W08, a fase Plena não apareceu em nenhum minuto.
- **Não houve desarme.** TAG43 = 2 (B-02 em Operando) em todos os minutos de 15:47 a 16:28, sem estado 4 e sem parada. TAG42 = 0 (B-01 parada) o tempo todo, como antes do início, sem partida. TAG44 = 2 e TAG46 = 380 sem troca.
- **TAG48 = 4 e TAG49 = 1 de 15:48 até 16:28, sem interrupção** (41 min e ainda ativo). O ciclo do código 04 de hoje durava 11 min (13:44–13:55, 15:24–15:35). Em 08/12, ele ficou 18 h ativo (de 20:01 a 14:01 de 09/12). A causa não foi conferida. Fica registrado como fato; o script não conta o código 4 como aviso do CLP.
- Só foram lidas as tags do gabarito, das bombas, do set-point e do CLP. Nenhum dado da IA foi olhado.
- **Janelas a partir do fim:**
  - a da IA vai até **16:37** (fim + 10);
  - a do CLP vai até **17:27** (fim + 60), lida depois no Bridge, independente da API.
- **A 04 foi a última injeção da campanha** (5ª revisão). A demo pode parar a partir de 16:38. A hora real fica com a responsável.
- **Comando da medição de 10/12**, pelo PREREGISTRO: só depois da janela da última injeção (17:27). Início = 1ª injeção do dia (14:25) − 30; fim = última (16:27) + 60.
  - `python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py dados/logs/iaapi_20261210_104731.log 2026-12-10T13:55 2026-12-10T17:27`

## 10/12/2026, 16:41: demo parada; hash do log de 10/12

- **Demo parada às 16:39:46** (pedido da responsável), depois do fim da janela da IA da 04 (16:37). Parada pelo Claude com `tools\Parar-Demo.ps1`, que encerra só os processos registrados no `dados\logs\demo.pid.json` desta subida (10:46:37).
  - A prévia (`-WhatIf`, às 16:39:29) listou: janela do IAFront (PID 6668), IAApi (PID 14300), janela do log (PID 5196), Bridge (PID 26372) e janela do Bridge (PID 21840).
  - **1ª execução (16:39:46–16:39:57):** o Bridge saiu pelo Ctrl+C, fechando a conexão com o PSi4, e o IAFront foi encerrado. O `Stop-IAApi` avisou que o PID 14300 ainda vivia depois de 15 s, mas as portas 5145, 5001 e 5174 já estavam livres no fim. Código de saída 1.
  - **Às 16:40:02, o PID 14300 não existia mais.** Só a janela do log (5196) continuava aberta.
  - **2ª execução (16:40:09):** removeu o `iaapi.pid.json`; às 16:40:09 o PID 5196 também não existia mais.
  - **3ª execução:** código 0. O `demo.pid.json` foi apagado. Nenhum `dotnet` ou `node` rodando.
  - **A parada é forçada** (`Stop-IAApi`): o ciclo em andamento é interrompido. As últimas linhas mostravam a busca da janela de treino da TAG27 (12:41–16:39) no Bridge. A última linha com hora no log é de **16:39:46**; a última gravação do arquivo, de **16:39:47**.
  - **Banco original intocado:** o SHA-256 do `ia_config.db`, do `-shm` e do `-wal` no diretório da IAApi ficou IGUAL ao de antes da subida (a demo usou a cópia `dados\demo_0712\banco\ia_config.db`).
- **API no ar de 10:47:32 a 16:39:46, no mesmo processo (PID 14300), sem reinício durante as injeções** (09: 14:25–15:04; 04: 15:48–16:27).
- **O Bridge também foi parado.** A janela do CLP da 04 (até 17:27) depende do simulador e do PSi4 continuarem gravando, não do Bridge. Na medição, o histórico de 16:39–17:27 é conferido no Bridge antes de rodar o script.
- **SHA-256 do log, com a API parada** (calculado às 16:40:20):
  - `dados/logs/iaapi_20261210_104731.log` (23.218.054 bytes, última gravação às 16:39:47): `c9f921f192866136a290443fb23e50e3727a4c6c1b56b2e18e3319dc4e56a29d`
  - `dados/logs/iaapi_20261210_104731.err.log` (0 bytes): `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`
  - `dados/logs/iaapi_20261210_104731.config.json` (1.816 bytes): `aabc83e7be80f90d7a101159f18d03f4e95dfb3a238e4fac648c563ff1893bd7`
- **Comando da medição de 10/12** (sem mudança): `python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py dados/logs/iaapi_20261210_104731.log 2026-12-10T13:55 2026-12-10T17:27`, só depois de 17:27.
- **Commit do fim do dia:** a lista exata vai para a responsável antes do commit.
