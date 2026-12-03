# Replay offline CP300 (Parte A)

Reproduz, minuto a minuto, a detecção univariada de produção sobre o histórico exportado do Bridge. Gera um CSV com o detalhamento de cada detector. O subcomando `placar` (seção 6) compara essa saída com o gabarito do simulador por evento de falha.

**Isolamento:** SQLite em memória, histórico lido do CSV. Não acessa Bridge, PSi4, CLP nem `ia_config.db`, e não altera código de runtime.

## 1. Exportar o histórico (equipe, com autorização)

```powershell
.\tools\Cp300Export\Export-Cp300Historico.ps1 -BridgeUrl http://<bridge>:5001 `
    -Inicio '2026-11-10 06:00' -Fim '2026-11-11 14:00' -Cliente PK2 `
    -Saida .\dados\cp300.csv
```

- Por padrão exporta TAG22–TAG51 e TAG60–TAG81. Usa `GET /historico?tagName&inicio&fim`, o mesmo endpoint de `BridgeHistoricoService.BuscarHistoricoPorPeriodo`.
- Para o treino "como em produção", o período precisa começar **pelo menos 24 h antes** do instante de treino.
- Formato: `ClienteId,TagName,DataHora,Valor`. `DataHora` vem sem fuso, como o Bridge entrega.
- Consulta em pedaços de 2 h (`-PedacoHoras`), timeout de 180 s (`-TimeoutSeg`) e até 3 tentativas por pedaço. Cada tag é gravada assim que termina. Depois de timeouts ou Ctrl+C, repita o mesmo comando com `-Completar`: busca só os pedaços incompletos e acrescenta sem duplicar. Se o arquivo já existir, o script exige `-Completar` ou `-Sobrescrever`. Os tempos de cada pedaço ficam em `<saída>.pedacos.csv`.
- No Bridge as tags têm o prefixo do cliente (`PK2.TAG22`). O script consulta com prefixo e grava `TagName` **sem** ele (`TAG22`); o cliente fica em `ClienteId`. Antes de exportar, rode com `-Teste -BridgeUrl … -Cliente PK2`: busca `PK2.TAG22` das últimas 2 h e mostra a URL e os 3 primeiros pontos.

### 1.1 Exportar as decisões reais da IAApi (para o placar)

`tools/Cp300Export/Export-AnomaliasIaReal.ps1` lê as decisões que a **IAApi local** gravou em `AnomaliaDetectada` e grava um CSV que o `placar` (seção 6) lê no lugar da saída do replay. Assim dá para comparar a IA real com o gabarito do simulador.

```powershell
.\tools\Cp300Export\Export-AnomaliasIaReal.ps1 -Inicio '2026-11-11 15:06' -Fim '2026-11-11 17:40'
# -> dados\anomalias_ia_PK2_20261111_1506_20261111_1740.csv
dotnet run --project tools/Cp300OfflineReplay -- placar `
    --replay .\dados\anomalias_ia_PK2_20261111_1506_20261111_1740.csv `
    --gabarito .\dados\cp300_10a11nov.csv --saida .\dados\placar_preset6_ia_real
```

- **Fonte:** `GET {ApiUrl}/api/anomalias` (`AnomaliaController.Listar`), o mesmo endpoint que o LiveMonitor usa para as decisões. Faz um único GET, só de leitura. O endpoint devolve **todas** as linhas, de todos os clientes, sem paginação; o script filtra cliente (`-Cliente`, padrão `PK2`) e período **antes** de gravar.
- A tabela tem **uma linha por decisão** (anomalia ou não): `PredictionFinalizationService.Finalizar` → `AnomaliaHistoricoService.Registrar` em toda leitura processada.
- `-ApiUrl` padrão `http://localhost:5145`. Por padrão recusa endereço fora do loopback (`-PermitirRemoto` só com autorização). `-TimeoutSeg` padrão 300. Se a saída existir, exige `-Sobrescrever`.

> **Atenção: a hora gravada é a do PROCESSAMENTO, não a da leitura (P18).** `AnomaliaDetectada.DataDeteccao` recebe `DateTime.Now` quando a IA termina de processar, e `/api/anomalias` não informa a hora da leitura. Por isso:
> - `data_processamento` = `DataDeteccao` exatamente como veio da API (com segundos);
> - `data_hora` = minuto de `DataDeteccao − DefasagemMinutos` (padrão 0, ou seja, o **minuto do processamento**). É a coluna que o placar usa;
> - `base_data_hora` registra como `data_hora` foi obtida (`processamento` ou `processamento-menos-N-min`);
> - `-Inicio`/`-Fim` (inclusivos) também filtram pela hora do processamento.
>
> Consequências no placar: **o atraso medido inclui a latência leitura → decisão**; uma leitura processada com atraso cai num minuto posterior; um ciclo acima de 1 min deixa minutos sem decisão e pode juntar duas decisões no mesmo minuto. Só use `-DefasagemMinutos` com uma defasagem **medida** (BACKLOG 6). A correção de fundo é a tarefa 5 do BACKLOG (gravar a hora da leitura).

| Coluna | Origem |
|---|---|
| `data_hora` | minuto de `DataDeteccao − DefasagemMinutos` (processamento) |
| `cliente`, `tag`, `valor` | `clienteId`, `tagName`, `valor` (`ValorRecebido`) |
| `decisao_final` | `ehAnomalia` (decisão operacional), 1/0 |
| `nota_final` | `score`, como veio da API. **Escala 0–5 (nota ÷ 20)**, ver o aviso abaixo |
| `erro` | sempre vazio (a tabela só tem decisões concluídas) |
| `data_processamento` | `dataDeteccao`, texto original |
| `base_data_hora`, `id`, `tipo_tag`, `criticidade`, `classificacao_risco` | método da hora; campos de `AnomaliaDetectada` |
| `nota_0_100` | `score × 20`. **Escala 0–100**, a mesma do `nota_final` do replay (seção 5) e do limiar 60 |

> **Atenção: a coluna `nota_final` NÃO tem a mesma escala nos dois arquivos (P30).**
>
> | Arquivo | `nota_final` | Nota 0–100 |
> |---|---|---|
> | Saída do replay (seção 5) | nota do ensemble, **0–100** (`ScoreNormalizado`) | a própria `nota_final` |
> | Exportação da IA real (esta seção) | `AnomaliaDetectada.Score` = **nota ÷ 20, 0–5** | `nota_0_100` |
>
> Origem: `Services/AnomalyDetection/EnsembleDetectionService.cs`, `Score = scoreFinalNormalizado / 20.0`; o `PredictionService` grava `resultadoDetector.Score`. Exemplos: 3,0 gravado = nota 60 (limiar); 2,1 = nota 42. **Para comparar notas da IA real com o replay, use `nota_0_100`.** O placar não é afetado: usa só `decisao_final`. O valor gravado e o contrato de `GET /api/anomalias` não mudaram.

O endpoint não expõe as notas por detector, o baseline nem os campos de auditoria do runtime (`LegacyEhAnomalia` etc.); para isso seria preciso outro endpoint (os diagnósticos do Intelligence Lab, que exigem chave).

## 2. Rodar o replay

```powershell
dotnet run --project tools/Cp300OfflineReplay -- `
    --entrada .\dados\cp300.csv --saida .\dados\replay_preset3.csv `
    --treino-ate 2026-11-11T06:00:00 --fim 2026-11-11T13:30:00

# Treino por período escolhido (ex.: preset 5), replay depois:
dotnet run --project tools/Cp300OfflineReplay -- `
    --entrada .\dados\cp300.csv --saida .\dados\replay_preset3.csv `
    --treino-inicio 2026-11-10T06:00:00 --treino-fim 2026-11-10T11:30:00 `
    --inicio 2026-11-11T06:00:00 --fim 2026-11-11T13:30:00
