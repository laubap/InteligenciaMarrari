<#
.SYNOPSIS
    Encerra o que o tools\Subir-Demo.ps1 subiu: IAFront, IAApi (pelo
    Stop-IAApi.ps1) e Bridge, nessa ordem, e fecha as janelas da demo.

.DESCRIPTION
    Le dados\logs\demo.pid.json (gravado pelo Subir-Demo) e so encerra
    processos cuja identidade confere: mesmo PID, mesma hora de inicio
    (diferenca < 2 s) e nome esperado. PID reutilizado pelo Windows = nada e
    encerrado. Suporta -WhatIf e -Confirm (repassados ao Stop-IAApi).

    Ordem (inversa da subida):
      1. IAFront: encerra a arvore da janela "Demo - IAFront" (npm, node do
         Vite). O Vite nao guarda estado; o encerramento e direto.
      2. IAApi: chama tools\Stop-IAApi.ps1, que confere o PID salvo no
         iaapi.pid.json, mostra CPU, memoria e as ultimas linhas do log e
         encerra (forcado; um ciclo em andamento e interrompido e a decisao
         da tag em processamento pode nao ser gravada). Depois fecha a janela
         do log. Se o Stop-IAApi recusar (codigo 2: PID nao confere; 3: nao
         morreu), a janela fica aberta e o script avisa.
      3. Bridge: manda Ctrl+C ao console do Bridge (o Bridge trata o Ctrl+C:
         para de atender e fecha a conexao com o PSi4) e espera
         -EsperaBridgeSegundos. Se nao sair, encerra a forca (a menos que
         -SemForcarBridge). Depois fecha a janela. Um Bridge que a demo
         reusou (-ReusarBridge) nao e encerrado.
      4. Confere as portas 5001, 5145 (ou a da demo) e 5174.
      5. Se a demo subiu contra uma copia (Subir-Demo -Banco), recalcula o
         SHA-256 dos ia_config.db* originais e compara com o de antes da
         subida (IGUAL/DIFERENTE), ja com a API parada.
      6. Apaga o demo.pid.json se tudo da demo parou.

    Sem demo.pid.json (demo nao subiu pelo script), so a IAApi e parada (pelo
    iaapi.pid.json); o Bridge e o IAFront ficam como estao.

    Codigo de saida: 0 = tudo o que a demo subiu parou; 1 = algo ficou.

.PARAMETER PastaIAApi
    Repositorio da IAApi (onde ficam dados\logs). Padrao: o deste script.

.PARAMETER EsperaBridgeSegundos
    Espera pelo Bridge depois do Ctrl+C. Padrao: 20.

.PARAMETER SemForcarBridge
    Nao encerra o Bridge a forca se ele nao sair com o Ctrl+C.

.EXAMPLE
    .\tools\Parar-Demo.ps1

