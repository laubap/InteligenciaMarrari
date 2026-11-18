<#
.SYNOPSIS
    Teste offline do Medir-Perfis.ps1 (BACKLOG 27.2).

.DESCRIPTION
    Nao usa dados industriais: CSV e perfis sinteticos numa pasta temporaria.
    Secoes:
      1. sintaxe (arvore sintatica, sem executar);
      2. -SoPlanejar: os comandos certos (simular-perfis com --perfis-atuais;
         um replay por janela e conjunto, com --perfis e --historico-causal;
         placar-comparar com --base, --estado, --noite e as rodadas), codigo 0
         e nenhuma pasta criada;
      3. recusas com codigo 2 e sem criar a pasta;
      4. execucao de verdade com o replay offline (SQLite em memoria, historico
         do CSV sintetico; sem API, Bridge ou banco), com -SemBuild. Pula a
         secao se o replay nao estiver compilado.

    Mesmo padrao do tools\Start-IAApiComLog.Tests.ps1: script simples, codigo
    de saida 0 (passou) ou 1 (falhou).

.EXAMPLE
    powershell -NoProfile -File .\tools\Cp300OfflineReplay\Medir-Perfis.Tests.ps1
#>
Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$script = Join-Path $PSScriptRoot 'Medir-Perfis.ps1'
$falhas = 0
$total = 0
function Confere([bool]$condicao, [string]$descricao) {
    $script:total++
    if ($condicao) { Write-Host "  ok    $descricao" }
    else { Write-Host "  FALHA $descricao"; $script:falhas++ }
}

# --- 1. Sintaxe -----------------------------------------------------------
Write-Host '1. Sintaxe'
$tokens = $null; $erros = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($script, [ref]$tokens, [ref]$erros)
Confere (-not $erros -or $erros.Count -eq 0) 'Medir-Perfis.ps1 sem erro de sintaxe'

