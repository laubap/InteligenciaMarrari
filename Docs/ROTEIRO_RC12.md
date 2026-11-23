# Roteiro RC-12, sessão B: cadastro dos regimes do PK2 no `ia_config.db` e ensaio ao vivo no preset 5

Base: plano da RC-12 aprovado em 18/11/2026 com as decisões D1 a D8 (`BACKLOG.md`, atualização de 18/11 e linha RC-12). A sessão A (18/11) entregou:
- o subcomando `cadastrar-regimes` (`tools/Cp300OfflineReplay/README.md` §2.6);
- os defaults em Development (`appsettings.Development.json`);
- o `Start-IAApiComLog.ps1` com `-SemHistoricoCausal`/`-SemRegimeCombinado`;
- o ensaio do cadastro numa **cópia** do banco (o original não foi aberto: SHA-256 igual antes e depois).

**Esta sessão muda a detecção do PK2** (é a RC-12) e exige a **aprovação explícita da responsável no dia**. Ela fala com o Bridge (subida da API e exportação do CSV, autorizadas na D8) e grava no `ia_config.db`. Nada escreve no PSi4 nem no CLP.

**Ordem do dia (decisão da responsável, 18/11): sessão B → preset 5 de manhã → preset 4 depois.**
- O preset 4 (falhas de comunicação, `CENARIOS_CP300.md` §4) **não marca a TAG73**. Os dados congelados e repetidos dele entrariam nas 24 h móveis do regime sem que a trava do replay os visse.
- Por isso o preset 4 só começa **depois do fim do preset 5** (`$TFim`, fase 9). Nada do preset 4 entra nas janelas do preset 5, porque a janela só olha para trás.
- Registre também a hora de início e de fim do preset 4: qualquer sessão nas 24 h seguintes terá esses dados nas janelas, sem rótulo.

**O preset 2 de 18/11 (~14:53 a ~22:25) está dentro das 24 h anteriores ao preset 5.**
- **Até onde ele fica na janela:**
  - com `$T0` até ~09:23 de 19/11 (`$TFim` ≤ 14:53), o preset 2 inteiro fica na janela de **todas** as leituras do preset 5;
  - com `$T0` mais tarde, o começo dele vai saindo da janela ao longo do preset.
- **Quantos minutos [inferência pelo `CENARIOS_CP300.md` §4]:** são 7 falhas com TAG73 = 1 (01, 03, 04, 06, 08, 12 e 07), ~235 min no nominal, ou mais com rampa e recuperação. O número real é contado na fase 10 e registrado.
- **Na sessão C:** o replay com regime precisa de `--permitir-falha-no-treino`. Sem a opção, a trava recusa a janela móvel do regime (`Treino recusado: N min com TAG73 = 1 … (janela movel do regime (antes do replay))`).
- **Efeito esperado nos falsos do preset 5 [inferência, não medido]:**
  - **Bombas (TAG27–TAG32):** o baseline de cada classe vem das 24 h móveis da própria tag. As falhas do preset 2 trazem para dentro dessas classes valores fora do normal com a B-01 ligada: cavitação (TAG29/30), desgaste e vazamento (TAG27/28, TAG31/32) e oscilação (TAG31/32). Isso **alarga o desvio e o MAD** e desloca a média das classes "B-01 ligada". Efeito provável: **menos falsos** nessas tags no preset 5 do que com 24 h limpas, porque os limites ficam mais largos. Exceção: onde a média se deslocou mais que o desvio, valores normais podem parecer anômalos.
  - **TAG24 (← TAG46) e TAG26 (← TAG45):** o mesmo efeito na classe do set-point e da válvula. O vazamento do reservatório (falha 07) aumenta as manobras da TAG26.
  - **TAG22, TAG23, TAG25 e TAG33 (sem regime):** a média e o desvio vêm do perfil do banco (30/10), que não muda. Só os detectores que olham as 24 h de histórico (o MAD, pelo que a RC-1 mostrou) sentem o preset 2.
  - **Failovers do preset 2** (falha 01 e possíveis trips): somam pontos de transição à classe "B-02 sozinha". Isso pode mudar quantas classes passam de 30 pontos.
  - **Consequência:** os falsos medidos no preset 5 tendem a ser **otimistas**, ou seja, menos do que se veria com 24 h limpas. Eles não se comparam diretamente com a 27.2 e devem ser registrados como "medidos com o preset 2 nas 24 h".
  - **A equivalência API × replay não é afetada:** os dois veem a mesma janela.

