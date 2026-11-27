<#
.SYNOPSIS
    Compila e sobe a IAApi em segundo plano (janela escondida), com a saida
    gravada em arquivo com data e hora, e salva o PID para o Stop-IAApi.ps1.

.DESCRIPTION
    Automatiza o passo "a" de P27 ("Como confirmar", Docs/PROBLEMAS_ENCONTRADOS.md)
    e a execucao aprovada da BACKLOG 6: a saida deixa de depender da janela do
    console (hipotese 1 do P27: console bloqueado no modo "Selecionar") e os
    logs Information ficam guardados com data e hora.

    ATENCAO: a IAApi sobe com o hosted service MonitoramentoTagsService, que
    le o Bridge, roda a deteccao e GRAVA decisoes no banco (ia_config.db).
    So execute numa sessao de teste autorizada.

    Passos:
      0. Recusa subir se a -Url nao for local (localhost, 127.0.0.1 ou [::1]):
         a IAApi nao tem autenticacao (P34, Docs/PROBLEMAS_ENCONTRADOS.md).
      1. Recusa subir se o PID salvo ainda estiver vivo ou se a porta da -Url
         ja estiver em uso.
      2. dotnet build IAApi.csproj -c <Configuracao> (pule com -SemBuild).
      3. Define as variaveis de ambiente abaixo SO para o processo filho
         (os valores anteriores da sessao sao restaurados no final).
      4. Start-Process dotnet bin\<Configuracao>\net10.0\IAApi.dll, com
         -WindowStyle Hidden, diretorio de trabalho = raiz do repositorio
         (o SQLite usa o caminho relativo "ia_config.db"), stdout e stderr
         redirecionados para dados\logs. Com -PastaBanco, o diretorio de
         trabalho e essa pasta e a DLL recebe --contentRoot <raiz> (fase A5
         do Docs/ROTEIRO_T43_T46.md).
      5. Confere apos alguns segundos se o processo continua vivo e grava
         dados\logs\iaapi.pid.json (lido pelo Stop-IAApi.ps1) e uma copia
         dados\logs\iaapi_<data>.config.json ao lado do log.

    Variaveis de ambiente definidas (sobrepoem appsettings*.json):
      ASPNETCORE_ENVIRONMENT                               = -Ambiente (Development)
      ASPNETCORE_URLS                                      = -Url (http://localhost:5145)
      Logging__Console__FormatterName                      = simple
      Logging__Console__FormatterOptions__TimestampFormat  = "yyyy-MM-dd HH:mm:ss "
      Logging__Console__FormatterOptions__ColorBehavior    = Disabled
      Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command = Warning
      AnomalyDetection__HistoricoCausal__Habilitado        = valor efetivo (ver abaixo)
      AnomalyDetection__RegimeCombinado__Habilitado        = valor efetivo (ver abaixo)
      IAAPI_PERF_DIAGNOSTICS                               = 1 so com -PerfDiag (senao 0)
      IAAPI_EXPERIMENT_REUSE_PREDICTION_HISTORY            = 1 so com -ReusarHistorico (senao 0)
    As chaves de deteccao e as duas variaveis IAAPI_* sao SEMPRE definidas,
    para que o estado fique explicito e registrado no config.json do log. O
    valor explicito tambem impede que uma variavel esquecida na sessao do
    PowerShell (IAAPI_PERF_DIAGNOSTICS=1, AnomalyDetection__...=false etc.)
    mude a subida sem querer.

    Valor efetivo das chaves de deteccao (RC-12, decisao D4 de 18/11/2026):
      - sem switch: o valor de appsettings.json + appsettings.<Ambiente>.json
        (o mesmo que a API leria). Hoje: LIGADAS em Development (o
        appsettings.Development.json liga as duas) e desligadas fora dele;
      - -SemHistoricoCausal / -SemRegimeCombinado: desliga (false);
      - -HistoricoCausal / -RegimeCombinado: forca ligado (mantidos para os
        roteiros anteriores; em Development nao mudam nada).
    LLM (Llm:Habilitado): o script NAO define a variavel; o processo herda a
    da sessao (o Subir-Demo define Llm__Habilitado=false, a menos que -ComLlm).
    O config.json registra em "Llm__Habilitado" o valor herdado ou, se a
    variavel nao existir, "appsettings" (vale o Llm:Habilitado dos arquivos).

    O config.json registra o valor e a origem (arquivo ou switch). A lista de
    tags proibidas como regime (TAG60-TAG81 do PK2) nao e variavel do script:
    vem do appsettings.Development.json.

    Data e hora no log (P44, tarefa 36): o FormatterName=simple e OBRIGATORIO.
    Sem ele, o provedor de console escolhe o formatador "simple" copiando as
    opcoes antigas (Logging:Console:TimestampFormat) e DESCARTA
    Logging:Console:FormatterOptions; foi por isso que o log de 16/11 saiu sem
    horario. Provado por IAApi.Tests\Monitoring\ConsoleLogFormatoSessaoTests.cs.

    SQL do EF (P44): o filtro em Warning vale so para esta sessao (o
    appsettings*.json nao muda). As falhas do EF (Failed executing DbCommand,
    avisos) continuam no log; so some o "Executed DbCommand" em Information.

    Arquivos (pasta dados\ e ignorada pelo git):
      dados\logs\iaapi_<yyyyMMdd_HHmmss>.log         stdout (logs do console)
      dados\logs\iaapi_<yyyyMMdd_HHmmss>.err.log     stderr
      dados\logs\iaapi_<yyyyMMdd_HHmmss>.config.json parametros desta subida
      dados\logs\iaapi.pid.json                      PID da ultima subida

    Limites: o log cresce sem rotacao; o processo nao tem janela, entao a
    parada e pelo Stop-IAApi.ps1 (encerramento forcado, sem Ctrl+C).

.PARAMETER HistoricoCausal
    Forca AnomalyDetection:HistoricoCausal:Habilitado = true (P31). Sem switch,
    vale o appsettings do ambiente (ligado em Development desde a RC-12).

.PARAMETER RegimeCombinado
    Forca AnomalyDetection:RegimeCombinado:Habilitado = true (RC-8). Sem switch,
    vale o appsettings do ambiente (ligado em Development desde a RC-12).

.PARAMETER SemHistoricoCausal
    Desliga AnomalyDetection:HistoricoCausal:Habilitado nesta subida.
    Nao combina com -HistoricoCausal.

.PARAMETER SemRegimeCombinado
    Desliga AnomalyDetection:RegimeCombinado:Habilitado nesta subida.
    Nao combina com -RegimeCombinado. ATENCAO: com regimes cadastrados e
    Ativo = 1 no banco, desligar a chave NAO desliga o regime: as tags passam
    a usar so o componente 1, sem mapa (e TAG24/TAG26 continuam com regime).
    O rollback do regime e o "cadastrar-regimes --desativar" (Docs/ROTEIRO_RC12.md).

.PARAMETER PerfDiag
    Liga o PERF_DIAG (IAAPI_PERF_DIAGNOSTICS=1; Docs/performance-diagnostics.md),
    para a etapa 0 da BACKLOG 6 (6.0). Desligado por padrao. So instrumenta:
    nao muda a decisao de anomalia, mas acrescenta linhas "PERF_DIAG" ao log e
    um pequeno custo por predicao. O PERF_DIAG so liga com o ambiente
    Development; com -PerfDiag e outro -Ambiente, o script recusa subir.

.PARAMETER ReusarHistorico
    Liga o experimento de reuso do historico da predicao
    (IAAPI_EXPERIMENT_REUSE_PREDICTION_HISTORY=1;
    Docs/prediction-history-reuse-experiment.md), para a sessao 6.0b da BACKLOG 6.
    Desligado por padrao. Com ele, a tendencia de valor deixa de fazer a segunda
    consulta de historico ao Bridge e usa a mesma aquisicao da predicao; a
    tendencia (e trechos da mensagem) pode diferir, a decisao do detector nao.
    Parametro proprio, separado do -PerfDiag. So liga com o ambiente
    Development; com outro -Ambiente, o script recusa subir.

.PARAMETER Configuracao
    Debug (padrao, o mesmo do "dotnet run") ou Release.

.PARAMETER Url
    Endereco de escuta. Padrao: http://localhost:5145 (perfil "http" do
    Properties/launchSettings.json, o mesmo que o LiveMonitor usa).
    So aceita um endereco http/https em localhost, 127.0.0.1 ou [::1] (P34);
    0.0.0.0, *, + ou IP da rede sao recusados antes de qualquer acao.

