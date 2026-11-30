# Roteiro T43–T46 no `ia_config.db`: ensaio na cópia (45.7) e rascunho do banco real (1/12)

**Situação: só plano (26/11/2026), com as decisões D1 a D6 da responsável tomadas em 26/11 e a D3 fechada em 27/11 (seção "Decisões").** Nada foi executado: não rodei a API, nenhum `dotnet ef`, o `cadastrar-regras` nem o banco. Cada fase precisa da aprovação da responsável no dia. O ensaio (parte A, **segunda, 30/11**) muda só cópias; o banco real (parte B, **terça, 1/12**) muda a detecção do PK2 em Development.

**O que li para montar o roteiro:**
- os roteiros anteriores, [ROTEIRO_D3C.md](ROTEIRO_D3C.md) e [ROTEIRO_RC12.md](ROTEIRO_RC12.md), cujas fases 0 a 3 e o rollback são reaproveitados aqui;
- as tarefas 43, 44, 45 (45.4, 45.4b, 45.5R, 45.RT) e 46 (46.1, 46.2, 46.4) do [BACKLOG.md](BACKLOG.md);
- o [README do cadastro](../config/regras/README.md), o §2.7 do [README da ferramenta](../tools/Cp300OfflineReplay/README.md) e o `config/regras/regras_PK2.json`;
- as rotas `api/tags/configurar`, `api/tags/contexto`, `api/tags/treinar-perfil`, `api/equipamentos`, `api/relacoes-tags` e `api/regras-tags`;
- só os nomes das chaves do `appsettings.Development.json`, sem a string de conexão.

Marcação usada: **[código]** confirmado no código; **[histórico a validar]** vem do BACKLOG e é conferido na fase A3; **[inferência]** não verificado.

---

## Pontos antes do roteiro

1. **Estado esperado do banco real [histórico a validar]:**
   - 34 migrations, a última a T37 (D3c, 18/11);
   - regimes do PK2 gravados na RC-12 (19/11): 8 configurações e 12 componentes;
   - `TagsIaConfig` do PK2 só com a TAG22–TAG33 (12 tags; fase 3 da RC-12).
   - **Pendentes no repositório [código]:** 6 migrations, nesta ordem: `T43_AddRegrasTag`, `T43_A5_SomenteEvidenciaIndependente`, `T44_BalancoMassa`, `T45_RelacaoTags`, `T45_5_RotulosEstados` e `T46_RelacaoDinamica`. Depois delas, o banco fica com **40**. Nenhuma foi aplicada em banco real. Todas são só aditivas.

2. **O `cadastrar-regras` recusa o arquivo do PK2 como está [código, README §2.7]:**
   - **(a) Seção `relacoesTags`:** o arquivo inteiro é recusado. A fase A0 gera uma cópia sem a seção. As relações são criadas pela API ou pela tela (decisão 3 da 45.P).
   - **(b) Tag fora de `TagsIaConfig`:** o arquivo tem regras para **8 tags que não são monitoradas** no banco real: TAG34–TAG37 (faixa e "só regras"), TAG40 (contador), TAG42, TAG43 e TAG45 (estado). A detecção também exige **perfil treinado** para avaliar uma tag (decisão 3 da 43, `PredictionService`). Para as regras dessas tags funcionarem ao vivo, antes do cadastro é preciso, pela API:
     - criar a tag monitorada (`POST api/tags/configurar`);
     - gravar o tipo (`POST api/tags/contexto`, `tipoRepresentacao`: `contador` na TAG40, `digital` na TAG42/43/45);
     - treinar o perfil (`POST api/tags/treinar-perfil`: simular com período e gravar pelo `simulacaoId`). **Treinar perfil exige aprovação** (CLAUDE.md) e fala com o Bridge.
   - **(c) Equipamento inexistente:** os 3 equipamentos (`Bomba B-01`, `Bomba B-02`, `Válvula de entrada XV-01`) precisam existir em `EquipamentosIa` do PK2. A fase A3 lista o que existe; o que faltar é criado por `POST api/equipamentos`.
   - **(d) Carga única:** um cliente que já tem alguma regra é recusado. Para acrescentar depois, é preciso `--remover` e recarregar tudo.
   - **Decisão D1 (26/11): lote completo**, com as 8 tags novas monitoradas e com perfil. O lote mínimo (faixa da TAG22–TAG33 e balanço) fica só como saída, se o treino de alguma tag for recusado (fase A5).

3. **Custo do ciclo [inferência]:** 8 tags monitoradas a mais são ~67 % a mais de tags no PK2. Na RC-12, o ciclo médio já foi de 14,4 s, com falta de memória à tarde. Somam-se ainda as buscas do balanço (2 vazões) e das 3 relações (4 tags cada). O ensaio mede o ciclo antes do dia 1/12.

4. **Chaves só em Development e só para o PK2:**
   - `ValorCongelado`, `EstadoEquipamento`, `FaixaValida`, `ContadorVida`, `BalancoMassa` e `RelacaoTags`, cada uma com `Habilitado = true` e `ClientesHabilitados = ["PK2"]`;
   - o `RegimeCombinado` (e o `HistoricoCausal`) **já estão ligados** em Development desde a RC-12: só se confere.
   - **No ensaio:** as chaves vão por variável de ambiente, só na janela do PowerShell, sem nada em disco.
   - **No dia 1/12:** vão para o `appsettings.Development.json` num commit próprio (bloco na fase B0).
   - **Atenção [código]:** com a chave ligada, um parâmetro inválido derruba a subida (`ValidateOnStart`). O valor congelado vale para **todas** as tags contínuas do PK2, com os padrões da chave: a A1.2 (ajuste por tag) não foi feita, e o PK2 não tem linhas de congelado. **D5 (26/11): ligar assim mesmo.**

5. **API apontada para a cópia (ensaio) [código + inferência]:**
   - O banco é `Data Source=ia_config.db`, caminho relativo e fixo no código, resolvido a partir do diretório atual do processo [inferência sobre o SQLite].
   - Para o ensaio, a API sobe com o **diretório atual na pasta da cópia** e `--contentRoot` no repositório (para achar os `appsettings`), na porta 5145.
   - **A confirmar na fase A5:** o hash do original não muda, e as linhas novas aparecem na cópia.
   - **A API do ensaio conversa com o Bridge** (o serviço de monitoramento sobe junto, e o treino e as relações buscam histórico). **D4 (26/11): autorizado para segunda, 30/11.**

