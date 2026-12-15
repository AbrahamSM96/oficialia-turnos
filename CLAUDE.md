# Oficialía de Partes — Access Migration

## What this project is

We are replacing a Microsoft Access database (`oficialiaBienestar-2026.accdb`) used by the
**Oficialía de Partes** (document intake office) of the Secretaría de Bienestar delegation in
Hidalgo, Mexico. Staff use it to register every incoming official document ("oficio"), record who
sent it, assign ("turnar") it to an internal area, and print a routing slip ("volante de turno").

The Access file lives on a network share and is opened by several Windows 10 PCs at once, which
causes severe slowness. The data volume is tiny (~1,400 documents per year), so the slowness is
caused by the architecture (file-based DB over SMB), not by the data.

**Goal:** a client/server system with a PostgreSQL database on a Windows Server, an
HTTP API, and a lightweight, modern-looking WPF desktop client that runs well on old hardware.

Full analysis of the legacy database: `docs/legacy-analysis.md`.
Raw legacy schema (auto-exported): `docs/legacy-schema.sql`.

## Hard constraints

- **Client PCs:** **Windows 10** (corrected by the user 2026-12-14; earlier notes said Windows 7),
  8 GB RAM, SSD, Intel Core i7 3rd gen (~2012–2015). Old CPU: keep the client light. A browser
  is considered too heavy for these PCs, so the client is a native WPF app.
- **Client runtime:** **.NET 10** (`net10.0-windows`, decided 2026-12-14), distributed
  self-contained so no runtime install or admin rights are needed. .NET 10 LTS support ends
  Nov 2028: plan the move to .NET 12 before then.
- **Client must feel fast:** cold start < 3 s, idle memory < 150 MB, no UI freezes.
- **Server:** the office PC **192.168.112.230**, **Windows 10 22H2, no internet** (user, 2026-12-15).
  It hosts PostgreSQL 17, the API (Windows service `OficialiaApi`) and the PDF share
  (`F:\OFICIALIA` = `\\192.168.112.230\oficialia`). Installed offline with
  `deploy/install-api.ps1` (`docs/server-setup.md`). Keep server code cross-platform anyway:
  development happens on macOS.
- **Personal data:** the DB holds citizens' names and phone numbers. Never commit the `.accdb`,
  exports, or real data to git. Use synthetic data in tests and seeds.

## Architecture

```
[WPF client .NET 10] --HTTP/JSON--> [ASP.NET Core API .NET 10] --Npgsql--> [PostgreSQL 17]
  (Windows 10 PCs)                   (Windows service on 192.168.112.230, Windows 10)
                                              |
                                              +--> file share / storage for scanned PDFs
```

Why an API instead of the client connecting straight to PostgreSQL:
- DB credentials never live on client PCs.
- Authentication, roles, folio generation and audit log are enforced in one place.
- Scanned documents can be served by the API instead of every PC mapping the share.
- A future web client can reuse the same API.

## Tech stack

| Layer | Choice | Notes |
|---|---|---|
| Database | PostgreSQL 17 | Versioned SQL migrations in `db/migrations` |
| API | ASP.NET Core, .NET 10 (LTS) | Minimal APIs or controllers, Dapper + Npgsql |
| Data access | Dapper | Lightweight; no EF in the client |
| Auth | JWT bearer, users/roles in DB | Passwords hashed (PBKDF2/BCrypt) |
| Shared contracts | `net10.0` class library | DTOs + enums + validation shared by API and client |
| Desktop client | WPF, .NET 10 (`net10.0-windows`), MVVM | `CommunityToolkit.Mvvm` |
| Migrator | Console app, `net10.0` | Cross-platform (dev is on macOS). Reads `.accdb` by streaming `mdb-export` (mdbtools) output, writes via Npgsql + Dapper |
| Tests | xUnit | API + migrator cleaning rules |

Keep ASP.NET/Microsoft.Extensions packages on 10.0.x (11.x targets .NET 11).

## Solution layout

```
/src
  Oficialia.Shared/      net10.0         DTOs, enums, validation rules
  Oficialia.Api/         net10.0         HTTP API, auth, folio generation, audit, file serving
  Oficialia.Desktop.Core/ net10.0        Client logic: ViewModels, ApiClient, session, catalog cache (no WPF, testable on macOS)
  Oficialia.Desktop/     net10.0-windows WPF views only: themes, atoms..pages (atomic design), composition root
  Oficialia.Migrator/    net10.0         One-off Access -> PostgreSQL migration + data cleaning
/tests
  Oficialia.Api.Tests/
  Oficialia.Migrator.Tests/
  Oficialia.Desktop.Tests/   ViewModels + ApiClient (run on macOS)
/db/migrations/          V001__init.sql, V002__..., applied in order
/docs/                   analysis, decisions (ADRs), user guide
/legacy/                 the .accdb file — GITIGNORED, never commit
```