.PARAMETER Ambiente
    ASPNETCORE_ENVIRONMENT. Padrao: Development (o mesmo do launchSettings).

.PARAMETER SemBuild
    Nao compila; usa a DLL que ja esta em bin\<Configuracao>\net10.0.

.PARAMETER PastaLogs
    Pasta dos logs e do arquivo de PID. Padrao: <raiz>\dados\logs.

.PARAMETER PastaBanco
    Pasta com o ia_config.db a usar (copia do ensaio da 45.7). O banco e
    "Data Source=ia_config.db", relativo ao diretorio de trabalho e fixo no
    codigo; por isso o processo roda nessa pasta, com --contentRoot na raiz
    do repositorio para achar os appsettings [a confirmar na primeira subida,
    como na fase A5]. Pastas resolvidas pelo ContentRootPath (Models\,
    ModelsML\) continuam as do repositorio. Recusa se a pasta nao tiver
    ia_config.db. Sem o parametro (ou com a propria raiz): o banco de sempre,
    sem --contentRoot.

.PARAMETER EsperaSegundos
    Segundos de espera antes de conferir se o processo continua vivo (padrao 5).

.EXAMPLE
    .\tools\Start-IAApiComLog.ps1

.EXAMPLE
    .\tools\Start-IAApiComLog.ps1 -PerfDiag -ReusarHistorico

    Sessao da RC-12 (Docs/ROTEIRO_RC12.md): Development com HistoricoCausal e
    regime combinado ligados pelo appsettings, PERF_DIAG e reuso do historico.