**Quatro pontos antes do roteiro:**
- **Nomes [confirmado na cópia em 18/11]:** no banco e no Bridge as tags do PK2 são `PK2.TAGnn`. O subcomando recebe os **mesmos argumentos da `combr`** (`TAG27=TAG42+…`) e grava `PK2.TAG27 ← PK2.TAG42+PK2.TAG43+PK2.TAG46`, avisando no log. Na API, a chave de regime sai `PK2.TAG42=2|PK2.TAG43=0|PK2.TAG46=450`; no replay, `TAG42=2|…`. A comparação da sessão C tira o prefixo.
- **Rollback:** desligar a chave **não** desfaz o regime. Com as linhas `Ativo = 1` e a chave em `false`, as bombas usam só o componente 1, sem mapa, e TAG24/TAG26 continuam com regime (teste `Provider_ChaveDesligada_ComAsLinhasAtivas_AplicaSoOComponente1`). O rollback é `cadastrar-regimes --desativar --gravar`, **com a API parada**.
- **Intelligence Lab [conferido em 18/11]:** a chave do Dump **não está configurada** (nem no `appsettings*.json` nem em variável de ambiente de processo, usuário ou máquina). A fase 7 a configura **só na janela do PowerShell desta sessão**, sem gravar em disco.
- **O que não se mede aqui:** a equivalência API × replay e os falsos do preset 5 por janela são analisados na **sessão C**, com o CSV exportado no fim desta. Aqui se mede a saúde da sessão e se coleta o que a sessão C precisa.

---

## Fase 0: preparação (não toca no banco; pode ser feita com a API rodando)

```powershell
$R   = 'C:\Users\Laura Marrari\Documents\IA MARRARI\IAApi_RECUPERADO'
$B   = 'C:\Users\Laura Marrari\Documents\IA MARRARI\backup_ia_config_2026-11-19_RC12'
$S   = "$R\tools\D3c"
$W   = Join-Path $R 'dados\rc12_20261119'
$Cad = "$R\tools\Cp300OfflineReplay\bin\Debug\net10.0\IAApi.Cp300OfflineReplay.exe"
$Combr = @('--cliente','PK2',
  '--regime','TAG27=TAG42+TAG43+TAG46','--regime','TAG29=TAG42+TAG43+TAG46','--regime','TAG31=TAG42+TAG43+TAG46',
  '--regime','TAG28=TAG43+TAG42+TAG46','--regime','TAG30=TAG43+TAG42+TAG46','--regime','TAG32=TAG43+TAG42+TAG46',
  '--regime','TAG26=TAG45','--regime','TAG24=TAG46',
  '--regime-mapa','TAG42=2:2;*:0','--regime-mapa','TAG43=2:2;*:0','--regime-mapa','TAG46=380:380;*:450')
Set-Location $R

git status --short; git branch --show-current; git log -1 --oneline
New-Item -ItemType Directory -Path "$W\antes","$W\ensaio","$W\depois","$W\logs" | Out-Null
dotnet build IAApi.csproj
dotnet build tools\Cp300OfflineReplay\IAApi.Cp300OfflineReplay.csproj
Select-String -Path appsettings.Development.json -Pattern '"Habilitado": true' | Measure-Object | Select-Object Count
Select-String -Path appsettings.Development.json -Pattern 'PK2\.TAG73'
powershell -NoProfile -File .\tools\Start-IAApiComLog.Tests.ps1 | Select-Object -Last 1
python --version
```

**Conferir:**
- `git status` vazio, branch `feat/intelligence-lab-e2e-validation` e HEAD = o commit da sessão A (o que criou este roteiro).
- Os dois builds com 0 erros. Os avisos `NU190x` já são conhecidos.
- No `appsettings.Development.json`: 2 linhas `"Habilitado": true` e a lista com `PK2.TAG73`.
- `RESULTADO: todos os testes passaram.` (o teste usa um `dotnet` falso e não sobe nada).
- **Hora de início do preset 5** (de manhã) combinada com quem opera o simulador; anote-a como `$T0` na fase 9. A API precisa estar no ar e conferida (fase 8) **antes** do preset começar. O cadastro e a subida levam ~30 min.
- **Preset 4 só depois do fim do preset 5** (`$T0` + 330 min), com quem opera o simulador ciente disso.
- Horário do preset 2 de 18/11 confirmado com quem o rodou (anotado como ~14:53 a ~22:25).

**PARAR se:** houver mudança no git ou HEAD diferente, algum build falhar, ou o appsettings não tiver as chaves.

## Fase 1: parar a API e conferir que parou (regra do P45, igual à fase 1 do D3c)

```powershell
.\tools\Stop-IAApi.ps1 -Diagnostico
.\tools\Stop-IAApi.ps1
$LASTEXITCODE

Get-CimInstance Win32_Process -Filter "Name='dotnet.exe' OR Name='IAApi.exe'" |
  Where-Object { $_.CommandLine -like '*IAApi*' } | Select-Object ProcessId, Name
Get-NetTCPConnection -State Listen -LocalPort 5145,7295 -ErrorAction SilentlyContinue |
  Select-Object LocalPort, OwningProcess
foreach ($n in 'ia_config.db','ia_config.db-wal','ia_config.db-shm') {
  $p = Join-Path $R $n
  if (-not (Test-Path -LiteralPath $p)) { "$n : nao existe"; continue }
  try { $f = [IO.File]::Open($p,'Open','Read','None'); $f.Close(); "$n : exclusivo OK" }
  catch { "$n : EM USO -> PARAR" }
}
```

