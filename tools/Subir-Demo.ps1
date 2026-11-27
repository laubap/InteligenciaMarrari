<#
.SYNOPSIS
    Sobe tudo para a demo, cada servico na sua janela do PowerShell:
    Bridge (5001), IAApi em Development com as chaves do roteiro T43-T46
    (5145) e IAFront (npm run dev, 5174). Para parar: tools\Parar-Demo.ps1.

.DESCRIPTION
    Licao da RC-12 (BACKLOG, atualizacao de 23/11): PC com pouca RAM; Bridge e
    API em janelas proprias, fora do VS Code; sem o Dump; fechar programas
    pesados. Este script so organiza a subida; nao muda codigo, appsettings
    nem banco.

    ATENCAO: a IAApi sobe com o MonitoramentoTagsService, que le o Bridge, roda
    a deteccao e GRAVA decisoes no ia_config.db. As chaves de regra mudam a
    deteccao do PK2. Use so numa sessao autorizada.

    Passos:
      0. Confere os caminhos (exe do Bridge, IAApi.csproj, Start-IAApiComLog,
         IAFront com node_modules) e se ja existe uma demo no ar.
      1. Portas livres: 5001 (Bridge), a da -UrlApi (5145) e 5174 (IAFront).
         Porta ocupada = PARA sem subir nada. A 5001 do Bridge aparece como do
         PID 4 (System), porque o HttpListener usa o http.sys.
         Com -ReusarBridge, um Bridge ja aberto (pelo iniciar-bridge.bat, p.ex.)
         e aproveitado, e o Parar-Demo nao o encerra.
      2. Avisos (nao bloqueiam sozinhos; perguntam antes de seguir, a menos que
         -SemPerguntar): LiveMonitor aberto (porta 5173 ou node do LiveMonitor;
         P42), mais janelas do VS Code que -MaxJanelasVSCode, Dump do
         Intelligence Lab rodando, DB Browser aberto, memoria fisica livre ou
         memoria virtual (commit) livre abaixo de -MemoriaLivreMinimaMB.
      3. Bridge na janela "Demo - Bridge" e espera responder: primeiro GET /
         (404 do proprio Bridge = laco de atendimento no ar), depois GET
         /valor-atual?tagName=<-TagTesteBridge> (so leitura no PSi4).
         200 = ok; 404 = conectado, mas a tag sem valor nos ultimos 2 min
         (aviso); outro codigo ou sem resposta = PARA e NAO sobe a API.
      4. IAApi na janela "Demo - IAApi (log)": a janela define as chaves de
         regra como variaveis de ambiente (so naquele processo, nada em disco,
         como na fase A7 do roteiro), define Llm__Habilitado=false (a menos
         que -ComLlm) e chama tools\Start-IAApiComLog.ps1,
         que compila, sobe a API escondida com log em dados\logs e grava o
         iaapi.pid.json (lido pelo Stop-IAApi.ps1). Depois a janela mostra o
         log ao vivo (Get-Content -Wait). Fechar essa janela NAO para a API.
         Espera o GET /api/regras-tags/<Cliente> responder 200.
         Se a API nao subir, PARA e nao sobe o IAFront.
      5. IAFront na janela "Demo - IAFront", com IAAPI_URL = -UrlApi e
         VITE_CLIENTE_ID = -Cliente (so naquele processo; sobrepoe o
         .env.local). Espera http://127.0.0.1:5174/ responder.
      6. Resumo: cada servico no ar ou nao, o banco em uso e as chaves pela
         rota GET /api/regras-tags/<Cliente> (campos "ligada" de cada regra).

    Banco (-Banco, ensaio da 45.7 contra a copia, como na fase A do roteiro):
      - o banco e "Data Source=ia_config.db", relativo ao diretorio de
        trabalho e fixo no codigo. Por isso -Banco tem de apontar para um
        arquivo chamado ia_config.db, numa pasta propria (a copia feita com
        os ia_config.db* do roteiro). A API roda nessa pasta, com
        --contentRoot no repositorio (Start-IAApiComLog -PastaBanco);
      - sem -Banco (ou apontando para o do repositorio): o banco de sempre;
      - com copia: o SHA-256 dos ia_config.db* ORIGINAIS (pasta da IAApi) e
        calculado antes de subir e de novo no resumo (IGUAL/DIFERENTE), e a
        ultima escrita da copia e mostrada (antes/agora; mudar e o indicio de
        que a API grava na copia). O Parar-Demo compara de novo no fim;
      - Models\ e ModelsML\ (ContentRootPath) continuam os do repositorio.

    Registro: dados\logs\demo.pid.json (PID e hora de inicio de cada janela e
    do Bridge), gravado a cada passo, para o Parar-Demo encerrar so o que esta
    demo subiu.

    Chaves de regra (Docs/ROTEIRO_T43_T46.md, ponto 4 e fase A7), cada uma com
    Habilitado = true e ClientesHabilitados = [<Cliente>]:
      ValorCongelado, EstadoEquipamento, FaixaValida, ContadorVida,
      BalancoMassa, RelacaoTags.
    HistoricoCausal e RegimeCombinado vem do appsettings.Development.json
    (Start-IAApiComLog registra o valor no config.json do log).
    Com uma chave ligada, um parametro invalido derruba a subida
    (ValidateOnStart). -SemChavesRegras sobe sem elas.

    LLM: por padrao a janela da API define Llm__Habilitado=false (variavel de
    ambiente so naquele processo, como as chaves de regra; o appsettings.json
    continua com o valor dele). Com Llm:Habilitado=false, a interpretacao das
    anomalias usa o RuleBasedAnomalyInterpretationService (caminho por regras)
    e nao chama o LM Studio. -ComLlm nao define a variavel: vale o appsettings.

    Limites da conferencia pela rota:
      - a rota so lista tags com regra cadastrada; sem cadastro (ou sem as
        migrations T43-T46 no banco) volta lista vazia, e o "ligada" nao
        aparece mesmo com a chave pedida;
      - ValorCongelado so aparece em tag com linha propria (o PK2 nao tem);
      - RelacaoTags nao tem campo "ligada": a rota mostra so as relacoes.

