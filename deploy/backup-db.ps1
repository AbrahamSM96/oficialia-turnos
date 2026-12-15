<#
.SYNOPSIS
    Backs up the "oficialia" database. Runs every day at 20:00 (scheduled task created by
    install-api.ps1); can also be run by hand, as Administrator, before risky changes.

.DESCRIPTION
    Writes C:\Oficialia\respaldos\oficialia-AAAAMMDD-HHMM.dump (pg_dump custom format) and
    deletes backups older than -KeepDays. Restore one with restore-db.ps1.
    The backups contain personal data: copy them only to encrypted media.
#>
param(
    [string] $BackupsDir = 'C:\Oficialia\respaldos',
    [string] $ApiConfig = 'C:\Oficialia\Api\appsettings.Production.json',
    [string] $PgBin = 'C:\Program Files\PostgreSQL\17\bin',
    [int] $KeepDays = 30
)

$ErrorActionPreference = 'Stop'
$log = Join-Path $BackupsDir 'respaldos.log'
New-Item -ItemType Directory -Force -Path $BackupsDir | Out-Null

function Log($text) {
    $line = "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $text"
    Add-Content -Path $log -Value $line -Encoding UTF8
    Write-Host $line
}

try {
    # The database password is in the API's private configuration (only admins/SYSTEM can read it).
    $connection = (Get-Content $ApiConfig -Raw | ConvertFrom-Json).ConnectionStrings.Oficialia
    if ($connection -notmatch 'Password=([^;]+)') { throw "No se encontró la contraseña en $ApiConfig" }
    $env:PGPASSWORD = $Matches[1]

    $file = Join-Path $BackupsDir ("oficialia-{0}.dump" -f (Get-Date -Format 'yyyyMMdd-HHmm'))
    & "$PgBin\pg_dump.exe" -h localhost -p 5432 -U oficialia -d oficialia --format=custom --file $file
    if ($LASTEXITCODE -ne 0) { throw "pg_dump terminó con código $LASTEXITCODE" }

    $sizeMb = [math]::Round((Get-Item $file).Length / 1MB, 2)
    Log "OK   $file ($sizeMb MB)"

    Get-ChildItem -Path $BackupsDir -Filter 'oficialia-*.dump' |
        Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$KeepDays) } |
        ForEach-Object { Remove-Item $_.FullName; Log "BORRADO (más de $KeepDays días) $($_.Name)" }
} catch {
    Log "ERROR $($_.Exception.Message)"
    exit 1
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}