6. **Ferramentas:**
   - o `tools/D3c/d3c_ler_copia.py` (leitura e comparação das cópias) já existe;
   - a lista de tags, equipamentos e regras do PK2 sai do `--listar` dos dois subcomandos e de uma consulta só leitura (`mode=ro`) na fase A3;
   - nada novo precisa ser escrito no repositório.

---

## O que ter em mãos

| Item | Para quê | Fase |
|---|---|---|
| Aprovação no dia, por fase (ensaio e banco real separados) | regras do CLAUDE.md | todas |
| Decisões D1 a D6 (tomadas em 26/11; abaixo) | escopo do cadastro | A0 |
| Bridge e simulador no ar | treino dos perfis e prévia das relações | A5, A8, B6, B8 |
| **Período da D2, 26/11 09:00 → 27/11 09:00, conferido** pelo gabarito no CSV exportado em 27/11: TAG73 = 0 em todos os minutos, nenhum preset e nenhuma injeção (a 46.V começa depois das 09:00 de 27/11); o mesmo período serve para os perfis das 8 tags e para as relações | treino dos perfis e prévia das relações | A0 (portão), A5, A8, B6, B8 |
| O período ainda no histórico do PSi4 em 30/11 e em 1/12 (4 a 5 dias depois) | treino e prévia | A5, B6 |
| Janela com a API e o LiveMonitor parados (~1 h no ensaio, ~1 h no dia) | migrations e cadastro (P45) | A1, B1 |
| PC com memória livre (lição da RC-12: fechar programas pesados; Bridge e API em janelas próprias, fora do VS Code; sem o Dump) | ciclo | A7, B7 |
| Espaço para 2 cópias do banco e um backup fora da máquina | backup | A2, B2 |
| Este roteiro e o resultado do ensaio, com os números anotados | conferência do dia | B |
| ~~Resultado da 46.V, se for criar as relações dinâmicas TAG34–TAG37~~ **D3 decidida em 27/11: sim** (46.V no BACKLOG) | D3 | A8, B8 |
| R5b da 45.6 pronta, se as relações forem criadas pela tela | relações | A7, B8 |

## Decisões da responsável (26/11)

- **D1. Lote do cadastro: completo.** Cria e treina as 8 tags novas e depois carrega o arquivo inteiro, sem as relações. Saída, se o treino de alguma tag for recusado na A5: tirar só as regras daquela tag do arquivo gerado (e, se for a TAG34–TAG37, também do "só regras"); o lote mínimo fica como último recurso.
- **D2. Período de treino dos perfis e das relações: 26/11/2026 09:00 → 27/11/2026 09:00** (24 h; recorte `[inicio, fim)`; sem preset nem falha pelo que a responsável sabe).
  - **Portão (fase A0):** a responsável confere pelo gabarito no CSV de 27/11 antes de usar: TAG73 = 0 nos 1.440 minutos e nenhum preset no intervalo.
  - **Se o portão falhar:** não treinar nem calibrar com esse período. Escolher outro com a responsável antes da A5.
  - Usado em: perfis das 8 tags (A5, B6), relações da TAG25 (A8, B8) e relações dinâmicas da D3 (A8, B8).
- ~~**D3. Relações dinâmicas TAG34–TAG37 em 1/12: sim, se a 46.V passar.** Elas também dependem das TAG34–TAG37 monitoradas com perfil (D1). Se a 46.V não passar, só as 3 relações estáticas da TAG25.~~
- **D3 (decisão da responsável, 27/11): SIM. As 4 relações de temperatura (TAG34–TAG37) entram na demo.** São aplicadas no **passo A8**, pela API ou pela tela, e não pelo arquivo de regras; na parte B, de novo na B8.
  - **Motivo:** a 09 passou na validação cega (TAG37 +38); na 08, na configuração da demo (treino D2), o aviso veio 3 min antes do desarme; com a calibração da validação (P1+P2), 7 min; 0 falsos das classes (b) e (c). **30/11: mantém o treino D2** (fixado em 26/11). Detalhe na "46.V Resultado" do `Docs/BACKLOG.md`.
  - Continuam dependendo das TAG34–TAG37 monitoradas com perfil (D1, fase A5) e da migration T46 (fase A4).
- **D4. API do ensaio apontada para a cópia, com o Bridge: autorizada para segunda, 30/11.**
- **D5. Valor congelado ligado para o PK2 inteiro: sim.** Vale para todas as tags contínuas, com os padrões. A A1.1 mediu 0 falsos ganhos no replay; ao vivo, é a primeira vez.
- **D6. Datas: ensaio em 30/11** (junto com a R5b da 45.6), **banco real em 1/12.**

## Tempo por fase

| Fase | Ensaio (A) | Banco real (B) |
|---|---|---|
| 0 Preparação (sem banco) | 20 min | 15 min (+ commit das chaves) |
| 1 Parar a API | 5 min | 5 min |
| 2 Backup | 5 min | 5 min |
| 3 Leitura da cópia | 10 min | 10 min |
| 4 Migrations | 10 min (cópia) | 10 min (ensaio da cópia do dia + original) |
| 5 Tags, equipamentos e perfis pela API | 45–60 min | 45–60 min |
| 6 `cadastrar-regras` | 10 min | 15 min (cópia do dia + original) |
| 7 Subida com as chaves e conferência | 30 min | 30 min |
| 8 Relações pela API ou pela tela | 40 min (20 + 20 da D3) | 40 min (20 + 20 da D3) |
| 9 Acompanhamento / ensaio do rollback | 20 min (rollback na cópia) | 60 min de operação acompanhada |
| **Total** | **~3 h 20 min** (com a D3) | **~3 h 50 min** (com a D3) |

---

# Parte A: ensaio numa cópia (45.7)

## Fase A0: preparação (não toca no banco; pode ser com a API rodando)