.PARAMETER PastaIAMarrari
    Pasta que contem os projetos. Padrao: a pasta acima do repositorio da
    IAApi (IA MARRARI).

.PARAMETER PastaBridge
    Projeto do Bridge. Padrao: <PastaIAMarrari>\PowerServerCurrentTagsPropGet\PowerServerCurrentTagsPropGet.

.PARAMETER ExeBridge
    Executavel do Bridge. Padrao: <PastaBridge>\bin\Debug\net48\PowerServerCurrentTagsPropGet.exe.

.PARAMETER PastaIAApi
    Repositorio da IAApi. Padrao: o repositorio deste script.

.PARAMETER PastaIAFront
    Projeto do IAFront. Padrao: <PastaIAMarrari>\IAFront.

.PARAMETER Banco
    Caminho do ia_config.db a usar (copia do ensaio). O arquivo tem de se
    chamar ia_config.db. Padrao: o ia_config.db do repositorio da IAApi.

.PARAMETER UrlApi
    Endereco da IAApi (repassado ao Start-IAApiComLog e ao proxy do IAFront).
    Padrao: http://localhost:5145.

.PARAMETER Cliente
    Cliente das chaves, da rota de conferencia e do IAFront. Padrao: PK2.

.PARAMETER TagTesteBridge
    Tag lida no teste do Bridge. Padrao: <Cliente>.TAG22.

.PARAMETER SemChavesRegras
    Sobe a API sem as 6 chaves de regra.

.PARAMETER ComLlm
    Nao desliga o LLM: sobe sem a variavel Llm__Habilitado, valendo o
    appsettings (Llm:Habilitado). Sem o switch: Llm__Habilitado=false.

.PARAMETER SemBuild
    Repassado ao Start-IAApiComLog (usa a DLL ja compilada; poupa memoria).

.PARAMETER ReusarBridge
    Aceita um Bridge ja aberto na 5001 em vez de exigir a porta livre.

.PARAMETER SemPerguntar
    Segue mesmo com avisos, sem perguntar.

.PARAMETER MemoriaLivreMinimaMB
    Abaixo disso (fisica ou virtual livre), avisa. Padrao: 2048.

.PARAMETER MaxJanelasVSCode
    Mais janelas do VS Code que isso, avisa. Padrao: 1.

.PARAMETER EsperaBridgeSegundos
    Tempo maximo para o Bridge responder. Padrao: 90.

.PARAMETER EsperaApiSegundos
    Tempo maximo para a API responder (inclui o build). Padrao: 300.

.PARAMETER EsperaFrontSegundos
    Tempo maximo para o IAFront responder. Padrao: 90.

.EXAMPLE
    .\tools\Subir-Demo.ps1

.EXAMPLE
    .\tools\Subir-Demo.ps1 -SemBuild -ReusarBridge

.EXAMPLE
    .\tools\Subir-Demo.ps1 -SemChavesRegras

.EXAMPLE
    .\tools\Subir-Demo.ps1 -ComLlm

    Sobe com o LLM conforme o appsettings (LM Studio precisa estar no ar).

.EXAMPLE
    .\tools\Subir-Demo.ps1 -Banco "$W\ensaio\ia_config.db" -SemChavesRegras

    Ensaio da 45.7 (fase A5: chaves desligadas) contra a copia.
#>
[CmdletBinding()]
param(
    [string]$PastaIAMarrari,
    [string]$PastaBridge,
    [string]$ExeBridge,
    [string]$PastaIAApi,
    [string]$PastaIAFront,
    [string]$Banco,
    [string]$UrlApi = 'http://localhost:5145',
    [string]$Cliente = 'PK2',
    [string]$TagTesteBridge,
    [switch]$SemChavesRegras,
    [switch]$ComLlm,
    [switch]$SemBuild,
    [switch]$ReusarBridge,
    [switch]$SemPerguntar,
    [ValidateRange(0, 65536)]
    [int]$MemoriaLivreMinimaMB = 2048,
    [ValidateRange(0, 20)]
    [int]$MaxJanelasVSCode = 1,
    [ValidateRange(5, 600)]
    [int]$EsperaBridgeSegundos = 90,
    [ValidateRange(10, 1200)]
    [int]$EsperaApiSegundos = 300,
    [ValidateRange(5, 600)]
    [int]$EsperaFrontSegundos = 90
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$PortaBridge = 5001   # fixa no Program.cs do Bridge (HttpListener)
$PortaFront  = 5174   # fixa no vite.config.ts do IAFront (strictPort)
$PortaLiveMonitor = 5173
$ChavesRegras = @('ValorCongelado', 'EstadoEquipamento', 'FaixaValida', 'ContadorVida', 'BalancoMassa', 'RelacaoTags')

# ---------------------------------------------------------------- funcoes

function Write-Passo([string]$Texto) {
    Write-Host ''
    Write-Host ("== {0}" -f $Texto) -ForegroundColor Cyan
}

# Texto entre aspas simples para um comando do PowerShell.
function ConvertTo-Literal([string]$Texto) { return "'" + $Texto.Replace("'", "''") + "'" }

# Abre uma janela nova do PowerShell rodando $Comando (-NoExit: a janela fica
# aberta se o programa cair, para ler o erro).
function Start-JanelaPowerShell([string]$Comando, [string]$Pasta) {
    $codificado = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($Comando))
    return Start-Process -FilePath 'powershell.exe' `
        -ArgumentList @('-NoExit', '-NoProfile', '-EncodedCommand', $codificado) `
        -WorkingDirectory $Pasta -PassThru
}