**Conferir:** o mesmo da fase 1 do D3c. A saída 0 do `Stop` é a esperada. A saída 1 (sem arquivo de PID) também é aceitável se as três conferências estiverem limpas. Em 18/11 não havia PID salvo nem API rodando, e só existia o `ia_config.db`.

**PARAR se:** o `Stop` sair com 2 ou 3, ou aparecer um processo, uma porta em uso ou um arquivo `EM USO`. Feche também o LiveMonitor, o DB Browser e extensões SQLite.

## Fase 2: cópia de segurança (padrão da 35.1 e do D3c)

```powershell
New-Item -ItemType Directory -Path $B | Out-Null      # falha se ja existir: bom
Get-ChildItem -LiteralPath $R -Filter 'ia_config.db*' | Copy-Item -Destination $B
$hO = Get-ChildItem -LiteralPath $R -Filter 'ia_config.db*' | Get-FileHash -Algorithm SHA256
$hC = Get-ChildItem -LiteralPath $B -Filter 'ia_config.db*' | Get-FileHash -Algorithm SHA256
Compare-Object $hO $hC -Property Hash
$hC | ForEach-Object { '{0}  {1,12}  {2}' -f $_.Hash, (Get-Item $_.Path).Length, (Split-Path $_.Path -Leaf) } |
  Set-Content -Encoding utf8 (Join-Path $B 'SHA256SUMS.txt')
Get-Content (Join-Path $B 'SHA256SUMS.txt')
```

**Conferir:** o `Compare-Object` não imprime nada. Para referência, em 18/11 às 13:09 o `ia_config.db` tinha 1.626.112 bytes e SHA-256 `8F9E2551…F753`. Ele terá mudado se a API rodou depois.

**PARAR se:** algum hash ou tamanho for diferente. Nesse caso, volte à fase 1.

## Fase 3: leitura da cópia e JSON Q3 (a sessão C precisa do Q3)

```powershell
Get-ChildItem -LiteralPath $B -Filter 'ia_config.db*' | Copy-Item -Destination "$W\antes"
python -I "$S\d3c_ler_copia.py" ler "$W\antes\ia_config.db" "$W\antes" --q3
Copy-Item "$W\antes\q3_PerfisIa_PK2.json" $B
Get-FileHash -Algorithm SHA256 "$B\q3_PerfisIa_PK2.json" |
  ForEach-Object { '{0}  {1,12}  {2}' -f $_.Hash, (Get-Item $_.Path).Length, 'q3_PerfisIa_PK2.json' } |
  Add-Content -Encoding utf8 (Join-Path $B 'SHA256SUMS.txt')
& $Cad cadastrar-regimes --db "$W\antes\ia_config.db" --cliente PK2 --listar
# Q3: compara so as linhas (e as colunas) com o Q3 do D3c; o hash do arquivo muda com o campo "origem"
$q3    = Get-Content "$W\antes\q3_PerfisIa_PK2.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$q3ref = Get-Content "$R\..\backup_ia_config_2026-11-18_D3c\q3_PerfisIa_PK2.json" -Raw -Encoding UTF8 | ConvertFrom-Json
'Q3 linhas iguais ao D3c: {0} ({1} e {2} linhas); colunas iguais: {3}' -f `
  (($q3.linhas | ConvertTo-Json -Depth 5 -Compress) -ceq ($q3ref.linhas | ConvertTo-Json -Depth 5 -Compress)),
  @($q3.linhas).Count, @($q3ref.linhas).Count, ((@($q3.colunas) -join ',') -ceq (@($q3ref.colunas) -join ','))