```

| Opção | Efeito |
|---|---|
| `--treino-ate T` | Treina o perfil com `[T − HorasHistorico, T)` usando o `PerfilTagService` real, como em produção. O replay começa em T. |
| `--treino-inicio A --treino-fim B` | **Alternativa a `--treino-ate`** (não combinar os dois). Treina o perfil com `[A, B)`, também com o `PerfilTagService` real. Permite escolher um período limpo (por exemplo, o preset 5) em vez das 24 h anteriores. |
| `--inicio R` | Com `--treino-inicio/--treino-fim`: início do replay. Padrão: `--treino-fim`. Não pode ser anterior a `--treino-fim`. Com `--perfis`: obrigatório. |
| `--perfis <json>` | BACKLOG 27.1: **terceira alternativa ao treino** (não combina com `--treino-*`; exige `--inicio`). Os perfis do arquivo (formato Q3, seção 2.5) entram no `PerfisIa` em memória no lugar do treino; o resto do replay não muda. A trava de TAG73 do treino não se aplica. **Sem a opção, a saída é a anterior, byte a byte.** |
| `--permitir-falha-no-treino` | Força a execução quando a trava de TAG73 encontra falha rotulada (seção 2.1). Sai um aviso no log. |
| `--fim` | Fim do replay, inclusivo. Padrão: última leitura do CSV. |
| `--tags` | Lista separada por vírgula. Padrão: todas do CSV, menos TAG60–TAG81. Rótulos são sempre recusados. |
| `--cliente` | Necessário se o CSV não tiver `ClienteId` ou tiver mais de um. |
| `--appsettings` | Padrão: `appsettings.json` da pasta atual. Fornece pesos, limiares e `Bridge:HorasHistorico`. |
| `--horas-historico N` | Substitui `Bridge:HorasHistorico`, tanto no treino quanto na detecção. |
| `--historico-inclui-atual` | Inclui a própria leitura t no histórico servido a ela. Padrão: não inclui. |
| `--historico-periodo-fim-exclusivo` | A consulta por período (`BuscarHistoricoPorPeriodo`: regime, relações e demais usos) passa a servir `[inicio, fim)`, como o `GET /historico?inicio&fim` do Bridge real (confirmado em 02/12/2026; BACKLOG 41). Padrão: `[inicio, fim]`, o comportamento anterior. Não muda a consulta por horas. Ligada, o log ganha uma linha "Historico por periodo: fim exclusivo". |
| `--historico-periodo-inclui-fim` | Liga `Bridge:HistoricoPeriodoIncluiFim` (correção na fonte, BACKLOG 41.B) na fonte do replay, com a mesma função do `BridgeHistoricoService`: a consulta por período pede `fim + 1 min` e descarta o que passar de `fim`. Com `--historico-periodo-fim-exclusivo`, o período volta a ser `[inicio, fim]` para todos os chamadores (regime, relações, balanço). Padrão: desligada (fonte como antes). Ligada, o log ganha uma linha "Bridge:HistoricoPeriodoIncluiFim ligada". |
| `--contadores-relacao-balanco` | No fim do log, uma linha `RELACAO ENTRE TAGS: RESUMO` / `BALANCO DE MASSA: RESUMO` por tag com a regra: avaliadas, não avaliáveis, última avaliada, última não avaliável e último motivo (os mesmos contadores em memória da API, BACKLOG 41.B). Padrão: desligada (log como antes). |
| `--regime-inclui-minuto-leitura` | Liga `AnomalyDetection:RegimeOperacional:IncluirMinutoDaLeitura` (correção A da tarefa 41) no provider de regime: as consultas do regime pedem até o minuto da leitura + 1 min e descartam o que passar dele. Com `--historico-periodo-fim-exclusivo`, o regime volta a ver o minuto da leitura, como no modo padrão. Padrão: desligada (provider como antes). Ligada, o log ganha uma linha "IncluirMinutoDaLeitura ligada". |
| `--historico-causal` | Liga a chave `AnomalyDetection:HistoricoCausal` (P31) nas duas preparações, com a tolerância padrão de 30 min: só os pontos anteriores à leitura entram na detecção. Sem `--historico-inclui-atual`, o CSV já serve só esses pontos; o recorte não remove nada e a saída é idêntica. Com `--historico-inclui-atual`, o recorte tira o ponto t, e a entrada dos detectores volta a ser a do padrão (não verificado byte a byte). |
| `--regime TAGx=TAGy` | Baseline por regime: TAGy (tag de estado) vira a `TagRegime` de TAGx. Pode ser repetida, ou receber pares separados por vírgula. Cria a linha em `TagsRegimesOperacionaisIa` (SQLite em memória) com os padrões do modelo: lag 0, tolerância de 2 min, `ToleranciaEstado` 0,001 e mínimo de 30 amostras. **Recusa TAG60–TAG81** (rótulos), uma tag como regime de si mesma, TAGx fora das tags reproduzidas e TAGy ausente do CSV. TAGy precisa estar no CSV, mas não precisa ser reproduzida. |
| `--regime-combinado` | RC-10 (`Docs/PLANO_REGIME_COMBINADO.md` §6): liga `AnomalyDetection:RegimeCombinado:Habilitado` no provider do replay, com TAG60–TAG81 na lista de tags proibidas do cliente (defesa extra). Só com ela `--regime` aceita vários componentes e `--regime-mapa` é aceito; a saída ganha a coluna `chave_regime` e o log, a cobertura por chave (seção 2.3). **Sem a opção, `+` e `--regime-mapa` são recusados (código 2) e a saída é a anterior, byte a byte.** |
| `--regime TAGx=TAGa+TAGb+TAGc` | Só com `--regime-combinado`. Regime combinado com N componentes, na ordem da tupla (ex.: `TAG27=TAG42+TAG43+TAG46`). O componente 1 vai para a linha de `TagsRegimesOperacionaisIa` (com o mapa em `MapaEstados`) e os demais para `TagsRegimesComponentesIa` (`Ordem` 2..N, `ToleranciaEstado` 0,001), como na configuração alvo de §6.2. Lag e tolerância de alinhamento da linha principal valem para todos. **Recusa TAG60–TAG81 em qualquer componente**, componente ausente do CSV, componente repetido e a própria TAGx como componente. Um regime de 1 componente segue o caminho atual do runtime (o mapa dele é ignorado, com aviso). |
| `--regime-mapa "TAGa=2:2;*:0"` | Só com `--regime-combinado`. Mapa de estados da tag de regime TAGa (sintaxe de `OperationalRegimeStateMap`), aplicado a ela em todas as configurações. Repetível, um mapa por opção. Recusa sintaxe inválida, mapa repetido e tag que não é componente de nenhum `--regime`. |
| `--detector-congelado` | BACKLOG 33.C (passo 2): registra o `ValorCongeladoDetector` no ensemble de produção e no de detalhamento, com `AnomalyDetection:ValorCongelado` ligada só para o cliente do CSV e os parâmetros padrão (10 pontos, 10 min, 30 pontos antes, taxa 0,60, repouso 10 min). É **evidência independente**: fica fora da média (`participou = 0`, contribuição 0) e, quando confirma, a decisão vira anomalia por "OU" com nota final = máximo entre a média e 100. Cada leitura ganha uma 7ª linha (`Valor congelado`) e o log, uma linha `Detector de valor congelado: ligado`. A conferência (`conferencia`) compara a soma das contribuições com a média ponderada (`scoreMediaPonderada`) quando há evidência independente. **Sem a opção, a saída é a anterior, byte a byte.** |
| `--detector-estado` | BACKLOG 43 (A3): registra o `EstadoEquipamentoDetector` nos dois ensembles (depois do valor congelado), com `AnomalyDetection:EstadoEquipamento` ligada só para o cliente do CSV. Os estados anômalos de cada tag vêm do arquivo de `--regras` (seção `estadoEquipamento`); sem a linha da tag, o detector sai "não aplicável" (`NoRegisteredRule`). Evidência independente, como o valor congelado: fora da média e "OU" na decisão. Cada leitura ganha uma linha `Estado do equipamento` e o log, `Detector de estado do equipamento: ligado`. **Sem a opção, a saída é a anterior, byte a byte.** |
| `--detector-faixa` | BACKLOG 43 (A4): registra o `FaixaValidaDetector` nos dois ensembles (depois do estado), com `AnomalyDetection:FaixaValida` ligada só para o cliente do CSV e a retenção padrão da chave (0 min, decisão 4). A escala de cada tag vem do arquivo de `--regras` (seção `faixaValida`: `minimo`, `maximo`, `minimoIndicaFalha`, `maximoIndicaFalha`, `tolerancia`, `retencaoMinutos`). Leitura fora da escala é sempre falha; no limite (com a tolerância), só com a flag daquele lado. Sem a linha da tag, o detector sai "não aplicável" (`NoRegisteredRule`). Evidência independente: fora da média e "OU" na decisão. Cada leitura ganha uma linha `Faixa válida` e o log, `Detector de faixa valida: ligado`. **Sem a opção, a saída é a anterior, byte a byte.** |
| `--detector-contador-vida` | BACKLOG 43 (A2): registra o `ContadorVidaDetector` nos dois ensembles (depois da faixa), com `AnomalyDetection:ContadorVida` ligada só para o cliente do CSV e os padrões da chave (tolerância 10 %, janela 3 min). O contador de cada tag vem do arquivo de `--regras` (seção `contadorVida`: `avancoEsperadoPorMinuto`, `valorMaximo`, `toleranciaPercentual`, `janelaMinutos`). Avanço médio = soma dos passos desde a última leitura com `DataHora <= agora − janela`, dividida pelos minutos decorridos; com `valorMaximo`, cada passo é contado módulo `valorMaximo + 1` (a volta a 0 não é recuo). Confirma quando o avanço médio **e** o avanço do último intervalo (leitura anterior → atual) ficam abaixo de `avanço × (1 − tolerância/100)`; a segunda condição desliga o alarme no mesmo minuto em que a comunicação volta. Lacuna em que o contador poderia dar uma volta inteira ⇒ "não aplicável" (`NoContiguousHistory`); histórico mais curto que a janela ⇒ `InsufficientHistory`; sem a linha da tag ⇒ `NoRegisteredRule`. Evidência independente: fora da média e "OU" na decisão. Cada leitura ganha uma linha `Contador de vida` e o log, `Detector de contador de vida: ligado`. **Sem a opção, a saída é a anterior, byte a byte.** |
| `--tipo-representacao TAGx=tipo` | BACKLOG 43: grava `TagContextoIa.TipoRepresentacao` da tag no banco em memória, como o cadastro do cliente (ex.: `TAG42=digital`). Produção e detalhamento leem o tipo dali: com `digital`/`contador` a tag sai `Discrete`/`Counter` com confiança 0,99 e os 6 detectores da média ficam bloqueados nela; só um detector de regra cadastrada para a tag é liberado. Repetível; recusa rótulos TAG60–TAG81 e tag repetida; tag fora do replay vai para o log. **Sem a opção, nenhum `TagContextoIa` e a saída é a anterior, byte a byte.** |
| `--verbose` | Mostra os `Console.WriteLine` do runtime. Por padrão ficam ocultos. |

Código de saída: 0 = ok; 1 = erro, divergência na conferência ou treino recusado pela trava de TAG73; 2 = uso incorreto (inclusive combinação inválida de opções de treino).

### 2.1 Trava de TAG73 (falha rotulada no treino)

A TAG73 é o gabarito do simulador (1 = alguma falha ativa). Ela **nunca** é entrada da IA, mas a ferramenta a usa para não treinar sobre falha:

| Onde verifica | Intervalo | Se houver TAG73 = 1 |
|---|---|---|
| Treino (os dois modos) | `[início, fim)` do treino | Recusa (`Treino recusado: N min com TAG73 = 1 ...`), salvo com `--permitir-falha-no-treino` |
| Baseline por regime (só com `--regime`) | Parte anterior ao replay das janelas móveis: `[R − HorasHistorico, R)`, onde R é o início do replay | Idem |
| Dentro do replay | `[R, fim]` | **Não bloqueia**: é o cenário em teste. O log informa quantos minutos vão entrar nas janelas móveis das leituras seguintes |

- Se o CSV não tiver TAG73 (por exemplo, dados de planta real), a trava avisa `TAG73 ausente no CSV, nao verificada` e segue.
- A trava também vale com `--treino-ate`. Um replay antigo cujo treino continha falha (por exemplo, o preset 6 com treino até 15:06, que inclui a obstrução do preset 1) agora precisa de `--permitir-falha-no-treino` para reproduzir o mesmo resultado.

### 2.2 Baseline por regime e período de treino

O `--regime` **mantém o comportamento de produção**: a cada leitura t, o `OperationalRegimeBaselineProvider` recalcula o baseline sobre o histórico móvel `[t − HorasHistorico, t)`. Ele **não** usa o período de treino: o provider recebe o histórico pronto de `PrepararAsync` e não aceita outra janela sem mudar o runtime (ver `Docs/PROPOSTA_BASELINE_ESTAVEL.md`). O perfil treinado só é usado quando o regime não se aplica (fallback global).

### 2.3 Relatório no início da execução

```
Treino (periodo escolhido): [2026-11-10T15:06:00..., 2026-11-11T15:06:00...) | Replay: [...]
Trava TAG73 (treino): 0 min com TAG73 = 1 em [...)
Regime: baseline movel de 24 h (producao), independente do periodo de treino. Primeira janela [...), ultima [...); dados anteriores ao replay usados: [...)
Trava TAG73 (janela movel do regime (antes do replay)): ...
Perfil TAG22: pontos_treino=1434 media=... desvio=... deadband=... usados=... outliers=...
Regime TAG28 <- TAG43, pontos por estado no treino: 0=... 2=... 3=...
Regime TAG28 <- TAG43, pontos por estado na primeira janela movel: ...
```

Com `--regime-combinado`, aparecem também (só para regimes com 2 ou mais componentes):

```
Regime combinado: ligado (AnomalyDetection:RegimeCombinado:Habilitado = true no replay; ...)
Regime: TAG29 <- TAG42+TAG43+TAG46 | mapas: TAG42=2:2;*:0 TAG43=2:2;*:0 TAG46=380:380;*:450
Regime TAG29 <- TAG42+TAG43+TAG46, pontos por chave no treino: TAG42=0|TAG43=2|TAG46=380 (20), ... | fora do mapa: nenhum
Regime TAG29 <- TAG42+TAG43+TAG46, pontos por chave na primeira janela movel: ... | fora do mapa: TAG46=400 (12)
```

- A chave tem o formato de `OperationalRegimeKey` (valores **mapeados**). `fora do mapa` lista, por componente com mapa, os valores que não casaram com nenhuma entrada nem com `*` (passam sem mudança; decisão de §6.2). `sem_estado` = algum componente sem leitura nos 2 min anteriores.
- Mesmo alinhamento simplificado da contagem por estado. Para componente sem mapa, a chave usa o valor lido, mas o resolver compara com `ToleranciaEstado` (não exato).

- `pontos_treino` = pontos da tag no período de treino, **antes** da limpeza IQR (`usados` e `outliers` são depois).
- A contagem por estado usa um alinhamento simplificado: o último estado até 2 min antes, com lag 0 (os padrões do modelo). A seleção real é feita pelo `OperationalRegimeHistoryResolver`; a contagem serve para ver se o período cobre os regimes.
- O resumo da API (`Cp300ReplaySummary`) traz os mesmos dados: `TreinoInicio`, `TreinoFim`, `InicioReplay`, `PontosTreino`, `MinutosFalhaNoTreino` e `MinutosFalhaNaJanelaDoRegime`.

### 2.4 Regressão byte a byte (`Compare-Replay.ps1`, RC-2)

```powershell
.\tools\Cp300OfflineReplay\Compare-Replay.ps1 -Gerar   # uma vez: referência em dados\rc2_referencia\
.\tools\Cp300OfflineReplay\Compare-Replay.ps1          # depois de cada mudança: 0 diferenças = código 0
```

- `-Gerar` roda `sem` e `rec` de preset 1, madrugada e preset 6 (`Docs/PLANO_REGIME_COMBINADO.md` §5.2) e grava o manifesto (comandos e SHA-256 da entrada, do `appsettings.json` e de cada `.csv`). Recusa sobrescrever sem `-Sobrescrever`.
- O modo padrão roda os comandos do manifesto em `dados\rc2_rodadas\<data_hora>` e compara cada `.csv` por SHA-256 e cada `.log` linha a linha, ignorando só a linha `Saida:` (caminho). Para se a entrada mudou; avisa se o `appsettings.json` mudou.
- Opções: `-Somente preset6_rec`, `-Pasta`, `-SemBuild`, `-Configuracao` (padrão `Debug`, a mesma da etapa 0).
- `-HistoricoCausal` (P31, só na comparação): acrescenta `--historico-causal` a cada execução e compara com a **mesma** referência. Esperado: 0 diferenças. O `-Gerar` recusa a opção.
- Teste golden sem dados industriais: `Cp300OfflineReplayTests.Golden_BombasComRegime_SaidaIdenticaAReferencia`, referência em `IAApi.Tests/Cp300Replay/Golden/`. Roda com a chave desligada e ligada, contra a mesma referência. Regravar de propósito com `IAAPI_ATUALIZAR_GOLDEN=1` (só a partir da execução sem a chave).
- RC-10: `Golden_BombasComRegimeCombinado_SaidaIdenticaAReferencia` (`--regime-combinado`, `TAG29=TAG42+TAG43+TAG46`, `TAG30=TAG43+TAG42`, mapas de §6.2), referência `replay_bombas_regime_combinado.csv`. O `Compare-Replay.ps1` não usa `--regime-combinado`: ele prova que a saída sem a opção não mudou.

### 2.5 Perfis de arquivo (`--perfis`) e candidatos (`simular-perfis`) — BACKLOG 27.1

```powershell
# Candidatos: PerfilTagService.SimularPerfilPorPeriodo de produção sobre o CSV
dotnet run --project tools/Cp300OfflineReplay -- simular-perfis `
    --entrada .\dados\cp300_09a13nov.csv --cliente PK2 --tags TAG22,TAG23 `
    --inicio 2026-11-12T15:00 --fim 2026-11-13T15:00 `
    --saida .\dados\27_2\cand.json --perfis-atuais .\dados\27_2\q3_PerfisIa_PK2.json

# Replay com perfis fixos (os do banco ou os candidatos)
dotnet run --project tools/Cp300OfflineReplay -- `
    --entrada .\dados\cp300_09a13nov.csv --saida .\dados\27_2\r.csv --cliente PK2 --tags TAG22,TAG23 `
    --perfis .\dados\27_2\cand.json --inicio 2026-11-13T15:00 --fim 2026-11-13T22:59
```

