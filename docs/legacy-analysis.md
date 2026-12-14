# Legacy Access Database — Analysis

Source file: `oficialiaBienestar-2026.accdb` (Access 2007+ / ACE12, ~13 MB).
Analyzed with mdbtools on 2026-12-11. Counts reflect the file at that date.

## Summary

- 1 main table (`Principal`, 1,427 rows, 45 columns) + 7 lookup tables.
- Documents received between 2025-10-13 and 2026-11-27 (one file per year).
- No primary key in use, no relationships, no VBA modules.
- 2 forms: `volante_complemento` (data entry) and `VOLANTE` (routing slip). Their only logic is
  embedded UI macros: first/previous/next/last record, new record, save record, open `VOLANTE`.
- Most of the 13 MB is form/theme resources (logos, images). Real data is small.
- Scanned documents are NOT inside the DB: rows hold UNC paths to a file share.

## Tables

| Table | Rows | Columns | Purpose |
|---|---|---|---|
| Principal | 1,427 | 45 | Every incoming document (oficio) |
| Mun | 84 | Id, Municipio | Hidalgo municipalities |
| region | 9 | Id, REGIONES | Regions I–IX |
| SECTOR | 25 | Id, SECTORES | Sector of the request |
| TIPO_SOL | 30 | Id, Campo1 | Request type (used by column `Área`) |
| Programas | 9 | Id, Programas | Social programs (not referenced by Principal) |
| Priori | 3 | Id, Prioridad | Normal / Alta / Muy alta |
| Destinatario | 2 | Id, Destinatario | Addressee (Delegado / Presidente) |

Lookup tables referenced by form combo boxes but **missing** from the file:
`peticion`, `Via_recep`, `tipe_recep`.

## `Principal` column inventory

| Column | Filled | Distinct | Notes |
|---|---|---|---|
| Id | 1410/1427 | 1 | Always 0 — NOT a usable key |
| Folio | 1323/1427 | 1316 | Format NNNN-YYYYO; 7 duplicates |
| Fecha | 22/1427 | 1 |  |
| Día | 0/1427 | 0 |  |
| Paterno | 1424/1427 | 344 |  |
| Materno | 1417/1427 | 314 |  |
| Nombre | 1426/1427 | 584 |  |
| Cargo envía | 1412/1427 | 384 |  |
| UA Envía | 1222/1427 | 38 |  |
| Area envía | 1409/1427 | 201 |  |
| Num Documento | 1391/1427 | 897 |  |
| Fecha Documento | 1423/1427 | 271 |  |
| Fecha Recibido | 1425/1427 | 222 |  |
| Fecha turnado | 1424/1427 | 220 |  |
| Tipo asunto | 60/1427 | 26 |  |
| Prioridad | 1424/1427 | 2 | Stores Priori.Id as text |
| Fecha Lim | 0/1427 | 0 |  |
| Resumen asunto | 1424/1427 | 1311 |  |
| Remitido a | 1424/1427 | 75 |  |
| Cargo remitido | 0/1427 | 0 |  |
| UA remitido | 0/1427 | 0 |  |
| Area remitido | 1056/1427 | 13 |  |
| Instrucción | 2/1427 | 1 |  |
| Informacion Complementaria | 56/1427 | 54 |  |
| Turno | 1427/1427 | 1426 | Sequential turn number (near-unique) |
| Quíen Recibe | 3/1427 | 2 |  |
| Fecha de Entrega | 0/1427 | 0 |  |
| Entregó Respuesta | 3/1427 | 2 |  |
| Localidad | 238/1427 | 75 |  |
| Municipio | 1153/1427 | 66 | Stores Mun.Id as text |
| Región | 1150/1427 | 9 | Stores region.Id as text |
| Sector | 1308/1427 | 8 | Stores SECTOR.Id as text |
| Área | 1303/1427 | 11 | Stores TIPO_SOL.Id as text (40 = OTRO) |
| Especificar | 39/1427 | 14 |  |
| Hipervinculo | 1319/1427 | 1319 | Path to scanned document (UNC share) |
| Datos adjuntos | 1427/1427 | 1427 | Attachment field — no files stored |
| Petición | 0/1427 | 0 | Combo source table `peticion` is missing |
| Vía recepción | 0/1427 | 0 | Combo source table `Via_recep` is missing |
| Destinatario | 1400/1427 | 2 | Stores Destinatario.Id as text |
| Tipo de recepción | 0/1427 | 0 | Combo source table `tipe_recep` is missing |
| Link a volante | 1238/1427 | 1238 | Path to scanned acknowledgment (acuse) |
| Teléfono | 1413/1427 | 507 |  |
| Anexos | 1417/1427 | 86 | Free text, e.g. "2 Fojas", "S/A" |
| Recibe | 0/1427 | 0 |  |

