<#
.SYNOPSIS
    First installation of the Oficialía server (PostgreSQL + API) on the office PC 192.168.112.230.

.DESCRIPTION
    Works WITHOUT internet: everything comes from files copied to the PC (USB or network).
    Run ONCE, in PowerShell as Administrator. Later versions: update-api.ps1.

      1. PostgreSQL 17 (silent install), listening only on this PC
      2. database "oficialia" and its user, with a random password
      3. the API in C:\Oficialia\Api, with its private configuration
      4. Windows service "OficialiaApi" (starts with Windows, restarts if it fails)
      5. firewall: port 5102 open only to the local network
      6. power: the PC never sleeps
      7. first administrator user (temporary password shown at the end)
      8. daily database backup (scheduled task, 20:00, keeps 30 days)

    Passwords are generated here and stored only on this PC, readable by administrators:
      C:\Oficialia\Api\appsettings.Production.json   (database + token key; used by the API)
      C:\Oficialia\secretos\postgres-superusuario.txt  (PostgreSQL "postgres" user)

.EXAMPLE
    .\install-api.ps1 -PostgresInstaller D:\instalar\postgresql-17.6-1-windows-x64.exe `
                      -ApiPackage D:\instalar\Oficialia-API-1.0.0.zip
#>
param(
    # postgresql-17.x-windows-x64.exe from enterprisedb.com. Not needed if PostgreSQL 17 is already installed.
    [string] $PostgresInstaller,

    # Oficialia-API-X.Y.Z.zip from the GitHub Release, or a folder with the published API.
    [Parameter(Mandatory = $true)]
    [string] $ApiPackage,

    # Folder where the PDFs live (the folder behind the share \\192.168.112.230\oficialia).
    [string] $FilesRoot = 'F:\OFICIALIA',

    # How the PDFs migrated from Access refer to that folder (read from FilesRoot instead).
    [string] $LegacyShare = '\\192.168.112.230\oficialia',

    [string] $InstallDir = 'C:\Oficialia\Api',
    [int] $Port = 5102,
    [string] $AdminUser = 'admin',
    [string] $AdminFullName = 'Administrador',

    # Only if PostgreSQL 17 was installed before (by hand): password of its "postgres" user.
    [string] $PostgresSuperPassword,

    # Repeat an installation that stopped halfway: removes the service and installs again.
    # The database and its data are kept.
    [switch] $Reinstall
)

$ErrorActionPreference = 'Stop'
$ServiceName = 'OficialiaApi'
$ServiceAccount = "NT SERVICE\$ServiceName"   # virtual account: no password, minimal rights
$PgService = 'postgresql-x64-17'
$PgHome = 'C:\Program Files\PostgreSQL\17'
$Root = Split-Path $InstallDir -Parent        # C:\Oficialia
$SecretsDir = Join-Path $Root 'secretos'
$ScriptsDir = Join-Path $Root 'scripts'
$BackupsDir = Join-Path $Root 'respaldos'
$HealthUrl = "http://localhost:$Port/health"

function Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

# Random password with letters and digits only (safe inside SQL and connection strings).
function New-Secret([int] $Length = 32) {
    $chars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] $Length
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    $rng.Dispose()
    -join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })
}

# Writes UTF-8 without BOM and leaves the file readable only by SYSTEM, Administrators
# (SIDs, so it works on a Spanish Windows where the group is "Administradores") and,
# optionally, the API service.
function Write-PrivateFile($path, $content, [switch] $ServiceCanRead) {
    New-Item -ItemType Directory -Force -Path (Split-Path $path) | Out-Null
    [IO.File]::WriteAllText($path, $content, (New-Object Text.UTF8Encoding $false))
    $grants = @('*S-1-5-18:F', '*S-1-5-32-544:F')
    if ($ServiceCanRead) { $grants += "${ServiceAccount}:R" }
    icacls $path /inheritance:r /grant:r $grants | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "No se pudieron poner permisos a $path" }
}

function Invoke-Psql($sql, $database = 'postgres') {
    $env:PGPASSWORD = $script:SuperPassword
    $output = & "$PgHome\bin\psql.exe" -h localhost -p 5432 -U postgres -d $database -v ON_ERROR_STOP=1 -tAc $sql 2>&1
    $code = $LASTEXITCODE
    Remove-Item Env:PGPASSWORD
    if ($code -ne 0) { throw "PostgreSQL rechazó: $sql`n$output" }
    return ($output | Out-String).Trim()
}