```

**Conferir:**
- `integrity_check = ok`.
- `migrations = 34`, com última `20261117185507_T37_AddTagPerfilVersao`.
- `__EFMigrationsLock: 0`.
- `TagsRegimesOperacionaisIa: 0` e `TagsRegimesComponentesIa: 0`; o `--listar` mostra `Antes: 0 configuracao(oes)`.
- `PerfisIa: 13` e `TagsIaConfig: 13` (12 do PK2 e 1 do PK7 em 18/11).
- **Q3:** `Q3 linhas iguais ao D3c: True (12 e 12 linhas); colunas iguais: True`, porque não houve retreino (decisão D5). Se der `False`, alguém gravou perfil depois de 18/11: entenda antes de seguir. A sessão C usa **este** Q3 no `--perfis`.
  - **[Corrigido em 23/11]** ~~o hash deve ser o do D3c (`D33500D8…F121`)~~. **Não compare o hash do arquivo:** o JSON traz em `origem` o caminho da cópia lida, e o caminho muda a cada sessão. Em 19/11, o Q3 saiu com SHA-256 `BB4C3C15…05DF`, diferente do D3c só por esse campo; as 12 linhas eram idênticas.

**PARAR se:**
- `integrity_check` não for `ok`;
- houver migration pendente;
- as tabelas de regime não estiverem vazias (alguém cadastrou antes: use `--listar` e decida com a responsável);
- `__EFMigrationsLock` tiver linhas.

## Fase 4: ensaio do cadastro numa cópia (repete o ensaio da sessão A com o banco do dia)

```powershell
Get-ChildItem -LiteralPath $B -Filter 'ia_config.db*' | Copy-Item -Destination "$W\ensaio"
& $Cad cadastrar-regimes --db "$W\ensaio\ia_config.db" @Combr                 # simulacao
& $Cad cadastrar-regimes --db "$W\ensaio\ia_config.db" @Combr --gravar | Tee-Object "$W\ensaio\cadastro.txt"
& $Cad cadastrar-regimes --db "$W\ensaio\ia_config.db" @Combr --gravar        # tem de recusar (codigo 1)
$LASTEXITCODE
& $Cad cadastrar-regimes --db "$W\ensaio\ia_config.db" --cliente PK2 --listar | Tee-Object "$W\ensaio\listar.txt"
python -I "$S\d3c_ler_copia.py" ler "$W\ensaio\ia_config.db" "$W\ensaio"
python -I "$S\d3c_ler_copia.py" comparar "$W\antes\resumo.json" "$W\ensaio\resumo.json"
$h2 = Get-ChildItem -LiteralPath $R -Filter 'ia_config.db*' | Get-FileHash -Algorithm SHA256
Compare-Object $hO $h2 -Property Hash                                         # original intocado
```

**Conferir:**
- **Simulação:**
  - `Nomes: as tags do cliente em TagsIaConfig usam o prefixo 'PK2.'`;
  - `AVISO Regime PK2.TAG24: 1 componente; o mapa de PK2.TAG46 nao sera gravado`;
  - `Planejado: 8 configuracao(oes), 12 componente(s)`;
  - `SIMULACAO: nada foi gravado`.
- **Gravação:** `GRAVADO: Cadastrar no cliente PK2 (8 configuracao(oes), 12 componente(s) agora)`, com estas 8 linhas, idênticas às do ensaio de 18/11:
  ```text
  PK2 PK2.TAG24 <- PK2.TAG46 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1=(sem)
  PK2 PK2.TAG26 <- PK2.TAG45 | Ativo=1 Lag=0 TolAlinh=2 TolEstado=0.001 Minimo=30 | mapas: 1=(sem)
  PK2 PK2.TAG27 <- PK2.TAG42+PK2.TAG43+PK2.TAG46 | Ativo=1 ... | mapas: 1=2:2;*:0 2=2:2;*:0(tol 0.001) 3=380:380;*:450(tol 0.001)
  PK2 PK2.TAG28 <- PK2.TAG43+PK2.TAG42+PK2.TAG46 | Ativo=1 ... | (mesmos mapas)
  PK2 PK2.TAG29 <- PK2.TAG42+PK2.TAG43+PK2.TAG46 | ...
  PK2 PK2.TAG30 <- PK2.TAG43+PK2.TAG42+PK2.TAG46 | ...
  PK2 PK2.TAG31 <- PK2.TAG42+PK2.TAG43+PK2.TAG46 | ...
  PK2 PK2.TAG32 <- PK2.TAG43+PK2.TAG42+PK2.TAG46 | ...
  ```
- A segunda gravação é recusada com `ja tem 8 configuracao(oes)` e código 1.
- `comparar antes → ensaio`: tudo `IGUAL`, exceto `TagsRegimesComponentesIa 0 -> 12` e `TagsRegimesOperacionaisIa 0 -> 8`; sem mudança de schema; migrations `34 -> 34`.
- O `Compare-Object` do original não imprime nada.

**PARAR se:** qualquer linha for diferente, outra tabela mudar ou o original tiver mudado.

## Fase 5: cadastro no original

Repita as três conferências da fase 1 (processo, portas, abertura exclusiva) e o `Compare-Object $hO` com o hash atual. Depois:

```powershell
& $Cad cadastrar-regimes --db "$R\ia_config.db" @Combr --gravar | Tee-Object "$W\cadastro_original.txt"
$LASTEXITCODE
```

**Conferir:**
- Código 0.
- A saída termina com `Gravado e conferido: 8 configuracao(oes), 12 componente(s)` e `GRAVADO: Cadastrar no cliente PK2 (8 configuracao(oes), 12 componente(s) agora)`.
- As 8 linhas são as da fase 4. O próprio subcomando lê as linhas de volta antes do commit e desfaz a transação se forem diferentes.

**PARAR se:** aparecer qualquer erro. Não repita o comando: com o cliente já cadastrado, ele recusa; analise primeiro e veja o "Rollback".

## Fase 6: conferência depois do cadastro

```powershell
Get-ChildItem -LiteralPath $R -Filter 'ia_config.db*' | Copy-Item -Destination "$W\depois"
python -I "$S\d3c_ler_copia.py" ler "$W\depois\ia_config.db" "$W\depois"
python -I "$S\d3c_ler_copia.py" comparar "$W\antes\resumo.json" "$W\depois\resumo.json"
& $Cad cadastrar-regimes --db "$W\depois\ia_config.db" --cliente PK2 --listar | Tee-Object "$W\depois\listar.txt"
Compare-Object (Get-Content "$W\ensaio\listar.txt" | Select-Object -Skip 1) (Get-Content "$W\depois\listar.txt" | Select-Object -Skip 1)
```

**Conferir:**
- `integrity_check = ok`.
- `comparar antes → depois` igual ao da fase 4: só as duas tabelas de regime mudam.
- O `Compare-Object` dos `--listar` (sem a 1ª linha, que tem o caminho) não imprime nada: o original ficou igual ao ensaio.

**PARAR se:** algo diferente disso aparecer. Nesse caso, vá para o rollback (a).

## Fase 7: Intelligence Lab só para esta sessão (chave do Dump; nada vai para disco)

Na **mesma janela do PowerShell** que vai subir a API (fase 8) e rodar o Dump (fase 9). O `Start-IAApiComLog.ps1` só sobrescreve as variáveis da lista dele; as abaixo são herdadas pelo processo da API.

```powershell
$bytes = New-Object byte[] 36
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$chave = [Convert]::ToBase64String($bytes)                     # 48 caracteres; nao imprimir
$env:IntelligenceLab__Enabled        = 'true'
$env:IntelligenceLab__BufferCapacity = '2000'
$env:IntelligenceLab__ReadAccessKey  = $chave
$env:IAAPI_DIAGNOSTICS_KEY           = $chave                  # o Dump le daqui
$env:IntelligenceLab__Version__ApiVersion                    = 'IAApi-dev'
$env:IntelligenceLab__Version__BuildIdentifier               = 'Debug-RC12-20261119'
$env:IntelligenceLab__Version__CommitIdentifier              = (git rev-parse HEAD)
$env:IntelligenceLab__Version__AlgorithmConfigurationVersion = 'RC12-combr-Development'
Remove-Variable bytes, chave
'chave definida: {0} caracteres' -f $env:IntelligenceLab__ReadAccessKey.Length
```

**Conferir:** `chave definida: 48 caracteres`. O endpoint exige ≥ 32 e só responde em Development e em loopback (`IntelligenceLabLocalReadAccess`).

**Observação:** o Intelligence Lab só **coleta** diagnóstico; a decisão não muda (`IAApi.Tests/IntelligenceLab/PredictionServiceObservabilityEquivalenceTests.cs`, `ObservabilidadeLigada_MantemRespostaHistoricoEDetector` e `FalhaNoColetor_NaoMudaRespostaHistoricoOuExecucoes`). O buffer de 2.000 cobre ~3 h com 12 tags a ~1,1 min. O Dump a cada 120 s deixa folga.

**Ao fechar a janela, a chave some.** Não grave a chave em arquivo, perfil do PowerShell nem variável de usuário.

## Fase 8: subida da API e conferência (antes do preset 5)

LiveMonitor **fechado** durante toda a sessão (D8; mesmas condições da 6.0c).

```powershell
.\tools\Start-IAApiComLog.ps1 -PerfDiag -ReusarHistorico
$cfg = Get-Content (Get-Content .\dados\logs\iaapi.pid.json -Raw | ConvertFrom-Json).Log.Replace('.log','.config.json') -Raw | ConvertFrom-Json
$cfg | Select-Object Ambiente, HistoricoCausal, OrigemHistoricoCausal, RegimeCombinado, OrigemRegimeCombinado, PerfDiag, ReusarHistorico
$log = (Get-Content .\dados\logs\iaapi.pid.json -Raw | ConvertFrom-Json).Log
```

Depois de **10 minutos** (~9 ciclos):

```powershell
Select-String -Path $log -Pattern 'no such table|no such column|SQLite Error|Failed executing DbCommand|PerfisVersoesIa|T37_AddTagPerfilVersao' | Measure-Object | Select-Object Count
Select-String -Path $log -Pattern 'BASELINE POR REGIME (RECUSADO|FAIL-OPEN)' | Select-Object -First 5
$aplicado = Select-String -Path $log -Pattern 'BASELINE POR REGIME APLICADO Cliente=PK2 Tag=(PK2\.TAG\d+)' |
  ForEach-Object { $_.Matches[0].Groups[1].Value } | Group-Object | Select-Object Name, Count