- **Formato (Q3, o de `tools/D3c/d3c_ler_copia.py`):** `{ "origem", "tabela": "PerfisIa", "clienteId", "colunas", "linhas": [ { coluna: valor } ] }`.
  - `TagName` como no banco (`PK2.TAG22`) ou curto (`TAG22`): o prefixo `<cliente>.` é retirado sem diferenciar maiúsculas.
  - Obrigatórios: `TagName` e os 4 campos da detecção (`Media`, `DesvioPadrao`, `VariacaoMinimaRelevante`, `ConfiancaDeadband`), finitos. As outras colunas de `PerfisIa` são carregadas se vierem; datas como texto (`yyyy-MM-dd HH:mm:ss[.fffffff]`), `bool` como `true/false` ou `0/1`; `Id` é ignorado.
  - Cliente: `clienteId` na raiz e/ou `ClienteId` em cada linha; todos iguais ao do CSV.
- **Recusas de `--perfis` (código 2, nada gravado):** arquivo ausente ou JSON inválido; `tabela` diferente de `PerfisIa`; `linhas` vazia; cliente diferente do CSV; tag repetida; rótulo TAG60–TAG81; campo da detecção ausente ou não numérico; coluna desconhecida; tag de `--tags` sem perfil no arquivo; combinação com `--treino-*`; falta de `--inicio`.
- **`--perfis` repetido (BACKLOG 43):** une os arquivos, na ordem (por exemplo, os perfis do banco mais candidatos de tags novas). Uma tag em mais de um arquivo é recusada (código 2). O log e o resumo trazem os caminhos e os SHA-256 separados por ` + `. Com um arquivo só, nada muda.
- **Sem `--tags`:** só as tags do CSV que têm perfil; as outras saem como `Ignorada: TAGnn: sem perfil em --perfis`. Tags do arquivo fora do CSV aparecem no log (`esta no arquivo e fica fora do replay`).
- **Log:** `Perfis (--perfis): <arquivo> | SHA-256 ... | N perfis no arquivo; treino nao executado` e uma linha `Perfil TAGnn: (arquivo) media=... desvio=... deadband=... confianca=...` por tag. O resumo traz `PerfisArquivo` e `PerfisSha256`; `PontosTreino` fica vazio e `MinutosFalhaNoTreino`, nulo.
- **`simular-perfis`:** chama o `SimularPerfilPorPeriodo` sem mudança, com o histórico do CSV em `[inicio, fim)`, `agora` = fim e os limites padrão de `TreinoPerfil` (os da API). Aplica a trava de TAG73 no período (recusa, código 1). Com `--perfis-atuais`, carrega o perfil atual antes, e os avisos saem contra ele (`mudanca_grande`).
  - Saída: o JSON no formato Q3 (sem `Id`, `TagName` como no banco, `DataTreinamento` = fim, sem `simulacaoId`) e `<nome>.avisos.md` ao lado (pontos, atual → candidato, bloqueios, avisos e informações).
  - Tag com bloqueio fica fora do JSON e vai para o relatório; código 1. Sem bloqueio, código 0.
  - **Limitação offline:** o banco em memória não tem anomalias nem regime cadastrados; `anomalias_no_periodo` e `regime_ativo` não são avaliados.
