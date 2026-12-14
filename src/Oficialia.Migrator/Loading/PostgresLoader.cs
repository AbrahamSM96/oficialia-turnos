using System.Text.Json;
using Dapper;
using Npgsql;
using Oficialia.Migrator.Cleaning;
using Oficialia.Migrator.Planning;

namespace Oficialia.Migrator.Loading;

// Writes a MigrationPlan into PostgreSQL. Everything happens in ONE transaction:
// if any insert fails, nothing is saved and the database stays as it was.
public sealed class PostgresLoader(string connectionString)
{
    private static readonly string[] CatalogTables =
        ["priority", "recipient", "region", "municipality", "sector", "request_type"];

    // Reads the ids that exist in each catalog, for CatalogIdsRule.
    public async Task<KnownCatalogIds> ReadCatalogIdsAsync(CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        var known = new KnownCatalogIds();
        foreach (var table in CatalogTables)
        {
            // Table names come from the fixed list above, never from input.
            var ids = await conn.QueryAsync<int>(new CommandDefinition($"SELECT id FROM {table}", cancellationToken: ct));
            known.Add(table, ids);
        }

        return known;
    }

    public async Task LoadAsync(MigrationPlan plan, CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        // Safety: the migration is meant for an empty database. Refuse instead of
        // mixing legacy data with documents already captured in the new system.
        var existing = await conn.ExecuteScalarAsync<long>("SELECT count(*) FROM document", transaction: tx);
        if (existing > 0)
        {
            throw new InvalidOperationException($"The target database already has {existing} documents. Migrate into an empty database.");
        }

        var unitIds = await InsertNamesAsync(conn, tx, "organizational_unit", plan.Units);
        var entityIds = await InsertNamesAsync(conn, tx, "external_entity", plan.Entities);

        // ReferenceEqualityComparer: rows share the SAME SenderDraft object after merging,
        // so the object itself identifies the sender.
        var senderIds = new Dictionary<SenderDraft, long>(ReferenceEqualityComparer.Instance);
        foreach (var sender in plan.Senders)
        {
            senderIds[sender] = await conn.ExecuteScalarAsync<long>(
                """
                INSERT INTO sender (paternal_surname, maternal_surname, first_name, position, area, phone, external_entity_id)
                VALUES (@PaternalSurname, @MaternalSurname, @FirstName, @Position, @Area, @Phone, @EntityId)
                RETURNING id
                """,
                new
                {
                    sender.PaternalSurname,
                    sender.MaternalSurname,
                    sender.FirstName,
                    sender.Position,
                    sender.Area,
                    sender.Phone,
                    EntityId = sender.EntityName is null ? (int?)null : entityIds[Text.Key(sender.EntityName)],
                },
                tx);
        }

        foreach (var row in plan.Rows)
        {
            await InsertDocumentAsync(conn, tx, row, unitIds, senderIds);
        }

        // Next documents created in the new system continue after the last migrated turn.
        foreach (var year in plan.Rows.Where(r => r.Draft.TurnNumber is not null).GroupBy(r => r.Draft.Year))
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO turn_counter (year, last_value) VALUES (@year, @last)
                ON CONFLICT (year) DO UPDATE SET last_value = GREATEST(turn_counter.last_value, EXCLUDED.last_value)
                """,
                new { year = year.Key, last = year.Max(r => r.Draft.TurnNumber!.Value) },
                tx);
        }

        // One audit entry for the whole migration (no user: done by the migrator).
        var summary = JsonSerializer.Serialize(new
        {
            documents = plan.Rows.Count,
            needsReview = plan.Rows.Count(r => r.NeedsReview),
            senders = plan.Senders.Count,
            units = plan.Units.Count,
            entities = plan.Entities.Count,
        });
        await conn.ExecuteAsync(
            "INSERT INTO audit_log (action, entity, after) VALUES ('insert', 'legacy_migration', @summary::jsonb)",
            new { summary }, tx);

        await tx.CommitAsync(ct);
    }

    // Inserts a list of names into a catalog-like table. Returns Text.Key(name) -> new id.
    private static async Task<Dictionary<string, int>> InsertNamesAsync(
        NpgsqlConnection conn, NpgsqlTransaction tx, string table, IReadOnlyList<string> names)
    {
        var ids = new Dictionary<string, int>();
        foreach (var name in names)
        {
            ids[Text.Key(name)] = await conn.ExecuteScalarAsync<int>(
                $"INSERT INTO {table} (name) VALUES (@name) RETURNING id", new { name }, tx);
        }

        return ids;
    }

    private static async Task InsertDocumentAsync(
        NpgsqlConnection conn, NpgsqlTransaction tx, RowContext row,
        Dictionary<string, int> unitIds, Dictionary<SenderDraft, long> senderIds)
    {
        var d = row.Draft;
        var reviewMessages = row.Issues.Where(i => i.Severity == IssueSeverity.Review).Select(i => i.Message).ToList();

        var documentId = await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO document (
                year, turn_number, document_number, document_date, received_at, assigned_at,
                summary, additional_info, sender_id, recipient_id, priority_id, region_id,
                municipality_id, locality, sector_id, request_type_id, request_type_detail,
                annex_pages, annex_note, status, needs_review, review_note,
                legacy_folio, legacy_row_number, legacy_turn)
            VALUES (
                @Year, @TurnNumber, @DocumentNumber, @DocumentDate, @ReceivedAt, @AssignedAt,
                @Summary, @AdditionalInfo, @SenderId, @RecipientId, @PriorityId, @RegionId,
                @MunicipalityId, @Locality, @SectorId, @RequestTypeId, @RequestTypeDetail,
                @AnnexPages, @AnnexNote, @Status, @NeedsReview, @ReviewNote,
                @LegacyFolio, @LegacyRowNumber, @LegacyTurn)
            RETURNING id
            """,
            new
            {
                d.Year,
                d.TurnNumber,
                d.DocumentNumber,
                d.DocumentDate,
                ReceivedAt = d.ReceivedAtUtc,
                AssignedAt = d.AssignedAtUtc,
                d.Summary,
                AdditionalInfo = d.AdditionalInfo.Count == 0 ? null : string.Join("\n", d.AdditionalInfo),
                SenderId = d.Sender is null ? (long?)null : senderIds[d.Sender],
                d.RecipientId,
                d.PriorityId,
                d.RegionId,
                d.MunicipalityId,
                d.Locality,
                d.SectorId,
                d.RequestTypeId,
                d.RequestTypeDetail,
                d.AnnexPages,
                d.AnnexNote,
                d.Status,
                row.NeedsReview,
                ReviewNote = reviewMessages.Count == 0 ? null : string.Join("\n", reviewMessages),
                d.LegacyFolio,
                LegacyRowNumber = row.Raw.RowNumber,
                d.LegacyTurn,
            },
            tx);

        foreach (var unit in d.Units)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO document_assignment (document_id, organizational_unit_id, instruction, assigned_at)
                VALUES (@documentId, @unitId, @instruction, COALESCE(@assignedAt, @receivedAt, now()))
                """,
                new
                {
                    documentId,
                    unitId = unitIds[Text.Key(unit)],
                    instruction = d.Instruction,
                    assignedAt = d.AssignedAtUtc,
                    receivedAt = d.ReceivedAtUtc,
                },
                tx);
        }

        foreach (var file in d.Files)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO document_file (document_id, kind, storage_path, original_name, is_reachable)
                VALUES (@documentId, @Kind, @StoragePath, @OriginalName, @IsReachable)
                """,
                new { documentId, file.Kind, file.StoragePath, file.OriginalName, file.IsReachable },
                tx);
        }
    }
}