$aplicado
Select-String -Path $log -Pattern 'BASELINE POR REGIME APLICADO Cliente=PK2 Tag=PK2\.TAG29 .*Chave=' | Select-Object -Last 1
Select-String -Path $log -Pattern 'Predição finalizada cliente PK2' | Measure-Object | Select-Object Count
.\tools\IntelligenceLabDump\Dump-Diagnostics.ps1 -ClienteId PK2 -Saida $W\logs     # uma passada: testa a chave
```

**Conferir:**
- `config.json`:
  - `Ambiente = Development`;
  - `HistoricoCausal = True` e `RegimeCombinado = True`, com origem `appsettings.Development.json`;
  - `PerfDiag = True` e `ReusarHistorico = True`.
- **0** linhas de erro de banco. Isso fecha a **fase 7 do D3c**, que fica com a expectativa revista: "Baseline estatístico: global" agora só nas tags sem regime e nos fallbacks.
- Nenhum `RECUSADO` ou `FAIL-OPEN`.
- `$aplicado`:
  - as 8 tags com regime aparecem (TAG24, TAG26 e TAG27–TAG32), cada uma com contagem próxima do número de predições dela;
  - as 6 de bomba com `Chave=PK2.TAG4x=…|PK2.TAG4y=…|PK2.TAG46=…`;
  - TAG24 e TAG26 **sem** `Chave=` (1 componente).
- O Dump grava `ia_real_<data>.json/.csv` em `$W\logs` sem erro de chave (`401`/`404`).
- Tempo de ciclo: anote as `Predição finalizada` de 10 min. A referência da 6.0c é ~12 tags × 9 ciclos ≈ 109 em 10 min, com ~1,1 min por tag.

**PARAR se** (e ir ao rollback (a), sem começar o preset):
- erro de banco;
- `RECUSADO` ou `FAIL-OPEN`;
- **nenhuma** linha `APLICADO` para as bombas em 10 min. Causa provável: o Bridge não achou `PK2.TAG4x`, ou a classe tem menos de 30 pontos. O log **não** registra o motivo do "não aplicado" [código]; ele está na coluna `motivo_baseline` do `ia_real_*.csv` do Dump (por exemplo `Não foi possível obter o histórico do componente 2 (PK2.TAG43)…`);
- o Dump falhar por chave. Nesse caso, pare a API, refaça a fase 7 na mesma janela e suba de novo.

## Fase 9: preset 5 (operação normal, 5,5 h)

Anote `$T0` = hora em que o simulador iniciou o preset 5 (relógio da máquina da API).

```powershell
$T0 = Get-Date '2026-11-19 HH:mm'            # preencher
$TFim = $T0.AddMinutes(330)
.\tools\IntelligenceLabDump\Dump-Diagnostics.ps1 -ClienteId PK2 -IntervaloSegundos 120 -DuracaoMinutos 345 -Saida $W\logs
```

Rode o Dump numa **segunda janela** criada a partir desta, para herdar o `$env:IAAPI_DIAGNOSTICS_KEY`: `Start-Process powershell -ArgumentList '-NoExit','-Command',"Set-Location '$R'"`. Ou rode-o nesta janela e use outra só para as conferências.

**A cada ~30 min** (em outra janela, só leitura do log):

```powershell
Select-String -Path $log -Pattern 'no such table|no such column|SQLite Error|Failed executing DbCommand|BASELINE POR REGIME (RECUSADO|FAIL-OPEN)|Timeout|TaskCanceled' | Measure-Object | Select-Object Count
$lim = (Get-Date).AddMinutes(-30).ToString('yyyy-MM-dd HH:mm:ss')
(Select-String -Path $log -Pattern '^(\S+ \S+) .*Predição finalizada cliente PK2' |
  Where-Object { $_.Matches[0].Groups[1].Value -ge $lim }).Count       # ~325 em 30 min (12 tags a ~1,1 min)