- **Equivalência:** `simular-perfis` num período e `--perfis` com o JSON gerado dão a **mesma saída, byte a byte,** que `--treino-inicio/--treino-fim` no mesmo período (teste `Perfis_DoSimularPerfis_SaidaIgualAoTreinoPorPeriodo_ByteAByte`).

### 2.6 Cadastro dos regimes no banco (`cadastrar-regimes`) — RC-12

**Carga única** dos regimes do PK2 iguais à `combr` (decisão D1 da RC-12, 18/11/2026). Depois, a API de regime (tarefa 37, D5) passa a editar as mesmas linhas. É a **única** parte desta ferramenta que abre um banco em arquivo; o roteiro é o `Docs/ROTEIRO_RC12.md` (IAApi parada, cópia de segurança antes).

```powershell
# Simulação (padrão): abre o banco SÓ PARA LEITURA e mostra o que gravaria
dotnet run --project tools/Cp300OfflineReplay -- cadastrar-regimes --db <copia>\ia_config.db --cliente PK2 `
    --regime TAG27=TAG42+TAG43+TAG46 --regime TAG29=TAG42+TAG43+TAG46 --regime TAG31=TAG42+TAG43+TAG46 `
    --regime TAG28=TAG43+TAG42+TAG46 --regime TAG30=TAG43+TAG42+TAG46 --regime TAG32=TAG43+TAG42+TAG46 `
    --regime TAG26=TAG45 --regime TAG24=TAG46 `
    --regime-mapa "TAG42=2:2;*:0" --regime-mapa "TAG43=2:2;*:0" --regime-mapa "TAG46=380:380;*:450"
# Acrescente --gravar para gravar. Outras ações (sem --regime): --listar, --desativar [--gravar], --remover [--gravar]
```

- **Mesmas linhas do replay:** a montagem é a do banco em memória do replay com `--regime-combinado` (`Cp300Replay.MontarConfiguracoesRegime`), com os padrões do modelo (`Ativo = 1`, lag 0, tolerância de alinhamento 2 min, `ToleranciaEstado` 0,001, mínimo 30). A única diferença: num regime de **1 componente** (TAG24, TAG26) o mapa **não é gravado**, porque o runtime o ignora nesse caminho (`OperationalRegimeHistoryResolver` só lê `MapaEstados` com componentes); o replay grava e avisa.
- **Validação:** as regras do `--regime-combinado` (rótulo TAG60–TAG81 em qualquer posição, componente repetido, tag de regime de si mesma, mapa de tag que não é componente, sintaxe do mapa). A tag analisada tem de estar em `TagsIaConfig` do cliente; a grafia gravada é a do banco (o provider compara exato).
- **Recusas (nada gravado):** banco inexistente (nunca cria), banco sem `__EFMigrationsHistory` ou sem a migration RC-5, cliente sem tags em `TagsIaConfig`, cliente que **já tem** alguma configuração de regime (sem diferenciar caixa; carga única: `--remover` antes).
- **Gravação:** uma transação; as linhas são lidas de volta **antes do commit** e comparadas com o planejado (diferença ⇒ desfaz). Só toca nas linhas do cliente informado.
- **Rollback:** `--desativar --gravar` (`Ativo = 0`, mantém as linhas) ou `--remover --gravar` (apaga componentes e configurações). **Desligar a chave `RegimeCombinado` não é rollback** com as linhas ativas: as bombas passariam a usar só o componente 1, sem mapa, e TAG24/TAG26 continuariam com regime (teste `Provider_ChaveDesligada_ComAsLinhasAtivas_AplicaSoOComponente1`).
- **Simulação e WAL:** abrir um banco em modo WAL só para leitura pode criar um `-wal` vazio ao lado; o `.db` não muda. Por isso o roteiro simula numa **cópia**.
- Códigos: 0 = ok (simulação ou gravado); 1 = recusa ou falha; 2 = uso incorreto.
- Testes: `IAApi.Tests/Cp300Replay/Cp300CadastroRegimesTests.cs` (SQLite temporário com a cadeia de migrations; inclui o provider real lendo as linhas gravadas).