.EXAMPLE
    .\tools\Start-IAApiComLog.ps1 -SemHistoricoCausal -SemRegimeCombinado

    Subida com as duas chaves desligadas (comportamento anterior a RC-12).

.EXAMPLE
    .\tools\Start-IAApiComLog.ps1 -HistoricoCausal -PerfDiag -ReusarHistorico

    Sessao 6.0b da BACKLOG 6 (em Development, o -HistoricoCausal ja e o padrao).

.EXAMPLE
    Get-Content (Get-Content .\dados\logs\iaapi.pid.json | ConvertFrom-Json).Log -Wait -Tail 50
#>
[CmdletBinding()]
param(
    [switch]$HistoricoCausal,
    [switch]$RegimeCombinado,
    [switch]$SemHistoricoCausal,
    [switch]$SemRegimeCombinado,
    [switch]$PerfDiag,
    [switch]$ReusarHistorico,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuracao = 'Debug',
    [string]$Url = 'http://localhost:5145',
    [string]$Ambiente = 'Development',
    [switch]$SemBuild,
    [string]$PastaLogs,
    [string]$PastaBanco,
    [ValidateRange(1, 120)]
    [int]$EsperaSegundos = 5
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

# P34: a IAApi nao tem autenticacao. So aceita escutar na propria maquina.
# Testado por tools\Start-IAApiComLog.Tests.ps1 (le so esta funcao).
function Test-EnderecoLocal([string]$Endereco) {
    $uri = $null
    if (-not [uri]::TryCreate($Endereco, [UriKind]::Absolute, [ref]$uri)) { return $false }
    if (@('http', 'https') -notcontains $uri.Scheme) { return $false }
    if ($uri.HostNameType -eq [UriHostNameType]::Dns) { return $uri.Host -eq 'localhost' }
    # IP: o .NET Framework expande o IPv6 ([::1] vira 0000:...:0001); comparar como endereco.
    $ip = $null
    if (-not [System.Net.IPAddress]::TryParse($uri.DnsSafeHost, [ref]$ip)) { return $false }
    return $ip.Equals([System.Net.IPAddress]::Loopback) -or $ip.Equals([System.Net.IPAddress]::IPv6Loopback)
}

# 0. Endereco so local (antes de qualquer outra acao).
if (-not (Test-EnderecoLocal $Url)) {
    throw (("Endereco '{0}' recusado: a IAApi nao tem autenticacao (P34) e so pode subir em " +
        "localhost, 127.0.0.1 ou [::1] (ex.: http://localhost:5145). Nao subi nada.") -f $Url)
}

# 0b. O PERF_DIAG so liga em Development (PerformanceDiagnostics compara o
# ambiente sem diferenciar maiusculas). Recusar antes de criar qualquer arquivo,
# para nao rodar uma sessao de medicao sem medicao.
if ($PerfDiag -and -not [string]::Equals($Ambiente, 'Development', [StringComparison]::OrdinalIgnoreCase)) {
    throw (("-PerfDiag exige -Ambiente Development (recebido: '{0}'): fora dele o PERF_DIAG " +
        "fica desligado mesmo com IAAPI_PERF_DIAGNOSTICS=1. Nao subi nada.") -f $Ambiente)
}

# 0c. O reuso do historico tambem so liga em Development (PredictionHistoryReuseOptions).
if ($ReusarHistorico -and -not [string]::Equals($Ambiente, 'Development', [StringComparison]::OrdinalIgnoreCase)) {
    throw (("-ReusarHistorico exige -Ambiente Development (recebido: '{0}'): fora dele o reuso " +
        "fica desligado mesmo com IAAPI_EXPERIMENT_REUSE_PREDICTION_HISTORY=1. Nao subi nada.") -f $Ambiente)
}

# 0d. Ligar e desligar a mesma chave e contraditorio.
if ($HistoricoCausal -and $SemHistoricoCausal) {
    throw '-HistoricoCausal e -SemHistoricoCausal juntos sao contraditorios. Nao subi nada.'
}
if ($RegimeCombinado -and $SemRegimeCombinado) {
    throw '-RegimeCombinado e -SemRegimeCombinado juntos sao contraditorios. Nao subi nada.'
}

$raiz = Split-Path -Parent $PSScriptRoot
$projeto = Join-Path $raiz 'IAApi.csproj'
if (-not (Test-Path -LiteralPath $projeto)) {
    throw "IAApi.csproj nao encontrado em '$raiz'. O script deve ficar em <raiz>\tools."
}

# 0f. Banco: o ia_config.db da -PastaBanco (copia) ou o da raiz. Recusa antes de criar qualquer arquivo.
$pastaTrabalho = $raiz.TrimEnd('\')
if ($PastaBanco) {
    if (-not (Test-Path -LiteralPath (Join-Path $PastaBanco 'ia_config.db') -PathType Leaf)) {
        throw ("-PastaBanco '{0}' nao tem ia_config.db (o nome e fixo no codigo). Nao subi nada." -f $PastaBanco)
    }
    $pastaTrabalho = (Resolve-Path -LiteralPath $PastaBanco).ProviderPath.TrimEnd('\')
}
$usaCopia = -not [string]::Equals($pastaTrabalho, $raiz.TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)
$banco = Join-Path $pastaTrabalho 'ia_config.db'

# 0e. Valor de AnomalyDetection:<Secao>:Habilitado como a API leria dos arquivos:
# appsettings.json e depois appsettings.<Ambiente>.json (o ultimo que define vale).
# Sem nenhum dos dois, o padrao do codigo (false).
function Get-ChaveAppsettings([string]$Raiz, [string]$NomeAmbiente, [string]$Secao) {
    $valor = $false
    $origem = 'padrao do codigo'
    foreach ($nome in @('appsettings.json', ('appsettings.{0}.json' -f $NomeAmbiente))) {
        $arquivo = Join-Path $Raiz $nome
        if (-not (Test-Path -LiteralPath $arquivo)) { continue }
        $json = Get-Content -LiteralPath $arquivo -Raw -Encoding UTF8 | ConvertFrom-Json
        $ad = $json.PSObject.Properties['AnomalyDetection']
        if (-not $ad -or $null -eq $ad.Value) { continue }
        $sec = $ad.Value.PSObject.Properties[$Secao]
        if (-not $sec -or $null -eq $sec.Value) { continue }
        $hab = $sec.Value.PSObject.Properties['Habilitado']
        if (-not $hab -or $null -eq $hab.Value) { continue }
        $valor = [bool]::Parse([string]$hab.Value)
        $origem = $nome
    }
    return [pscustomobject]@{ Valor = $valor; Origem = $origem }
}

function Resolve-ChaveDeteccao([string]$Secao, [bool]$Forcar, [bool]$Desligar) {
    if ($Forcar) { return [pscustomobject]@{ Valor = $true; Origem = ('-{0}' -f $Secao) } }
    if ($Desligar) { return [pscustomobject]@{ Valor = $false; Origem = ('-Sem{0}' -f $Secao) } }
    return Get-ChaveAppsettings $raiz $Ambiente $Secao
}

$chaveHistoricoCausal = Resolve-ChaveDeteccao 'HistoricoCausal' ([bool]$HistoricoCausal) ([bool]$SemHistoricoCausal)
$chaveRegimeCombinado = Resolve-ChaveDeteccao 'RegimeCombinado' ([bool]$RegimeCombinado) ([bool]$SemRegimeCombinado)
if ($chaveRegimeCombinado.Valor -and
    -not [string]::Equals($Ambiente, 'Development', [StringComparison]::OrdinalIgnoreCase)) {
    Write-Warning (('Regime combinado ligado fora de Development ({0}): a lista TAG60-TAG81 do PK2 ' +
        'so existe no appsettings.Development.json.') -f $Ambiente)
}
if (-not $PastaLogs) { $PastaLogs = Join-Path $raiz 'dados\logs' }
if (-not (Test-Path -LiteralPath $PastaLogs)) {
    New-Item -ItemType Directory -Path $PastaLogs -Force | Out-Null
}
$arquivoPid = Join-Path $PastaLogs 'iaapi.pid.json'

# 1a. Instancia anterior ainda viva?
if (Test-Path -LiteralPath $arquivoPid) {
    $anterior = Get-Content -LiteralPath $arquivoPid -Raw | ConvertFrom-Json
    $procAnterior = Get-Process -Id $anterior.Pid -ErrorAction SilentlyContinue
    if ($procAnterior) {
        $mesmo = $false
        try {
            $inicioSalvo = [datetime]::Parse($anterior.InicioProcesso, $null,
                [System.Globalization.DateTimeStyles]::RoundtripKind)
            $mesmo = [math]::Abs(($procAnterior.StartTime - $inicioSalvo).TotalSeconds) -lt 2
        } catch { $mesmo = $true }
        if ($mesmo) {
            throw ("A IAApi ja esta rodando (PID {0}, log {1}). Pare com tools\Stop-IAApi.ps1 antes." -f
                $anterior.Pid, $anterior.Log)
        }
    }
}

# 1b. Porta livre?
$porta = ([uri]$Url).Port
$ouvindo = $null
try {
    $ouvindo = Get-NetTCPConnection -LocalPort $porta -State Listen -ErrorAction Stop |
        Select-Object -First 1
} catch { $ouvindo = $null }
if ($ouvindo) {
    throw ("A porta {0} ja esta em uso (PID {1}). Outra IAApi rodando? Nao subi nada." -f
        $porta, $ouvindo.OwningProcess)
}

# 2. Build
$dll = Join-Path $raiz ("bin\{0}\net10.0\IAApi.dll" -f $Configuracao)
if (-not $SemBuild) {
    Write-Host "dotnet build IAApi.csproj -c $Configuracao ..."
    & dotnet build $projeto -c $Configuracao --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet build falhou (codigo $LASTEXITCODE). Nao subi nada." }
}
if (-not (Test-Path -LiteralPath $dll)) {
    throw "DLL nao encontrada: $dll. Rode sem -SemBuild."
}
$dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source

# 3. Variaveis de ambiente (so para o processo filho)
$carimbo = Get-Date -Format 'yyyyMMdd_HHmmss'
$log = Join-Path $PastaLogs ("iaapi_{0}.log" -f $carimbo)
$logErro = Join-Path $PastaLogs ("iaapi_{0}.err.log" -f $carimbo)
$arquivoConfig = Join-Path $PastaLogs ("iaapi_{0}.config.json" -f $carimbo)

$variaveis = [ordered]@{
    'ASPNETCORE_ENVIRONMENT'                              = $Ambiente
    'ASPNETCORE_URLS'                                     = $Url
    # FormatterName=simple e obrigatorio: sem ele o FormatterOptions e descartado (P44).
    'Logging__Console__FormatterName'                     = 'simple'
    'Logging__Console__FormatterOptions__TimestampFormat' = 'yyyy-MM-dd HH:mm:ss '
    'Logging__Console__FormatterOptions__ColorBehavior'   = 'Disabled'
    # So a sessao: o SQL "Executed DbCommand" (Information) sai do log; Warning/Error do EF ficam.
    'Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command' = 'Warning'
    'AnomalyDetection__HistoricoCausal__Habilitado'       = $(if ($chaveHistoricoCausal.Valor) { 'true' } else { 'false' })
    'AnomalyDetection__RegimeCombinado__Habilitado'       = $(if ($chaveRegimeCombinado.Valor) { 'true' } else { 'false' })
    'IAAPI_PERF_DIAGNOSTICS'                              = $(if ($PerfDiag) { '1' } else { '0' })
    'IAAPI_EXPERIMENT_REUSE_PREDICTION_HISTORY'           = $(if ($ReusarHistorico) { '1' } else { '0' })
}

# LLM: herdado da sessao (nao entra em $variaveis, que o script define); sem a variavel, vale o appsettings.
$llmHabilitado = [Environment]::GetEnvironmentVariable('Llm__Habilitado', 'Process')
if ([string]::IsNullOrEmpty($llmHabilitado)) { $llmHabilitado = 'appsettings' }

$salvas = @{}
foreach ($nome in $variaveis.Keys) {
    $salvas[$nome] = [Environment]::GetEnvironmentVariable($nome, 'Process')
}

# 4. Subida
$proc = $null
try {
    foreach ($nome in $variaveis.Keys) {
        [Environment]::SetEnvironmentVariable($nome, $variaveis[$nome], 'Process')
    }
    $argumentosDll = @(('"{0}"' -f $dll))
    if ($usaCopia) { $argumentosDll += @('--contentRoot', ('"{0}"' -f $raiz.TrimEnd('\'))) }
    $proc = Start-Process -FilePath $dotnet `
        -ArgumentList $argumentosDll `
        -WorkingDirectory $pastaTrabalho `
        -WindowStyle Hidden `
        -RedirectStandardOutput $log `
        -RedirectStandardError $logErro `
        -PassThru
}
finally {
    foreach ($nome in $salvas.Keys) {
        [Environment]::SetEnvironmentVariable($nome, $salvas[$nome], 'Process')
    }
}

# 5. Conferencia e registro do PID
Start-Sleep -Seconds $EsperaSegundos
$proc.Refresh()
if ($proc.HasExited) {
    Write-Warning ("A IAApi encerrou logo apos subir (codigo {0}). Ultimas linhas:" -f $proc.ExitCode)
    foreach ($arq in @($logErro, $log)) {
        if (Test-Path -LiteralPath $arq) { Get-Content -LiteralPath $arq -Tail 20 }
    }
    throw "Subida falhou. Logs: $log / $logErro"
}

$registro = [ordered]@{
    Pid             = $proc.Id
    InicioProcesso  = $proc.StartTime.ToString('o')
    Log             = $log
    LogErro         = $logErro
    Dll             = $dll
    Url             = $Url
    Banco           = $banco
    BancoCopia      = [bool]$usaCopia
    Ambiente        = $Ambiente
    Configuracao    = $Configuracao
    HistoricoCausal = [bool]$chaveHistoricoCausal.Valor
    OrigemHistoricoCausal = $chaveHistoricoCausal.Origem
    RegimeCombinado = [bool]$chaveRegimeCombinado.Valor
    OrigemRegimeCombinado = $chaveRegimeCombinado.Origem
    PerfDiag        = [bool]$PerfDiag
    ReusarHistorico = [bool]$ReusarHistorico
    Llm__Habilitado = $llmHabilitado
    Variaveis      = $variaveis
}
$json = $registro | ConvertTo-Json -Depth 3
Set-Content -LiteralPath $arquivoPid -Value $json -Encoding UTF8
Set-Content -LiteralPath $arquivoConfig -Value $json -Encoding UTF8

Write-Host ''
Write-Host ("IAApi rodando: PID {0}, {1}" -f $proc.Id, $Url)
Write-Host ("  HistoricoCausal = {0} ({1}); RegimeCombinado = {2} ({3}); PerfDiag = {4}; ReusarHistorico = {5}" -f
    [bool]$chaveHistoricoCausal.Valor, $chaveHistoricoCausal.Origem,
    [bool]$chaveRegimeCombinado.Valor, $chaveRegimeCombinado.Origem, [bool]$PerfDiag, [bool]$ReusarHistorico)
Write-Host ("  Llm__Habilitado = {0}" -f $llmHabilitado)
Write-Host ("  Banco:    {0}{1}" -f $banco, $(if ($usaCopia) { ' (COPIA; --contentRoot no repositorio)' } else { '' }))
Write-Host ("  Log:      {0}" -f $log)
Write-Host ("  Erros:    {0}" -f $logErro)
Write-Host ("  PID em:   {0}" -f $arquivoPid)
Write-Host ("  Acompanhar: Get-Content -LiteralPath '{0}' -Wait -Tail 50" -f $log)
Write-Host  '  Parar:      .\tools\Stop-IAApi.ps1'