function Wait-Healthy([int] $Seconds = 90) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $health = Invoke-RestMethod -Uri $HealthUrl -TimeoutSec 5
            if ($health.status -eq 'ok') { return $health }
        } catch { }
        Start-Sleep -Seconds 3
    }
    return $null
}

# ---- 0. checks ---------------------------------------------------------------------------
Step 'Revisando requisitos'
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).
    IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Abre PowerShell como Administrador y vuelve a ejecutar el script.' }
$existing = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($existing -and -not $Reinstall) {
    throw "El servicio $ServiceName ya existe. Para versiones nuevas usa update-api.ps1; para repetir una instalación que quedó a medias, agrega -Reinstall (los datos se conservan)."
}
if ($existing) {
    Write-Host 'Quitando el servicio de la instalación anterior (los datos se conservan)...'
    if ($existing.Status -ne 'Stopped') { Stop-Service -Name $ServiceName -Force }
    sc.exe delete $ServiceName | Out-Null
    Start-Sleep -Seconds 2
}
if (-not (Test-Path $ApiPackage)) { throw "No existe $ApiPackage" }
if (-not (Test-Path $FilesRoot)) { throw "No existe la carpeta de PDFs $FilesRoot" }
$freeGb = [math]::Round((Get-PSDrive -Name ($Root.Substring(0, 1))).Free / 1GB, 1)
if ($freeGb -lt 5) { throw "Solo hay $freeGb GB libres en el disco de $Root; se necesitan al menos 5 GB." }
Write-Host "Espacio libre: $freeGb GB"

