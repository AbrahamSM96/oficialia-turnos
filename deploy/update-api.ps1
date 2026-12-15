<#
.SYNOPSIS
    Updates the Oficialía API on the Windows Server from a release zip.

.DESCRIPTION
    Only needed for releases marked "Requiere actualizar la API" on GitHub. Steps:
      1. stops the OficialiaApi Windows service
      2. backs up the current files (keeps the last 3 backups)
      3. copies the new version (configuration files on the server are NOT replaced)
      4. starts the service; pending database migrations apply by themselves on start
      5. checks /health; if the new version does not answer, restores the backup

    Run in PowerShell **as Administrator** on the server.

.EXAMPLE
    .\update-api.ps1 -ZipPath C:\Users\admin\Downloads\Oficialia-API-1.3.0.zip
#>
param(
    [Parameter(Mandatory = $true)]
    [string] $ZipPath,

    # Where the API is installed and the name of its Windows service.
    [string] $InstallDir = 'C:\Oficialia\Api',
    [string] $ServiceName = 'OficialiaApi',

    # Address where the API answers on the server itself.
    [string] $HealthUrl = 'http://localhost:5102/health',

    [int] $HealthTimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'

function Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

# ---- checks ----------------------------------------------------------------------------
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).
    IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Abre PowerShell como Administrador y vuelve a ejecutar el script.' }
if (-not (Test-Path $ZipPath)) { throw "No existe el archivo $ZipPath" }
$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if (-not $service) { throw "No existe el servicio $ServiceName. La primera instalación se hace con install-api.ps1." }

# Files that belong to THIS server and must survive updates.
$keepFiles = @('appsettings.Production.json')

function Wait-Healthy {
    $deadline = (Get-Date).AddSeconds($HealthTimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $health = Invoke-RestMethod -Uri $HealthUrl -TimeoutSec 5
            if ($health.status -eq 'ok') { return $health }
        } catch { }
        Start-Sleep -Seconds 3
    }
    return $null
}

function Copy-Mirror($from, $to) {
    # /MIR = make $to identical to $from, except the excluded server files and logs.
    # /SEC = keep each file's permissions: the private configuration copied into a backup
    #        must stay readable by administrators only.
    robocopy $from $to /MIR /SEC /XF $keepFiles /XD logs /NFL /NDL /NJH /NJS /NP | Out-Null
    # robocopy: exit codes 0-7 mean success (8+ = failure).
    if ($LASTEXITCODE -ge 8) { throw "robocopy falló con código $LASTEXITCODE" }
}

# ---- 1. unzip --------------------------------------------------------------------------
Step 'Descomprimiendo la nueva versión'
# A folder with the published API is accepted too (e.g. a build copied by USB).
$isFolder = (Get-Item $ZipPath).PSIsContainer
if ($isFolder) {
    $staging = (Resolve-Path $ZipPath).Path
} else {
    $staging = Join-Path $env:TEMP ("oficialia-api-" + [Guid]::NewGuid().ToString('N'))
    Expand-Archive -Path $ZipPath -DestinationPath $staging
}
if (-not (Test-Path (Join-Path $staging 'Oficialia.Api.exe'))) { throw 'El zip no contiene Oficialia.Api.exe' }

# ---- 2. stop + backup ------------------------------------------------------------------
Step "Deteniendo el servicio $ServiceName"
Stop-Service -Name $ServiceName
(Get-Service -Name $ServiceName).WaitForStatus('Stopped', [TimeSpan]::FromSeconds(60))

$backup = "$InstallDir.backup-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
Step "Respaldando la versión actual en $backup"
Copy-Mirror $InstallDir $backup

# ---- 3. copy ---------------------------------------------------------------------------
Step 'Copiando la nueva versión'
Copy-Mirror $staging $InstallDir

# ---- 4-5. start + verify (or roll back) ---------------------------------------------------
Step 'Iniciando el servicio y verificando /health'
Start-Service -Name $ServiceName
$health = Wait-Healthy

if (-not $health) {
    Write-Host "`nLa nueva versión no respondió. Restaurando la anterior..." -ForegroundColor Yellow
    Stop-Service -Name $ServiceName -ErrorAction SilentlyContinue
    Copy-Mirror $backup $InstallDir
    Start-Service -Name $ServiceName
    if (Wait-Healthy) {
        throw "Se restauró la versión anterior y está funcionando. Revisa el Visor de eventos (Aplicación) para ver por qué falló la nueva."
    }
    throw 'ATENCIÓN: ni la nueva ni la versión anterior responden. Revisa el Visor de eventos.'
}

if (-not $isFolder) { Remove-Item $staging -Recurse -Force }

# Keep only the 3 most recent backups.
Get-ChildItem -Path (Split-Path $InstallDir) -Directory -Filter "$(Split-Path $InstallDir -Leaf).backup-*" |
    Sort-Object Name -Descending | Select-Object -Skip 3 | Remove-Item -Recurse -Force

Write-Host "`nListo: la API está en la versión $($health.version)." -ForegroundColor Green