```powershell
$R    = 'C:\Users\Laura Marrari\Documents\IA MARRARI\IAApi_RECUPERADO'
$B    = 'C:\Users\Laura Marrari\Documents\IA MARRARI\backup_ia_config_2026-11-30_T43T46'
$S    = "$R\tools\D3c"
$W    = Join-Path $R 'dados\t43t46_20261130'
$Cad  = "$R\tools\Cp300OfflineReplay\bin\Debug\net10.0\IAApi.Cp300OfflineReplay.exe"
$T37  = '20261117185507_T37_AddTagPerfilVersao'
$T46  = '20261126171245_T46_RelacaoDinamica'
Set-Location $R

git status --short; git branch --show-current; git log -1 --oneline
New-Item -ItemType Directory -Path "$W\antes","$W\ensaio","$W\vazio","$W\logs","$W\rollback" | Out-Null
dotnet build IAApi.csproj
dotnet build tools\Cp300OfflineReplay\IAApi.Cp300OfflineReplay.csproj
dotnet ef migrations has-pending-model-changes --no-build
dotnet ef migrations script $T37 $T46 --no-build -o "$W\t43_t46.sql"
Select-String -Path "$W\t43_t46.sql" -Pattern 'DROP|ef_temp|UPDATE |DELETE '
Select-String -Path "$W\t43_t46.sql" -Pattern 'ALTER TABLE'
Select-String -Path "$W\t43_t46.sql" -Pattern 'CREATE TABLE|CREATE (UNIQUE )?INDEX'
Get-FileHash -Algorithm SHA256 config\regras\regras_PK2.json
```

**Portão da D2 (26/11 09:00 → 27/11 09:00), antes de qualquer treino ou prévia.** Só lê o CSV exportado em 27/11 (o mesmo método da fase 10 da RC-12):

```powershell
$inv = [Globalization.CultureInfo]::InvariantCulture
$D2i = [datetime]'2026-11-26 09:00'; $D2f = [datetime]'2026-11-27 09:00'
$tag73 = Import-Csv '<CSV exportado em 27/11>' | Where-Object { $_.TagName -eq 'TAG73' } |
  Where-Object { $t = [datetime]::Parse($_.DataHora, $inv); $t -ge $D2i -and $t -lt $D2f }
'TAG73 no periodo da D2: {0} pontos, {1} minutos com valor >= 0,5' -f @($tag73).Count,
  @($tag73 | Where-Object { [double]::Parse($_.Valor, $inv) -ge 0.5 }).Count | Tee-Object "$W\portao_D2.txt"
```

- **Esperado:** ~1.440 pontos e **0** minutos com TAG73 = 1; a responsável confirma que nenhum preset rodou no intervalo.
- **PARAR (não treinar nem calibrar) se:** algum minuto com TAG73 = 1, muitos pontos faltando ou preset no intervalo. Escolher outro período com a responsável e trocar as datas nas fases A5, A8, B6 e B8.

**Gerar a cópia do arquivo sem `relacoesTags`** (D1: lote completo; a opção `--minimo` fica só como último recurso). O script fica no scratchpad da sessão; o arquivo versionado não muda:

```python
# python -I sem_relacoes.py <entrada> <saida> [--minimo]
import json, re, sys
t = open(sys.argv[1], encoding='utf-8').read()
t = re.sub(r'(?m)^\s*//.*$', '', t); t = re.sub(r',(\s*[\]}])', r'\1', t)   # comentarios de linha inteira e virgula final
d = json.loads(t)
antes = {k: len(v) for k, v in d.items() if isinstance(v, list)}
d.pop('relacoesTags', None)
if '--minimo' in sys.argv:
    monitoradas = {f'TAG{n}' for n in range(22, 34)}           # as 12 de TagsIaConfig (conferir na fase A3)
    for k in list(d):
        if isinstance(d[k], list):
            d[k] = [x for x in d[k] if x['tag'] in monitoradas and k != 'somenteEvidenciaIndependente']
            if not d[k]: d.pop(k)
json.dump(d, open(sys.argv[2], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('antes:', antes); print('depois:', {k: len(v) for k, v in d.items() if isinstance(v, list)})
```

**Conferir:**
- `git status` vazio, a branch do dia e HEAD com os commits da T46.4 e da 45.RT.
- Os dois builds com 0 erros e o modelo sem mudanças pendentes.
- No `t43_t46.sql`:
  - **nenhum** `DROP`, `ef_temp`, `UPDATE` ou `DELETE`. **[A confirmar no script]** a `A5` (coluna com padrão) e a `T45_5`/`T46` (colunas nulas) devem sair como `ALTER TABLE … ADD`, sem reconstruir a tabela. Se aparecer `ef_temp`, o SQLite está reconstruindo uma tabela: PARAR e analisar;
  - `ALTER TABLE` só em `TagsIaConfig` (1, A5), `TagsEstadosEquipamentoIa` (1, T45_5), `TagsRelacoesIa` (3) e `TagsRelacoesVersoesIa` (3) (T46);
  - `CREATE TABLE` de 7 tabelas: `TagsContadoresVidaIa`, `TagsEstadosEquipamentoIa`, `TagsFaixasValidasIa`, `TagsValoresCongeladosIa`, `TagsBalancosMassaIa`, `TagsRelacoesIa` e `TagsRelacoesVersoesIa`;
  - 10 índices, `IX_…ClienteId_TagName` (5 tabelas de regra), `IX_TagsRelacoesIa_ClienteId_TagName_Nome`, `IX_TagsRelacoesVersoesIa_ClienteId_RelacaoIaId` e 3 de `EquipamentoIaId`;
  - 6 `INSERT INTO "__EFMigrationsHistory"`.
- Cópia sem relações: `depois` igual a `antes` sem `relacoesTags`: contador 1, estado 3, faixa 16, só regras 4, balanço 1. No mínimo: faixa 12 e balanço 1.

**PARAR se:** git diferente, build falhar, modelo pendente ou o script SQL tiver qualquer outro comando.

## Fase A1: parar a API e conferir que parou (P45; igual à fase 1 do D3c)

Os mesmos comandos da fase 1 do [ROTEIRO_D3C.md](ROTEIRO_D3C.md): `Stop-IAApi.ps1 -Diagnostico`, `Stop-IAApi.ps1`, processo, portas 5145/7295 e abertura exclusiva dos `ia_config.db*`. Feche também o LiveMonitor, o DB Browser e as extensões SQLite.

**PARAR se:** o `Stop` sair com 2 ou 3, ou houver processo, porta ou arquivo `EM USO`.

## Fase A2: cópia de segurança (padrão da 35.1, do D3c e da RC-12)

Os mesmos comandos da fase 2 do D3c, com o `$B` do dia: criar `$B`, copiar `ia_config.db*`, `$hO`/`$hC`, `Compare-Object` vazio e `SHA256SUMS.txt`.

**PARAR se:** algum hash ou tamanho for diferente.

## Fase A3: leitura da cópia