```

Linha do tempo do preset 5 (`CENARIOS_CP300.md` §4), com o que se espera **[inferência]**:

| Min | Evento | Janela | Esperado com o regime |
|---|---|---|---|
| 0–60 | perfil diário | estável | regime aplicado nas bombas |
| 60–90 | consumo 900 ‰ (auxiliar pode ligar) | estável | classe (2,2,·) nas bombas |
| 90–120 | consumo 300 ‰ | estável | — |
| 120–140 | set-point 3,80 bar | **transitório** | classe `TAG46=380` com demanda de dia |
| 140–160 | set-point 5,00 bar | **transitório** | TAG46 = 500 → mapa `*→450`; **TAG24 sem regime** (500 nunca visto, 0 pontos ⇒ global) |
| 160–170 | parada da estação | **transitório** | estado (0,0,·) nunca visto ⇒ **global** e alarmes prováveis |
| 170–190 | partida | **transitório** | — |
| 190–210 | rodízio forçado | **transitório** | possíveis fallbacks por poucos pontos (item 24) |
| 210–330 | normal | estável | — |

**Conferir durante:** 0 erros nas checagens de 30 min; contagem de predições estável.

**PARAR o ensaio se:** erro de banco repetido, timeouts em sequência ou o ciclo travar (contagem de 30 min abaixo da metade da esperada). Registre a hora, siga a fase 10 e avalie o rollback com a responsável.

## Fase 10: fim do ensaio e coleta para a sessão C

Com o Dump já terminado (ou interrompido com Ctrl+C depois de `$TFim`, sem perder o que foi lido):

```powershell
.\tools\Cp300Export\Export-AnomaliasIaReal.ps1 -Inicio $T0.ToString('yyyy-MM-dd HH:mm') -Fim $TFim.AddMinutes(10).ToString('yyyy-MM-dd HH:mm') -Saida "$W\anomalias_ia_real.csv"
.\tools\Stop-IAApi.ps1
$LASTEXITCODE
.\tools\Cp300Export\Export-Cp300Historico.ps1 -BridgeUrl http://localhost:5001 -Cliente PK2 `
  -Inicio $T0.AddHours(-26).ToString('yyyy-MM-dd HH:mm') -Fim $TFim.AddMinutes(10).ToString('yyyy-MM-dd HH:mm') -Saida "$W\cp300_preset5.csv"