## Domain model (target)

Normalize the single wide `Principal` table into:

- **Catalogs:** `region`, `municipality` (independent of region), `sector`, `request_type` (legacy `TIPO_SOL`),
  `program`, `priority`, `recipient` (legacy `Destinatario`), `reception_channel`,
  `reception_type`, `request_kind` (last three were lost in Access — see open questions).
- **`organizational_unit`**: internal areas a document is assigned to (legacy free text
  `Remitido a` / `Area remitido`).
- **`external_entity`**: sending institution/unit (legacy `UA Envía`, `Area envía`).
- **`sender`**: person who sends the document (paternal/maternal surname, first name, position,
  phone, FK external_entity).
- **`document`** (the oficio): `id` bigint identity PK, `year` + `turn_number` (unique per year,
  `folio` text generated as `NNNN-YYYY` from it), `document_number`, `document_date`,
  `received_at`, `assigned_at`, `priority_id`, `summary`, `additional_info`, `sender_id`,
  `recipient_id`, `region_id`, `municipality_id`, `locality`, `sector_id`, `request_type_id`,
  `request_type_detail` (legacy `Especificar`), optional `request_kind_id`,
  `reception_channel_id`, `reception_type_id`, `annex_pages` (int, nullable) + `annex_note`,
  `status`, review flags, legacy traceability columns, timestamps.
- **`document_assignment`**: document → organizational_unit, instruction, assigned_at, assigned_by.
- **`turn_counter`**: last turn number per year (atomic upsert in the API).
- **`document_file`**: document → file (kind: `scan` | `acknowledgment`), storage path, hash.
- **`app_user`**, **`role`**, **`audit_log`** (who changed what, before/after JSON).

All years live in one database (the legacy system used one `.accdb` per year).

## Coding conventions

- All code, identifiers, comments, commit messages and technical docs in **English**.
  UI text shown to users is **Spanish (es-MX)** and lives in resource dictionaries, not hardcoded.
- DB naming: `snake_case`, singular table names, `id` PK, `<table>_id` FKs, `created_at` /
  `updated_at` as `timestamptz`.
- C#: nullable reference types on where supported, async all the way for I/O,
  `CancellationToken` on API endpoints.
- MVVM strictly: no logic in code-behind except pure view concerns.
- Dates: store UTC in DB, display in `America/Mexico_City`, format `dd/MM/yyyy`.
- Small, reviewable commits; one phase/feature per branch.

## WPF performance rules (old hardware)

- Server-side paging, filtering and sorting. Never load all documents into the client.
- `DataGrid`/`ListView` with UI virtualization and `VirtualizingPanel.VirtualizationMode="Recycling"`.
- Avoid `DropShadowEffect`, `BlurEffect` and other bitmap effects; fake depth with borders and
  gradients instead. Keep animations short and few.
- Freeze brushes/geometries defined in resources (`PresentationOptions:Freeze="True"`).
- Load catalogs once at startup and cache them in memory.
- All API calls async; show loading states, never block the UI thread.
- Publish ReadyToRun + self-contained so cold start stays under 3 s on the old CPUs.

## Design patterns (required)

Use these patterns where they solve the listed problem. Do not add a pattern where no such problem
exists. Prefer the .NET-idiomatic form: DI lifetimes instead of static singletons, events and
`INotifyPropertyChanged` instead of hand-rolled observer interfaces.

