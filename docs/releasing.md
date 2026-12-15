# Releasing and updating

## What triggers what

| Action | What happens |
|---|---|
| `git push` to any branch / pull request | **CI only** (`.github/workflows/ci.yml`): build + all tests. Nothing is published. |
| `git push` of a tag `vX.Y.Z` | **Release** (`.github/workflows/release.yml`): tests, then a GitHub Release. Installed clients download it within ~2 hours and install it on their next start. |

Commits accumulate on `main` for as long as you want; users only see a new version when a tag
is pushed.

## Version numbers (SemVer)

`MAJOR.MINOR.PATCH`, e.g. `1.4.2`:

- **PATCH** (`1.4.2` → `1.4.3`): bug fixes only.
- **MINOR** (`1.4.3` → `1.5.0`): new features, icons/design changes, anything compatible.
- **MAJOR** (`1.5.0` → `2.0.0`): big changes that need training or a coordinated server update.

## How to publish a version

1. Make sure `main` has everything and CI is green.
2. Add the user-facing notes at the top of `CHANGELOG.md` (Spanish, one line per bullet):

   ```markdown
   ## [1.1.0] - 2026-12-20

   ### Corregido
   - El volante ya imprime el nombre completo del área.
   ```

3. Commit and push, then tag:

   ```bash
   git commit -am "Release 1.1.0" && git push
   git tag v1.1.0 && git push origin v1.1.0
   ```

4. Watch **Actions → Release** on GitHub (~10 min). The release page says whether the server
   needs updating.

If the workflow fails before publishing (e.g. missing CHANGELOG section), fix it, then move the
tag: `git tag -d v1.1.0 && git push origin :refs/tags/v1.1.0`, and tag again.

A published version is never "unpublished" from the PCs: to undo a bad release, publish a new
PATCH version with the fix (or the previous code).

## One-time setup

- **`OFICIALIA_API_URL`** (Settings → Secrets and variables → Actions): production API address,
  `http://192.168.112.230:5102/`. A Variable is preferred (it is not secret and stays visible);
  a Secret with the same name also works. The release writes it into the client's
  `appsettings.json`.
- Per-PC override (rare, e.g. a test PC): `C:\ProgramData\Oficialia\appsettings.json` with only
  the keys to change, e.g. `{ "ApiBaseUrl": "http://otro-servidor:5102/" }`. Updates never touch it.
  Notepad adds `.txt` by default: save with "Tipo: Todos los archivos" and check the real name
  with `Get-ChildItem C:\ProgramData\Oficialia`. The client reads it only when it starts.

## Installing on a new PC

Download `OficialiaPartes-win-Setup.exe` from the latest release and run it. No admin rights:
it installs into `%LocalAppData%\OficialiaPartes` and creates the shortcuts. The installer is not
code-signed, so Windows SmartScreen may warn the first time: "Más información" → "Ejecutar de
todas formas". Updates afterwards are silent.

User data (theme, logs, release-notes state) lives in `%LocalAppData%\Oficialia`, a different
folder, so updating or uninstalling never deletes it.

## Updating the API on the server

Only when the release page says **"Requiere actualizar la API"** (the workflow attaches the API
only if `src/Oficialia.Api`, `src/Oficialia.Shared`, `db/migrations` or `global.json` changed
since the previous tag).

1. If it also says **"Incluye cambios en la base de datos"**, back up PostgreSQL first.
2. Download `Oficialia-API-X.Y.Z.zip` and `update-api.ps1` to the server.
3. PowerShell as Administrator:

   ```powershell
   .\update-api.ps1 -ZipPath .\Oficialia-API-X.Y.Z.zip
   ```

   It stops the service, backs up the current files, installs the new ones (server config files
   are kept), starts the service (migrations apply on start) and checks `/health`. If the new
   version does not answer, it restores the backup automatically.
4. Check: `http://localhost:5102/health` shows `"version": "X.Y.Z"`.

Update the API **before** the clients pick up the new version when the client depends on new
API features: the clients only change on their next start, which gives the window to do it.

## Velopack notes

- `PACK_ID` (`OficialiaPartes`) must never change: it is how installed copies find updates.
- The `vpk` version in `release.yml` must equal the `Velopack` package version in
  `src/Oficialia.Desktop/Oficialia.Desktop.csproj`; update both together.
