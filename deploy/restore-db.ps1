<#
.SYNOPSIS
    Restores the "oficialia" database from a backup made by backup-db.ps1.

.DESCRIPTION
    REPLACES all current data with the backup's. Everything captured after that backup is
    lost. Steps: stops the API, takes a safety backup of the current data, restores, starts
    the API and checks /health. Run in PowerShell as Administrator.

.EXAMPLE
    .\restore-db.ps1 -DumpFile C:\Oficialia\respaldos\oficialia-20261215-2000.dump
#>
param(
    [Parameter(Mandatory = $true)]
    [string] $DumpFile,

    [string] $ApiConfig = 'C:\Oficialia\Api\appsettings.Production.json',
    [string] $PgBin = 'C:\Program Files\PostgreSQL\17\bin',
    [string] $ServiceName = 'OficialiaApi',
    [string] $HealthUrl = 'http://localhost:5102/health'
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path $DumpFile)) { throw "No existe $DumpFile" }

Write-Host "Esto REEMPLAZA todos los datos actuales con los del respaldo:`n  $DumpFile" -ForegroundColor Yellow
Write-Host 'Todo lo capturado después de ese respaldo se pierde.'
if ((Read-Host 'Escribe RESTAURAR para continuar') -ne 'RESTAURAR') { Write-Host 'Cancelado.'; exit 1 }

Write-Host "`n==> Respaldo de seguridad de los datos actuales" -ForegroundColor Cyan
& (Join-Path $PSScriptRoot 'backup-db.ps1')
if ($LASTEXITCODE -ne 0) { throw 'No se pudo respaldar el estado actual; no se restauró nada.' }

Write-Host "`n==> Deteniendo la API" -ForegroundColor Cyan
Stop-Service -Name $ServiceName

try {
    $connection = (Get-Content $ApiConfig -Raw | ConvertFrom-Json).ConnectionStrings.Oficialia
    if ($connection -notmatch 'Password=([^;]+)') { throw "No se encontró la contraseña en $ApiConfig" }
    $env:PGPASSWORD = $Matches[1]

    Write-Host "`n==> Restaurando" -ForegroundColor Cyan
    # --clean --if-exists: drops each object before recreating it from the backup.
    & "$PgBin\pg_restore.exe" -h localhost -p 5432 -U oficialia -d oficialia --clean --if-exists --no-owner $DumpFile
    if ($LASTEXITCODE -ne 0) { throw "pg_restore terminó con código $LASTEXITCODE" }
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    Write-Host "`n==> Iniciando la API" -ForegroundColor Cyan
    Start-Service -Name $ServiceName
}

$deadline = (Get-Date).AddSeconds(90)
while ((Get-Date) -lt $deadline) {
    try {
        $health = Invoke-RestMethod -Uri $HealthUrl -TimeoutSec 5
        if ($health.status -eq 'ok') { Write-Host "`nListo: datos restaurados y la API responde." -ForegroundColor Green; exit 0 }
    } catch { }
    Start-Sleep -Seconds 3
}
throw 'Se restauró la base, pero la API no responde. Revisa el Visor de eventos.'
