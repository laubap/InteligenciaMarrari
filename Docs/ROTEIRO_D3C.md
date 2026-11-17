# Roteiro D3c (tarefa 37): backup do `ia_config.db`, JSON Q3 do `PerfisIa` e aplicação da migration T37

Hoje só li arquivos: o [BACKLOG.md](BACKLOG.md) (tarefa 35, Q3 da 27, D3/D3a/D3b da 37), a seção 10 do [MEDICAO_ETAPA0.md](MEDICAO_ETAPA0.md), o P45, [Stop-IAApi.ps1](../tools/Stop-IAApi.ps1), a [migration T37](../Migrations/20261117185507_T37_AddTagPerfilVersao.cs) e o [AppDbContextFactory.cs](../Data/AppDbContextFactory.cs). Não rodei a API, o `dotnet ef`, nenhum build e não abri o banco.

**Três pontos antes do roteiro:**
- O BACKLOG não tem uma seção própria do D3c, só "backup e aplicação no `ia_config.db`, sem código; o JSON Q3 na mesma parada". Montei o roteiro juntando a 35.0, a 35.1, a 35.2 e o Q3. O que não fazia parte do padrão está marcado como **[acréscimo]** e precisa da sua aprovação.
- Uma lição da 35.0: o `dotnet ef migrations list` abriu o banco original antes da cópia e o SQLite consolidou o `-wal` no `.db`. Por isso, aqui nenhum comando `ef` toca o original antes da fase 5. As conferências rodam em cópias, com `--connection`.
- O BACKLOG ainda diz que o D2b-2 está "sem commit", mas o `git log` mostra o `1a5a31d`. Dá para corrigir quando você registrar o D3c.

---

## Fase 0: preparação (não toca no banco; pode ser feita com a API rodando)

```powershell
$R   = 'C:\Users\Laura Marrari\Documents\IA MARRARI\IAApi_RECUPERADO'
$B   = 'C:\Users\Laura Marrari\Documents\IA MARRARI\backup_ia_config_2026-11-18_D3c'
$S   = "$R\tools\D3c"
$W   = Join-Path $R 'dados\d3c_20261118'
$T37 = '20261117185507_T37_AddTagPerfilVersao'
$RC5 = '20261113160248_RC5_AddTagRegimeComponente'
Set-Location $R

git status --short; git branch --show-current; git log -1 --oneline
New-Item -ItemType Directory -Path "$W\antes","$W\ensaio","$W\depois","$W\vazio" | Out-Null
dotnet build IAApi.csproj
dotnet ef migrations has-pending-model-changes --no-build
dotnet ef migrations script $RC5 $T37 --no-build -o "$W\t37.sql"
Select-String -Path "$W\t37.sql" -Pattern 'ALTER|DROP|ef_temp|UPDATE |DELETE '
Select-String -Path "$W\t37.sql" -Pattern 'CREATE|INSERT'
python --version
```

**Conferir:**
- `git status` vazio, branch `feat/intelligence-lab-e2e-validation` e HEAD = o commit do roteiro (o que criou `Docs/ROTEIRO_D3C.md` e `tools/D3c/d3c_ler_copia.py`).
- Build com 0 erros. O aviso `NU1903` já é conhecido.
- O `has-pending-model-changes` responde "No changes have been made…".
- No `t37.sql`:
  - a primeira busca não encontra nada;
  - a segunda encontra só três linhas: `CREATE TABLE "PerfisVersoesIa"`, `CREATE INDEX "IX_PerfisVersoesIa_ClienteId_TagName_DataVersao"` e `INSERT INTO "__EFMigrationsHistory"` com a T37.

**PARAR se:** houver mudança no git ou HEAD diferente (salvo um commit que não mexa em `Migrations/` nem em `Data/`), o build falhar, o modelo tiver mudanças pendentes ou o script SQL tiver qualquer outro comando.

O script abaixo já está no repositório, em `$S\d3c_ler_copia.py` (`tools/D3c/`), e vem no commit do roteiro; não precisa salvar de novo. Ele só lê (`mode=ro`), sempre numa cópia, e não imprime valores de linha.

