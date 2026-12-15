# Server setup (first installation)

The server is the office PC **192.168.112.230** (Windows 10 22H2). It already shares the PDF
folder `F:\OFICIALIA` as `\\192.168.112.230\oficialia`, and it **has no internet**: every file is
downloaded on another PC and copied over (USB or network).

```
Office PCs (Oficialia.exe) --HTTP :5102--> 192.168.112.230
                                            ├─ service OficialiaApi      C:\Oficialia\Api
                                            ├─ service postgresql-x64-17 (localhost only)
                                            ├─ F:\OFICIALIA              PDFs (same disk, no network hop)
                                            └─ C:\Oficialia\respaldos    daily database backups
```

## 1. Download on a PC with internet

| File | Where |
|---|---|
| `postgresql-17.x-…-windows-x64.exe` (latest 17.x) | enterprisedb.com → Download the installer → 17 → Windows x86-64 |
| `Oficialia-API-X.Y.Z.zip` | GitHub Release (first release `v1.0.0` always includes it) |
| `install-api.ps1`, `update-api.ps1`, `backup-db.ps1`, `restore-db.ps1` | Same GitHub Release (or `deploy/` in the repo) |
| `AccessDatabaseEngine_X64.exe` (Access Database Engine 2016 Redistributable) | microsoft.com — only for the data migration (phase 7) |

Nothing else: the API is self-contained (no .NET install), no IIS, no Docker, no browser.
Put everything in one folder, e.g. `D:\instalar`, and keep the four `.ps1` files together.

## 2. Run the installer

On 192.168.112.230, PowerShell **as Administrator**:

```powershell
cd D:\instalar
Set-ExecutionPolicy -Scope Process Bypass    # allow the scripts for this window only
.\install-api.ps1 -PostgresInstaller .\postgresql-17.x-windows-x64.exe -ApiPackage .\Oficialia-API-1.0.0.zip
```

Defaults: PDFs in `F:\OFICIALIA`, legacy paths `\\192.168.112.230\oficialia`, API in
`C:\Oficialia\Api`, port 5102, admin user `admin` (change with `-FilesRoot`, `-InstallDir`, `-Port`,
`-AdminUser`, `-AdminFullName`).

What it does (see the script header): silent PostgreSQL install (Stack Builder disabled),
database + user with random passwords, API files, Windows service `OficialiaApi` running as the
virtual account `NT SERVICE\OficialiaApi` (read on the program, modify on `F:\OFICIALIA`),
private `appsettings.Production.json` (admins + service only), Event Viewer source, firewall
rule (port 5102, local subnet only), never sleep on AC power, first admin, daily backup task at
20:00 plus a first backup.

**Write down** the admin temporary password printed at the end, and move
`C:\Oficialia\secretos\postgres-superusuario.txt` to IT's password manager.

## 3. Check

- On the server: `Invoke-RestMethod http://localhost:5102/health` → `status ok`, `version X.Y.Z`.
- From an office PC: `http://192.168.112.230:5102/health` in a browser or PowerShell.
- Install the client on that PC (`OficialiaPartes-win-Setup.exe`), log in as `admin`, change the
  password.

## Rehearsal on a developer PC

Same script on any Windows 10/11 PC, using a test folder for the PDFs and a locally built API:

```powershell
dotnet publish src/Oficialia.Api -c Release -r win-x64 --self-contained -o artifacts\api
mkdir C:\PruebaPDF
.\deploy\install-api.ps1 -PostgresInstaller <installer.exe> -ApiPackage artifacts\api `
    -FilesRoot C:\PruebaPDF -LegacyShare '\\192.168.112.230\oficialia'
```

To start over: stop and delete the service (`sc.exe delete OficialiaApi`), uninstall
PostgreSQL 17 from Settings → Apps, and delete `C:\Oficialia` and `C:\Program Files\PostgreSQL`.

## Day to day

| Task | How |
|---|---|
| Update the API | Only for releases marked "Requiere actualizar la API": `update-api.ps1` (`docs/releasing.md`) |
| Manual backup | `C:\Oficialia\scripts\backup-db.ps1` (as Administrator) |
| Restore a backup | `C:\Oficialia\scripts\restore-db.ps1 -DumpFile C:\Oficialia\respaldos\oficialia-….dump` |
| Backup log | `C:\Oficialia\respaldos\respaldos.log` |
| API errors | Event Viewer → Windows Logs → Application, source `Oficialia.Api` |
| Restart the API | `Restart-Service OficialiaApi` |

Backups stay on the same PC: copy them weekly to an **encrypted** USB drive kept elsewhere
(they contain personal data). Windows 10 no longer receives security updates (support ended
Oct 2025); the PC has no internet, which lowers the risk, but plan a move to a supported OS.