# Codigo HTTP da resposta, ou $null sem resposta.
function Get-CodigoHttp([string]$Url, [int]$TimeoutSec = 10) {
    try {
        $r = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec $TimeoutSec -ErrorAction Stop
        return [int]$r.StatusCode
    } catch [System.Net.WebException] {
        if ($_.Exception.Response) { return [int]$_.Exception.Response.StatusCode }
        return $null
    } catch {
        return $null
    }
}

function Get-OcupantePorta([int]$Porta) {
    try {
        $c = Get-NetTCPConnection -LocalPort $Porta -State Listen -ErrorAction Stop | Select-Object -First 1
    } catch { return $null }
    if (-not $c) { return $null }
    $nome = '?'
    if ($c.OwningProcess -eq 4) { $nome = 'System (http.sys; um HttpListener, p.ex. o Bridge)' }
    else {
        $p = Get-Process -Id $c.OwningProcess -ErrorAction SilentlyContinue
        if ($p) { $nome = $p.ProcessName }
    }
    return [pscustomobject]@{ Porta = $Porta; Pid = $c.OwningProcess; Processo = $nome }
}

function Get-ProcessoVivo($Registro) {
    if ($null -eq $Registro -or -not $Registro.Pid) { return $null }
    $p = Get-Process -Id $Registro.Pid -ErrorAction SilentlyContinue
    if (-not $p) { return $null }
    try {
        $inicio = [datetime]::Parse($Registro.Inicio, $null, [Globalization.DateTimeStyles]::RoundtripKind)
        if ([math]::Abs(($p.StartTime - $inicio).TotalSeconds) -ge 2) { return $null }
    } catch { return $null }
    return $p
}