```powershell
Get-ChildItem -LiteralPath $B -Filter 'ia_config.db*' | Copy-Item -Destination "$W\antes"
python -I "$S\d3c_ler_copia.py" ler "$W\antes\ia_config.db" "$W\antes" --q3
& $Cad cadastrar-regimes --db "$W\antes\ia_config.db" --cliente PK2 --listar | Tee-Object "$W\antes\regimes.txt"
# Tags monitoradas e equipamentos do PK2 (so leitura; nomes de configuracao, nao valores de processo)
python -I -c "import sqlite3,pathlib,sys; c=sqlite3.connect(pathlib.Path(sys.argv[1]).resolve().as_uri()+'?mode=ro',uri=True); q=lambda s:[r[0] for r in c.execute(s)]; print('TagsIaConfig PK2:',q(\"SELECT TagName||':'||IaAtiva FROM TagsIaConfig WHERE ClienteId='PK2' ORDER BY TagName\")); print('PerfisIa PK2:',q(\"SELECT TagName FROM PerfisIa WHERE ClienteId='PK2' ORDER BY TagName\")); print('EquipamentosIa PK2:',q(\"SELECT Id||':'||Nome FROM EquipamentosIa WHERE ClienteId='PK2' ORDER BY Id\")); print('TagsContextoIa PK2:',q(\"SELECT TagName||':'||IFNULL(TipoRepresentacao,'-') FROM TagsContextoIa WHERE ClienteId='PK2' ORDER BY TagName\"))" "$W\antes\ia_config.db" | Tee-Object "$W\antes\pk2.txt"
```

Nomes das tabelas conferidos no `AppDbContext` [código]: `TagsIaConfig`, `PerfisIa`, `EquipamentosIa` e `TagsContextoIa` (sem `ToTable` próprio, o nome é o do `DbSet`).

**Conferir (anote cada número):**
- `integrity_check = ok`, `__EFMigrationsLock: 0`.
- `migrations = 34`, última T37 [histórico a validar]. Se houver menos, outra migration está pendente: PARAR e decidir.
- Nenhuma tabela da T43–T46 existe (`TagsFaixasValidasIa` etc. ausentes).
- Regimes: 8 configurações e 12 componentes do PK2, ativos (RC-12).
- `TagsIaConfig` do PK2: anote a lista. Esperado: `PK2.TAG22` a `PK2.TAG33` [histórico a validar]. Se alguma das 8 tags novas já existir, ela sai da fase A5.
- `PerfisIa` do PK2: as mesmas 12 tags.
- `EquipamentosIa` do PK2: anote quais dos 3 nomes existem.

**PARAR se:** integridade, lock ou migrations diferentes do esperado, ou regime ausente/inativo (a RC-12 mudou sem registro).

## Fase A4: migrations na cópia

```powershell
dotnet ef migrations list --no-build --connection "Data Source=$W\vazio\ia_config.db"      # prova do --connection
Get-ChildItem -LiteralPath $B -Filter 'ia_config.db*' | Copy-Item -Destination "$W\ensaio"
dotnet ef migrations list --no-build --connection "Data Source=$W\ensaio\ia_config.db"
dotnet ef database update $T46 --no-build --connection "Data Source=$W\ensaio\ia_config.db"
python -I "$S\d3c_ler_copia.py" ler "$W\ensaio\ia_config.db" "$W\ensaio\m"
python -I "$S\d3c_ler_copia.py" comparar "$W\antes\resumo.json" "$W\ensaio\m\resumo.json"
Compare-Object $hO (Get-ChildItem -LiteralPath $R -Filter 'ia_config.db*' | Get-FileHash -Algorithm SHA256) -Property Hash
```

**Conferir:**
- Banco vazio: 40 migrations, todas `(Pending)`.
- Cópia: só as 6 da T43–T46 `(Pending)`. O `update` aplica as 6, na ordem, e termina com `Done.`.
- `comparar`:
  - `__EFMigrationsHistory 34 -> 40`;
  - tabelas novas `None -> 0`: as 7 da fase A0;
  - `TagsIaConfig` fica `DIFERENTE` com o **mesmo número de linhas** (a coluna nova muda a linha lida; todas com `SomenteEvidenciaIndependente = 0`);
  - o resto `IGUAL`, inclusive `PerfisIa`, regimes e anomalias;
  - schema: entram as 7 tabelas e os 10 índices; `TagsIaConfig` sai e entra (o `sql` muda pelo `ALTER`); nada mais sai.
- Original intocado (`Compare-Object` vazio).

**PARAR se:** outra tabela ficar `DIFERENTE`, mudar o número de linhas de `TagsIaConfig`, algum objeto sair do schema sem voltar ou o original mudar.

## Fase A5: tags, equipamentos e perfis pela API apontada para a cópia (D1 completo; D4 autorizada para 30/11; período da D2 depois do portão)

A API sobe só nesta janela, na porta 5145, com a cópia como diretório atual. As chaves de regra continuam **desligadas** nesta fase.

```powershell
Set-Location "$W\ensaio"
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS        = 'http://localhost:5145'
Start-Process dotnet -ArgumentList "`"$R\bin\Debug\net10.0\IAApi.dll`"","--contentRoot","`"$R`"" `
  -RedirectStandardOutput "$W\logs\api_ensaio.log" -RedirectStandardError "$W\logs\api_ensaio.err" -PassThru |
  Tee-Object -Variable apiEnsaio
Set-Location $R
$U = 'http://localhost:5145/api'
Invoke-RestMethod "$U/regras-tags/PK2"            # deve responder 200 e [] (tabelas vazias, chaves desligadas)
```

**[A confirmar]** o caminho do `IAApi.dll` (Debug ou Release) e se o `--contentRoot` basta para os `appsettings`. Se o log mostrar um banco criado do zero (`EnsureCreated`/migrations aplicadas na pasta errada) ou a API não subir, pare a API e PARE a fase.

**Prova de que a API usa a cópia:** anote `(Get-Item "$W\ensaio\ia_config.db").LastWriteTime`, rode o primeiro `POST` abaixo e confira que a data da cópia mudou e o `Compare-Object $hO` do original continua vazio.

Depois, na ordem:

1. **Equipamentos que faltaram na A3** (nomes exatos do arquivo de regras):
   ```powershell
   foreach ($n in 'Bomba B-01','Bomba B-02','Válvula de entrada XV-01') {   # so os ausentes
     Invoke-RestMethod -Method Post "$U/equipamentos" -ContentType 'application/json; charset=utf-8' `
       -Body (@{ clienteId='PK2'; nome=$n } | ConvertTo-Json) }
   ```
2. **Tags monitoradas, primeiro com `iaAtiva = false`** (o monitor não tenta avaliar a tag sem perfil [inferência; conferir no log]):
   ```powershell
   $novas = 'PK2.TAG34','PK2.TAG35','PK2.TAG36','PK2.TAG37','PK2.TAG40','PK2.TAG42','PK2.TAG43','PK2.TAG45'
   foreach ($t in $novas) { Invoke-RestMethod -Method Post "$U/tags/configurar" -ContentType 'application/json' `
       -Body (@{ clienteId='PK2'; tagName=$t; iaAtiva=$false } | ConvertTo-Json) }
   ```
3. **Tipo da tag:** `contador` na TAG40 e `digital` na TAG42/43/45 (`POST $U/tags/contexto` com `clienteId`, `tagName` e `tipoRepresentacao`). **[A confirmar]** que o `SalvarAsync` não apaga outros campos de um contexto que já exista (na A3 não há contexto dessas tags [histórico a validar]).
4. **Perfil por tag:** simular com o período da D2 e gravar pelo `simulacaoId`:
   ```powershell
   foreach ($t in $novas) {
     $s = Invoke-RestMethod -Method Post "$U/tags/treinar-perfil" -ContentType 'application/json' `
            -Body (@{ clienteId='PK2'; tagName=$t; inicio='2026-11-26T09:00:00'; fim='2026-11-27T09:00:00' } | ConvertTo-Json)
     $s | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 "$W\logs\perfil_sim_$($t).json"
     # conferir bloqueios/avisos antes de gravar
     Invoke-RestMethod -Method Post "$U/tags/treinar-perfil" -ContentType 'application/json' `
       -Body (@{ clienteId='PK2'; tagName=$t; simulacaoId=$s.simulacaoId; gravar=$true } | ConvertTo-Json) }
   ```
5. **Ligar as tags:** o mesmo `POST $U/tags/configurar` com `iaAtiva = $true`.
6. Parar a API do ensaio: `Stop-Process -Id $apiEnsaio.Id` e conferir a porta 5145 livre.

**Conferir:**
- Cada simulação sem bloqueio. Avisos anotados: o simulador tem contador e estado com pouca variação, e na A2/A3 o `simular-perfis` aceitou essas tags com 24 h limpas.
- 8 gravações com `200`.
- Na cópia (`ler` + `comparar` com a A4): `TagsIaConfig` +8 linhas, `PerfisIa` +8, `TagsContextoIa` +4 (ou o que a rota grava), `EquipamentosIa` + os que faltavam, `PerfisVersoesIa` sem versão nova (perfil novo não tem versão anterior [inferência]), anomalias e snapshots crescendo (o monitor rodou), e o resto `IGUAL`.
- Original intocado.

**PARAR se:** alguma simulação for bloqueada (treino recusado para contador ou estado é o risco já registrado na 43). Nesse caso, a tag fica fora: anote, e no D1 ela sai do arquivo de regras.

## Fase A6: `cadastrar-regras` na cópia (API parada)

```powershell
$Arq = "$W\regras_PK2_sem_relacoes.json"         # D1: lote completo
& $Cad cadastrar-regras --db "$W\ensaio\ia_config.db" --cliente PK2 --arquivo config\regras\regras_PK2.json   # tem de recusar (relacoesTags), codigo 2
& $Cad cadastrar-regras --db "$W\ensaio\ia_config.db" --cliente PK2 --arquivo $Arq                             # simulacao
& $Cad cadastrar-regras --db "$W\ensaio\ia_config.db" --cliente PK2 --arquivo $Arq --gravar | Tee-Object "$W\ensaio\cadastro_regras.txt"
& $Cad cadastrar-regras --db "$W\ensaio\ia_config.db" --cliente PK2 --arquivo $Arq --gravar                    # carga unica: recusa, codigo 1
& $Cad cadastrar-regras --db "$W\ensaio\ia_config.db" --cliente PK2 --listar | Tee-Object "$W\ensaio\listar_regras.txt"
python -I "$S\d3c_ler_copia.py" ler "$W\ensaio\ia_config.db" "$W\ensaio\r"
python -I "$S\d3c_ler_copia.py" comparar "$W\ensaio\m\resumo.json" "$W\ensaio\r\resumo.json"
```

**Conferir:**
- Arquivo versionado recusado (código 2, nada feito).
- Simulação: nomes com o prefixo `PK2.`, os 3 equipamentos achados e `SIMULACAO: nada foi gravado`.
- Gravação (D1 completo): `TagsFaixasValidasIa 0 -> 16`, `TagsContadoresVidaIa 0 -> 1`, `TagsEstadosEquipamentoIa 0 -> 3` (com `Rotulos=…` no `--listar`), `TagsBalancosMassaIa 0 -> 1` (`PK2.TAG22`, `PK2.TAG26=+1;PK2.TAG25=-1`), `TagsValoresCongeladosIa 0`, `TagsRelacoesIa 0`; `TagsIaConfig` `DIFERENTE` com 4 tags `somente-evidencia` (TAG34–TAG37). No D1 mínimo: faixa 12, balanço 1, o resto 0.
- 2ª gravação recusada (código 1).
- O resto `IGUAL`; sem mudança de schema.

**PARAR se:** recusa por tag, equipamento ou tag proibida; números diferentes; outra tabela mudar.

## Fase A7: API na cópia com as chaves ligadas (variáveis de ambiente) e conferência

Mesma subida da A5, com as chaves só na janela:

```powershell
foreach ($c in 'ValorCongelado','EstadoEquipamento','FaixaValida','ContadorVida','BalancoMassa','RelacaoTags') {
  Set-Item "env:AnomalyDetection__${c}__Habilitado" 'true'
  Set-Item "env:AnomalyDetection__${c}__ClientesHabilitados__0" 'PK2' }
# RegimeCombinado e HistoricoCausal vem do appsettings.Development.json (conferir que nao foram desligados)
```

Depois de **15 minutos**:

```powershell
$log = "$W\logs\api_ensaio.log"
Select-String -Path $log -Pattern 'no such table|no such column|SQLite Error|Failed executing DbCommand|OptionsValidationException' | Measure-Object
Select-String -Path $log -Pattern 'REGRAS DA TAG NAO LIDAS|BALANCO DE MASSA NAO APLICADO|RELACAO ENTRE TAGS NAO APLICADA' | Measure-Object
Select-String -Path $log -Pattern 'BASELINE POR REGIME (RECUSADO|FAIL-OPEN)' | Measure-Object
Select-String -Path $log -Pattern 'BASELINE POR REGIME APLICADO Cliente=PK2 Tag=(PK2\.TAG\d+)' |
  ForEach-Object { $_.Matches[0].Groups[1].Value } | Group-Object | Select-Object Name, Count
Select-String -Path $log -Pattern 'Predição finalizada cliente PK2' | Measure-Object       # ciclo
# $regras e nao $r: no PowerShell $r e $R (a pasta do repositorio) sao a mesma variavel. O ForEach desdobra a lista no PowerShell 5.1.
$regras = @(Invoke-RestMethod "$U/regras-tags/PK2" | ForEach-Object { $_ }); $regras | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 "$W\logs\regras_tags.json"
$regras | Select-Object tagName, somenteRegras, @{n='faixa';e={$_.faixaValida.ligada}}, @{n='estado';e={$_.estadoEquipamento.ligada}},
  @{n='contador';e={$_.contadorVida.ligada}}, @{n='balanco';e={$_.balancoMassa.papel}} | Format-Table
(Invoke-RestMethod "$U/relacoes-tags/PK2/tags-estado").tags | Select-Object tag, equipamento, @{n='rotulos';e={$_.rotulosEstados.Count}}
```

**Conferir:**
- **0** erros de banco e 0 `OptionsValidationException`; 0 regras não lidas; 0 `RECUSADO`/`FAIL-OPEN`.
- Regime ainda `APLICADO` nas 8 tags com regime (RC-12).
- `regras-tags` (D1 completo) com **20 tags**: TAG22–TAG37 com `faixaValida.ligada = true`; TAG34–TAG37 com `somenteRegras = true`; TAG40 com contador; TAG42/43/45 com estado, rótulos e `ligada = true`; TAG22 `nivel`, TAG25 e TAG26 `vazao` com `tagNivel = PK2.TAG22`; `relacoes` vazias. No D1 mínimo: TAG22–TAG33.
- `tags-estado`: TAG42/43 com 6 rótulos e TAG45 com 5.
- **Ciclo:** anote as `Predição finalizada` em 15 min e o tempo médio por ciclo. Compare com a RC-12 (~1,1 min por tag; ciclo médio de 7 s de manhã). Mais de ~1,5 min por tag é o sinal de alerta da D6 da RC-12.
- Nas tags `contador`/`digital`, os 6 da média sem alarme (critério de aceite da decisão 3 da 43), no Intelligence Lab ou nas anomalias gravadas na cópia.

**PARAR se:** erro de banco, a API não subir (chave inválida), regras não lidas ou ciclo travado. Antes de qualquer outra coisa, pare a API.

## Fase A8: relações pela API ou pela tela (na mesma subida)

As 3 relações da TAG25 (família A da conferência; exemplo do `regras_PK2.json`), **calibradas de novo** no período da D2. Não use os coeficientes do arquivo: o aplicar grava exatamente o que a prévia calculou.

```powershell
$cond = @( @(@{tag='PK2.TAG42';valor=2},@{tag='PK2.TAG43';valor=0}),
           @(@{tag='PK2.TAG42';valor=0},@{tag='PK2.TAG43';valor=2}),
           @(@{tag='PK2.TAG42';valor=2},@{tag='PK2.TAG43';valor=2}) )
$nomes = 'Vazão pela potência e pressão (só B-01)','Vazão pela potência e pressão (só B-02)','Vazão pela potência e pressão (B-01 e B-02)'
for ($i = 0; $i -lt 3; $i++) {
  $p = Invoke-RestMethod -Method Post "$U/relacoes-tags/simular" -ContentType 'application/json; charset=utf-8' -Body (@{
         clienteId='PK2'; nome=$nomes[$i]; tagPrevista='PK2.TAG25'; entradas=@('PK2.TAG33','PK2.TAG24');
         condicao=$cond[$i]; inicio='2026-11-26T09:00:00'; fim='2026-11-27T09:00:00' } | ConvertTo-Json -Depth 5)
  $p | ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8 "$W\logs\relacao_previa_$i.json"
  # conferir bloqueios e avisos; depois:
  Invoke-RestMethod -Method Post "$U/relacoes-tags/aplicar" -ContentType 'application/json' `
    -Body (@{ clienteId='PK2'; simulacaoId=$p.simulacaoId } | ConvertTo-Json) }