.EXAMPLE
    .\tools\Parar-Demo.ps1 -WhatIf
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
param(
    [string]$PastaIAApi,
    [ValidateRange(1, 300)]
    [int]$EsperaBridgeSegundos = 20,
    [switch]$SemForcarBridge
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$PortaBridge = 5001
$PortaFront  = 5174

function Write-Passo([string]$Texto) {
    Write-Host ''
    Write-Host ("== {0}" -f $Texto) -ForegroundColor Cyan
}

function Get-Campo($Objeto, [string]$Nome) {
    if ($null -eq $Objeto) { return $null }
    $p = $Objeto.PSObject.Properties[$Nome]
    if ($p) { return $p.Value }
    return $null
}

# Processo vivo com o mesmo PID, a mesma hora de inicio e (se dado) o mesmo nome.
function Get-ProcessoConferido($Registro, [string]$Nome) {
    $id = Get-Campo $Registro 'Pid'
    if (-not $id) { return $null }
    $p = Get-Process -Id $id -ErrorAction SilentlyContinue
    if (-not $p) { return $null }
    if ($Nome -and $p.ProcessName -ne $Nome) {
        Write-Warning ("PID {0} agora e '{1}', nao '{2}': PID reutilizado, nao encerro." -f $id, $p.ProcessName, $Nome)
        return $null
    }
    try {
        $inicio = [datetime]::Parse((Get-Campo $Registro 'Inicio'), $null, [Globalization.DateTimeStyles]::RoundtripKind)
        if ([math]::Abs(($p.StartTime - $inicio).TotalSeconds) -ge 2) {
            Write-Warning ("PID {0} iniciou em {1:o}, o registro diz {2}: PID reutilizado, nao encerro." -f $id, $p.StartTime, (Get-Campo $Registro 'Inicio'))
            return $null
        }
    } catch { return $null }
    return $p
}

# Descendentes de um processo (criados depois do pai, para nao pegar PID reutilizado),
# do mais profundo para o mais raso.
function Get-Descendentes([System.Diagnostics.Process]$Raiz) {
    $todos = @(Get-CimInstance Win32_Process)
    $achados = New-Object System.Collections.ArrayList
    $fila = New-Object System.Collections.Queue
    $fila.Enqueue([pscustomobject]@{ Pid = $Raiz.Id; Inicio = $Raiz.StartTime })
    while ($fila.Count -gt 0) {
        $atual = $fila.Dequeue()
        foreach ($p in $todos) {
            if ($p.ParentProcessId -eq $atual.Pid -and $p.ProcessId -ne $atual.Pid -and
                $p.CreationDate -ge $atual.Inicio.AddSeconds(-1)) {
                [void]$achados.Add($p)
                $fila.Enqueue([pscustomobject]@{ Pid = $p.ProcessId; Inicio = $p.CreationDate })
            }
        }
    }
    $lista = @($achados)
    [array]::Reverse($lista)
    return $lista
}

function Stop-Arvore {
    [CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
    param([System.Diagnostics.Process]$Raiz, [string]$Descricao)
    $filhos = @(Get-Descendentes $Raiz)
    if (-not $PSCmdlet.ShouldProcess(("{0} (PID {1} e {2} processo(s) filho(s))" -f $Descricao, $Raiz.Id, $filhos.Count), 'Encerrar')) { return }
    foreach ($f in $filhos) {
        Stop-Process -Id $f.ProcessId -Force -ErrorAction SilentlyContinue
    }
    Stop-Process -Id $Raiz.Id -Force -ErrorAction SilentlyContinue
    try { Wait-Process -Id $Raiz.Id -Timeout 10 -ErrorAction Stop } catch { }
}

function Get-OcupantePorta([int]$Porta) {
    try {
        $c = Get-NetTCPConnection -LocalPort $Porta -State Listen -ErrorAction Stop | Select-Object -First 1
    } catch { return $null }
    if (-not $c) { return $null }
    $nome = '?'
    if ($c.OwningProcess -eq 4) { $nome = 'System (http.sys)' }
    else { $p = Get-Process -Id $c.OwningProcess -ErrorAction SilentlyContinue; if ($p) { $nome = $p.ProcessName } }
    return ('PID {0} ({1})' -f $c.OwningProcess, $nome)
}

# Ctrl+C no console de outro processo, a partir de um PowerShell escondido
# (FreeConsole/AttachConsole nao podem rodar nesta sessao sem soltar o console dela).
function Send-CtrlC([int]$Alvo) {
    $codigo = @"
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class DemoCtrlC {
    [DllImport("kernel32.dll")] public static extern bool FreeConsole();
    [DllImport("kernel32.dll")] public static extern bool AttachConsole(uint pid);
    [DllImport("kernel32.dll")] public static extern bool SetConsoleCtrlHandler(IntPtr h, bool add);
    [DllImport("kernel32.dll")] public static extern bool GenerateConsoleCtrlEvent(uint ev, uint grupo);
}
'@
[void][DemoCtrlC]::FreeConsole()
if (-not [DemoCtrlC]::AttachConsole($Alvo)) { exit 2 }
[void][DemoCtrlC]::SetConsoleCtrlHandler([IntPtr]::Zero, `$true)
if (-not [DemoCtrlC]::GenerateConsoleCtrlEvent(0, 0)) { exit 3 }
Start-Sleep -Milliseconds 500
exit 0
"@
    $cod = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($codigo))
    $p = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-EncodedCommand', $cod) `
        -WindowStyle Hidden -Wait -PassThru
    return $p.ExitCode
}

# SHA-256 com compartilhamento total (as mesmas funcoes do Subir-Demo).
function Get-HashCompartilhado([string]$Caminho) {
    try {
        $fs = [IO.File]::Open($Caminho, [IO.FileMode]::Open, [IO.FileAccess]::Read,
            ([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
        try {
            $sha = [Security.Cryptography.SHA256]::Create()
            try { return (-join ($sha.ComputeHash($fs) | ForEach-Object { $_.ToString('X2') })) }
            finally { $sha.Dispose() }
        } finally { $fs.Dispose() }
    } catch {
        return ('ERRO: ' + $_.Exception.Message)
    }
}

function Get-HashesBanco([string]$Pasta) {
    return @(Get-ChildItem -LiteralPath $Pasta -Filter 'ia_config.db*' -File | Sort-Object Name |
        ForEach-Object { [pscustomobject]@{ Arquivo = $_.Name; Hash = (Get-HashCompartilhado $_.FullName) } })
}

# ---------------------------------------------------------------- registro

$repoDoScript = Split-Path -Parent $PSScriptRoot
if (-not $PastaIAApi) { $PastaIAApi = $repoDoScript }
$pastaLogs = Join-Path $PastaIAApi 'dados\logs'
$arquivoDemo = Join-Path $pastaLogs 'demo.pid.json'
$arquivoStatusApi = Join-Path $pastaLogs 'demo_api.status.txt'
$stopApi = Join-Path $PastaIAApi 'tools\Stop-IAApi.ps1'
if (-not (Test-Path -LiteralPath $stopApi)) { throw "Stop-IAApi.ps1 nao encontrado: $stopApi" }

$reg = $null
if (Test-Path -LiteralPath $arquivoDemo) {
    $reg = Get-Content -LiteralPath $arquivoDemo -Raw | ConvertFrom-Json
    Write-Host ("Demo registrada em {0} (subida em {1})." -f $arquivoDemo, (Get-Campo $reg 'Criado'))
} else {
    Write-Warning "Sem $arquivoDemo : so a IAApi sera parada (pelo iaapi.pid.json). Bridge e IAFront ficam como estao."
}
$urlApi = $(if (Get-Campo $reg 'UrlApi') { Get-Campo $reg 'UrlApi' } else { 'http://localhost:5145' })
$portaApi = ([uri]$urlApi).Port
$ficou = @()

# ---------------------------------------------------------------- 1. IAFront

Write-Passo '1. IAFront'
$janelaFront = Get-ProcessoConferido (Get-Campo (Get-Campo $reg 'Front') 'Janela') 'powershell'
if ($janelaFront) {
    Stop-Arvore $janelaFront 'janela do IAFront'
    if (-not $WhatIfPreference) {
        if (Get-Process -Id $janelaFront.Id -ErrorAction SilentlyContinue) { $ficou += 'janela do IAFront' }
        else { Write-Host '  IAFront encerrado.' }
    }
} else {
    Write-Host '  Janela do IAFront da demo nao esta aberta.'
}

# ---------------------------------------------------------------- 2. IAApi

Write-Passo '2. IAApi (Stop-IAApi.ps1)'
# O Stop-IAApi so chama "exit" nos desvios; no sucesso termina sem exit e nao mexe no $LASTEXITCODE.
$global:LASTEXITCODE = 0
& $stopApi -PastaLogs $pastaLogs -WhatIf:$WhatIfPreference
$codigoStop = $LASTEXITCODE
switch ($codigoStop) {
    0 { }
    1 { Write-Host '  Nenhuma IAApi registrada no iaapi.pid.json.' }
    2 { $ficou += 'IAApi (Stop-IAApi: PID nao confere; nada encerrado)' }
    3 { $ficou += 'IAApi (Stop-IAApi: processo nao morreu em 15 s)' }
    default { $ficou += ("IAApi (Stop-IAApi saiu com {0})" -f $codigoStop) }
}
$janelaApi = Get-ProcessoConferido (Get-Campo (Get-Campo $reg 'Api') 'Janela') 'powershell'
if ($janelaApi) {
    if ($codigoStop -eq 0 -or $codigoStop -eq 1) {
        # Sem IAApi registrada viva, o que ainda estiver sob a janela (build em andamento) pode sair junto.
        Stop-Arvore $janelaApi 'janela do log da IAApi'
        if (-not $WhatIfPreference -and (Get-Process -Id $janelaApi.Id -ErrorAction SilentlyContinue)) { $ficou += 'janela do log da IAApi' }
    } else {
        Write-Warning ("Janela do log da IAApi (PID {0}) mantida: a IAApi pode ser filha dela e o Stop-IAApi nao a encerrou." -f $janelaApi.Id)
        $ficou += 'janela do log da IAApi'
    }
}

# ---------------------------------------------------------------- 3. Bridge

Write-Passo '3. Bridge'
$bridge = Get-Campo $reg 'Bridge'
if ($null -eq $bridge) {
    Write-Host '  Sem registro da demo: Bridge nao e encerrado por este script.'
} elseif (Get-Campo $bridge 'Reusado') {
    Write-Host '  O Bridge foi reusado (-ReusarBridge): nao foi a demo que o subiu; fica aberto.'
} else {
    $exeNome = [IO.Path]::GetFileNameWithoutExtension([string](Get-Campo $bridge 'Exe'))
    $janelaBridge = Get-ProcessoConferido (Get-Campo $bridge 'Janela') 'powershell'
    $procBridge = Get-ProcessoConferido (Get-Campo $bridge 'Processo') $exeNome
    if (-not $procBridge -and $janelaBridge) {
        # O Bridge pode ter subido sem ser registrado (nao respondeu a tempo): procurar sob a janela.
        $filho = @(Get-Descendentes $janelaBridge | Where-Object { $_.Name -eq "$exeNome.exe" }) | Select-Object -First 1
        if ($filho) { $procBridge = Get-Process -Id $filho.ProcessId -ErrorAction SilentlyContinue }
    }
    if ($procBridge) {
        if ($PSCmdlet.ShouldProcess(("Bridge (PID {0})" -f $procBridge.Id), 'Enviar Ctrl+C')) {
            $codCtrl = Send-CtrlC $procBridge.Id
            if ($codCtrl -ne 0) { Write-Warning ("Envio do Ctrl+C saiu com {0}; conferindo se o Bridge saiu mesmo assim." -f $codCtrl) }
            $saiu = $true
            try { Wait-Process -Id $procBridge.Id -Timeout $EsperaBridgeSegundos -ErrorAction Stop } catch { $saiu = $false }
            if (-not (Get-Process -Id $procBridge.Id -ErrorAction SilentlyContinue)) { $saiu = $true }
            if ($saiu) {
                Write-Host '  Bridge saiu pelo Ctrl+C (conexao com o PSi4 fechada pelo proprio Bridge).'
            } elseif ($SemForcarBridge) {
                Write-Warning ("O Bridge nao saiu em {0} s e -SemForcarBridge foi pedido: fica aberto." -f $EsperaBridgeSegundos)
                $ficou += 'Bridge'
            } else {
                Write-Warning ("O Bridge nao saiu em {0} s com o Ctrl+C: encerrando a forca." -f $EsperaBridgeSegundos)
                Stop-Process -Id $procBridge.Id -Force
                try { Wait-Process -Id $procBridge.Id -Timeout 10 -ErrorAction Stop } catch { }
                if (Get-Process -Id $procBridge.Id -ErrorAction SilentlyContinue) { $ficou += 'Bridge' }
            }
        }
    } else {
        Write-Host '  Processo do Bridge da demo nao esta rodando.'
    }
    if ($janelaBridge -and @($ficou | Where-Object { $_ -eq 'Bridge' }).Count -eq 0) {
        Stop-Arvore $janelaBridge 'janela do Bridge'
        if (-not $WhatIfPreference -and (Get-Process -Id $janelaBridge.Id -ErrorAction SilentlyContinue)) { $ficou += 'janela do Bridge' }
    }
}

# ---------------------------------------------------------------- 4. conferencia

Write-Passo '4. Portas'
foreach ($porta in @($PortaFront, $portaApi, $PortaBridge)) {
    $o = Get-OcupantePorta $porta
    if ($o) { Write-Host ("  {0}: ainda ocupada por {1}" -f $porta, $o) -ForegroundColor Yellow }
    else    { Write-Host ("  {0}: livre" -f $porta) }
}
if ((Get-Campo $bridge 'Reusado') -and (Get-OcupantePorta $PortaBridge)) {
    Write-Host '  (a 5001 e do Bridge reusado, que nao e encerrado por este script)'
}

$banco = Get-Campo $reg 'Banco'
if ($banco -and (Get-Campo $banco 'Copia')) {
    Write-Passo '5. Banco original (a demo usou uma copia)'
    $pastaOriginal = Get-Campo $banco 'PastaOriginal'
    Write-Host ("  Copia usada: {0}" -f (Get-Campo $banco 'Caminho'))
    Write-Host ("  SHA-256 dos originais em {0}:" -f $pastaOriginal)
    $antes = @(Get-Campo $banco 'HashOriginalAntes')
    $agora = @(Get-HashesBanco $pastaOriginal)
    $nomes = @(@($antes | ForEach-Object { $_.Arquivo }) + @($agora | ForEach-Object { $_.Arquivo }) | Sort-Object -Unique)
    $difOriginal = 0
    foreach ($nome in $nomes) {
        $a = @($antes | Where-Object { $_.Arquivo -eq $nome } | ForEach-Object { $_.Hash }) | Select-Object -First 1
        $d = @($agora | Where-Object { $_.Arquivo -eq $nome } | ForEach-Object { $_.Hash }) | Select-Object -First 1
        $sit = $(if (-not $a) { 'NOVO' } elseif (-not $d) { 'SUMIU' }
                 elseif ($a -like 'ERRO*' -or $d -like 'ERRO*') { 'ERRO DE LEITURA' }
                 elseif ($a -eq $d) { 'IGUAL' } else { 'DIFERENTE' })
        if ($sit -ne 'IGUAL') { $difOriginal++ }
        Write-Host ("    {0}: {1}" -f $nome, $sit) -ForegroundColor $(if ($sit -eq 'IGUAL') { 'Gray' } else { 'Red' })
        Write-Host ("      antes: {0}" -f $(if ($a) { $a } else { '-' }))
        Write-Host ("      agora: {0}" -f $(if ($d) { $d } else { '-' }))
    }
    if ($difOriginal -gt 0) { Write-Warning 'O ORIGINAL MUDOU (ou nao pode ser lido) durante a demo com a copia. Investigue antes de seguir o roteiro.' }
    elseif ($nomes.Count -gt 0) { Write-Host '  Original intocado.' }
}

if ($WhatIfPreference) { exit 0 }
if ($ficou.Count -gt 0) {
    Write-Warning ("Ficou rodando: {0}. Registro mantido em {1}." -f ($ficou -join '; '), $arquivoDemo)
    exit 1
}
foreach ($arq in @($arquivoDemo, $arquivoStatusApi)) {
    if (Test-Path -LiteralPath $arq) { Remove-Item -LiteralPath $arq }
}
Write-Host ''
Write-Host 'Demo parada. Logs da IAApi mantidos em dados\logs.'
exit 0