```python
# Uso: python -I d3c_ler_copia.py ler <copia.db> <pasta> [--q3]
#      python -I d3c_ler_copia.py comparar <resumo_a.json> <resumo_b.json>
import sqlite3, sys, json, hashlib, pathlib

def ler(db, out, q3):
    out = pathlib.Path(out); out.mkdir(parents=True, exist_ok=True)
    con = sqlite3.connect(pathlib.Path(db).resolve().as_uri() + '?mode=ro', uri=True)
    q = lambda s: con.execute(s).fetchall()
    r = {'arquivo': str(pathlib.Path(db).resolve()),
         'integrity_check': q('PRAGMA integrity_check')[0][0],
         'journal_mode': q('PRAGMA journal_mode')[0][0],
         'migrations': [m for (m,) in q('SELECT MigrationId FROM "__EFMigrationsHistory" ORDER BY MigrationId')],
         'schema': [list(x) for x in q("SELECT type,name,tbl_name,sql FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' ORDER BY type,name")],
         'perfis_por_cliente': [list(x) for x in q('SELECT ClienteId, COUNT(*) FROM PerfisIa GROUP BY ClienteId ORDER BY ClienteId')],
         'tabelas': {}}
    for (t,) in q("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name"):
        h, n = hashlib.sha256(), 0
        for row in con.execute(f'SELECT * FROM "{t}" ORDER BY rowid'):
            h.update(repr(row).encode('utf-8')); n += 1
        r['tabelas'][t] = {'linhas': n, 'sha256': h.hexdigest()}
    (out / 'resumo.json').write_text(json.dumps(r, ensure_ascii=False, indent=1), encoding='utf-8')
    print('integrity_check =', r['integrity_check'], '| journal_mode =', r['journal_mode'])
    print('migrations =', len(r['migrations']), '| ultima =', r['migrations'][-1])
    print('PerfisVersoesIa existe =', 'PerfisVersoesIa' in r['tabelas'])
    print('perfis por cliente =', r['perfis_por_cliente'])
    for t, v in r['tabelas'].items(): print(f'  {t}: {v["linhas"]}')
    if q3:
        cur = con.execute("SELECT * FROM PerfisIa WHERE ClienteId = 'PK2' ORDER BY Id")
        cols = [d[0] for d in cur.description]
        linhas = [dict(zip(cols, row)) for row in cur]
        p = out / 'q3_PerfisIa_PK2.json'
        p.write_text(json.dumps({'origem': r['arquivo'], 'tabela': 'PerfisIa', 'clienteId': 'PK2',
                                 'colunas': cols, 'linhas': linhas}, ensure_ascii=False, indent=1), encoding='utf-8')
        print('Q3:', len(linhas), 'linhas,', len(cols), 'colunas, sha256 =', hashlib.sha256(p.read_bytes()).hexdigest().upper())
    con.close()

def comparar(a, b):
    A = json.load(open(a, encoding='utf-8')); B = json.load(open(b, encoding='utf-8'))
    for t in sorted(set(A['tabelas']) | set(B['tabelas'])):
        x, y = A['tabelas'].get(t), B['tabelas'].get(t)
        print(f"{'IGUAL    ' if x == y else 'DIFERENTE'} {t}: {x and x['linhas']} -> {y and y['linhas']}")
    sa = {tuple(s) for s in A['schema']}; sb = {tuple(s) for s in B['schema']}
    for s in sorted(sa - sb): print('SCHEMA SAIU  :', s[0], s[1])
    for s in sorted(sb - sa): print('SCHEMA ENTROU:', s[0], s[1])
    print('migrations:', len(A['migrations']), '->', len(B['migrations']),
          '| novas:', [m for m in B['migrations'] if m not in A['migrations']])

if __name__ == '__main__':
    if sys.argv[1] == 'ler': ler(sys.argv[2], sys.argv[3], '--q3' in sys.argv)
    elif sys.argv[1] == 'comparar': comparar(sys.argv[2], sys.argv[3])
```

## Fase 1: parar a API e conferir que parou (regra do P45)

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

**Conferir:**
- O `Stop` termina com saída 0. A saída 1 (sem arquivo de PID, por exemplo se a API subiu pelo `iniciar-ia.bat`) é aceitável se as três conferências abaixo estiverem limpas.
- Nenhum processo com IAApi.
- Nada escutando nas portas 5145 e 7295.
- Os arquivos que existem abrem em modo exclusivo. Anote quais existem.

**PARAR se:** o `Stop` sair com 2 (o PID não é a IAApi) ou 3 (o processo não terminou em 15 s). Também parar se aparecer um processo, uma porta em uso ou um arquivo `EM USO`. Nesse caso, espere e repita a fase inteira. Se não limpar, não continue. Feche também o DB Browser ou extensões SQLite que estejam com o banco aberto.

## Fase 2: cópia de segurança (padrão da 35.1)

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