function Get-JanelasVSCode {
    if (-not ('DemoJanelasVisiveis' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class DemoJanelasVisiveis {
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    // Janelas visiveis e com titulo dos processos informados.
    public static int Contar(int[] pids) {
        var alvo = new HashSet<uint>();
        foreach (var p in pids) alvo.Add((uint)p);
        int n = 0;
        EnumWindows((h, l) => {
            uint p; GetWindowThreadProcessId(h, out p);
            if (alvo.Contains(p) && IsWindowVisible(h) && GetWindowTextLength(h) > 0) n++;
            return true;
        }, IntPtr.Zero);
        return n;
    }
}
'@
    }
    $procs = @(Get-Process -Name 'Code' -ErrorAction SilentlyContinue)
    if ($procs.Count -eq 0) { return [pscustomobject]@{ Janelas = 0; MB = 0 } }
    $mb = [int](($procs | Measure-Object -Property WorkingSet64 -Sum).Sum / 1MB)
    return [pscustomobject]@{ Janelas = [DemoJanelasVisiveis]::Contar([int[]]@($procs | ForEach-Object { $_.Id })); MB = $mb }
}

# Propriedade de um objeto do JSON, ou $null (sem erro do StrictMode se nao existir).
function Get-Campo($Objeto, [string]$Nome) {
    if ($null -eq $Objeto) { return $null }
    $p = $Objeto.PSObject.Properties[$Nome]
    if ($p) { return $p.Value }
    return $null
}

# PID da janela registrada (ou o motivo de nao haver), para o resumo.
function Get-TextoJanela($Parte) {
    if ($null -eq $Parte) { return '' }
    if ($Parte.Contains('Reusado') -and $Parte.Reusado) { return 'Bridge ja aberto (reusado)' }
    if ($Parte.Janela) { return ('PID {0}' -f $Parte.Janela.Pid) }
    return 'nao aberta'
}

# SHA-256 de um arquivo aberto com compartilhamento total (o SQLite pode estar com ele aberto).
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

# Hash de cada ia_config.db* da pasta (o mesmo filtro do roteiro).
function Get-HashesBanco([string]$Pasta) {
    return @(Get-ChildItem -LiteralPath $Pasta -Filter 'ia_config.db*' -File | Sort-Object Name |
        ForEach-Object { [pscustomobject]@{ Arquivo = $_.Name; Hash = (Get-HashCompartilhado $_.FullName) } })
}

# Compara os hashes de antes com os de agora: IGUAL, DIFERENTE, NOVO, SUMIU ou ERRO.
function Show-ComparacaoHashes($Antes, $Agora) {
    $nomes = @(@($Antes | ForEach-Object { $_.Arquivo }) + @($Agora | ForEach-Object { $_.Arquivo }) | Sort-Object -Unique)
    $diferentes = 0
    foreach ($nome in $nomes) {
        $a = @($Antes | Where-Object { $_.Arquivo -eq $nome } | ForEach-Object { $_.Hash }) | Select-Object -First 1
        $d = @($Agora | Where-Object { $_.Arquivo -eq $nome } | ForEach-Object { $_.Hash }) | Select-Object -First 1
        $sit = $(if (-not $a) { 'NOVO' } elseif (-not $d) { 'SUMIU' }
                 elseif ($a -like 'ERRO*' -or $d -like 'ERRO*') { 'ERRO DE LEITURA' }
                 elseif ($a -eq $d) { 'IGUAL' } else { 'DIFERENTE' })
        if ($sit -ne 'IGUAL') { $diferentes++ }
        $cor = $(if ($sit -eq 'IGUAL') { 'Gray' } else { 'Red' })
        Write-Host ("    {0}: {1}" -f $nome, $sit) -ForegroundColor $cor
        Write-Host ("      antes: {0}" -f $(if ($a) { $a } else { '-' }))
        Write-Host ("      agora: {0}" -f $(if ($d) { $d } else { '-' }))
    }
    if ($nomes.Count -eq 0) { Write-Host '    (nenhum ia_config.db* na pasta original)' }
    return $diferentes
}

function Show-Banco {
    $b = $script:registro.Banco
    if (-not $b.Copia) {
        Write-Host ("Banco em uso: {0} (o de sempre)" -f $b.Caminho)
    } else {
        Write-Host ("Banco em uso: {0} (COPIA)" -f $b.Caminho) -ForegroundColor Yellow
        $escritaAgora = (Get-Item -LiteralPath $b.Caminho).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
        Write-Host ("  Ultima escrita da copia: antes {0}; agora {1}{2}" -f $b.CopiaUltimaEscritaAntes, $escritaAgora,
            $(if ($escritaAgora -ne $b.CopiaUltimaEscritaAntes) { ' (mudou: a API esta gravando na copia)' }
              else { ' (sem mudanca ainda; o primeiro ciclo pode demorar)' }))
        Write-Host ("  SHA-256 dos originais em {0}:" -f $b.PastaOriginal)
        $dif = Show-ComparacaoHashes $b.HashOriginalAntes (Get-HashesBanco $b.PastaOriginal)
        if ($dif -gt 0) { Write-Warning 'O ORIGINAL MUDOU ou nao pode ser lido. Pare a demo (tools\Parar-Demo.ps1) e investigue antes de seguir.' }
    }
    if (Test-Path -LiteralPath $arquivoPidApi) {
        $regApi = Get-Content -LiteralPath $arquivoPidApi -Raw | ConvertFrom-Json
        $bancoApi = Get-Campo $regApi 'Banco'
        if ($bancoApi -and -not [string]::Equals($bancoApi, $b.Caminho, [StringComparison]::OrdinalIgnoreCase)) {
            Write-Warning ("O iaapi.pid.json registra outro banco: {0}" -f $bancoApi)
        }
    }
}

function Save-Registro {
    $script:registro.Atualizado = (Get-Date).ToString('o')
    Set-Content -LiteralPath $arquivoDemo -Value ($script:registro | ConvertTo-Json -Depth 4) -Encoding UTF8
}

function Show-Resumo {
    Write-Passo 'Resumo'
    $linhas = @()
    $codBridge = Get-CodigoHttp ("http://localhost:{0}/" -f $PortaBridge) 5
    $linhas += [pscustomobject]@{ Servico = 'Bridge';  Endereco = "http://localhost:$PortaBridge"
        Situacao = $(if ($codBridge) { 'NO AR' } else { 'FORA' }); Janela = Get-TextoJanela $script:registro.Bridge }
    $codApi = Get-CodigoHttp ("{0}/api/regras-tags/{1}" -f $UrlApi.TrimEnd('/'), $Cliente) 30
    $linhas += [pscustomobject]@{ Servico = 'IAApi';   Endereco = $UrlApi
        Situacao = $(if ($codApi -eq 200) { 'NO AR' } elseif ($codApi) { "RESPONDE $codApi" } else { 'FORA' }); Janela = Get-TextoJanela $script:registro.Api }
    $codFront = Get-CodigoHttp ("http://127.0.0.1:{0}/" -f $PortaFront) 10
    $linhas += [pscustomobject]@{ Servico = 'IAFront'; Endereco = "http://127.0.0.1:$PortaFront"
        Situacao = $(if ($codFront -eq 200) { 'NO AR' } elseif ($codFront) { "RESPONDE $codFront" } else { 'FORA' }); Janela = Get-TextoJanela $script:registro.Front }
    $linhas | Format-Table -AutoSize | Out-Host

    Show-Banco
    Write-Host ''
    Write-Host ("Chaves pedidas nesta subida: {0}" -f $(if ($SemChavesRegras) { 'nenhuma (-SemChavesRegras)' }
        else { ($ChavesRegras -join ', ') + " = true para $Cliente" }))
    Write-Host ("LLM nesta subida: {0}" -f $(if ($ComLlm) { 'conforme o appsettings (-ComLlm)' }
        else { 'desligado (Llm__Habilitado=false; interpretacao por regras)' }))

    if ($codApi -ne 200) {
        Write-Host 'Sem a API no ar, nao ha como conferir as chaves pela rota.'
        return
    }
    $regras = @(Invoke-RestMethod -Uri ("{0}/api/regras-tags/{1}" -f $UrlApi.TrimEnd('/'), $Cliente) -TimeoutSec 30)
    if ($regras.Count -eq 0) {
        Write-Warning (("GET /api/regras-tags/{0} voltou vazio: nenhuma regra cadastrada (ou o banco sem as " +
            "migrations T43-T46). O campo 'ligada' so aparece em tag com regra.") -f $Cliente)
        return
    }
    Write-Host ("Chaves pela rota GET /api/regras-tags/{0} ({1} tags com regra):" -f $Cliente, $regras.Count)
    $porRegra = @()
    foreach ($campo in @('faixaValida', 'estadoEquipamento', 'contadorVida', 'valorCongelado', 'balancoMassa')) {
        $com = @($regras | Where-Object { $null -ne (Get-Campo $_ $campo) })
        $ligadas = @($com | Where-Object { (Get-Campo (Get-Campo $_ $campo) 'ligada') -eq $true })
        $porRegra += [pscustomobject]@{
            Regra = $campo; TagsComRegra = $com.Count; Ligada = $ligadas.Count
            Situacao = $(if ($com.Count -eq 0) { 'sem regra cadastrada (rota nao mostra)' }
                         elseif ($ligadas.Count -eq $com.Count) { 'LIGADA' }
                         elseif ($ligadas.Count -eq 0) { 'DESLIGADA' } else { 'PARCIAL' })
        }
    }
    $relacoes = @($regras | ForEach-Object { @(Get-Campo $_ 'relacoes') } |
        Where-Object { $null -ne $_ -and (Get-Campo $_ 'papel') -eq 'prevista' })
    $porRegra += [pscustomobject]@{ Regra = 'relacoes (RelacaoTags)'; TagsComRegra = $relacoes.Count
        Ligada = @($relacoes | Where-Object { (Get-Campo $_ 'ativa') -eq $true }).Count; Situacao = 'sem campo ligada; Ligada = relacoes ativas' }
    $porRegra | Format-Table -AutoSize | Out-Host
    $regras | ForEach-Object {
        $balanco = Get-Campo $_ 'balancoMassa'
        [pscustomobject]@{
            Tag       = Get-Campo $_ 'tagName'
            SoRegras  = Get-Campo $_ 'somenteRegras'
            Faixa     = Get-Campo (Get-Campo $_ 'faixaValida') 'ligada'
            Estado    = Get-Campo (Get-Campo $_ 'estadoEquipamento') 'ligada'
            Contador  = Get-Campo (Get-Campo $_ 'contadorVida') 'ligada'
            Congelado = Get-Campo (Get-Campo $_ 'valorCongelado') 'ligada'
            Balanco   = $(if ($null -ne $balanco) { '{0} {1}' -f (Get-Campo $balanco 'papel'), (Get-Campo $balanco 'ligada') })
        }
    } | Format-Table -AutoSize | Out-Host
}

# ---------------------------------------------------------------- 0. caminhos

$repoDoScript = Split-Path -Parent $PSScriptRoot
if (-not $PastaIAMarrari) { $PastaIAMarrari = Split-Path -Parent $repoDoScript }
if (-not $PastaIAApi)     { $PastaIAApi = $repoDoScript }
if (-not $PastaBridge)    { $PastaBridge = Join-Path $PastaIAMarrari 'PowerServerCurrentTagsPropGet\PowerServerCurrentTagsPropGet' }
if (-not $ExeBridge)      { $ExeBridge = Join-Path $PastaBridge 'bin\Debug\net48\PowerServerCurrentTagsPropGet.exe' }
if (-not $PastaIAFront)   { $PastaIAFront = Join-Path $PastaIAMarrari 'IAFront' }
if (-not $TagTesteBridge) { $TagTesteBridge = "$Cliente.TAG22" }

Write-Passo '0. Caminhos'
$startApi = Join-Path $PastaIAApi 'tools\Start-IAApiComLog.ps1'
$faltando = @()
foreach ($item in @($ExeBridge, (Join-Path $PastaIAApi 'IAApi.csproj'), $startApi,
                    (Join-Path $PastaIAFront 'package.json'), (Join-Path $PastaIAFront 'node_modules'))) {
    if (-not (Test-Path -LiteralPath $item)) { $faltando += $item }
}
if (-not (Get-Command 'npm.cmd' -ErrorAction SilentlyContinue)) { $faltando += 'npm.cmd (Node.js no PATH)' }
if ($faltando.Count -gt 0) {
    $faltando | ForEach-Object { Write-Warning "Nao encontrado: $_" }
    throw 'Faltam caminhos (node_modules ausente: instalar dependencias exige aprovacao). Nao subi nada.'
}
$portaApi = ([uri]$UrlApi).Port
Write-Host ("Bridge:  {0}" -f $ExeBridge)
Write-Host ("IAApi:   {0} ({1})" -f $PastaIAApi, $UrlApi)
Write-Host ("IAFront: {0}" -f $PastaIAFront)

$pastaLogs = Join-Path $PastaIAApi 'dados\logs'
if (-not (Test-Path -LiteralPath $pastaLogs)) { New-Item -ItemType Directory -Path $pastaLogs -Force | Out-Null }
$arquivoDemo = Join-Path $pastaLogs 'demo.pid.json'
$arquivoPidApi = Join-Path $pastaLogs 'iaapi.pid.json'
$arquivoStatusApi = Join-Path $pastaLogs 'demo_api.status.txt'

# Banco: o de sempre (repositorio) ou a copia do ensaio (-Banco).
$pastaOriginal = (Resolve-Path -LiteralPath $PastaIAApi).ProviderPath.TrimEnd('\')
$bancoCopia = $false
$avisoBanco = $null
if ($Banco) {
    if (-not (Test-Path -LiteralPath $Banco -PathType Leaf)) { throw "-Banco '$Banco' nao existe. Nao subi nada." }
    $bancoArquivo = (Resolve-Path -LiteralPath $Banco).ProviderPath
    if ([IO.Path]::GetFileName($bancoArquivo) -ne 'ia_config.db') {
        throw ("-Banco tem de ser um arquivo chamado ia_config.db (o nome e fixo no codigo: Data Source=ia_config.db); " +
            "recebido '{0}'. Copie os ia_config.db* para uma pasta propria. Nao subi nada." -f $bancoArquivo)
    }
    $pastaBanco = (Split-Path -Parent $bancoArquivo).TrimEnd('\')
    $bancoCopia = -not [string]::Equals($pastaBanco, $pastaOriginal, [StringComparison]::OrdinalIgnoreCase)
} else {
    $pastaBanco = $pastaOriginal
    $bancoArquivo = Join-Path $pastaOriginal 'ia_config.db'
}
$hashOriginalAntes = @()
$escritaCopiaAntes = $null
if ($bancoCopia) {
    $hashOriginalAntes = @(Get-HashesBanco $pastaOriginal)
    $escritaCopiaAntes = (Get-Item -LiteralPath $bancoArquivo).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
    Write-Host ("Banco:   {0} (COPIA; ultima escrita {1})" -f $bancoArquivo, $escritaCopiaAntes) -ForegroundColor Yellow
    Write-Host ("  SHA-256 dos originais em {0}, antes de subir:" -f $pastaOriginal)
    $hashOriginalAntes | ForEach-Object { Write-Host ("    {0}: {1}" -f $_.Arquivo, $_.Hash) }
    if ($hashOriginalAntes.Count -eq 0) {
        $avisoBanco = "Nenhum ia_config.db* em $pastaOriginal : nao ha original para comparar."
    } elseif (@($hashOriginalAntes | Where-Object { $_.Hash -like 'ERRO*' }).Count -gt 0) {
        $avisoBanco = 'Nao consegui ler o SHA-256 de algum ia_config.db* original: a comparacao do resumo fica sem base.'
    }
} else {
    Write-Host ("Banco:   {0} (o de sempre)" -f $bancoArquivo)
}

if (Test-Path -LiteralPath $arquivoDemo) {
    $anterior = Get-Content -LiteralPath $arquivoDemo -Raw | ConvertFrom-Json
    $vivos = @()
    foreach ($n in @('Bridge', 'Api', 'Front')) {
        $parte = $anterior.PSObject.Properties[$n]
        if ($parte -and $parte.Value -and $parte.Value.PSObject.Properties['Janela'] -and (Get-ProcessoVivo $parte.Value.Janela)) { $vivos += $n }
    }
    if ($vivos.Count -gt 0) {
        throw ("Uma demo anterior ainda tem janela aberta ({0}). Rode tools\Parar-Demo.ps1 antes. Nao subi nada." -f ($vivos -join ', '))
    }
}

# ---------------------------------------------------------------- 1. portas

Write-Passo '1. Portas'
$bridgeAberto = @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($ExeBridge)) -ErrorAction SilentlyContinue)
$usarBridgeAberto = $false
$ocupadas = @()
foreach ($porta in @($PortaBridge, $portaApi, $PortaFront)) {
    $o = Get-OcupantePorta $porta
    if (-not $o) { Write-Host ("  {0}: livre" -f $porta); continue }
    if ($porta -eq $PortaBridge -and $ReusarBridge -and $bridgeAberto.Count -gt 0) {
        Write-Host ("  {0}: ocupada pelo Bridge ja aberto (PID {1}); -ReusarBridge: sera aproveitado" -f $porta, $bridgeAberto[0].Id)
        $usarBridgeAberto = $true
        continue
    }
    Write-Host ("  {0}: OCUPADA por PID {1} ({2})" -f $porta, $o.Pid, $o.Processo) -ForegroundColor Red
    $ocupadas += $o
}
if ($ocupadas.Count -gt 0) {
    $dica = ''
    if (@($ocupadas | Where-Object { $_.Porta -eq $PortaBridge }).Count -gt 0 -and $bridgeAberto.Count -gt 0) {
        $dica = ' O Bridge ja esta aberto: feche-o ou use -ReusarBridge.'
    }
    throw ("Porta(s) ocupada(s): {0}.{1} Nao subi nada." -f (($ocupadas | ForEach-Object { $_.Porta }) -join ', '), $dica)
}
if ($ReusarBridge -and -not $usarBridgeAberto) { Write-Host '  -ReusarBridge: nenhum Bridge aberto; um novo sera iniciado.' }

# ---------------------------------------------------------------- 2. avisos

Write-Passo '2. LiveMonitor, VS Code, outros programas e memoria'
$avisos = @()
if ($avisoBanco) { $avisos += $avisoBanco }

$nodeLive = @(Get-CimInstance Win32_Process -Filter "Name='node.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -like '*IAApi.LiveMonitor*' })
if ((Get-OcupantePorta $PortaLiveMonitor) -or $nodeLive.Count -gt 0) {
    $avisos += "LiveMonitor aberto (porta $PortaLiveMonitor ou node do LiveMonitor): sobrecarrega o Bridge e o banco (P42). Feche antes da demo."
}
$vsc = Get-JanelasVSCode
Write-Host ("  VS Code: {0} janela(s), {1:N0} MB no total" -f $vsc.Janelas, $vsc.MB)
if ($vsc.Janelas -gt $MaxJanelasVSCode) {
    $avisos += ("VS Code com {0} janelas (limite {1}), {2:N0} MB. Feche as janelas extras." -f $vsc.Janelas, $MaxJanelasVSCode, $vsc.MB)
}
$dump = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -like '*IntelligenceLabDump*' })
if ($dump.Count -gt 0) { $avisos += 'Dump do Intelligence Lab rodando (licao da RC-12: demo sem o Dump).' }
if (Get-Process -Name 'DB Browser for SQLite' -ErrorAction SilentlyContinue) {
    $avisos += 'DB Browser for SQLite aberto (pode prender o ia_config.db).'
}