# Minutos com TAG73 = 1 nas 24 h antes do $T0 (preset 2 de 18/11). So le o CSV.
$inv = [Globalization.CultureInfo]::InvariantCulture
$ini73 = $T0.AddHours(-24)
$tag73 = Import-Csv "$W\cp300_preset5.csv" | Where-Object { $_.TagName -eq 'TAG73' }
$min73 = @($tag73 | Where-Object {
    $t = [datetime]::Parse($_.DataHora, $inv)
    $t -ge $ini73 -and $t -lt $T0 -and [double]::Parse($_.Valor, $inv) -ge 0.5 }).Count
$pontos73 = @($tag73 | Where-Object { $t = [datetime]::Parse($_.DataHora, $inv); $t -ge $ini73 -and $t -lt $T0 }).Count
'TAG73 = 1 em [{0:yyyy-MM-dd HH:mm}, {1:yyyy-MM-dd HH:mm}): {2} min (de {3} pontos da TAG73 na janela)' -f $ini73, $T0, $min73, $pontos73 |
  Tee-Object "$W\tag73_24h_antes_T0.txt"
Get-ChildItem $W -Recurse -File | Where-Object { $_.Name -match '^(ia_real_|anomalias_|cp300_|tag73_)|\.log$' } |
  Get-FileHash -Algorithm SHA256 | ForEach-Object { '{0}  {1}' -f $_.Hash, $_.Path } | Set-Content -Encoding utf8 "$W\SHA256SUMS.txt"