**Conferir:** o `Compare-Object` não imprime nada, e o original e a cópia têm o mesmo número de arquivos e os mesmos tamanhos.

**PARAR se:** algum hash ou tamanho for diferente. Nesse caso, volte à fase 1.

## Fase 3: leitura da cópia e JSON Q3

```powershell
Get-ChildItem -LiteralPath $B -Filter 'ia_config.db*' | Copy-Item -Destination "$W\antes"
python -I "$S\d3c_ler_copia.py" ler "$W\antes\ia_config.db" "$W\antes" --q3
Copy-Item "$W\antes\q3_PerfisIa_PK2.json" $B
Get-FileHash -Algorithm SHA256 "$B\q3_PerfisIa_PK2.json" |
  ForEach-Object { '{0}  {1,12}  {2}' -f $_.Hash, (Get-Item $_.Path).Length, 'q3_PerfisIa_PK2.json' } |
  Add-Content -Encoding utf8 (Join-Path $B 'SHA256SUMS.txt')
```

**Conferir:**
- `integrity_check = ok`.
- `migrations = 33`, com última `20261113160248_RC5_AddTagRegimeComponente`.
- `PerfisVersoesIa existe = False`.
- `__EFMigrationsLock: 0`.
- `PerfisIa` com 13 linhas no total, como na 35.1. Anote a divisão por cliente.
- O Q3 tem o mesmo número de linhas do PK2 em `perfis por cliente`. O hash impresso deve bater com o que entrou no `SHA256SUMS.txt`.
- É esperado que `AnomaliasDetectadas` e `RuntimeRolloutSnapshots` tenham crescido por causa das sessões 6.0b e 6.0c.

**PARAR se:**
- `integrity_check` não for `ok`;
- houver outra migration pendente além da T37, ou a T37 já estiver aplicada;
- `PerfisVersoesIa` já existir;
- `__EFMigrationsLock` tiver linhas, porque o `update` ficaria esperando o lock;
- `PerfisIa` não tiver 13 linhas, ou aparecer um `ClienteId` inesperado (por exemplo `pk2` ou com espaço). Isso pode indicar treino depois de 17/11; entenda antes de seguir.

## Fase 4 [acréscimo]: ensaio da migration numa cópia

```powershell
# 4a. Provar que o --connection é respeitado: banco inexistente → todas Pending
dotnet ef migrations list --no-build --connection "Data Source=$W\vazio\ia_config.db"
# 4b. Na cópia
Get-ChildItem -LiteralPath $B -Filter 'ia_config.db*' | Copy-Item -Destination "$W\ensaio"
dotnet ef migrations list --no-build --connection "Data Source=$W\ensaio\ia_config.db"
dotnet ef database update $T37 --no-build --connection "Data Source=$W\ensaio\ia_config.db"
python -I "$S\d3c_ler_copia.py" ler "$W\ensaio\ia_config.db" "$W\ensaio"
python -I "$S\d3c_ler_copia.py" comparar "$W\antes\resumo.json" "$W\ensaio\resumo.json"
# 4c. O original não foi tocado
$h2 = Get-ChildItem -LiteralPath $R -Filter 'ia_config.db*' | Get-FileHash -Algorithm SHA256
Compare-Object $hO $h2 -Property Hash
```

**Conferir:**
- 4a: 34 migrations, todas `(Pending)`.
- 4b: só a T37 `(Pending)`. O `update` imprime `Applying migration '20261117185507_T37_AddTagPerfilVersao'. Done.`
- `comparar`:
  - tudo `IGUAL`, exceto `__EFMigrationsHistory 33 -> 34` e `PerfisVersoesIa None -> 0`;
  - `SCHEMA ENTROU` lista só a tabela `PerfisVersoesIa` e o índice `IX_PerfisVersoesIa_ClienteId_TagName_DataVersao`;
  - nenhum `SCHEMA SAIU`;
  - a lista de migrations novas tem só a T37.
- 4c: `Compare-Object` vazio.

**PARAR se:**
- a 4a não mostrar as 34 pendentes, porque aí o `--connection` não foi respeitado e o comando pode ter ido ao original;
- alguma outra tabela ficar `DIFERENTE`;
- algum objeto sair do schema;
- o original tiver mudado. Nesse caso, compare com a cópia como na 35.1 antes de qualquer outra coisa.

## Fase 5: aplicação no original

Repita as três conferências da fase 1 (processo, portas, abertura exclusiva) e o `Compare-Object $hO` com o hash atual. Depois:

```powershell
dotnet ef database update $T37 --no-build
```