$os = Get-CimInstance Win32_OperatingSystem
$livreMB = [int]($os.FreePhysicalMemory / 1KB)
$totalMB = [int]($os.TotalVisibleMemorySize / 1KB)
$virtualLivreMB = [int]($os.FreeVirtualMemory / 1KB)
Write-Host ("  Memoria fisica livre: {0:N0} de {1:N0} MB; memoria virtual (commit) livre: {2:N0} MB" -f $livreMB, $totalMB, $virtualLivreMB)
if ($livreMB -lt $MemoriaLivreMinimaMB) {
    $avisos += ("Memoria fisica livre {0:N0} MB < {1:N0} MB. Feche programas pesados." -f $livreMB, $MemoriaLivreMinimaMB)
}
if ($virtualLivreMB -lt $MemoriaLivreMinimaMB) {
    $avisos += ("Memoria virtual livre {0:N0} MB < {1:N0} MB (na RC-12 o Windows avisou 'pouca memoria virtual')." -f $virtualLivreMB, $MemoriaLivreMinimaMB)
}
Write-Host '  Maiores consumidores de memoria agora:'
Get-Process | Sort-Object WorkingSet64 -Descending | Select-Object -First 6 |
    ForEach-Object { Write-Host ("    {0,-28} {1,7:N0} MB" -f $_.ProcessName, ($_.WorkingSet64 / 1MB)) }