### 2.7 Cadastro das regras por tag (`cadastrar-regras`) — BACKLOG 43, G0

Carga das regras por tag de **qualquer cliente** a partir de um JSON: contador de vida, estado do equipamento, faixa válida e ajuste por tag do valor congelado (tabelas `TagsContadoresVidaIa`, `TagsEstadosEquipamentoIa`, `TagsFaixasValidasIa` e `TagsValoresCongeladosIa`, migration `T43_AddRegrasTag`). Nenhum nome de tag, estado ou limite fica no código: tudo vem do arquivo. Mesmas regras de segurança do `cadastrar-regimes` (infraestrutura comum em `CadastroBanco.cs`). **Nada lê estas tabelas na detecção até a parte 2 da G0.**

```powershell
# Simulação (padrão): abre o banco SÓ PARA LEITURA e mostra o que gravaria
dotnet run --project tools/Cp300OfflineReplay -- cadastrar-regras --db <copia>\ia_config.db --cliente <id> --arquivo regras_<id>.json
# Acrescente --gravar para gravar. Outras ações (sem --arquivo): --listar, --desativar [--gravar], --remover [--gravar]
# Tags proibidas: --appsettings <arquivo> (repetível, em camadas); sem a opção, appsettings.json + appsettings.Development.json
```

**Cadastro do PK2 (versionado):** `config/regras/regras_PK2.json`, com a origem de cada seção e o que está "a confirmar no CLP" em `config/regras/README.md`. É o arquivo do `--regras` nas medições das tarefas 43 a 45 (cópia byte a byte de `dados/27_2/estado/regras_PK2.json` até a T45.5, que acrescentou `rotulosEstados` só ao versionado; a cópia fica onde estava porque os registros das medições antigas apontam para ela). Ele tem a seção `relacoesTags`, então o `cadastrar-regras` o recusa inteiro (abaixo); para cadastrar num banco, use uma cópia sem essa seção.

Formato do arquivo (comentários e vírgula final aceitos; campo desconhecido é recusado; `ativo` e `observacao` opcionais em qualquer entrada):

```json
{
  "cliente": "<id>",
  "contadorVida":      [ { "tag": "...", "avancoEsperadoPorMinuto": 60, "valorMaximo": 59999 } ],
  "estadoEquipamento": [ { "tag": "...", "equipamento": "<EquipamentoIa.Nome>", "estadosAnomalos": "4=Falha;5=Manutenção",
                           "rotulosEstados": "0=Parada;2=Operando;4=Falha;5=Manutenção" } ],
  "faixaValida":       [ { "tag": "...", "minimo": 0, "maximo": 1000, "minimoIndicaFalha": true, "observacao": "a confirmar" } ],
  "valorCongelado":    [ { "tag": "...", "minimoMinutos": 15 } ],
  "somenteEvidenciaIndependente": [ { "tag": "..." } ],
  "balancoMassa":      [ { "tag": "<nível>", "fluxos": "<entrada>=+1;<saída>=-1", "coeficiente": 0.03333,
                           "toleranciaDeficit": 2.95, "saltoMaximoPorMinuto": 30.7, "observacao": "origem dos valores" } ]
}
```

- **`rotulosEstados` (T45.5, opcional, em `estadoEquipamento`):** rótulos de **todos** os valores do estado (`valor=rótulo;…`, mesma sintaxe de `estadosAnomalos`), para a tela mostrar "equipamento = rótulo" (rotas `api/relacoes-tags/{clienteId}/tags-estado` e `…/estados`). Coluna `TagsEstadosEquipamentoIa.RotulosEstados` (migration `T45_5_RotulosEstados`, exigida pelo subcomando); vazio = nulo; gravado na forma canônica. Recusado: sintaxe inválida, valor repetido, tolerância que casa dois valores e o mesmo valor com rótulo diferente do de `estadosAnomalos`. `estadosAnomalos` não muda e continua sendo a única coisa que o detector lê. `--listar` mostra `Rotulos=…` quando houver. Testes: `RotulosEstadosTests`, `RotulosEstadosMigrationTests` e `CadastroRegrasTagTests` (`Rotulos_*`).
- **`balancoMassa` (BACKLOG 44, etapa 44.1):** balanço de massa de um reservatório (tabela `TagsBalancosMassaIa`, migration `T44_BalancoMassa`, exigida pelo subcomando). A `tag` é o nível (tem de estar em `TagsIaConfig`); `fluxos` lista as vazões como `tag=fator` (+ entrada, − saída; o módulo converte a unidade; gravado na forma canônica). Obrigatórios: `fluxos`, `coeficiente` (> 0, unidades de nível por unidade de vazão × minuto) e `toleranciaDeficit` (> 0, unidades de nível/min). Opcionais: `vies` (0), `saltoMaximoPorMinuto` (vazio = sem a regra; tem de ser maior que a tolerância), `janelaMinutos` e `persistenciaMinutos` (vazios = padrão da chave), `nivelMinimoAplicavel`/`nivelMaximoAplicavel` (vazios = sem limite) e `equipamento` (nome do `EquipamentoIa`, para a mensagem). As **vazões não precisam estar em `TagsIaConfig`** (só são lidas no histórico); grafia como no `cadastrar-regimes`: a de `TagsIaConfig` se estiver lá, senão `<cliente>.` quando o nível ganhou o prefixo e a vazão não tem `.`, senão como veio. A lista de tags proibidas vale para o nível e para cada vazão (no arquivo e pelo nome gravado). `--listar` mostra `balanco-massa`; `--desativar` e `--remover` incluem a tabela. Testes: `BalancoMassaMigrationTests`, `BalancoMassaValidacaoTests` e `CadastroRegrasTagTests` (`Balanco_*`).
- **No replay (`--regras` + `--detector-balanco`, BACKLOG 44.2):** o balanço entra no banco em memória quando o nível está no replay; as vazões **não precisam estar em `--tags`**: vêm do histórico do CSV (`BuscarHistoricoPorPeriodo`, de `agora − (janela + persistência + 1)` min até `agora`, nunca depois da leitura). `--detector-balanco` liga `AnomalyDetection:BalancoMassa` só para o cliente do CSV (janela padrão 10 min, persistência padrão 3) e registra o `BalancoMassaDetector` depois do contador, nos dois ensembles. A linha `Regras (--regras)` ganha `, balanco de massa N (nivel: fluxos)` só quando N > 0. Sem a opção, a saída é igual byte a byte (`Balanco_RegrasSemAChave_SaidaIgualAoReplaySemRegras`). Vazão que é rótulo TAG60–TAG81 é recusada. Testes: `BalancoMassaDetectorTests`, `BalancoMassaLeituraTests`, `Cp300OfflineReplayBalancoTests`.

