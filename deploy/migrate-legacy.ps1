<#
.SYNOPSIS
    Loads the documents of the Access file (.accdb) into the Oficialía database on this PC.

.DESCRIPTION
    Run on the server (or the rehearsal PC), in PowerShell as Administrator, AFTER
    install-api.ps1. The database must not have documents yet: the migrator refuses to
    mix legacy data with documents already captured in the new system.

    Without -Load it is a SIMULATION: it reads and cleans everything and writes the review
    report, but saves nothing. Always run the simulation first and read the report.

    Needs the Access driver: 64-bit Microsoft Access, or the free "Microsoft Access Database
    Engine 2016 Redistributable" (AccessDatabaseEngine_X64.exe).

    The report contains personal data: it is saved where only administrators can open it.

.EXAMPLE
    .\migrate-legacy.ps1 -AccessFile D:\oficialiaBienestar-2026.accdb          # simulation
    .\migrate-legacy.ps1 -AccessFile D:\oficialiaBienestar-2026.accdb -Load    # real load
#>
param(
    [Parameter(Mandatory = $true)]
    [string] $AccessFile,

    # Year of that Access file (one .accdb per year): folios are numbered within it.
    [int] $Year = 2026,

    [switch] $Load,

    # Folder with Oficialia.Migrator.exe (next to this script by default).
    [string] $MigratorDir = (Join-Path $PSScriptRoot 'migrator'),
    [string] $ApiConfig = 'C:\Oficialia\Api\appsettings.Production.json',
    [string] $ReportDir = 'C:\Oficialia\migracion'
)

$ErrorActionPreference = 'Stop'
function Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

# ---- checks ------------------------------------------------------------------------------
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).
    IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Abre PowerShell como Administrador y vuelve a ejecutar el script.' }
if (-not (Test-Path $AccessFile)) { throw "No existe el archivo $AccessFile" }
$exe = Join-Path $MigratorDir 'Oficialia.Migrator.exe'
if (-not (Test-Path $exe)) { throw "No se encontró $exe" }
if (-not (Test-Path $ApiConfig)) { throw "No se encontró $ApiConfig. Primero instala el servidor con install-api.ps1." }

Step 'Revisando el controlador de Access'
$providers = (New-Object System.Data.OleDb.OleDbEnumerator).GetElements() | ForEach-Object { $_.SOURCES_NAME }
if ($providers -notcontains 'Microsoft.ACE.OLEDB.16.0') {
    throw 'Falta el controlador de Access de 64 bits. Instala AccessDatabaseEngine_X64.exe (Microsoft Access Database Engine 2016 Redistributable) y vuelve a intentar.'
}

# Same database connection as the API (password read from its private configuration).
$connection = (Get-Content $ApiConfig -Raw | ConvertFrom-Json).ConnectionStrings.Oficialia
if ($connection -notmatch 'GSS Encryption Mode') {
    $connection += ';SSL Mode=Disable;GSS Encryption Mode=Disable'
}

# Report folder readable only by SYSTEM and Administrators (it lists names and folios).
New-Item -ItemType Directory -Force -Path $ReportDir | Out-Null
icacls $ReportDir /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null

# ---- run ---------------------------------------------------------------------------------
$arguments = @('--accdb', $AccessFile, '--year', $Year, '--connection', $connection, '--report', $ReportDir)
if ($Load) {
    Step 'Respaldo de la base antes de cargar'
    & (Join-Path $PSScriptRoot 'backup-db.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo respaldar la base; no se cargó nada.' }
    Step "Cargando los oficios de $Year (todo o nada: una sola transacción)"
} else {
    $arguments += '--dry-run'
    Step "SIMULACIÓN con los oficios de $Year (no se guarda nada)"
}

& $exe @arguments
if ($LASTEXITCODE -ne 0) { throw "El migrador terminó con código $LASTEXITCODE (revisa el mensaje de arriba)." }

Write-Host "`nReporte: $ReportDir\migration-report.md  (detalle por oficio: flagged-rows.csv)" -ForegroundColor Green
if (-not $Load) {
    Write-Host 'Revisa el reporte. Si todo está bien, repite el comando agregando -Load para cargar los datos.'
}