# ---- 1. PostgreSQL -----------------------------------------------------------------------
$pgInstalled = [bool](Get-Service -Name $PgService -ErrorAction SilentlyContinue)
if ($pgInstalled) {
    Step 'PostgreSQL 17 ya está instalado'
    if (-not $PostgresSuperPassword) {
        $secure = Read-Host 'Contraseña del usuario "postgres" de PostgreSQL' -AsSecureString
        $PostgresSuperPassword = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
            [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
    }
    $script:SuperPassword = $PostgresSuperPassword
} else {
    if (-not $PostgresInstaller -or -not (Test-Path $PostgresInstaller)) {
        throw 'PostgreSQL 17 no está instalado: indica el instalador con -PostgresInstaller.'
    }
    Step 'Instalando PostgreSQL 17 (tarda unos minutos, sin ventanas)'
    $script:SuperPassword = New-Secret 24
    # Save it BEFORE installing: if anything fails later, the password is not lost.
    Write-PrivateFile (Join-Path $SecretsDir 'postgres-superusuario.txt') "Usuario: postgres`r`nContraseña: $($script:SuperPassword)`r`n"
    $process = Start-Process -FilePath $PostgresInstaller -Wait -PassThru -ArgumentList @(
        '--mode', 'unattended', '--unattendedmodeui', 'none',
        '--superpassword', $script:SuperPassword,
        '--servicename', $PgService, '--serverport', '5432',
        '--prefix', "`"$PgHome`"", '--datadir', "`"$PgHome\data`"",
        '--disable-components', 'stackbuilder')   # Stack Builder needs internet
    if ($process.ExitCode -ne 0) { throw "El instalador de PostgreSQL terminó con código $($process.ExitCode)." }
}
if ((Get-Service -Name $PgService).Status -ne 'Running') { Start-Service -Name $PgService }

Step 'PostgreSQL: solo acepta conexiones de esta misma PC'
Invoke-Psql "ALTER SYSTEM SET listen_addresses = 'localhost'" | Out-Null
Restart-Service -Name $PgService
Start-Sleep -Seconds 3

# ---- 2. database and user ----------------------------------------------------------------
Step 'Creando la base de datos "oficialia" y su usuario'
$dbPassword = New-Secret 32
if (Invoke-Psql "SELECT 1 FROM pg_roles WHERE rolname = 'oficialia'") {
    Invoke-Psql "ALTER ROLE oficialia WITH LOGIN PASSWORD '$dbPassword'" | Out-Null
} else {
    Invoke-Psql "CREATE ROLE oficialia WITH LOGIN PASSWORD '$dbPassword'" | Out-Null
}
if (-not (Invoke-Psql "SELECT 1 FROM pg_database WHERE datname = 'oficialia'")) {
    Invoke-Psql "CREATE DATABASE oficialia OWNER oficialia ENCODING 'UTF8' TEMPLATE template0" | Out-Null
}

# ---- 3. API files ------------------------------------------------------------------------
Step "Copiando la API a $InstallDir"
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
if ((Get-Item $ApiPackage).PSIsContainer) {
    Copy-Item -Path (Join-Path $ApiPackage '*') -Destination $InstallDir -Recurse -Force
} else {
    Expand-Archive -Path $ApiPackage -DestinationPath $InstallDir -Force
}
if (-not (Test-Path (Join-Path $InstallDir 'Oficialia.Api.exe'))) { throw 'El paquete no contiene Oficialia.Api.exe' }

# ---- 4. Windows service (created before the config so the config can grant it access) -----
Step "Registrando el servicio $ServiceName"
New-Service -Name $ServiceName -BinaryPathName "`"$InstallDir\Oficialia.Api.exe`"" `
    -DisplayName 'Oficialía de Partes - API' -StartupType Automatic `
    -Description 'API del sistema Oficialía de Partes. Las PCs de la oficina se conectan aquí.' | Out-Null
sc.exe config $ServiceName obj= $ServiceAccount | Out-Null           # run as its own virtual account
sc.exe config $ServiceName depend= $PgService | Out-Null             # start after PostgreSQL
sc.exe failure $ServiceName reset= 86400 actions= restart/10000/restart/10000/restart/60000 | Out-Null

# The API writes its errors to Event Viewer > Application under the source "Oficialia.Api".
# Registering a source needs admin rights, which the service does not have: do it here.
if (-not [System.Diagnostics.EventLog]::SourceExists('Oficialia.Api')) {
    New-EventLog -LogName Application -Source 'Oficialia.Api'
}

# Rights of the service account: read the program, read/write the PDFs.
icacls $InstallDir /grant "${ServiceAccount}:(OI)(CI)RX" | Out-Null
Write-Host "Dando permiso de escritura en $FilesRoot (con muchos PDFs puede tardar un poco)..."
icacls $FilesRoot /grant "${ServiceAccount}:(OI)(CI)M" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "No se pudieron dar permisos en $FilesRoot" }

Step 'Guardando la configuración privada del servidor'
$config = [ordered]@{
    # SSL and GSS (Kerberos) encryption off: the database is on this same PC, and as a service
    # Windows waits for a Kerberos attempt until the connection times out.
    ConnectionStrings = [ordered]@{
        Oficialia = "Host=localhost;Port=5432;Database=oficialia;Username=oficialia;Password=$dbPassword;SSL Mode=Disable;GSS Encryption Mode=Disable"
    }
    Jwt = [ordered]@{ SigningKey = (New-Secret 64) }
    Files = [ordered]@{
        RootPath = $FilesRoot
        PathAliases = @([ordered]@{ From = $LegacyShare; To = $FilesRoot })
    }
    Urls = "http://0.0.0.0:$Port"
}
Write-PrivateFile (Join-Path $InstallDir 'appsettings.Production.json') ($config | ConvertTo-Json -Depth 6) -ServiceCanRead

# ---- 5. firewall -------------------------------------------------------------------------
Step "Firewall: puerto $Port abierto solo para la red local"
Get-NetFirewallRule -DisplayName 'Oficialía API*' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
New-NetFirewallRule -DisplayName "Oficialía API (TCP $Port)" -Direction Inbound -Protocol TCP `
    -LocalPort $Port -RemoteAddress LocalSubnet -Action Allow -Profile Any | Out-Null

# ---- 6. power ----------------------------------------------------------------------------
Step 'Energía: la PC nunca se suspende (conectada a la corriente)'
powercfg /change standby-timeout-ac 0
powercfg /change hibernate-timeout-ac 0

# ---- 7. start + first admin ----------------------------------------------------------------
Step 'Iniciando la API (crea las tablas la primera vez)'
Start-Service -Name $ServiceName
$health = Wait-Healthy
if (-not $health) {
    throw 'La API no respondió. Revisa el Visor de eventos > Registros de Windows > Aplicación.'
}

Step "Creando el usuario administrador '$AdminUser'"
$adminPassword = New-Secret 10
Push-Location $InstallDir    # so the command finds appsettings.Production.json
try {
    $env:OFICIALIA_ADMIN_PASSWORD = $adminPassword
    $output = & "$InstallDir\Oficialia.Api.exe" create-admin --username $AdminUser --full-name $AdminFullName 2>&1 | Out-String
} finally {
    Remove-Item Env:OFICIALIA_ADMIN_PASSWORD -ErrorAction SilentlyContinue
    Pop-Location
}
$adminCreated = $output -match 'created'
if (-not $adminCreated) { Write-Host "Aviso: no se creó el administrador:`n$output" -ForegroundColor Yellow }

# ---- 8. backups --------------------------------------------------------------------------
Step 'Programando el respaldo diario de la base de datos (20:00)'
New-Item -ItemType Directory -Force -Path $ScriptsDir, $BackupsDir | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot '*.ps1') -Destination $ScriptsDir -Force
# Backups contain personal data: only SYSTEM and Administrators can open them.
icacls $BackupsDir /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null
$action = New-ScheduledTaskAction -Execute 'powershell.exe' `
    -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$ScriptsDir\backup-db.ps1`""