**Conferir:** a saída é exatamente `Applying migration '20261117185507_T37_AddTagPerfilVersao'. Done.` O alvo é explícito, como na 35.1.

**PARAR se:** aparecer qualquer erro ou outra migration. Não repita o comando: vá para "Rollback" e analise primeiro.

## Fase 6: conferência depois da aplicação

```powershell
dotnet ef migrations list --no-build
Get-ChildItem -LiteralPath $R -Filter 'ia_config.db*' | Copy-Item -Destination "$W\depois"
python -I "$S\d3c_ler_copia.py" ler "$W\depois\ia_config.db" "$W\depois"
python -I "$S\d3c_ler_copia.py" comparar "$W\antes\resumo.json"  "$W\depois\resumo.json"
python -I "$S\d3c_ler_copia.py" comparar "$W\ensaio\resumo.json" "$W\depois\resumo.json"
```

**Conferir:**
- Nenhuma `(Pending)` e a última migration é a T37.
- `integrity_check = ok`.
- A comparação `antes → depois` dá o mesmo resultado da fase 4, e `PerfisIa` fica `IGUAL` (o Q3 continua válido).
- A comparação `ensaio → depois` dá tudo `IGUAL`, sem diferença de schema.
- É esperado que o `-wal` e o `-shm` do original sumam: o EF consolida o `-wal` ao fechar, como na 35.1.

**PARAR se:** algo diferente disso aparecer. Nesse caso, avalie o rollback (a).

Depois:
- não suba a API sem uma aprovação própria;
- guarde `$B` também fora da máquina (regra do Q3);
- registre o resultado no BACKLOG, numa seção "D3c" com hashes, contagens e saídas. A edição do documento precisa da sua aprovação;
- tire os avisos "⚠️ Até o D3c" do D3a e do D3b.

## Fase 7: conferência na próxima sessão com a API (padrão da 35.2; aprovação própria)

- **No log da sessão:** `Select-String -Path <log> -Pattern 'no such table|PerfisVersoesIa|T37_AddTagPerfilVersao|SQLite Error'` deve dar **0** linhas. Também devem continuar `Preparation.RegimeBaseline` com `Succeeded` e "Baseline estatístico: global" em todas as predições.
- **Só leitura:** `GET /api/tags/perfis/PK2/<TAG>` deve dar `200` com `versaoAnterior: null`. Essa rota só lê o banco.
- **Não chamar** `treinar-perfil`, `retreinar-perfil`, gravação nem `restaurar-anterior`, porque mudam a decisão. Isso é a 27.5.

## Rollback

Antes da fase 5 não há o que desfazer: o original continua intacto e `$W` pode ser apagado depois.

- **(a) Desfazer só a T37** (preferível). Com a API parada e as conferências da fase 1 feitas:
  ```powershell
  dotnet ef database update 20261113160248_RC5_AddTagRegimeComponente --no-build
  dotnet ef migrations list --no-build
  ```
  - O `list` deve mostrar a T37 `(Pending)`.
  - O `Down` só apaga `PerfisVersoesIa` (`DropTable`) e não toca em `PerfisIa`. Perdem-se apenas as versões gravadas depois.
  - Confira com uma cópia nova e `comparar` contra `$W\antes\resumo.json`: tudo igual, exceto o que a API gravou nesse meio-tempo.
  - **Efeito:** com o código atual, `treinar-perfil` sem período, `retreinar-perfil`, a gravação simulada, o `GET` e o voltar de uma tag com perfil voltam a dar `500` (decisão 3 do D3). A predição não é afetada.
- **(b) Voltar ao estado exato do backup** (só se a opção (a) falhar ou o banco estiver corrompido). Perde tudo o que foi gravado depois da cópia, como anomalias e snapshots:
  1. Com a API parada, mova o `ia_config.db`, o `-wal` e o `-shm` atuais para uma pasta de quarentena. Não misture com os arquivos da cópia.
  2. Copie os arquivos `ia_config.db*` de `$B` para `$R`.
  3. Confira o `Get-FileHash` com o `SHA256SUMS.txt` **antes** de abrir o banco, porque abrir consolida o `-wal` e muda o hash.
- **(c) Dados de perfil:** o D3c não altera `PerfisIa`. O JSON Q3 serve para a 27.5 e a 27.6. O script de `UPDATE` gerado a partir dele ainda **não existe**; precisa ser escrito e aprovado antes da 27.5.

**Regra geral:** em qualquer saída inesperada, pare, copie a saída e não tente de novo nem improvise. Até a fase 5, o original não foi alterado.