if ($avisos.Count -gt 0) {
    Write-Host ''
    $avisos | ForEach-Object { Write-Warning $_ }
    if (-not $SemPerguntar) {
        $resp = Read-Host 'Continuar mesmo assim? (s/N)'
        if ($resp -notmatch '^(s|sim)$') { Write-Host 'Nada foi subido.'; exit 1 }
    }
} else {
    Write-Host '  Sem avisos.'
}

$script:registro = [ordered]@{
    Criado   = (Get-Date).ToString('o')
    Atualizado = $null
    UrlApi   = $UrlApi
    Cliente  = $Cliente
    ChavesRegras = $(if ($SemChavesRegras) { @() } else { $ChavesRegras })
    Banco    = [ordered]@{
        Caminho = $bancoArquivo; Copia = $bancoCopia; PastaOriginal = $pastaOriginal
        HashOriginalAntes = $hashOriginalAntes; CopiaUltimaEscritaAntes = $escritaCopiaAntes
    }
    Bridge   = [ordered]@{ Reusado = $usarBridgeAberto; Janela = $null; Processo = $null; Exe = $ExeBridge }
    Api      = [ordered]@{ Janela = $null }
    Front    = [ordered]@{ Janela = $null }
}

# ---------------------------------------------------------------- 3. Bridge