Invoke-RestMethod "$U/relacoes-tags/PK2" | Format-Table id, nome, ativa, r2, toleranciaDesvio
```

Pela tela (R5b da 45.6), o mesmo caminho: "Relações entre tags" → nova → entradas, condição e período → prévia → aplicar.

**D3 (decidida em 27/11: sim): as 4 relações de temperatura, na mesma subida.** Uma por tag, pelo `simular` com o τ fixo da conferência e a descontinuidade por queda, sem condição (como no `regras_PK2.json`), no período da D2. Não use o arquivo de regras: o `cadastrar-regras` recusa relações.

```powershell
$din = @( @{tag='PK2.TAG34'; ent='PK2.TAG27^2'; tau=44.8; nome='Temperatura do enrolamento pela corrente do motor (resposta lenta)'},
          @{tag='PK2.TAG36'; ent='PK2.TAG27^2'; tau=65.1; nome='Temperatura do mancal pela corrente do motor (resposta lenta)'},
          @{tag='PK2.TAG35'; ent='PK2.TAG28^2'; tau=30.5; nome='Temperatura do enrolamento pela corrente do motor (resposta lenta)'},
          @{tag='PK2.TAG37'; ent='PK2.TAG28^2'; tau=34.9; nome='Temperatura do mancal pela corrente do motor (resposta lenta)'} )