| Pattern | Where | Purpose |
|---|---|---|
| Singleton | DI `AddSingleton` (API: `NpgsqlDataSource`, `TimeProvider`; Desktop: `CatalogCache`, `ApiClient`, `SessionContext`) | One shared instance per process |
| Observer | Desktop: `ObservableObject` / `INotifyPropertyChanged` bindings, `IMessenger` for cross-screen events (e.g. document saved → list refreshes) | React to changes without coupling |
| Factory | Desktop: `IViewModelFactory` for navigation. Migrator: `CleaningRuleFactory` | Centralize object creation |
| Strategy | API: `IFolioGenerator`, `IFileStorage` (one `FileSystemStorage` serves both the UNC share and a local folder, so no storage factory is needed). Migrator: one `ICleaningRule` per rule in `legacy-analysis.md`. Desktop: export format (print vs PDF) | Swap algorithms behind one interface |
| Decorator | API: `AuditingDocumentRepository` wraps `DocumentRepository` to write `audit_log`. Desktop: `CachingCatalogService` wraps `CatalogService` | Add behavior without changing the wrapped class |
| Builder | API: `WebApplicationBuilder`, `DocumentQueryBuilder` (filters/paging → SQL). Routing-slip `VolanteBuilder`. Tests: `DocumentBuilder` for synthetic data | Build complex objects step by step |

## Atomic design (Desktop UI)

Organize `Oficialia.Desktop` views by atomic level. A level may only use levels below it.

```
Themes/       Tokens: Light.xaml, Dark.xaml, Typography.xaml, Spacing.xaml (design-system values)
Atoms/        Styles + ControlTemplates: Button, TextBox, ComboBox, Badge, Icon, Label
Molecules/    Small UserControls: FormField (label+input+error), SearchBox, KpiCard, NavItem
Organisms/    Sections: Sidebar, DocumentGrid, FilterPanel, AssignmentEditor, ChartPanel
Templates/    Page layouts without data: ShellLayout, ListPageLayout, FormPageLayout
Pages/        Real screens bound to ViewModels: LoginPage, DashboardPage, DocumentListPage...
ViewModels/   One per page/organism that has state (MVVM)
```

## UI design system

Institutional gob.mx look (user decision 2026-12-15, replaces the earlier violet dashboard
style): guinda sidebar and main buttons, flat cards, gold accents. Light theme by default, plus
a dark theme the user switches from the sidebar (saved per Windows user by `ThemeService`).

Colors live in `Themes/Light.xaml` and `Themes/Dark.xaml` with the same keys; never hardcode
hex values in views, and reference colors with `DynamicResource` (not `StaticResource`) so
they follow a theme change. Source colors from gob.mx: guinda `#611232` / `#9B2247` /
`#4E0E28` / `#3A0B1E` / `#270714`, green `#1E5B4F`, gold `#E6D194`, black `#161A1D`,
gray `#F3F3F3` / `#DEE2E6`. The rest are derived for contrast.

| Token | Light | Dark |
|---|---|---|
| `WindowBackground` | `#F3F3F3` | `#161A1D` |
| `PanelBackground` | `#FFFFFF` | `#1F2428` |
| `InputBackground` | `#FFFFFF` | `#161A1D` |
| `HoverBackground` | `#F6EEF1` | `#2A3035` |
| `SelectedBackground` | `#EEDFE5` | `#43232F` |
| `Border` | `#DEE2E6` | `#343B41` |
| `InputBorder` | `#858585` | `#737B82` |
| `ScrollBarThumb` | `#BDBDBD` | `#4A5259` |
| `TextPrimary` | `#161A1D` | `#F3F3F3` |
| `TextSecondary` | `#5C5C5C` | `#B4B8BC` |
| `AccentPrimary` | `#9B2247` | `#E6D194` |
| `ActionBackground` | `#611232` | `#9B2247` |
| `ActionText` | `#FFFFFF` | `#FFFFFF` |
| `SidebarBackground` | `#611232` | `#270714` |
| `SidebarHover` | `#74234A` | `#3A0B1E` |
| `SidebarSelected` | `#4E0E28` | `#4E0E28` |
| `SidebarBorder` | `#7F3555` | `#4E0E28` |
| `SidebarText` | `#FFFFFF` | `#FFFFFF` |
| `SidebarTextSecondary` | `#E8D5DC` | `#D9C3CB` |
| `SidebarAccent` | `#E6D194` | `#E6D194` |
| `Success` | `#1E5B4F` | `#6FCFB5` |
| `Warning` | `#8A5A00` | `#F2B84B` |
| `Info` | `#1F5FA8` | `#8FB8E8` |
| `DangerText` | `#C1121F` | `#FF9A9A` |
| `ChartBar` | `#9B2247` | `#E6D194` |
| `Kpi1Background` | `#611232` | `#611232` |
| `Kpi1Text` | `#FFFFFF` | `#FFFFFF` |
| `Kpi2Background` | `#1E5B4F` | `#1E5B4F` |
| `Kpi2Text` | `#FFFFFF` | `#FFFFFF` |
| `Kpi3Background` | `#E6D194` | `#E6D194` |
| `Kpi3Text` | `#161A1D` | `#161A1D` |
| `Kpi4Background` | `#9B2247` | `#9B2247` |
| `Kpi4Text` | `#FFFFFF` | `#FFFFFF` |