# --- Dados sinteticos ------------------------------------------------------
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ('IAApi-MedirPerfis-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
$inv = [System.Globalization.CultureInfo]::InvariantCulture
$t0 = [datetime]::new(2026, 1, 1, 0, 0, 0)
$sb = New-Object System.Text.StringBuilder
[void]$sb.Append("ClienteId,TagName,DataHora,Valor`n")
for ($i = 0; $i -lt 2 * 1440; $i++) {
    $ts = $t0.AddMinutes($i).ToString('yyyy-MM-ddTHH:mm:ss', $inv)
    $b2 = [int]([math]::Floor($i / 60) % 2)
    $valores = [ordered]@{
        TAG22 = 50 + 2 * [math]::Sin($i / 7.0)
        TAG24 = 300 + 3 * [math]::Sin($i / 11.0)
        TAG28 = $b2 * (25 + [math]::Sin($i / 5.0))
        TAG43 = 2 * $b2
        TAG73 = 0
    }
    foreach ($k in $valores.Keys) {
        [void]$sb.Append('PK2,').Append($k).Append(',').Append($ts).Append(',').Append(([double]$valores[$k]).ToString('R', $inv)).Append("`n")
    }
}
$csv = Join-Path $tmp 'dados.csv'
[System.IO.File]::WriteAllText($csv, $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))
$banco = Join-Path $tmp 'banco.json'
[System.IO.File]::WriteAllText($banco, @'
{ "tabela": "PerfisIa", "clienteId": "PK2", "linhas": [
  { "TagName": "PK2.TAG22", "Media": 50, "DesvioPadrao": 1.5, "VariacaoMinimaRelevante": 0.5, "ConfiancaDeadband": 80 },
  { "TagName": "PK2.TAG24", "Media": 280, "DesvioPadrao": 2, "VariacaoMinimaRelevante": 1, "ConfiancaDeadband": 80 },
  { "TagName": "PK2.TAG28", "Media": 0.3, "DesvioPadrao": 0.7, "VariacaoMinimaRelevante": 2, "ConfiancaDeadband": 58 } ] }
'@, (New-Object System.Text.UTF8Encoding($false)))

$padrao = @{
    Entrada = $csv; PerfisBanco = $banco; Sha256Banco = ''
    Candidatos = @('c1=2026-01-01T00:00/2026-01-02T00:00')
    Janelas = @('madrugada=2026-01-02T02:00/2026-01-02T02:20', 'dia=2026-01-02T10:00/2026-01-02T10:20')
    Tags = 'TAG22,TAG24,TAG28'
}

# Roda o script no mesmo processo (a lista vazia e o texto vazio chegam como sao).
function Rodar([hashtable]$extras) {
    $p = @{}
    foreach ($k in $padrao.Keys) { $p[$k] = $padrao[$k] }
    foreach ($k in $extras.Keys) { $p[$k] = $extras[$k] }
    $global:LASTEXITCODE = 0
    $saida = & $script @p *>&1 | ForEach-Object { "$_" }
    return [pscustomobject]@{ Codigo = $global:LASTEXITCODE; Texto = ($saida -join "`n") }
}

try {
    # --- 2. -SoPlanejar ---------------------------------------------------
    Write-Host '2. -SoPlanejar'
    $pasta = Join-Path $tmp 'plano'
    $r = Rodar @{ Pasta = $pasta; SoPlanejar = $true }
    $linhas = @($r.Texto -split "`n")
    $simular = @($linhas | Where-Object { $_ -like '*`[simular-perfis`]*' })
    $replays = @($linhas | Where-Object { $_ -like '*`[replay`]*' })
    $comparar = @($linhas | Where-Object { $_ -like '*`[placar-comparar`]*' })
    Confere ($r.Codigo -eq 0) "codigo 0 (veio $($r.Codigo))"
    Confere (-not (Test-Path $pasta)) 'nenhuma pasta criada'
    Confere ($r.Texto -match 'PLANO \(6 passos') 'plano com 6 passos (1 simular + 2 janelas x 2 conjuntos + 1 comparar)'
    Confere ($simular.Count -eq 1 -and $simular[0] -match '--perfis-atuais' -and $simular[0] -match '--inicio 2026-01-01T00:00 --fim 2026-01-02T00:00') 'simular-perfis com --perfis-atuais e o periodo do candidato'
    Confere ($replays.Count -eq 4) "4 replays (veio $($replays.Count))"
    Confere (@($replays | Where-Object { $_ -match '--perfis ' -and $_ -match '--historico-causal' -and $_ -notmatch '--regime' -and $_ -notmatch '--treino' }).Count -eq 4) 'todo replay com --perfis e --historico-causal, sem regime e sem treino'
    Confere (@($replays | Where-Object { $_ -match [regex]::Escape($banco) }).Count -eq 2) 'o banco nas 2 janelas'
    Confere (@($replays | Where-Object { $_ -match 'perfis_c1\.json' }).Count -eq 2) 'o candidato nas 2 janelas'
    Confere ($comparar.Count -eq 1 -and $comparar[0] -match '--base banco' -and $comparar[0] -match "--estado '?TAG43=TAG28,TAG30,TAG32" -and $comparar[0] -match '--noite TAG24@madrugada') 'placar-comparar com base, estado e noite'
    Confere (([regex]::Matches($comparar[0], '--rodada')).Count -eq 4) '4 rodadas no placar-comparar'
    Confere ($comparar[0] -match "madrugada:banco=" -and $comparar[0] -match "dia:c1=") 'rodadas no formato janela:perfil=csv'

    $r = Rodar @{ Pasta = (Join-Path $tmp 'plano2'); SoPlanejar = $true; Candidatos = 'a=2026-01-01T00:00/2026-01-01T12:00,b=2026-01-01T12:00/2026-01-02T00:00'; Estado = ''; Noite = '' }
    Confere ($r.Codigo -eq 0 -and $r.Texto -match 'PLANO \(9 passos') 'lista em texto unico com virgula: 2 candidatos, 9 passos'
    Confere ($r.Texto -notmatch '--estado' -and $r.Texto -match '--noite nenhuma') 'sem -Estado e sem -Noite: sem --estado e --noite nenhuma'
    Confere ($r.Texto -match 'Replay: --historico-causal, sem regime\.') 'sem -ArgsReplay: replay so com --historico-causal, sem regime'

    $extras = @('--regime-combinado', '--regime', 'TAG22=TAG43+TAG28', '--regime-mapa', 'TAG43=2:2;*:0', '--permitir-falha-no-treino')
    $r = Rodar @{ Pasta = (Join-Path $tmp 'plano3'); SoPlanejar = $true; ArgsReplay = $extras }
    $linhas = @($r.Texto -split "`n")
    $replays = @($linhas | Where-Object { $_ -like '*`[replay`]*' })
    $outros = @($linhas | Where-Object { $_ -like '*`[simular-perfis`]*' -or $_ -like '*`[placar-comparar`]*' })
    Confere ($r.Codigo -eq 0 -and $replays.Count -eq 4) '-ArgsReplay: codigo 0 e 4 replays'
    Confere (@($replays | Where-Object { $_.EndsWith("--historico-causal --regime-combinado --regime TAG22=TAG43+TAG28 --regime-mapa TAG43=2:2;*:0 --permitir-falha-no-treino") }).Count -eq 4) '-ArgsReplay: todo replay termina com as opcoes extras, na ordem'
    Confere ($outros.Count -eq 2 -and @($outros | Where-Object { $_ -match '--regime|--permitir' }).Count -eq 0) '-ArgsReplay: simular-perfis e placar-comparar sem as opcoes extras'

    # --- 3. Recusas -------------------------------------------------------
    Write-Host '3. Recusas (codigo 2, sem pasta)'
    $casos = [ordered]@{
        'candidato encosta na janela' = @{ Candidatos = @('c1=2026-01-01T00:00/2026-01-02T02:01') }
        'entrada inexistente'         = @{ Entrada = (Join-Path $tmp 'nao-existe.csv') }
        'hash do banco diferente'     = @{ Sha256Banco = ('0' * 64) }
        'janela repetida'             = @{ Janelas = @('x=2026-01-02T02:00/2026-01-02T02:20', 'x=2026-01-02T03:00/2026-01-02T03:20') }
        'candidato com o nome da base' = @{ Candidatos = @('banco=2026-01-01T00:00/2026-01-02T00:00') }
        'data invalida'               = @{ Janelas = @('x=2026-13-02T02:00/2026-01-02T02:20') }
        'fim antes do inicio'         = @{ Janelas = @('x=2026-01-02T03:00/2026-01-02T02:20') }
        'nome invalido'               = @{ Janelas = @('a:b=2026-01-02T02:00/2026-01-02T02:20') }
        '-ArgsReplay com opcao controlada' = @{ ArgsReplay = @('--regime-combinado', '--treino-fim', '2026-01-01T00:00') }
    }
    $n = 0
    foreach ($caso in $casos.Keys) {
        $n++
        $pasta = Join-Path $tmp "recusa$n"
        $extras = $casos[$caso]
        $extras['Pasta'] = $pasta
        $r = Rodar $extras
        Confere ($r.Codigo -eq 2 -and -not (Test-Path $pasta)) "$caso (codigo $($r.Codigo))"
    }
    $existente = Join-Path $tmp 'existente'
    New-Item -ItemType Directory -Path $existente | Out-Null
    $r = Rodar @{ Pasta = $existente }
    Confere ($r.Codigo -eq 2 -and @(Get-ChildItem $existente).Count -eq 0) 'pasta ja existente: recusa sem escrever nela'

    # --- 4. Execucao offline de verdade -----------------------------------
    Write-Host '4. Execucao (replay offline, -SemBuild)'
    $dll = Join-Path $PSScriptRoot 'bin\Debug\net10.0\IAApi.Cp300OfflineReplay.dll'
    if (-not (Test-Path $dll)) {
        Write-Host "  pulada: $dll nao existe (compile o replay antes)."
    }
    else {
        $pasta = Join-Path $tmp 'medicao'
        $r = Rodar @{ Pasta = $pasta; SemBuild = $true }
        Confere ($r.Codigo -eq 0) "codigo 0 (veio $($r.Codigo))"
        if ($r.Codigo -ne 0) { Write-Host $r.Texto }
        foreach ($f in 'perfis_c1.json', 'perfis_c1.avisos.md', 'madrugada_banco.csv', 'madrugada_c1.csv', 'dia_banco.csv', 'dia_c1.csv',
                       'comparacao.md', 'comparacao_regra.csv', 'comparacao_estado.csv', 'manifesto.json') {
            Confere (Test-Path (Join-Path $pasta $f)) "gerou $f"
        }
        if (Test-Path (Join-Path $pasta 'manifesto.json')) {
            $m = Get-Content -Raw (Join-Path $pasta 'manifesto.json') | ConvertFrom-Json
            Confere (@($m.passos).Count -eq 6 -and @($m.passos | Where-Object { $_.codigo -ne 0 }).Count -eq 0) 'manifesto: 6 passos, todos com codigo 0'
            Confere ($m.entrada.sha256 -eq (Get-FileHash -Algorithm SHA256 $csv).Hash) 'manifesto: SHA-256 da entrada'
            Confere ($m.codigo_final -eq 0 -and $m.commit) 'manifesto: codigo final 0 e commit'
            Confere (@($m.passos | Where-Object { $_.tipo -eq 'replay' -and $_.sha256 }).Count -eq 4) 'manifesto: SHA-256 dos 4 replays'
        }
        if (Test-Path (Join-Path $pasta 'comparacao_regra.csv')) {
            $regra = @(Get-Content (Join-Path $pasta 'comparacao_regra.csv'))
            Confere ($regra.Count -eq 4 -and $regra[1] -like 'c1,TAG22,*') 'regra: 3 tags do candidato c1'
        }
        Confere ($r.Texto -match 'c1 contra banco: aceitas') 'resumo da regra na saida'
        $repetir = Rodar @{ Pasta = $pasta; SemBuild = $true }
        Confere ($repetir.Codigo -eq 2) 'rodar de novo na mesma pasta: recusa (codigo 2)'
    }
}
finally {
    if (Test-Path $tmp) { Remove-Item -Recurse -Force $tmp }
}

Write-Host ''
if ($falhas -gt 0) { Write-Host "RESULTADO: $falhas de $total verificacoes falharam."; exit 1 }
Write-Host "RESULTADO: $total de $total verificacoes aprovadas."
exit 0