Write-Passo '3. Bridge'
if (-not $usarBridgeAberto) {
    $cmdBridge = @"
`$Host.UI.RawUI.WindowTitle = 'Demo - Bridge ($PortaBridge)'
Set-Location -LiteralPath $(ConvertTo-Literal $PastaBridge)
Write-Host 'Bridge da demo. Para parar tudo: tools\Parar-Demo.ps1 (Ctrl+C aqui para so o Bridge).'
& $(ConvertTo-Literal $ExeBridge)
Write-Host ("Bridge encerrado (codigo {0})." -f `$LASTEXITCODE)
"@
    $janela = Start-JanelaPowerShell $cmdBridge $PastaBridge
    $script:registro.Bridge.Janela = [ordered]@{ Pid = $janela.Id; Inicio = $janela.StartTime.ToString('o') }
    Save-Registro
    Write-Host ("  Janela aberta (PID {0}). Esperando o Bridge responder..." -f $janela.Id)
}

$limite = (Get-Date).AddSeconds($EsperaBridgeSegundos)
$codRaiz = $null
while ((Get-Date) -lt $limite) {
    $codRaiz = Get-CodigoHttp ("http://localhost:{0}/" -f $PortaBridge) 5
    if ($codRaiz) { break }
    Start-Sleep -Seconds 2
}
if (-not $codRaiz) {
    Show-Resumo
    throw (("O Bridge nao respondeu em {0} s (veja a janela 'Demo - Bridge'). A API NAO foi subida. " +
        "Para fechar o que abriu: tools\Parar-Demo.ps1") -f $EsperaBridgeSegundos)
}
$exeNome = [IO.Path]::GetFileNameWithoutExtension($ExeBridge)
$procBridge = $null
if ($script:registro.Bridge.Janela) {
    $procBridge = Get-CimInstance Win32_Process -Filter ("ParentProcessId = {0}" -f $script:registro.Bridge.Janela.Pid) |
        Where-Object { $_.Name -eq "$exeNome.exe" } | Select-Object -First 1
} else {
    $procBridge = Get-CimInstance Win32_Process -Filter ("Name = '{0}.exe'" -f $exeNome) | Select-Object -First 1
}
if ($procBridge) {
    $pb = Get-Process -Id $procBridge.ProcessId
    $script:registro.Bridge.Processo = [ordered]@{ Pid = $pb.Id; Inicio = $pb.StartTime.ToString('o') }
    Save-Registro
}
Write-Host ("  GET / -> {0} (laco de atendimento no ar)" -f $codRaiz)

$urlTeste = "http://localhost:{0}/valor-atual?tagName={1}" -f $PortaBridge, [uri]::EscapeDataString($TagTesteBridge)
$codTeste = Get-CodigoHttp $urlTeste 60
if ($codTeste -eq 200) {
    Write-Host ("  GET /valor-atual?tagName={0} -> 200 (PSi4 respondendo)" -f $TagTesteBridge)
} elseif ($codTeste -eq 404) {
    Write-Warning (("GET /valor-atual?tagName={0} -> 404: o Bridge leu o PSi4, mas a tag nao tem valor nos ultimos 2 min. " +
        "Confira o simulador. Seguindo.") -f $TagTesteBridge)
} else {
    Show-Resumo
    throw (("O Bridge nao leu o PSi4 (GET /valor-atual -> {0}). A API NAO foi subida. Veja a janela 'Demo - Bridge'; " +
        "para fechar: tools\Parar-Demo.ps1") -f $(if ($codTeste) { $codTeste } else { 'sem resposta' }))
}

# ---------------------------------------------------------------- 4. IAApi