foreach ($r in $din) {
  $p = Invoke-RestMethod -Method Post "$U/relacoes-tags/simular" -ContentType 'application/json; charset=utf-8' -Body (@{
         clienteId='PK2'; nome=$r.nome; tagPrevista=$r.tag; entradas=@($r.ent); tauMinutos=$r.tau;
         sentidoDescontinuidade='queda'; inicio='2026-11-26T09:00:00'; fim='2026-11-27T09:00:00' } | ConvertTo-Json -Depth 5)
  $p | ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8 "$W\logs\relacao_previa_$($r.tag -replace '\W','_').json"
  # conferir o previsto com tau e a lista de descontinuidades; depois:
  Invoke-RestMethod -Method Post "$U/relacoes-tags/aplicar" -ContentType 'application/json' `
    -Body (@{ clienteId='PK2'; simulacaoId=$p.simulacaoId } | ConvertTo-Json) }
```

Pela tela, o mesmo caminho, se a R5b tiver os campos de τ e de descontinuidade; senão, pela API.

**Conferir:**
- 3 prévias sem bloqueio; R², folga e aplicabilidade anotados e comparados com os da conferência (R² e tolerância da família A no `regras_fixadas.json`). Se o período for o mesmo, devem bater (aceite da 45.3).
- D3: 4 prévias sem bloqueio, com o previsto com τ e **nenhuma descontinuidade no período normal**. Anotar intercepto, coeficiente e tolerância e comparar com os do `regras_PK2.json` (calibrados em P1+P2; aqui o período é a D2). Esperado pela conferência de 30/11 (`dados/27_2/d3_recalibracao/`): tolerâncias de 328,9 (TAG34), 150,7 (TAG36), 307,0 (TAG35) e 153,8 (TAG37), e os avisos `r2_baixo` e `estados_misturados` nas 4 (não são bloqueio: as 4 não têm condição de estado, e o período tem 13 combinações das tags de estado). **Visto em 30/11 pela API:** 326,8 / 155,6 / 306,8 / 166,1, com R² de 0,884 / 0,797 / 0,876 / 0,713 (TAG34, TAG36, TAG35 e TAG37); a TAG36 (+3 %) e a TAG37 (+8 %) diferem da conferência, causa não investigada.
- `relacoes-tags/PK2`: **7** relações ativas (3 da TAG25 + 4 da D3). `regras-tags/PK2`: TAG25 com 3 `prevista`; TAG33 e TAG24 com 3 `entrada`; TAG34–TAG37 com 1 `prevista` cada; TAG27 e TAG28 com 2 `entrada` cada.
- Depois de 15 min: 0 `RELACAO ENTRE TAGS NAO APLICADA`, e a relação da condição atual aplicável (diagnóstico do Intelligence Lab ou anomalias da cópia). Na D3, a mensagem de aquecimento só nos primeiros minutos de cada tag.
- Ciclo de novo: as relações acrescentam 4 tags por avaliação da TAG25, e mais a entrada em cada TAG34–TAG37.

**PARAR se:** bloqueio na prévia, `409` no aplicar ou erro no log.

## Fase A9: ensaio do rollback na cópia (API parada)

```powershell
Stop-Process -Id $apiEnsaio.Id
Get-ChildItem -LiteralPath "$W\ensaio" -Filter 'ia_config.db*' | Copy-Item -Destination "$W\rollback"
& $Cad cadastrar-regras --db "$W\rollback\ia_config.db" --cliente PK2 --desativar --gravar
& $Cad cadastrar-regras --db "$W\rollback\ia_config.db" --cliente PK2 --listar          # Ativo=0; somente-evidencia desligado
dotnet ef database update $T37 --no-build --connection "Data Source=$W\rollback\ia_config.db"
python -I "$S\d3c_ler_copia.py" ler "$W\rollback\ia_config.db" "$W\rollback"
python -I "$S\d3c_ler_copia.py" comparar "$W\antes\resumo.json" "$W\rollback\resumo.json"
```

**Conferir:**
- O `--desativar` deixa as linhas com `Ativo = 0`.
- O `Down` até a T37 apaga as 7 tabelas e as colunas novas. **[A confirmar]** no SQLite, o `DropColumn` da A5 reconstrói `TagsIaConfig`; conferir que as linhas continuam.
- `comparar antes → rollback`: schema igual ao de antes. Diferenças só nas tabelas que a A5 alimentou (tags, perfis, contexto e equipamentos novos, anomalias e snapshots). Isso mostra que o rollback (d) da parte B tira as estruturas, mas **não** as tags e os perfis criados pela API.

**Ao fim do ensaio:** original intocado (`Compare-Object $hO`); anotar os tempos reais de cada fase, os números e os desvios; atualizar a parte B com o que mudou. Registro no BACKLOG (45.7) só com aprovação.

---

# Parte B: banco real, rascunho para 1/12 (revisar depois do ensaio)

**Muda a detecção do PK2 em Development.** Aprovação explícita no dia. Fala com o Bridge e grava no `ia_config.db`; nada escreve no PSi4 nem no CLP.

## Fase B0: preparação e commit das chaves (aprovação própria)

- Os mesmos comandos da A0, com `$B = …\backup_ia_config_2026-12-01_T43T46` e `$W = …\dados\t43t46_20261201`.
- Gere o arquivo sem relações de novo e confira que o SHA-256 do versionado não mudou desde o ensaio.
- **Commit das chaves** no `appsettings.Development.json`, dentro de `AnomalyDetection`, ao lado do `HistoricoCausal` e do `RegimeCombinado`, sem mudar o resto:
  ```json
  "ValorCongelado":    { "Habilitado": true, "ClientesHabilitados": [ "PK2" ] },
  "EstadoEquipamento": { "Habilitado": true, "ClientesHabilitados": [ "PK2" ] },
  "FaixaValida":       { "Habilitado": true, "ClientesHabilitados": [ "PK2" ] },
  "ContadorVida":      { "Habilitado": true, "ClientesHabilitados": [ "PK2" ] },
  "BalancoMassa":      { "Habilitado": true, "ClientesHabilitados": [ "PK2" ] },
  "RelacaoTags":       { "Habilitado": true, "ClientesHabilitados": [ "PK2" ] },
  ```
  Antes do commit: suíte completa e `Compare-Replay` 0 + 0. O replay usa o `appsettings.json` e as próprias opções, então o Development não entra [a confirmar no manifesto]. **A API não sobe até a fase B7.**
- **Conferir:** HEAD = o commit das chaves; `Select-String appsettings.Development.json -Pattern '"Habilitado": true'` com **8** linhas (2 de antes + 6).

## Fases B1 a B3: parar a API, backup e leitura

Iguais às A1 a A3, sobre o banco do dia. **Conferir em especial:** 34 migrations (ou o que o ensaio encontrou), regimes ativos, `TagsIaConfig` e equipamentos iguais aos do ensaio. Uma diferença significa que alguém mexeu desde 30/11: entenda antes de seguir.

## Fase B4: migrations (ensaio da cópia do dia, depois o original)

1. Repita a A4 numa cópia do dia (`$W\ensaio`): o resultado tem de ser idêntico ao do ensaio de 30/11.
2. Repita as conferências da fase 1 e o `Compare-Object $hO`. Depois:
   ```powershell
   dotnet ef database update $T46 --no-build
   dotnet ef migrations list --no-build
   ```
3. Cópia nova (`$W\depois_m`), `ler` e `comparar` com a cópia de ensaio do dia: tudo `IGUAL`.

**Conferir:** as 6 `Applying migration …` e `Done.`, nenhuma `(Pending)`. **PARAR se:** erro ou outra migration. Não repita: vá ao rollback.

## Fase B5: equipamentos que faltam (se a B3 mostrar)

Pela API real (fase B6) ou pela tela de equipamentos: os 3 nomes exatos do arquivo.

## Fase B6: tags, contexto e perfis (D1 completo; treino com aprovação no dia)

- Suba a API real com `.\tools\Start-IAApiComLog.ps1`. As chaves já estão no appsettings, mas ainda não há regra no banco, então os detectores de regra ficam `NoRegisteredRule` e nada muda nas 12 tags [código].
- Repita os passos 1 a 5 da A5 com `$U = 'http://localhost:5145/api'` e o mesmo período da D2.
- Pare a API (fase 1).
- **Conferir:** os mesmos números da A5; perfis das 8 tags sem bloqueio.

## Fase B7: `cadastrar-regras` no original e subida

1. Repita a A6 numa cópia do dia (resultado igual ao do ensaio).
2. Com a API parada (conferências da fase 1):
   ```powershell
   & $Cad cadastrar-regras --db "$R\ia_config.db" --cliente PK2 --arquivo $Arq --gravar | Tee-Object "$W\cadastro_regras_original.txt"
   ```
3. Cópia nova, `--listar` e `Compare-Object` com o `--listar` da cópia de ensaio do dia (sem a 1ª linha): vazio.
4. Suba a API: `.\tools\Start-IAApiComLog.ps1 -PerfDiag -ReusarHistorico`. No `config.json` da sessão, confira `RegimeCombinado` e `HistoricoCausal` = `True`.
5. Depois de 15 min, as conferências da A7 contra o log da sessão, com `$U` real.

**Conferir:** as mesmas da A6 e da A7, e mais:
- `GET /api/regras-tags/PK2` igual ao `regras_tags.json` do ensaio;
- ciclo dentro do que o ensaio mediu.

## Fase B8: relações da demo

- As 3 da TAG25 pela tela (R5b) ou pela API, como na A8, no período da D2.
- **D3 (decidida em 27/11: sim; com as TAG34–TAG37 monitoradas com perfil):** as 4 relações dinâmicas, como na A8: uma por tag, pelo `simular` com `tauMinutos` (o da conferência: TAG34 44,8; TAG36 65,1; TAG35 30,5; TAG37 34,9 min), `entradas = ['PK2.TAG27^2']` para TAG34/36 e `['PK2.TAG28^2']` para TAG35/37, e `sentidoDescontinuidade = 'queda'`. Conferir na prévia o previsto com τ e **nenhuma descontinuidade no período normal**. Aplicar.
- **Conferir:** como na A8 (7 relações ativas). Na D3, também 0 `RELACAO ENTRE TAGS NAO APLICADA` e a mensagem de aquecimento só nos primeiros minutos de cada tag.

## Fase B9: operação acompanhada (~60 min)

- A cada 15 min: as checagens de erro da A7 e a contagem de `Predição finalizada`.
- Anotar os alarmes das regras ao vivo (anomalias gravadas com o detector de regra). Em operação normal, o esperado é **nenhum** [inferência, pelas medições no replay: 0 falsos ganhos nas tarefas 43–45].
- Registrar no BACKLOG (45.7): hashes, contagens, horários, ciclo e saídas, com aprovação.
- Guardar `$B` fora da máquina.

## Critérios de aceite da parte B

| # | Critério | Onde |
|---|---|---|
| 1 | 40 migrations, 0 pendentes; `integrity_check = ok`; só as mudanças previstas no `comparar` | B4 |
| 2 | Cadastro igual ao do ensaio (`--listar` idêntico; `regras-tags` igual) | B7 |
| 3 | Saúde: 0 erros de banco, 0 `OptionsValidationException`, 0 regras não lidas, regime `APLICADO` como antes | B7–B9 |
| 4 | Ciclo: intervalo por tag ≤ 1,5 min (D6 da RC-12) com as tags novas | B7, B9 |
| 5 | Tags `contador`/`digital`: 0 alarmes dos 6 da média | B9 |
| 6 | Relações: 7 ativas (3 da TAG25 + 4 da D3), aplicáveis na condição atual, sem `NAO APLICADA` | B8 |

## Rollback (do mais leve ao mais pesado)

Antes da B4, não há o que desfazer: o original continua intacto.

- **(a) Desligar as regras na detecção:** reverter o commit das chaves (ou pôr `Habilitado: false`) e reiniciar a API.
  - Sem chave ligada, nenhuma tabela de regra é consultada [código, G0-P2]; o "só regras" também deixa de valer.
  - O regime combinado não muda (chave própria; o rollback dele é o da RC-12).
- **(b) Desativar o cadastro, mantendo as linhas:** com a API parada, `cadastrar-regras --cliente PK2 --desativar` (simulação) e `--desativar --gravar`.
  - Também desliga o `somente-evidencia` das TAG34–TAG37.
  - `--remover --gravar` apaga as linhas das regras (não as relações).
- **(c) Relações:** `PATCH api/relacoes-tags/PK2/{id}/desativar` com o `carimboAtual` (ou pela tela). Uma relação recalibrada volta com `restaurar-anterior`.
- **(d) Tags novas:** `POST api/tags/configurar` com `iaAtiva = false` para as 8. Os perfis e os contextos ficam; apagar exige aprovação própria.
- **(e) Migrations:** com a API parada, `dotnet ef database update 20261117185507_T37_AddTagPerfilVersao --no-build`.
  - Apaga as 7 tabelas (regras e relações gravadas) e as colunas novas. Ensaiado na A9.
  - Com o código atual, a API sem essas tabelas **não** derruba a detecção: a leitura das regras falha e a regra não é aplicada [código]. As rotas `relacoes-tags` respondem 500 e a `regras-tags` responde lista vazia.
- **(f) Estado exato do backup:** só se (b)–(e) falharem ou o banco estiver corrompido, como no rollback (b) do D3c. Perde tudo o que foi gravado depois da cópia, inclusive anomalias da sessão.

**Regra geral:** em qualquer saída inesperada, pare, copie a saída e não tente de novo nem improvise. Até a fase B4, o original não foi alterado.