- **`relacoesTags` (BACKLOG 45, etapa 45.1): só para o replay; o `cadastrar-regras` recusa o arquivo que tem a seção** (código 2, nada feito; decisão 3 da responsável: as relações são criadas e versionadas pela API, `api/relacoes-tags`). Formato: `{ "tag": "<prevista>", "nome": "<único por tag>", "entradas": "<a>=1.5;<b>=-0.2", "intercepto": 3, "sigma1Minuto": 2, "toleranciaDesvio": 12, "multiplicador": 6, "condicaoEstado": "<estado>=2;<outro>=0" }`. Obrigatórios: `nome`, `entradas` (coeficiente finito e ≠ 0), `intercepto`, `sigma1Minuto`, `toleranciaDesvio` e `multiplicador` (os três > 0). Opcionais: `condicaoEstado` (vazia = qualquer estado; valor 0 permitido), `janelaMinutos`, `persistenciaMinutos`, `periodoInicio`/`periodoFim`, `pontos`, `r2`, `equipamento`. A mesma tag pode ter várias linhas com nomes diferentes (uma por condição de estado); tag + nome repetidos são recusados. A prevista não pode ser entrada nem fazer parte da condição; uma tag não pode estar na condição e nas entradas. Lista de tags proibidas na prevista, nas entradas e na condição. Entradas e condição gravadas na forma canônica. Tabelas `TagsRelacoesIa` e `TagsRelacoesVersoesIa` (migration `T45_RelacaoTags`). O replay lê, valida e (45.2) grava a seção no banco em memória (abaixo). Testes: `RelacaoTagsMigrationTests`, `RelacaoTagsValidacaoTests`, `ListaTagNumeroTests` e `CadastroRegrasTagTests` (`Relacao_*`).
  - **BACKLOG 46 (T46.1):**
    - **Expoente opcional por entrada:** `"entradas": "<corrente>^2=0.0088;<b>=1"`, expoente de 0,5 a 3. Forma canônica sem `^1`. A mesma tag com expoentes diferentes é aceita (polinômio); a mesma tag com o mesmo expoente é recusada. O previsto usa `coeficiente × entrada^p`. Valor negativo com expoente não inteiro deixa a relação não aplicável naquele trecho.
    - **Opcionais novos:** `tauMinutos` (1 a 2000; vazio = relação estática), `sentidoDescontinuidade` (`queda`, `subida` ou `ambos`, gravado em minúsculas; exige `tauMinutos`) e `multiplicadorDescontinuidade` (> 0; exige o sentido). Migration `T46_RelacaoDinamica` (só colunas nulas, sem CHECK; validação no código).
    - ~~Até a T46.2, o replay recusa relação com `tauMinutos` ou `sentidoDescontinuidade`.~~ **T46.2: o replay aceita e o detector avalia a relação dinâmica com `--detector-relacao`:**
      - o previsto começa no real 5 τ antes das janelas (limite de 1440 min, chave `AquecimentoTaus`/`AquecimentoMaximoMinutos`), sem memória entre minutos avaliados, e anda 1/τ até o equilíbrio;
      - minuto sem alguma tag ou fora da condição faz o previsto recomeçar no real;
      - descontinuidade no sentido cadastrado (passo de 1 min além de multiplicador × `sigma1Minuto`; padrão 8) faz o previsto recomeçar no real e deixa a relação não aplicável por 10 min (`BloqueioDescontinuidadeMinutos`), com a mensagem própria;
      - desvio, tolerância, persistência e último minuto iguais aos da relação estática.
      - Reprodução da conferência em Python: `dados/27_2/t46_2/` (`rodar_t46_2.py`, `comparar.py`, `regras_teste_T46_2.json`).
    - Testes: `RelacaoDinamicaCadastroTests`, `RelacaoDinamicaMigrationTests`, `RelacaoDinamicaDetectorTests`, `RelacaoTagsDetectorTests` (`Expoente*`) e `Cp300OfflineReplayTests` (`Relacao_Expoente1Explicito_*`, `Relacao_Dinamica_*`).
- **No replay (`--regras` + `--detector-relacao`, BACKLOG 45.2):** as relações cuja tag prevista está no replay entram **só no banco em memória** (com o equipamento pelo nome); as entradas e as tags da condição **não precisam estar em `--tags`**: vêm do histórico do CSV (`BuscarHistoricoPorPeriodo`, de `agora − (janela + persistência)` min até `agora`, nunca depois da leitura; cada tag uma vez). `--detector-relacao` liga `AnomalyDetection:RelacaoTags` só para o cliente do CSV (janela padrão 10 min, persistência padrão 3, tolerância da condição 0,001) e registra o `RelacaoTagsDetector` depois do balanço, nos dois ensembles. Confirma com |desvio médio| > tolerância em 3 janelas seguidas **e** (45.2b) o resíduo do minuto da leitura fora da mesma tolerância, no mesmo sentido: quando a relação volta ao normal, o alarme desliga no mesmo minuto (`RelacaoVoltaAoNormal_AlarmeDesligaNoMesmoMinuto`). A linha `Regras (--regras)` ganha `, relacao entre tags N (prevista [nome]: entradas se condição)` só quando N > 0; prevista fora do replay gera `Regras: <tag> esta no arquivo e fica fora do replay.`. Sem a opção, a saída é igual byte a byte (`Relacao_RegrasSemAChave_SaidaIgualAoReplaySemRegras`). Testes: `RelacaoTagsDetectorTests`, `RelacaoTagsLeituraTests`, `Cp300OfflineReplayRelacaoTests`.

- **`somenteEvidenciaIndependente` (BACKLOG 43, A5):** a tag é avaliada só pelos detectores de evidência independente (valor congelado, faixa válida, estado, contador de vida); os 6 da média ficam bloqueados (`BlockedByApplicabilityPolicy`). Grava `TagsIaConfig.SomenteEvidenciaIndependente` (migration `T43_A5_SomenteEvidenciaIndependente`, exigida pelo subcomando). A tag precisa de alguma regra ativa no mesmo arquivo; `"ativo": false` não liga; `--desativar` e `--remover` desligam a opção em todas as tags do cliente; a `observacao` não é gravada (o `TagsIaConfig` não tem a coluna). Na execução, só vale com alguma chave de regra ligada para o cliente; sem nenhuma, nada muda. O campo fica fora do JSON da API (`[JsonIgnore]`; contrato HTTP igual). No replay, a linha `Regras (--regras)` ganha `, so evidencia independente N (tags)` só quando N > 0. Testes: `SomenteEvidenciaIndependenteTests`, `SomenteEvidenciaLeituraTests`, `CadastroRegrasTagTests` (`SoEvidencia_*`) e `Cp300OfflineReplaySomenteEvidenciaTests`.

- **Opcionais por seção:** contador `toleranciaPercentual`, `janelaMinutos` (vazios = padrão da chave); estado `toleranciaEstado` (0,001); faixa `maximoIndicaFalha` (true), `tolerancia` (0), `retencaoMinutos` (vazio = padrão da chave); congelado `minimoPontos`, `minimoMinutos`, `toleranciaIgualdade`, `minutosRepouso`, `janelaAnteriorPontos`, `taxaMaximaPassosIguaisAntes` (vazio = padrão; `"ativo": false` desliga o detector na tag).
- **Validação** (`Services/AnomalyDetection/RegrasTag/`, reaproveitável pela API): só invariantes genéricos (avanço > 0, volta maior que o avanço, máximo > mínimo, tolerâncias menores que a metade da faixa ou da distância entre estados, limites do valor congelado iguais aos de `ValorCongeladoOptions`). Todos os erros aparecem de uma vez.
- **Tags proibidas:** a seção `AnomalyDetection:RegimeOperacional:TagsProibidasPorCliente` (a mesma da API, RC-7). Tag da lista é recusada no arquivo e de novo pelo nome gravado. Sem lista para o cliente, o subcomando avisa.
- **Recusas (nada gravado):** banco inexistente (nunca cria), banco sem a migration T43 ou sem a T43_A5, arquivo de outro cliente, tag fora de `TagsIaConfig` do cliente (cadastre a tag monitorada antes), equipamento inexistente no cliente ou com nome ambíguo (sem diferenciar caixa), dois nomes do arquivo que viram o mesmo nome gravado, cliente que **já tem** alguma regra (carga única: `--remover` antes).
- **Grafia das tags:** igual ao `cadastrar-regimes`: procura a tag como veio e, se não achar, como `<cliente>.<tag>`; grava a grafia de `TagsIaConfig`.
- **Gravação, rollback e códigos:** iguais aos do `cadastrar-regimes` (transação conferida antes do commit; `--desativar` mantém as linhas com `Ativo = 0`; `--remover` apaga as 4 tabelas do cliente; 0 = ok, 1 = recusa ou falha, 2 = uso incorreto).
- Testes: `IAApi.Tests/Cp300Replay/CadastroRegrasTagTests.cs`, `IAApi.Tests/Services/AnomalyDetection/RegrasTagValidacaoTests.cs` e `RegrasTagMigrationTests.cs`.
- **No replay (`--regras regras.json`, G0 parte 2):** o mesmo arquivo e a mesma montagem carregam as regras no banco em memória (os equipamentos citados são criados ali pelo nome). Regras de tags fora do replay ficam de fora, com a linha `Regras: <tag> esta no arquivo e fica fora do replay.`; rótulos TAG60–TAG81 são recusados. A detecção só lê as regras com a chave da regra ligada: o valor congelado (`--detector-congelado`, cujo detector passa a usar o ajuste por tag na A1.2) o estado do equipamento (`--detector-estado`, A3), a faixa válida (`--detector-faixa`, A4) e o contador de vida (`--detector-contador-vida`, A2). **Sem chave ligada, a saída é igual byte a byte** (testes `Regras_SemChaveLigada_SaidaIgualByteAByte_ELogMostraACarga` e `Contador_RegrasSemAChave_SaidaIgualAoReplaySemRegras`).

## 3. O que é igual à produção

