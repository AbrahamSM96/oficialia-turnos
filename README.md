# Oficialía de Partes

Client/server replacement for the Microsoft Access database used by the Oficialía de Partes
(document intake office) of the Secretaría de Bienestar, Hidalgo delegation.

```
[WPF client .NET 10]  --HTTP/JSON--> [ASP.NET Core API .NET 10] --Npgsql--> [PostgreSQL 17]
```

See `CLAUDE.md` for architecture, conventions and delivery phases, and `docs/legacy-analysis.md`
for the analysis of the legacy database.

## Projects

| Project | Target | Purpose |
|---|---|---|
| `src/Oficialia.Shared` | net10.0 | DTOs, enums, validation shared by API and client |
| `src/Oficialia.Api` | net10.0 | HTTP API |
| `src/Oficialia.Desktop` | net10.0-windows | WPF client (Windows 10+, runs only on Windows) |
| `src/Oficialia.Migrator` | net10.0 | One-off Access → PostgreSQL migration |
| `tests/*` | net10.0 | xUnit tests |

## Development setup (macOS, Linux or Windows)

1. Install the .NET 10 SDK (version pinned in `global.json`).
   - macOS without admin rights: `curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0`,
     then add `~/.dotnet` to `PATH`.
2. Install Docker and start the database: `docker compose up -d`
   (PostgreSQL 17 on `localhost:5435`, database/user `oficialia`, password `oficialia_dev`).
3. Create the schema and seed catalogs: `./db/reset-dev.sh` (wipes the local DB, dev only).
   It runs `dotnet run --project src/Oficialia.Api -- migrate`; the API also applies pending
   migrations on startup.
4. Create the first admin (temporary password, must be changed at first login):
   `OFICIALIA_ADMIN_PASSWORD=Temporal123 dotnet run --project src/Oficialia.Api -- create-admin --username admin --full-name "Administrador"`
5. Run the API: `dotnet run --project src/Oficialia.Api` → `http://localhost:5102`
   (API description at `/openapi/v1.json`).
6. Build and test: `dotnet build && dotnet test` (Docker must be running).

## Migrating the Access data

Needs an **empty** database (run `./db/reset-dev.sh` first) and a way to read the Access file:

- Windows: 64-bit Microsoft Access, or the free "Access Database Engine 2016 Redistributable" (x64).
- macOS/Linux: mdbtools (`brew install mdbtools`).

```
dotnet run --project src/Oficialia.Migrator -- \
    --accdb legacy/oficialiaBienestar-2026.accdb --year 2026 \
    --connection "Host=localhost;Port=5435;Database=oficialia;Username=oficialia;Password=oficialia_dev" \
    --dry-run
```

`--dry-run` only writes the review report to `reports/` (gitignored: it contains personal data).
Remove it to load the data; everything is inserted in one transaction. Names typed in different
ways are unified in `src/Oficialia.Migrator/Cleaning/NameAliases.cs`.

## Trying the desktop client on Windows

The WPF client builds and publishes on macOS, but only runs on Windows (a VM or an office PC).

1. Find your Mac's IP: `ipconfig getifaddr en0` (e.g. `192.168.1.20`).
2. Run the API reachable from other machines: `dotnet run --project src/Oficialia.Api --launch-profile lan`.
3. Build the client pointing to it: `./scripts/publish-desktop.sh http://192.168.1.20:5102/`.
4. Copy `artifacts/Oficialia-win-x64.zip` to Windows, unzip, run `Oficialia.exe`.

The Desktop project **builds** on any OS, but the WPF client only **runs** on Windows
(a Windows VM or PC is needed to try it).

## Personal data

The legacy `.accdb` holds citizens' names and phone numbers. Keep it in `legacy/` (gitignored).
Never commit the database, exports, migration reports or real data. Use synthetic data in tests.

## Releases and automatic updates

Pushing code only runs CI. A **tag** `vX.Y.Z` publishes a GitHub Release; installed clients
update themselves. See `docs/releasing.md` and `CHANGELOG.md`.