## Data quality issues

1. `Id` is 0 in every row → no usable key. `Turno` is sequential and near-unique; `Folio` is the
   business key.
2. `Folio`: 104 rows empty, 7 values duplicated (`0011-2026O`, `0273-2026O`, `0440-2026O`,
   `0618-2026O`, `1075-2026O`, `1373-2026O`, `1391-2026O`). Format `NNNN-YYYY` + suffix; suffixes
   seen: `O` (1,304), `o` (2), `P` (1), none (16).
3. Lookup values stored as text IDs without FK validation (`Municipio`, `Región`, `Sector`,
   `Área`, `Prioridad`, `Destinatario`).
4. Placeholder values used instead of NULL: `S/D`, `*`, `S/A`, `.` (also as a SECTOR row, Id 14).
5. Spelling variants of the same value, e.g. `Unidad de Asuntos Jurídicos` / `Juridicos`;
   SECTOR `QUEJA CUIDADANA` (typo), `JÚAREZ` (wrong accent). Trailing spaces in some catalogs.
6. Sender data (name, position, unit, area) is retyped on every row → duplicates with variations.
7. `Remitido a` is free text with 75 distinct values → should be an `organizational_unit` catalog.
8. 12 file links point to a user's local Desktop (`C:\Users\...\Desktop\Scan\...`) and are
   unreachable from other PCs. The rest point to `\\192.168.112.230\oficialia\2026\OFICIOS\` and
   `\\192.168.112.230\oficialia\2026\ACUSES\Carpeta 1..3\`.
9. Hyperlink fields use Access format `display#address#` — parse the address part.
10. ~13 columns are empty or nearly empty (see inventory). Some look like planned features
    (due date, delivery tracking) that were never used.
11. `Fecha` (22 rows) and `Día` (0 rows) are redundant with `Fecha Recibido`.
12. `Fecha turnado` is a timestamp; other dates are date-only. Received→assigned lag is 0 days
    in 95% of rows; 1 row has a negative lag.

## Cleaning rules for the migrator

- Trim all strings; collapse repeated spaces; convert placeholders (`S/D`, `S/A`, `*`, `.`, empty)
  to NULL.
- Map text IDs to new catalog FKs; log any ID with no match.
- Turn/folio: `turn_number` comes from legacy `Turno` (it matched the folio number in 1,313 of
  1,320 valid folios; the 7 mismatches are exactly the 7 duplicated folios, i.e. folio typos).
  Year comes from the folio when present. Keep originals in `legacy_folio` / `legacy_turn`.
  Flag for human review (never silently drop): rows whose folio was empty, duplicated or differs
  from `Turno`, and rows whose `Turno` is repeated within the year (1 case; second one gets
  `turn_number` NULL).
- Deduplicate senders by normalized (surname, surname, name, position) — accent/case-insensitive —
  and external entities by normalized name. Keep a mapping report.
- Build `organizational_unit` from distinct `Remitido a` values after normalization; produce a
  review list of near-duplicates for the user to confirm.
- Parse `Anexos` (`N Foja(s)`) into `annex_pages`; keep the original text in `annex_note`.
- Parse hyperlink addresses into `document_file` rows (`scan` from `Hipervinculo`,
  `acknowledgment` from `Link a volante`); flag local-disk paths.
- Keep `legacy_row_number` and `legacy_turn` on `document` for traceability.
- Output a CSV/Markdown report: rows migrated, rows flagged, and why.