- `PredictionService.Detectar` real, com `PredictionContextLoader`, preparação, ensemble, decisão, pós-decisão e gravação em `AnomaliaDetectada` (no SQLite em memória).
- 6 detectores na ordem da injeção de dependências. Pesos e limiares vêm do `appsettings.json`, validados por `AnomalyDetectionOptionsValidator`.
- Classificação real do tipo da tag: sem `TagContextoIa`, o tipo é vazio, como em produção quando não há contexto cadastrado.
- Histórico de detecção = últimas `HorasHistorico` horas antes da leitura, que é o equivalente a `GET /historico?horas=N` no instante da leitura.

## 4. O que não é reproduzido

- **Isolation Forest:** desligado. O PK2 não tem modelo no repositório.
- **Multivariado** (shadow e fusão): desligado.
- **Decisão runtime/canário:** desligada, então a decisão é a legada do ensemble. Isso vale para o PK2, que está fora do canário.
- **Baseline por regime:** só com `--regime`. Nesse caso usa o `OperationalRegimeBaselineProvider` real, nas duas instâncias da preparação. Sem a opção, a coluna `origem_baseline` sai sempre `Global`, como antes. Regime combinado só com `--regime-combinado` (chave ligada só no replay). Na API, o padrão do código continua `false`; desde a RC-12 o `appsettings.Development.json` liga a chave (e o `HistoricoCausal`) em Development.
- **Baseline por comportamento:** não instanciado. O banco do PK2 não foi inventariado (BACKLOG, tarefa 2).
- **Latência, ciclo de 60 s e processamento sequencial:** não reproduzidos. Cada leitura do CSV é avaliada no próprio minuto.
- **Contexto da tag** (`TipoRepresentacao`) do banco real: não usado. Com `--tipo-representacao`, só o tipo informado na linha de comando entra (BACKLOG 43).

## 5. Saída

Uma linha por leitura e detector (6 por leitura). Se a leitura falhar antes do ensemble, sai uma única linha com `erro`. Formato: vírgula, ponto decimal e booleanos como 1/0.

| Coluna | Origem |
|---|---|
| `detector`, `aplicavel`, `participou`, `motivo_nao_aplicavel`, `nota_detector`, `peso` | `DetalhesDetectores` do ensemble |
| `contribuicao` | `nota × peso / soma dos pesos aplicáveis`. Somadas, dão `nota_final`. |
| `nota_final`, `limiar`, `decisao_ensemble` | Resultado do ensemble |
| `decisao_final` | `AnomaliaResponse.EhAnomalia` do `PredictionService` |
| `tipo_tag`, `confianca_tipo`, `roteamento_por_tipo` | `TagBehaviorProfileResolver` sobre o mesmo `DetectorInput` |
| `deadband`, `origem_deadband`, `confianca_deadband` | `BaselineProtectionProfile.Build`: `profile`, `client`, `history-p95` ou `relative-floor` |
| `origem_baseline`, `media`, `desvio`, `pontos_historico` | `DetectorInput` e `BaselineEfetivo` da preparação |
| `entrada_invalida`, `motivo_entrada_invalida` | `DetectionInputValidator.Validate` |
| `erro` | Exceção do `PredictionService` ou do detalhamento. Exemplos: histórico com menos de 10 pontos, perfil não treinado. |
| `conferencia` | `ok`, ou `divergente:<itens>` |
| `valor_regime`, `motivo_baseline` | `BaselineEfetivo.RegimeValue` (vazio se o regime não foi aplicado) e `BaselineEfetivo.Reason` |
| `chave_regime` | **Só com `--regime-combinado`** (última coluna). `BaselineEfetivo.RegimeKey` (RC-9), ex.: `TAG42=2\|TAG43=0\|TAG46=450`. Vazia se o regime não foi aplicado ou tem 1 componente. `valor_regime` continua sendo a leitura do componente 1 |

**Como o detalhamento é obtido.** A resposta de produção não expõe tipo, origem do deadband nem motivo de entrada inválida. Por isso, para cada leitura, a ferramenta pede o mesmo `DetectorInput` ao `PredictionDetectionPreparationService` real e roda nele uma **segunda instância** do mesmo `EnsembleDetectionService`. A coluna `conferencia` compara a decisão e a nota dessa execução com as do `PredictionService` e confere se as contribuições somam a nota final.

O gabarito não entra na saída do replay; a comparação com ele é feita pelo subcomando `placar` (seção 6). Da Parte C já existem o treino por período e a trava de TAG73 (seção 2); o modo experimental de referência estável por regime (`Docs/PROPOSTA_BASELINE_ESTAVEL.md`, F0) ainda não.

## 6. Placar por evento (`placar`)

Compara a saída de um replay com o gabarito do simulador **por evento de falha**, sem contar coincidências como acerto (`Docs/PROBLEMAS_ENCONTRADOS.md`, P21). Só lê os dois CSVs e o mapa JSON: não roda o replay, não acessa Bridge, PSi4, CLP nem banco.

```powershell
dotnet run --project tools/Cp300OfflineReplay -- placar `
    --replay .\dados\e0_preset6_sem.csv --gabarito .\dados\cp300_10a11nov.csv `
    --saida .\dados\placar_preset6_sem
```

| Opção | Efeito |
|---|---|
| `--replay` | CSV gerado pelo replay (seção 5) ou pelo `Export-AnomaliasIaReal.ps1` (seção 1.1; aí `data_hora` é a hora do processamento, P18). Usa `data_hora`, `tag`, `decisao_final` e `erro`. |
| `--gabarito` | CSV de dados (`ClienteId,TagName,DataHora,Valor`) com os slots TAG61–TAG72 e a TAG73. Normalmente o mesmo `--entrada` do replay. |
| `--saida P` | Prefixo dos arquivos gerados: `P.md`, `P_eventos.csv`, `P_por_tag.csv` e `P_falsos_por_hora.csv`. |
| `--mapa` | Mapa falha → tags. Padrão: `placar_falhas_cp300.json` (copiado para a pasta do executável). |
| `--janela-antes N` | Minutos antes da falha em que a tag não pode ter alarmado (padrão 20). `0` desliga a verificação. |
| `--duracao-minima D` | Minutos **seguidos** de alarme na mesma tag elegível para contar como detecção (padrão 3). Sequências mais curtas saem como "sinal breve". `1` = qualquer alarme (regra sem duração). |
| `--tolerancia-buraco M` | Buraco máximo, em minutos, entre leituras do mesmo código de falha dentro de um evento (padrão 2). |
| `--cliente` | Necessário se o gabarito não tiver `ClienteId` ou tiver mais de um. |
| `--sem-extensao` | BACKLOG 43 (A3): ignora o `estendeEnquanto` do mapa (evento só no intervalo do slot, como antes da A3). Também em `placar-comparar`. |

Código de saída: 0 = ok; 1 = erro de leitura; 2 = uso incorreto.

### 6.1 Regras

- **Alarme** = minuto-tag com `decisao_final = 1` (as 6 linhas de detector de uma leitura contam uma vez). Leituras com `erro` não contam como avaliadas nem como alarme.
- **Evento** = minutos seguidos com o mesmo código ≠ 0 num slot (TAG61, TAG65, TAG69). Início e fim são o primeiro e o último minuto com o código. Slot ausente no gabarito gera um aviso (o CSV atual do PK2 não tem o slot C). Só entram eventos que se sobrepõem ao período do replay.
- **Tags afetadas** vêm do mapa (`placar_falhas_cp300.json`, editável). Tokens: `TAGnn`; `ALVO.<campo>` e `OUTRA.<campo>` (bomba atingida e a outra); `CANAL` (falhas de sensor: canal = alvo % 100); `*` (todas as tags do replay).
  - **`efeitosPorCanal` (opcional, P41):** tags extras que contam quando `CANAL` resolve para aquele canal, nos dois sentidos (alvo k ou k + 100). No mapa atual, o canal 3 (PT-02, TAG24, medida da malha de pressão) inclui TAG25, TAG27, TAG28, TAG31, TAG32 e TAG33: uma falha nesse sensor deixa a leitura no set-point e aparece nas bombas. Só aceita `TAGnn` (sem rótulos TAG60–TAG81) e canais que existem em `canaisSensor`. Quando é usada, o evento ganha a observação `canal k: inclui ... (efeitosPorCanal, P41)`. Sem a seção, o resultado é o anterior, byte a byte. Para a leitura antiga (só a tag do sensor), passe um mapa sem a seção em `--mapa`. Alvo 0 = bomba principal no último minuto antes da falha (TAG44). Rótulos TAG60–TAG81 são recusados no mapa.
