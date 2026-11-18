<#
.SYNOPSIS
    BACKLOG 27.2: mede offline o perfil do banco contra perfis candidatos, pela
    regra P21 do placar, e aplica a regra de aceite por tag (decisao 9).

.DESCRIPTION
    Passos (todos com o replay offline, tools/Cp300OfflineReplay):
      1. simular-perfis: um JSON de candidatos por periodo (-Candidatos), com o
         PerfilTagService.SimularPerfilPorPeriodo de producao e os avisos contra
         o perfil do banco (--perfis-atuais);
      2. replay com --perfis em cada janela (-Janelas) para o banco e para cada
         candidato, com --historico-causal e sem regime (decisao 7); -ArgsReplay
         acrescenta opcoes a todo replay (ex.: o regime combinado da RES3, secao 4);
      3. placar-comparar com todas as rodadas: placar P21 por janela, por tag e
         somado, falsos por valor da tag de estado (-Estado, decisao 8) e a regra
         da decisao 9 (-Noite para a TAG24 na madrugada).
    Grava tudo em -Pasta (padrao dados\27_2\medicao_<data_hora>), com um
    manifesto.json (commit, SHA-256 das entradas e saidas, comandos e codigos).

    Antes de rodar qualquer coisa, confere: arquivos de entrada, SHA-256 do JSON
    do banco (-Sha256Banco; o do Q3 do D3c), nomes, datas e que nenhum periodo
    candidato encosta numa janela avaliada (fora da amostra). -SoPlanejar so
    mostra os comandos.

    Isolamento: so chama o replay offline (SQLite em memoria, historico lido do
    CSV). Nao sobe a API e nao acessa Bridge, PSi4, CLP nem ia_config.db. As
    saidas ficam em dados\ (fora do Git).

    Codigo de saida: 0 = ok; 1 = falha de execucao (inclusive candidato com
    bloqueio); 2 = uso incorreto (nada foi rodado e nenhuma pasta foi criada).

.EXAMPLE
    .\tools\Cp300OfflineReplay\Medir-Perfis.ps1 -SoPlanejar
    .\tools\Cp300OfflineReplay\Medir-Perfis.ps1

    # Com -File, listas chegam como um texto so, separado por virgula (aceito):
    powershell -File .\tools\Cp300OfflineReplay\Medir-Perfis.ps1 -Candidatos "a=2026-11-12T15:00/2026-11-13T15:00,b=..."