Font: Segoe UI (built into Windows). Rounded corners 10–12 px on cards.
Text must keep WCAG AA contrast in both themes (checked by `ThemeTests`).

## Screens (MVP)

1. Login.
2. Dashboard: KPI cards (received today / this month / this year, pending assignments),
   documents per area, per sector, per month.
3. Document list: search (folio, sender, summary, document number), filters (date range,
   area, sector, municipality, priority, status), paging.
4. Document form: register/edit an oficio, assign to areas, attach scan + acknowledgment.
   Replaces legacy forms `volante_complemento` (capture) and `VOLANTE` (slip).
5. Print/PDF of the routing slip ("volante de turno").
6. Catalog administration (admin role).
7. Users and roles (admin role).

## Delivery phases

0. Repo scaffold: solution, projects, `.gitignore`, `.editorconfig`, README, build passes.
1. Database: `V001__init.sql` with the domain model above, seed catalogs (non-personal data).
2. Migrator: read `.accdb`, apply cleaning rules from `docs/legacy-analysis.md`, load into
   PostgreSQL, produce a report of every row that needed fixing or could not be migrated.
3. API: auth, catalogs, documents CRUD, assignment, folio generation, files, audit, OpenAPI.
4. Desktop shell: theme, sidebar layout, login, navigation.
5. Desktop features: list, form, slip printing, dashboard, admin screens.
6. Deployment: API as Windows service, PostgreSQL on Windows Server + backups, client installer,
   tested on a real office PC (Windows 10).
7. Pilot: run in parallel with Access, final data migration, cutover.

## Resolved decisions (user, 2026-12-14)

- **Turn and folio are the same number:** `turn_number` is generated by the system, sequential
  per year (`turn_counter`); `folio` is computed by PostgreSQL as `NNNN-YYYY` from it. Both are
  shown in the UI. Legacy suffixes `O`/`P` were typos. In legacy data `Turno` matched the folio
  number in 99.5% of rows; the 7 duplicated folios were typing errors, so the migrator takes
  `turn_number` from legacy `Turno` and keeps the originals in `legacy_folio` / `legacy_turn`.
- **Lost catalogs** (petición → `request_kind`, vía de recepción → `reception_channel`, tipo de
  recepción → `reception_type`): kept as optional fields; catalogs start empty, admins fill them.
- **Region** is chosen independently of municipality: `document.region_id`, no FK
  municipality → region.
- **Response tracking and due date are out of scope:** no `due_date`, `received_by`,
  `delivered_at`, `response_note`. No "overdue" KPI.
- **Roles:** `capturista` and `admin` only. Every change is recorded in `audit_log`.
- **Login:** no Active Directory. Admins create users (username + password) and assign a role.
- **Routing slip** is generated on demand from the saved document (WPF sheet, printed or sent to
  "Microsoft Print to PDF"); it is never stored. The phrase of the year is in the client's
  `appsettings.json` (`YearMottos`) and must be added every January.
- **Scanned PDFs** stay in the existing share folder `F:\OFICIALIA` on the server. The API writes
  there directly and reads legacy `\\192.168.112.230\oficialia\...` paths through
  `Files:PathAliases`.
- **Server:** Windows 10 PC 192.168.112.230 without internet; PostgreSQL 17 (not 18: dev, tests
  and CI use 17).

## Releases and updates (decided 2026-12-15)

- Pushes run CI only (`.github/workflows/ci.yml`). A tag `vX.Y.Z` runs `release.yml`: tests,
  Velopack package of the client, GitHub Release with the notes of `CHANGELOG.md` (Spanish,
  user-facing, one line per bullet). Process: `docs/releasing.md`.
- The repo and its releases are public (no data or secrets in them). Clients update from GitHub
  Releases (`IUpdateService` / `VelopackUpdateService`), install per user in
  `%LocalAppData%\OficialiaPartes`; user data stays in `%LocalAppData%\Oficialia`.
- The API is attached to a release only when it changed; IT (the user) updates the server with
  `deploy/update-api.ps1`. Version for both comes from the tag (`Directory.Build.props`).

## Open questions (ask the user, do not guess)

- None right now.