- **Estado das bombas e extensão do evento (BACKLOG 43, A3):** cada bomba tem o campo `estado` (TAG42/TAG43); a parada inesperada (01) conta `ALVO.estado` como tag afetada e a válvula travada (11) conta a TAG45. A falha pode ter `"estendeEnquanto": { "tag": TAGnn | ALVO.<campo> | OUTRA.<campo>, "valor": v, "tolerancia": 0.001 }`: se a condição vale no fim do slot, o evento continua minuto a minuto enquanto ela valer no gabarito (buraco ≤ `--tolerancia-buraco`). O fim estendido vale para tudo (minutos com falha, atribuição, detecção, coincidências); a severidade continua só do slot; o evento ganha a observação `evento estendido ate HH:mm enquanto TAGnn = v (...)` e `FimGabarito` guarda o fim do slot. No mapa atual, só a 01 estende (`ALVO.estado = 4`: a bomba segue em Falha depois da injeção; no preset 2, 15:24–15:43 em vez de 15:24–15:28). São valores do simulador, só no placar. `--sem-extensao` dá a leitura anterior.
- **Detecção (P21):** a primeira sequência de **≥ D minutos seguidos** de alarme (padrão 3), dentro do evento, numa tag **afetada** e que **não alarmou** nos N minutos antes do início. Se várias tags começam a sequência no mesmo minuto, todas aparecem.
  - **1º alarme** = minuto em que a sequência começa; **confirmada às** = início + D − 1 (o minuto em que já dá para saber que ela durou D). **Atraso** = início da sequência − início do evento.
  - A sequência é cortada no fim do evento: alarmes depois do último minuto da falha não contam.
  - **Severidade** e **fase** = valor do slot (TAG63/67/71 e TAG64/68/72) no início da sequência.
- **Sinal breve:** a primeira sequência com **menos de D minutos** numa tag elegível, com tag, minuto, duração, atraso, severidade e fase. Só aparece se vier **antes** da detecção (ou se não houver detecção), ao lado dela no relatório, para não perder a informação. Com `--duracao-minima 1` não há sinal breve.
  - Tags afetadas que não estão no replay (ex.: TAG36 na perda de lubrificação) aparecem como "fora do replay"; tags excluídas aparecem com o número de alarmes na janela anterior.
- **Classificação de todos os alarmes** (a soma dá o total):
  - **Atribuídos:** dentro de um evento, numa tag elegível desse evento (independente da duração mínima: um sinal breve também entra aqui).
  - **Coincidências:** com falha ativa (evento ou TAG73 = 1), mas não atribuídos. Um alarme atribuído a uma falha não conta como coincidência de outra falha sobreposta.
  - **Falsos fora:** minutos sem evento e sem TAG73 = 1. Saem por tag e por hora do dia, com a soma de madrugada (00h–05h) e dia.

### 6.2 Limitações

- A regra é mecânica. A duração mínima separa alarmes de 1–2 minutos (ex.: preset 1 com regime combinado, 13:37, 2 min → sinal breve), mas também empurra a detecção quando há um buraco curto no alarme (ex.: preset 6 com regime combinado: 15:32 vira sinal breve de 1 min e a detecção passa a 15:35). Por isso as duas leituras saem lado a lado.
- Alarmes atribuídos incluem tudo o que a tag elegível alarmou durante o evento, inclusive efeitos indiretos (ex.: TAG29 com a B-01 parada depois do failover do preset 6).
- Atraso e severidade têm resolução de 1 minuto (amostragem do histórico); o início exato da falha pode estar até 1 min antes.

### 6.3 Comparar conjuntos de perfis (`placar-comparar`) — BACKLOG 27.2

```powershell
dotnet run --project tools/Cp300OfflineReplay -- placar-comparar `
    --gabarito .\dados\cp300_09a13nov.csv --saida .\dados\27_2\comparacao --base banco `
    --rodada preset3:banco=.\dados\27_2\preset3_banco.csv --rodada preset3:cand1215=.\dados\27_2\preset3_cand1215.csv `
    --estado TAG43=TAG28,TAG30,TAG32 --noite TAG24@madrugada
```

- Roda o `placar` (mesma regra P21, mesmo mapa) uma vez por `--rodada janela:conjunto=replay.csv`. Toda janela precisa de uma rodada de cada conjunto. As rodadas de uma janela precisam ter as mesmas tags, o mesmo trecho, os mesmos eventos e os mesmos minutos avaliados; senão, a comparação é recusada (código 1).
- **Regra por tag (decisão 9 de 18/11, somando as janelas), para cada candidato contra a `--base`:**
  - nenhum evento detectado **pela tag** com a base pode ser perdido com o candidato. A detecção da tag é o início da primeira sequência de ≥ D min dela dentro do evento; uma tag excluída por alarme antes do evento (P21) não detecta;
  - atraso da tag no máximo `--atraso-maximo` (padrão 2) min maior;
  - falsos fora no máximo `--falsos-maximo-percentual` (padrão 10) % acima da base; com base 0, nenhum a mais;
  - `--noite TAG@janela` (padrão `TAG24@madrugada`): falsos fora da tag na janela sem piorar. `--noite nenhuma` desliga.
  - Detecções ganhas aparecem, mas não mudam a regra.
- `--estado TAGe=TAGa,TAGb`: falsos fora de TAGa e TAGb contados pelo valor da TAGe (último valor até 2 min antes; senão `sem_estado`), o mesmo alinhamento do relatório de regime (§2.3).
- **Saídas:** `<prefixo>.md` (resumo por janela e total, regra por tag com os motivos de cada recusa, eventos lado a lado, falsos por estado), `_regra.csv`, `_por_tag.csv`, `_eventos.csv` (com a detecção de cada tag) e `_estado.csv`.
- Recusas de uso (código 2): base ausente das rodadas, só a base, rodada faltando ou repetida, nome com `:`/`=`, replay inexistente, `--estado` sem as tags.
- O `placar` ganhou duas informações para isso (`DeteccaoPorTag` no evento e `MinutosFalsosFora` na tag). As saídas dele não mudaram (conferido byte a byte em 3 replays reais).

### 6.4 Medição completa da 27.2 (`Medir-Perfis.ps1`)

```powershell
.\tools\Cp300OfflineReplay\Medir-Perfis.ps1 -SoPlanejar   # só mostra os comandos
.\tools\Cp300OfflineReplay\Medir-Perfis.ps1               # roda tudo em dados\27_2\medicao_<data_hora>
```

- **Passos:** `simular-perfis` para cada `-Candidatos nome=inicio/fim` (com `--perfis-atuais` = o banco); um replay com `--perfis` por janela e conjunto (sem regime, com `--historico-causal`); `placar-comparar` com todas as rodadas, `-Estado` e `-Noite`.
- **Padrões (decisões de 18/11):** entrada `dados\cp300_09a13nov.csv`; banco `dados\27_2\q3_PerfisIa_PK2.json`, conferido pelo SHA-256 do Q3 do D3c (`-Sha256Banco`); candidato `cand1215` (12/11 15:00 a 13/11 15:00); janelas `preset1`, `madrugada`, `preset6` (11/11) e `preset3` (13/11 15:00–22:59); TAG22 a TAG33; `TAG43=TAG28,TAG30,TAG32`; `TAG24@madrugada`.
- **Antes de rodar qualquer coisa (código 2, nenhuma pasta criada):** arquivos de entrada, hash do banco, nomes e datas, pasta já existente e **fora da amostra**: o período de um candidato `[inicio, fim)` não pode encostar em nenhuma janela `[inicio, fim]`.
- `-ArgsReplay <opções>`: acrescenta opções a **todo replay** (não ao `simular-perfis` nem ao `placar-comparar`), por exemplo o regime combinado `combr` da RES3 §4 e `--permitir-falha-no-treino`, que é necessário no preset 6 com regime, porque a janela móvel de 24 h dele contém a obstrução do preset 1. Recusa (código 2) as opções que o script controla (`--entrada`, `--saida`, `--cliente`, `--tags`, `--perfis`, `--inicio`, `--fim`, `--treino-*`, `--historico-causal`). Chame o script do PowerShell, e não com `-File`, que juntaria a lista num texto só. O manifesto grava as opções em `args_replay`.
- Grava `manifesto.json` (commit, SHA-256 da entrada, do banco e de cada saída, comandos e códigos). Para no primeiro passo com código diferente de 0 (código 1), inclusive candidato com bloqueio.
- Teste do script, sem dados industriais: `powershell -NoProfile -File .\tools\Cp300OfflineReplay\Medir-Perfis.Tests.ps1` (inclui uma execução de verdade sobre CSV sintético, com `-SemBuild`).