#>
[CmdletBinding()]
param(
    # CSV de dados (historico e gabarito do placar).
    [string]$Entrada = 'dados\cp300_09a13nov.csv',
    # Perfis do banco no formato Q3 (copia do backup do D3c, decisao 12).
    [string]$PerfisBanco = 'dados\27_2\q3_PerfisIa_PK2.json',
    # SHA-256 esperado de -PerfisBanco. Vazio = nao confere.
    [string]$Sha256Banco = 'D33500D8DB853CBD6088BA49122E302BFA3D3C99A8C79E5CCDDBDA0D88DDF121',
    # Nome do conjunto do banco nos relatorios.
    [string]$Base = 'banco',
    # nome=inicio/fim (fim exclusivo). Decisao 6: so 12/11 15:00 a 13/11 15:00.
    [string[]]$Candidatos = @('cand1215=2026-11-12T15:00/2026-11-13T15:00'),
    # nome=inicio/fim (fim inclusivo, como o --fim do replay). Fora da amostra (BACKLOG 27, Q2).
    [string[]]$Janelas = @(
        'preset1=2026-11-11T12:55/2026-11-11T14:25',
        'madrugada=2026-11-11T00:00/2026-11-11T05:30',
        'preset6=2026-11-11T15:06/2026-11-11T17:40',
        'preset3=2026-11-13T15:00/2026-11-13T22:59'),
    [string]$Tags = 'TAG22,TAG23,TAG24,TAG25,TAG26,TAG27,TAG28,TAG29,TAG30,TAG31,TAG32,TAG33',
    [string]$Cliente = 'PK2',
    # Decisao 8. Vazio = sem separacao por estado.
    [string]$Estado = 'TAG43=TAG28,TAG30,TAG32',
    # Decisao 9 (TAG24 na madrugada sem piorar). Vazio = regra da noite desligada.
    [string]$Noite = 'TAG24@madrugada',
    # Opcoes extras repassadas a cada replay (ex.: regime e --permitir-falha-no-treino).
    # Chame o script do PowerShell (com -File, a lista chega como um texto so).
    # Nao aceita as opcoes que o proprio script controla.
    [string[]]$ArgsReplay = @(),
    [string]$Pasta,
    [string]$Configuracao = 'Debug',
    [switch]$SemBuild,
    [switch]$SoPlanejar
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$raiz = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$projeto = Join-Path $raiz 'tools\Cp300OfflineReplay\IAApi.Cp300OfflineReplay.csproj'
$utf8SemBom = New-Object System.Text.UTF8Encoding($false)
$inv = [System.Globalization.CultureInfo]::InvariantCulture

function Caminho([string]$p) {
    if ([System.IO.Path]::IsPathRooted($p)) { return $p }
    return Join-Path $raiz $p
}

# Erro de uso: mensagem sem encerrar pelo $ErrorActionPreference e codigo 2.
function ErroDeUso([string]$mensagem) {
    Write-Error $mensagem -ErrorAction Continue
    exit 2
}

function Sha256([string]$p) { (Get-FileHash -Algorithm SHA256 -LiteralPath $p).Hash }

# Listas: com "powershell -File", a,b,c chega como um texto so.
function Lista($valores) {
    return @(@($valores) | ForEach-Object { "$_" -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
}

function LerData([string]$texto, [string]$onde) {
    $data = [datetime]::MinValue
    $formatos = [string[]]@('yyyy-MM-ddTHH:mm', 'yyyy-MM-ddTHH:mm:ss')
    if (-not [datetime]::TryParseExact($texto, $formatos, $inv, [System.Globalization.DateTimeStyles]::None, [ref]$data)) {
        ErroDeUso "$onde`: data '$texto' invalida (use yyyy-MM-ddTHH:mm)."
    }
    return $data
}

# "nome=inicio/fim"
function LerIntervalo([string]$texto, [string]$tipo) {
    if ($texto -notmatch '^([A-Za-z0-9_-]+)=([^/]+)/([^/]+)$') {
        ErroDeUso "$tipo '$texto' invalido: use nome=yyyy-MM-ddTHH:mm/yyyy-MM-ddTHH:mm (nome so com letras, numeros, _ e -)."
    }
    $nome = $Matches[1]; $ini = $Matches[2]; $fim = $Matches[3]
    $i = LerData $ini "$tipo $nome"
    $f = LerData $fim "$tipo $nome"
    if ($f -le $i) { ErroDeUso "$tipo $nome`: o fim deve ser posterior ao inicio." }
    return [pscustomobject]@{ Nome = $nome; Inicio = $i; Fim = $f; InicioTexto = $ini; FimTexto = $fim }
}

# --- Conferencias (nada roda e nenhuma pasta e criada antes delas) -------
$entradaCheia = Caminho $Entrada
$bancoCheio = Caminho $PerfisBanco
if (-not (Test-Path -LiteralPath $entradaCheia -PathType Leaf)) { ErroDeUso "Entrada nao encontrada: $entradaCheia" }
if (-not (Test-Path -LiteralPath $bancoCheio -PathType Leaf)) { ErroDeUso "Perfis do banco nao encontrados: $bancoCheio" }
$shaEntrada = Sha256 $entradaCheia
$shaBanco = Sha256 $bancoCheio
if ($Sha256Banco -and ($shaBanco -ne $Sha256Banco.ToUpperInvariant())) {
    ErroDeUso "SHA-256 de $bancoCheio e $shaBanco, diferente do esperado ($Sha256Banco). Copie de novo do backup do D3c."
}
if ($Base -notmatch '^[A-Za-z0-9_-]+$') { ErroDeUso "-Base '$Base' invalido (so letras, numeros, _ e -)." }
$ArgsReplay = @($ArgsReplay | Where-Object { $null -ne $_ })
$controladas = '--entrada', '--saida', '--cliente', '--tags', '--perfis', '--inicio', '--fim',
    '--treino-ate', '--treino-inicio', '--treino-fim', '--historico-causal'
$proibidas = @($ArgsReplay | Where-Object { $controladas -contains $_ })
if ($proibidas.Count -gt 0) { ErroDeUso "-ArgsReplay nao pode trazer $($proibidas -join ', '): o script ja controla essas opcoes." }
$descricaoReplay = '--historico-causal' + $(if ($ArgsReplay.Count -gt 0) { ' ' + ($ArgsReplay -join ' ') } else { ', sem regime' })

$cands = @(Lista $Candidatos | ForEach-Object { LerIntervalo $_ 'Candidato' })
$jans = @(Lista $Janelas | ForEach-Object { LerIntervalo $_ 'Janela' })
if ($cands.Count -eq 0) { ErroDeUso 'Informe ao menos um candidato (-Candidatos nome=inicio/fim).' }
if ($jans.Count -eq 0) { ErroDeUso 'Informe ao menos uma janela (-Janelas nome=inicio/fim).' }
$perfisNomes = @($Base) + @($cands | ForEach-Object { $_.Nome })
foreach ($grupo in @(@{ Nomes = $perfisNomes; Tipo = 'perfil (base e candidatos)' }, @{ Nomes = @($jans | ForEach-Object { $_.Nome }); Tipo = 'janela' })) {
    $repetidos = @($grupo.Nomes | Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
    if ($repetidos.Count -gt 0) { ErroDeUso "Nome de $($grupo.Tipo) repetido: $($repetidos -join ', ')." }
}

# Fora da amostra: o periodo do candidato [inicio, fim) nao pode encostar na janela [inicio, fim].
foreach ($c in $cands) {
    foreach ($j in $jans) {
        if (($c.Inicio -le $j.Fim) -and ($j.Inicio -lt $c.Fim)) {
            ErroDeUso ("O candidato {0} [{1}, {2}) encosta na janela {3} [{4}, {5}]: o perfil seria avaliado no periodo em que foi treinado." -f
                $c.Nome, $c.InicioTexto, $c.FimTexto, $j.Nome, $j.InicioTexto, $j.FimTexto)
        }
    }
}

if (-not $Pasta) { $Pasta = 'dados\27_2\medicao_' + (Get-Date -Format 'yyyyMMdd_HHmmss') }
$pastaCheia = Caminho $Pasta
if (Test-Path -LiteralPath $pastaCheia) { ErroDeUso "A pasta ja existe: $pastaCheia (escolha outra com -Pasta)." }

# --- Plano ---------------------------------------------------------------
$passos = New-Object System.Collections.Generic.List[object]
$jsonPorPerfil = @{ $Base = $bancoCheio }
foreach ($c in $cands) {
    $json = Join-Path $pastaCheia "perfis_$($c.Nome).json"
    $jsonPorPerfil[$c.Nome] = $json
    $passos.Add([pscustomobject]@{
        Tipo = 'simular-perfis'; Nome = $c.Nome; Saida = $json; Log = Join-Path $pastaCheia "perfis_$($c.Nome).log"
        Args = @('simular-perfis', '--entrada', $entradaCheia, '--cliente', $Cliente, '--tags', $Tags,
            '--inicio', $c.InicioTexto, '--fim', $c.FimTexto, '--saida', $json, '--perfis-atuais', $bancoCheio)
    })
}

$rodadas = New-Object System.Collections.Generic.List[string]
foreach ($j in $jans) {
    foreach ($p in $perfisNomes) {
        $csv = Join-Path $pastaCheia "$($j.Nome)_$p.csv"
        $rodadas.Add("$($j.Nome):$p=$csv")
        $passos.Add([pscustomobject]@{
            Tipo = 'replay'; Nome = "$($j.Nome)_$p"; Saida = $csv; Log = Join-Path $pastaCheia "$($j.Nome)_$p.log"
            Args = @('--entrada', $entradaCheia, '--saida', $csv, '--cliente', $Cliente, '--tags', $Tags,
                '--perfis', $jsonPorPerfil[$p], '--inicio', $j.InicioTexto, '--fim', $j.FimTexto, '--historico-causal') +
                @($ArgsReplay)
        })
    }
}

$comparar = @('placar-comparar', '--gabarito', $entradaCheia, '--saida', (Join-Path $pastaCheia 'comparacao'),
    '--base', $Base, '--cliente', $Cliente)
if ($Estado) { $comparar += @('--estado', $Estado) }
if ($Noite) { $comparar += @('--noite', $Noite) } else { $comparar += @('--noite', 'nenhuma') }
foreach ($r in $rodadas) { $comparar += @('--rodada', $r) }
$passos.Add([pscustomobject]@{
    Tipo = 'placar-comparar'; Nome = 'comparacao'; Saida = (Join-Path $pastaCheia 'comparacao.md')
    Log = Join-Path $pastaCheia 'comparacao.log'; Args = $comparar
})

function Comando($passo) {
    $partes = $passo.Args | ForEach-Object { if ($_ -match '[\s,]') { "'$_'" } else { $_ } }
    return 'dotnet run --project tools/Cp300OfflineReplay -- ' + ($partes -join ' ')
}

Write-Host "Entrada: $entradaCheia (SHA-256 $shaEntrada)"
Write-Host "Perfis do banco ($Base): $bancoCheio (SHA-256 $shaBanco)"
Write-Host ("Candidatos: " + (($cands | ForEach-Object { "$($_.Nome) [$($_.InicioTexto), $($_.FimTexto))" }) -join '; '))
Write-Host ("Janelas: " + (($jans | ForEach-Object { "$($_.Nome) [$($_.InicioTexto), $($_.FimTexto)]" }) -join '; '))
Write-Host "Replay: $descricaoReplay. Estado: $(if ($Estado) { $Estado } else { '(nenhum)' }). Noite: $(if ($Noite) { $Noite } else { '(desligada)' })."

if ($SoPlanejar) {
    Write-Host "PLANO ($($passos.Count) passos; nada foi executado e nenhuma pasta foi criada; pasta prevista: $pastaCheia):"
    foreach ($p in $passos) { Write-Host "  [$($p.Tipo)] $(Comando $p)" }
    exit 0
}

# --- Execucao ------------------------------------------------------------
if (-not $SemBuild) {
    Write-Host "Compilando o replay ($Configuracao)..."
    & dotnet build $projeto -c $Configuracao --nologo -v q | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Error "Build do replay falhou (codigo $LASTEXITCODE)." -ErrorAction Continue; exit 1 }
}

New-Item -ItemType Directory -Path $pastaCheia | Out-Null
$commit = (& git -C $raiz rev-parse HEAD 2>$null)
$sujo = [bool](& git -C $raiz status --porcelain --untracked-files=no 2>$null)
$executados = New-Object System.Collections.Generic.List[object]

function GravarManifesto([int]$codigoFinal) {
    $manifesto = [pscustomobject]@{
        tarefa = 'BACKLOG 27.2'
        data = (Get-Date).ToString('s')
        commit = "$commit"
        git_com_alteracoes = $sujo
        entrada = [pscustomobject]@{ caminho = $entradaCheia; sha256 = $shaEntrada }
        perfis_banco = [pscustomobject]@{ nome = $Base; caminho = $bancoCheio; sha256 = $shaBanco }
        candidatos = @($cands | ForEach-Object { [pscustomobject]@{ nome = $_.Nome; inicio = $_.InicioTexto; fim = $_.FimTexto } })
        janelas = @($jans | ForEach-Object { [pscustomobject]@{ nome = $_.Nome; inicio = $_.InicioTexto; fim = $_.FimTexto } })
        tags = $Tags; cliente = $Cliente; estado = $Estado; noite = $Noite
        configuracao = $descricaoReplay
        args_replay = @($ArgsReplay)
        passos = $executados.ToArray()
        codigo_final = $codigoFinal
    }
    [System.IO.File]::WriteAllText((Join-Path $pastaCheia 'manifesto.json'), ($manifesto | ConvertTo-Json -Depth 6), $utf8SemBom)
}

foreach ($p in $passos) {
    Write-Host -NoNewline "  [$($p.Tipo)] $($p.Nome) ... "
    $inicio = Get-Date
    $argv = @($p.Args)
    $linhas = & dotnet run --project $projeto -c $Configuracao --no-build --no-launch-profile -- @argv
    $codigo = $LASTEXITCODE
    [System.IO.File]::WriteAllLines($p.Log, [string[]]@($linhas | ForEach-Object { "$_" }), $utf8SemBom)
    $sha = $null
    if (Test-Path -LiteralPath $p.Saida) { $sha = Sha256 $p.Saida }
    $executados.Add([pscustomobject]@{
        tipo = $p.Tipo; nome = $p.Nome; comando = (Comando $p); codigo = $codigo
        saida = $p.Saida; sha256 = $sha; log = $p.Log; segundos = [int]((Get-Date) - $inicio).TotalSeconds
    })
    Write-Host "codigo $codigo, $([int]((Get-Date) - $inicio).TotalSeconds) s"
    if ($codigo -ne 0) {
        GravarManifesto 1
        $motivo = if ($p.Tipo -eq 'simular-perfis' -and $codigo -eq 1) { ' (bloqueio ou trava de TAG73; veja o .avisos.md e o log)' } else { '' }
        Write-Error "O passo $($p.Tipo) $($p.Nome) saiu com codigo $codigo$motivo. Log: $($p.Log)" -ErrorAction Continue
        exit 1
    }
}

GravarManifesto 0
Write-Host ''
Get-Content -LiteralPath $passos[$passos.Count - 1].Log | Where-Object { $_ -notlike 'Saida:*' } | ForEach-Object { Write-Host $_ }
Write-Host "Relatorio: $(Join-Path $pastaCheia 'comparacao.md')"
Write-Host "Manifesto: $(Join-Path $pastaCheia 'manifesto.json')"
exit 0