$trigger = New-ScheduledTaskTrigger -Daily -At '20:00'
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Hours 1)
Register-ScheduledTask -TaskName 'Oficialia - Respaldo diario' -Action $action -Trigger $trigger `
    -Settings $settings -User 'SYSTEM' -RunLevel Highest -Force | Out-Null
& "$ScriptsDir\backup-db.ps1"    # first backup right now, to prove it works

# ---- summary -----------------------------------------------------------------------------
$ip = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -like '192.168.*' } | Select-Object -First 1).IPAddress
Write-Host "`n================ INSTALACIÓN TERMINADA ================" -ForegroundColor Green
Write-Host "API:            http://${ip}:$Port   (versión $($health.version))"
Write-Host "Servicio:       $ServiceName (inicia con Windows)"
Write-Host "Respaldos:      $BackupsDir (todos los días a las 20:00, 30 días)"
if ($adminCreated) {
    Write-Host "Administrador:  usuario '$AdminUser', contraseña temporal: $adminPassword" -ForegroundColor Yellow
    Write-Host '                (se pide cambiarla al entrar por primera vez; anótala ahora)'
}
if (-not $pgInstalled) {
    Write-Host "PostgreSQL:     contraseña de 'postgres' guardada en $SecretsDir\postgres-superusuario.txt"
    Write-Host '                Cópiala a un lugar seguro (por ejemplo, el gestor de contraseñas de IT).'
}