Write-Passo '4. IAApi'
if (Test-Path -LiteralPath $arquivoStatusApi) { Remove-Item -LiteralPath $arquivoStatusApi }
$linhasChaves = ''
if (-not $SemChavesRegras) {
    $lista = ($ChavesRegras | ForEach-Object { ConvertTo-Literal $_ }) -join ', '
    $linhasChaves = @"
foreach (`$c in @($lista)) {
    Set-Item ("env:AnomalyDetection__{0}__Habilitado" -f `$c) 'true'
    Set-Item ("env:AnomalyDetection__{0}__ClientesHabilitados__0" -f `$c) $(ConvertTo-Literal $Cliente)
}
Write-Host 'Chaves de regra ligadas so nesta janela: $($ChavesRegras -join ', ') ($Cliente)'
"@
}
$linhaLlm = ''
if (-not $ComLlm) {
    $linhaLlm = @"
`$env:Llm__Habilitado = 'false'
Write-Host 'LLM desligado so nesta janela: Llm__Habilitado=false (interpretacao por regras)'
"@
}
$argSemBuild = $(if ($SemBuild) { ' -SemBuild' } else { '' })
if ($bancoCopia) { $argSemBuild += ' -PastaBanco ' + (ConvertTo-Literal $pastaBanco) }
$cmdApi = @"
`$Host.UI.RawUI.WindowTitle = 'Demo - IAApi (log)'
`$env:MSBUILDDISABLENODEREUSE = '1'
$linhasChaves
$linhaLlm
try {
    & $(ConvertTo-Literal $startApi) -Url $(ConvertTo-Literal $UrlApi)$argSemBuild
    Set-Content -LiteralPath $(ConvertTo-Literal $arquivoStatusApi) -Value 'subiu' -Encoding UTF8
} catch {
    Set-Content -LiteralPath $(ConvertTo-Literal $arquivoStatusApi) -Value ('falhou: ' + `$_.Exception.Message) -Encoding UTF8
    Write-Host ('SUBIDA DA IAApi FALHOU: ' + `$_.Exception.Message) -ForegroundColor Red
    return
}
Write-Host ''
Write-Host 'Fechar esta janela NAO para a API. Para parar: tools\Parar-Demo.ps1 (ou tools\Stop-IAApi.ps1).' -ForegroundColor Yellow
`$reg = Get-Content -LiteralPath $(ConvertTo-Literal $arquivoPidApi) -Raw | ConvertFrom-Json
Get-Content -LiteralPath `$reg.Log -Wait -Tail 40
"@
$inicioApi = Get-Date
$janela = Start-JanelaPowerShell $cmdApi $PastaIAApi
$script:registro.Api.Janela = [ordered]@{ Pid = $janela.Id; Inicio = $janela.StartTime.ToString('o') }
Save-Registro
Write-Host ("  Janela aberta (PID {0}): build + subida pelo Start-IAApiComLog. Esperando a API responder..." -f $janela.Id)

$urlRegras = "{0}/api/regras-tags/{1}" -f $UrlApi.TrimEnd('/'), $Cliente
$limite = (Get-Date).AddSeconds($EsperaApiSegundos)
$apiNoAr = $false
$falhaApi = $null
while ((Get-Date) -lt $limite) {
    if (Test-Path -LiteralPath $arquivoStatusApi) {
        $status = (Get-Content -LiteralPath $arquivoStatusApi -Raw).Trim()
        if ($status -like 'falhou*') { $falhaApi = $status; break }
    }
    if ((Get-CodigoHttp $urlRegras 10) -eq 200) { $apiNoAr = $true; break }
    Start-Sleep -Seconds 3
}
if ($apiNoAr -and (Test-Path -LiteralPath $arquivoPidApi)) {
    $regApi = Get-Content -LiteralPath $arquivoPidApi -Raw | ConvertFrom-Json
    $inicioRegistrado = [datetime]::Parse($regApi.InicioProcesso, $null, [Globalization.DateTimeStyles]::RoundtripKind)
    if ($inicioRegistrado -lt $inicioApi.AddSeconds(-5)) {
        Write-Warning ("A API que respondeu nao e a desta subida (PID {0}, iniciada em {1})." -f $regApi.Pid, $regApi.InicioProcesso)
    } else {
        Write-Host ("  API no ar: PID {0}; log {1}" -f $regApi.Pid, $regApi.Log)
    }
}
if (-not $apiNoAr) {
    Show-Resumo
    if ($falhaApi) { throw ("A IAApi nao subiu ({0}). O IAFront NAO foi subido. Para fechar: tools\Parar-Demo.ps1" -f $falhaApi) }
    throw (("A IAApi nao respondeu em {0} s (veja a janela 'Demo - IAApi (log)'). O IAFront NAO foi subido. " +
        "Para fechar: tools\Parar-Demo.ps1") -f $EsperaApiSegundos)
}

# ---------------------------------------------------------------- 5. IAFront

Write-Passo '5. IAFront'
$cmdFront = @"
`$Host.UI.RawUI.WindowTitle = 'Demo - IAFront ($PortaFront)'
`$env:IAAPI_URL = $(ConvertTo-Literal $UrlApi)
`$env:VITE_CLIENTE_ID = $(ConvertTo-Literal $Cliente)
Write-Host 'IAFront da demo: http://127.0.0.1:$PortaFront/ (API $UrlApi, cliente $Cliente). Para parar tudo: tools\Parar-Demo.ps1'
npm.cmd run dev
"@
$janela = Start-JanelaPowerShell $cmdFront $PastaIAFront
$script:registro.Front.Janela = [ordered]@{ Pid = $janela.Id; Inicio = $janela.StartTime.ToString('o') }
Save-Registro
Write-Host ("  Janela aberta (PID {0}). Esperando o Vite responder..." -f $janela.Id)
$limite = (Get-Date).AddSeconds($EsperaFrontSegundos)
while ((Get-Date) -lt $limite) {
    if ((Get-CodigoHttp ("http://127.0.0.1:{0}/" -f $PortaFront) 5) -eq 200) { break }
    Start-Sleep -Seconds 2
}

# ---------------------------------------------------------------- 6. resumo

Show-Resumo
Write-Host ''
Write-Host ("Abrir: http://127.0.0.1:{0}/   Parar tudo: .\tools\Parar-Demo.ps1" -f $PortaFront)