Copy-Item $log, ($log -replace '\.log$','.config.json') "$W\logs"
```

**Conferir:**
- o CSV do Bridge cobre de `$T0 − 26 h` a `$TFim`: as 24 h de janela móvel antes do preset e a margem;
- o arquivo do Dump não tem "possível lacuna" nem `EvictedTotal` acima de zero, ou as lacunas estão anotadas;
- `Stop` com saída 0.
- **Exporte no mesmo dia:** o tempo de histórico do PSi4 ainda é pendência (27.2). O `-Fim` não pode passar do início do preset 4. Se o preset 4 começar antes de `$TFim + 10 min`, use a hora de início dele.
- **TAG73 nas 24 h antes do `$T0`:**
  - o número fica em `tag73_24h_antes_T0.txt` e vai para o registro da RC-12;
  - esperado: algo perto de 235 min ou mais (preset 2; ver o início do roteiro);
  - a janela deve ter ~1.440 pontos da TAG73.
- **PARAR a análise (não a sessão) se** a contagem der 0: provavelmente o CSV não tem o preset 2, ou o horário anotado está errado. Confira antes da sessão C.

**Depois:**
- **Preset 4:** só agora, depois do fim do preset 5. Anote início e fim. Ele fica fora deste roteiro: se a API estiver no ar durante ele, é outra medição, com aprovação própria.
- **Não** desative o regime se a sessão passou nos critérios de saúde: ele fica ligado por padrão (decisões D3 e D4).
- Se houve PARAR, vá ao rollback (a).
- Guarde `$B` também fora da máquina.
- Registre no BACKLOG (linha RC-12) e no `PLANO_REGIME_COMBINADO.md`, numa seção "Resultado da RC-12": hashes, contagens, `$T0`, horas de cada fase e saídas. A edição precisa da aprovação da responsável.

## Critérios de aceite da RC-12 (decisões D6 e D7)

| # | Critério | Onde se mede |
|---|---|---|
| 1 | **Saúde:** 0 linhas `no such table/column`, `SQLite Error`, `Failed executing DbCommand`, `BASELINE POR REGIME RECUSADO/FAIL-OPEN`; 0 timeouts | sessão B (fases 8 e 9) |
| 2 | **Ciclo:** médio ≤ 10 s, idade p95 da leitura ≤ 2 min, intervalo por tag ≤ 1,5 min; buscas de regime por ciclo = 18 (PERF_DIAG) | sessão C (log, método da 6.0c, `MEDICAO_ETAPA0.md` §11) |
| 3 | **Cobertura do Dump:** ≥ 95 % das leituras do PK2 capturadas | sessão C |
| 4 | **Regime:** TAG27–32 com `OperationalRegime` e `RegimeKey` em ≥ 95 % das leituras da janela estável; TAG24/TAG26 com o regime aplicado e chave nula; cada fallback listado com a causa | sessão C (Dump) |
| 5 | **Falsos (preset 5 = tudo é falso):** na janela estável (min 0–120 e 210–330), ≤ ~15 por hora no total; **e** ≤ 25 % dos falsos do replay **sem regime** no mesmo CSV. Transitórios (120–210): só contar e registrar. **Registrar como "medido com o preset 2 nas 24 h"**: o número tende a ser otimista [inferência; ver o início do roteiro] | sessão C (placar e replay) |
| 6 | **Equivalência API × replay** por (tag, minuto da leitura), com a chave sem o prefixo `PK2.`: origem do baseline e chave iguais em ≥ 99 %; decisão final igual em ≥ 99 %; \|Δnota\| ≤ 1 (0–100) em ≥ 95 %; toda divergência explicada (borda da janela de 24 h, último minuto incompleto, classe perto de 30 pontos) | sessão C |

**Sessão C (resumo; aprovação própria):**
- **Replay com regime:** `--entrada $W\cp300_preset5.csv --cliente PK2 --tags TAG22,…,TAG33 --perfis <Q3 da fase 3> --inicio <T0> --fim <TFim> --historico-causal --regime-combinado --permitir-falha-no-treino` mais os mesmos `--regime`/`--regime-mapa` da `combr`.
  - O `--permitir-falha-no-treino` é **obrigatório** aqui: o preset 2 está na janela móvel do regime. É o mesmo uso da 27.2 no preset 6.
  - O log do replay tem de mostrar `AVISO Trava TAG73 (janela movel do regime (antes do replay)): N min com TAG73 = 1 …`, com **N igual** ao `tag73_24h_antes_T0.txt` da fase 10. As duas contagens usam [`$T0` − 24 h, `$T0`).
- **Replay sem regime:** a mesma chamada, sem `--regime-combinado`, sem `--regime` e sem `--permitir-falha-no-treino`. Com `--perfis` não há treino e, sem regime, não há janela do regime para a trava conferir.
- **Comparação:** script de leitura no scratchpad, juntando o `ia_real_*.csv` (e a `regimeKey` do `.json`) com o CSV do replay.
- **Validade:** registrar como **validação no simulador**, não em planta.

## Rollback

Antes da fase 5 não há o que desfazer: o original continua intacto, e `$W` pode ser apagado depois.

- **(a) Desativar** (preferível; mantém as linhas para análise). **Com a API parada** e as conferências da fase 1:
  ```powershell
  & $Cad cadastrar-regimes --db "$R\ia_config.db" --cliente PK2 --desativar            # simulacao
  & $Cad cadastrar-regimes --db "$R\ia_config.db" --cliente PK2 --desativar --gravar
  ```
  - A saída mostra as 8 linhas com `Ativo=0`, e o provider passa a responder "A configuração de regime operacional está desativada" (global, como antes).
  - Vale **também** com `RegimeCombinado` ligado no appsettings: sem linha ativa, nada muda.
  - **Não** confie só em `-SemRegimeCombinado`: com as linhas ativas, ele deixa as bombas com o componente 1 e TAG24/TAG26 com regime.
  - Para voltar também o recorte causal ao estado de antes: subir com `-SemHistoricoCausal`.
- **(b) Remover as linhas:** `--remover` (simulação) e depois `--remover --gravar`. Apaga os 12 componentes e as 8 configurações do PK2 e não toca em mais nada (ensaiado na cópia em 18/11: tudo `IGUAL` ao estado inicial). Depois disso, uma nova carga é possível.
- **(c) Voltar ao estado exato do backup:** só se (a) e (b) falharem ou o banco estiver corrompido, como no rollback (b) do D3c. Perde tudo o que foi gravado depois da cópia, **inclusive as decisões do ensaio**: exporte-as antes (fase 10).
- **Código e configuração:** reverter o commit da sessão A volta o `appsettings.Development.json` e o script de subida. Isso não mexe nas linhas do banco, que saem por (a) ou (b).

**Regra geral:** em qualquer saída inesperada, pare, copie a saída e não tente de novo nem improvise. Até a fase 5, o original não foi alterado.
