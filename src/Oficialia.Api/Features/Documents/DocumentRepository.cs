using Dapper;
using Npgsql;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Documents;

namespace Oficialia.Api.Features.Documents;

public interface IDocumentRepository
{
    Task<DocumentDto?> GetAsync(long id, CancellationToken ct);
    Task<PagedResult<DocumentListItemDto>> SearchAsync(DocumentQuery query, CancellationToken ct);
    Task<long> CreateAsync(SaveDocumentRequest request, int year, int turnNumber, CancellationToken ct);
    Task<bool> UpdateAsync(long id, SaveDocumentRequest request, CancellationToken ct);
    Task<bool> ChangeStatusAsync(long id, string status, CancellationToken ct);
    Task<DocumentFileDto> AddFileAsync(long documentId, NewFile file, CancellationToken ct);
    Task<StoredFile?> GetFileAsync(long documentId, long fileId, CancellationToken ct);
    Task<bool> RemoveFileAsync(long documentId, long fileId, CancellationToken ct);
}

// A file already written to storage, to be registered in document_file.
public sealed record NewFile(string Kind, string StoragePath, string OriginalName, string ContentType, long SizeBytes, string Sha256);

// Where a registered file lives, for downloading it.
public sealed record StoredFile(string StoragePath, string? OriginalName, string? ContentType);

public sealed class DocumentRepository(DbSession session, ICurrentUser currentUser) : IDocumentRepository
{
    private const string DocumentColumns =
        """
        id, year, turn_number, folio, document_number, document_date, received_at, assigned_at,
        summary, additional_info, sender_id, recipient_id, priority_id, region_id, municipality_id,
        locality, sector_id, request_type_id, request_type_detail, request_kind_id,
        reception_channel_id, reception_type_id, annex_pages, annex_note, status,
        needs_review, review_note, legacy_folio, created_at, updated_at
        """;

    // Joins shared by the list and its count: the sender and the sender's institution.
    private const string ListFrom =
        """
        FROM document d
        LEFT JOIN sender s ON s.id = d.sender_id
        LEFT JOIN external_entity e ON e.id = s.external_entity_id
        """;

    // ---------------------------------------------------------------- reads

    public async Task<DocumentDto?> GetAsync(long id, CancellationToken ct)
    {
        var conn = await session.ConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<DocumentRow>(Cmd($"SELECT {DocumentColumns} FROM document WHERE id = @id", new { id }, ct));
        if (row is null)
        {
            return null;
        }

        var dto = row.ToDto();

        if (row.SenderId is not null)
        {
            dto.Sender = await conn.QuerySingleOrDefaultAsync<SenderDto>(Cmd(
                """
                SELECT s.id, s.paternal_surname, s.maternal_surname, s.first_name, s.position, s.area, s.phone,
                       s.external_entity_id, e.name AS external_entity_name
                FROM sender s LEFT JOIN external_entity e ON e.id = s.external_entity_id
                WHERE s.id = @id
                """, new { id = row.SenderId }, ct));
        }

        var assignments = await conn.QueryAsync<AssignmentRow>(Cmd(
            """
            SELECT a.id, a.organizational_unit_id, u.name AS organizational_unit_name, a.instruction, a.assigned_at
            FROM document_assignment a JOIN organizational_unit u ON u.id = a.organizational_unit_id
            WHERE a.document_id = @id ORDER BY a.assigned_at, u.name
            """, new { id }, ct));
        dto.Assignments = assignments.Select(a => a.ToDto()).ToList();

        var files = await conn.QueryAsync<FileRow>(Cmd(
            """
            SELECT id, kind, original_name, size_bytes, is_reachable, created_at
            FROM document_file WHERE document_id = @id ORDER BY created_at, id
            """, new { id }, ct));
        dto.Files = files.Select(f => f.ToDto()).ToList();

        return dto;
    }

    public async Task<PagedResult<DocumentListItemDto>> SearchAsync(DocumentQuery query, CancellationToken ct)
    {
        var builder = DocumentQueryBuilder.From(query);
        var conn = await session.ConnectionAsync(ct);

        var total = await conn.ExecuteScalarAsync<int>(Cmd($"SELECT count(*) {ListFrom} {builder.Where}", builder.Parameters, ct));

        var rows = await conn.QueryAsync<ListRow>(Cmd(
            $"""
            SELECT d.id, d.year, d.turn_number, d.folio, d.received_at, d.document_number, d.summary,
                   d.status, d.priority_id, d.needs_review, e.name AS external_entity_name,
                   nullif(concat_ws(' ', s.first_name, s.paternal_surname, s.maternal_surname), '') AS sender_name,
                   (SELECT string_agg(u.name, ', ' ORDER BY u.name)
                    FROM document_assignment a JOIN organizational_unit u ON u.id = a.organizational_unit_id
                    WHERE a.document_id = d.id) AS units
            {ListFrom}
            {builder.Where}
            {builder.OrderByClause}
            {builder.Limit}
            """, builder.Parameters, ct));

        return new PagedResult<DocumentListItemDto>
        {
            Items = rows.Select(r => r.ToDto()).ToList(),
            Page = builder.Page,
            PageSize = builder.PageSize,
            TotalCount = total,
        };
    }

    // ---------------------------------------------------------------- writes

    public async Task<long> CreateAsync(SaveDocumentRequest r, int year, int turnNumber, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        var senderId = await SaveSenderAsync(conn, r.Sender, ct);

        var id = await conn.ExecuteScalarAsync<long>(Cmd(
            """
            INSERT INTO document (
                year, turn_number, document_number, document_date, received_at, summary, additional_info,
                sender_id, recipient_id, priority_id, region_id, municipality_id, locality, sector_id,
                request_type_id, request_type_detail, request_kind_id, reception_channel_id, reception_type_id,
                annex_pages, annex_note, created_by, updated_by)
            VALUES (
                @year, @turnNumber, @DocumentNumber, @DocumentDate, @ReceivedAt, @Summary, @AdditionalInfo,
                @senderId, @RecipientId, @PriorityId, @RegionId, @MunicipalityId, @Locality, @SectorId,
                @RequestTypeId, @RequestTypeDetail, @RequestKindId, @ReceptionChannelId, @ReceptionTypeId,
                @AnnexPages, @AnnexNote, @userId, @userId)
            RETURNING id
            """,
            DocumentParameters(r, senderId, new { year = (short)year, turnNumber }), ct));

        await SyncAssignmentsAsync(conn, id, r.Assignments, ct);
        return id;
    }

    public async Task<bool> UpdateAsync(long id, SaveDocumentRequest r, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        var senderId = await SaveSenderAsync(conn, r.Sender, ct);

        // Turn number, folio and year never change after creation.
        var rows = await conn.ExecuteAsync(Cmd(
            """
            UPDATE document SET
                document_number = @DocumentNumber, document_date = @DocumentDate, received_at = @ReceivedAt,
                summary = @Summary, additional_info = @AdditionalInfo, sender_id = @senderId,
                recipient_id = @RecipientId, priority_id = @PriorityId, region_id = @RegionId,
                municipality_id = @MunicipalityId, locality = @Locality, sector_id = @SectorId,
                request_type_id = @RequestTypeId, request_type_detail = @RequestTypeDetail,
                request_kind_id = @RequestKindId, reception_channel_id = @ReceptionChannelId,
                reception_type_id = @ReceptionTypeId, annex_pages = @AnnexPages, annex_note = @AnnexNote,
                needs_review = needs_review AND NOT @MarkReviewed,
                updated_by = @userId
            WHERE id = @id
            """,
            DocumentParameters(r, senderId, new { id }), ct));

        if (rows == 0)
        {
            return false;
        }

        await SyncAssignmentsAsync(conn, id, r.Assignments, ct);
        return true;
    }

    public async Task<bool> ChangeStatusAsync(long id, string status, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        // "open" goes back to received/assigned depending on whether it has areas.
        var rows = await conn.ExecuteAsync(Cmd(
            """
            UPDATE document SET
                status = CASE WHEN @status <> 'open' THEN @status
                              WHEN EXISTS (SELECT 1 FROM document_assignment a WHERE a.document_id = document.id) THEN 'assigned'
                              ELSE 'received' END,
                updated_by = @userId
            WHERE id = @id
            """, new { id, status, userId = currentUser.Id }, ct));
        return rows > 0;
    }

    public async Task<DocumentFileDto> AddFileAsync(long documentId, NewFile f, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        var row = await conn.QuerySingleAsync<FileRow>(Cmd(
            """
            INSERT INTO document_file (document_id, kind, storage_path, original_name, content_type, size_bytes, sha256, uploaded_by)
            VALUES (@documentId, @Kind, @StoragePath, @OriginalName, @ContentType, @SizeBytes, @Sha256, @userId)
            RETURNING id, kind, original_name, size_bytes, is_reachable, created_at
            """,
            new { documentId, f.Kind, f.StoragePath, f.OriginalName, f.ContentType, f.SizeBytes, f.Sha256, userId = currentUser.Id }, ct));
        return row.ToDto();
    }

    public async Task<StoredFile?> GetFileAsync(long documentId, long fileId, CancellationToken ct)
    {
        var conn = await session.ConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<StoredFile>(Cmd(
            "SELECT storage_path AS StoragePath, original_name AS OriginalName, content_type AS ContentType FROM document_file WHERE id = @fileId AND document_id = @documentId",
            new { documentId, fileId }, ct));
    }

    // Only the database record is removed; the PDF stays on the share (safer: nothing
    // is lost if someone removes the wrong file; the audit log has the path).
    public async Task<bool> RemoveFileAsync(long documentId, long fileId, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        return await conn.ExecuteAsync(Cmd(
            "DELETE FROM document_file WHERE id = @fileId AND document_id = @documentId", new { documentId, fileId }, ct)) > 0;
    }

    // ---------------------------------------------------------------- helpers

    // Existing sender (Id given): its data is refreshed with what was typed.
    // New sender: inserted. Returns the sender id.
    private async Task<long> SaveSenderAsync(NpgsqlConnection conn, SenderInput s, CancellationToken ct)
    {
        var values = new
        {
            s.Id,
            PaternalSurname = Clean(s.PaternalSurname),
            MaternalSurname = Clean(s.MaternalSurname),
            FirstName = Clean(s.FirstName),
            Position = Clean(s.Position),
            Area = Clean(s.Area),
            Phone = Clean(s.Phone),
            s.ExternalEntityId,
        };

        if (s.Id is not null)
        {
            var updated = await conn.ExecuteAsync(Cmd(
                """
                UPDATE sender SET paternal_surname = @PaternalSurname, maternal_surname = @MaternalSurname,
                    first_name = @FirstName, position = @Position, area = @Area, phone = @Phone,
                    external_entity_id = @ExternalEntityId
                WHERE id = @Id
                """, values, ct));
            return updated > 0
                ? s.Id.Value
                : throw new RequestValidationException("Sender", "El remitente seleccionado ya no existe.");
        }

        return await conn.ExecuteScalarAsync<long>(Cmd(
            """
            INSERT INTO sender (paternal_surname, maternal_surname, first_name, position, area, phone, external_entity_id)
            VALUES (@PaternalSurname, @MaternalSurname, @FirstName, @Position, @Area, @Phone, @ExternalEntityId)
            RETURNING id
            """, values, ct));
    }

    // Makes the document's assignments equal to the requested list: removes areas no
    // longer listed, adds new ones, updates instructions of the rest. Then recomputes
    // status/assigned_at (closed and cancelled documents keep their status).
    private async Task SyncAssignmentsAsync(NpgsqlConnection conn, long id, List<AssignmentInput> assignments, CancellationToken ct)
    {
        var unitIds = assignments.Select(a => a.OrganizationalUnitId).ToArray();

        await conn.ExecuteAsync(Cmd(
            "DELETE FROM document_assignment WHERE document_id = @id AND NOT (organizational_unit_id = ANY(@unitIds))",
            new { id, unitIds }, ct));

        foreach (var a in assignments)
        {
            await conn.ExecuteAsync(Cmd(
                """
                INSERT INTO document_assignment (document_id, organizational_unit_id, instruction, assigned_by)
                VALUES (@id, @OrganizationalUnitId, @Instruction, @userId)
                ON CONFLICT (document_id, organizational_unit_id) DO UPDATE SET instruction = EXCLUDED.instruction
                """, new { id, a.OrganizationalUnitId, Instruction = Clean(a.Instruction), userId = currentUser.Id }, ct));
        }

        await conn.ExecuteAsync(Cmd(
            """
            UPDATE document d SET
                assigned_at = CASE WHEN x.has_units THEN COALESCE(d.assigned_at, now()) END,
                status = CASE WHEN d.status IN ('closed', 'cancelled') THEN d.status
                              WHEN x.has_units THEN 'assigned' ELSE 'received' END
            FROM (SELECT EXISTS (SELECT 1 FROM document_assignment WHERE document_id = @id) AS has_units) x
            WHERE d.id = @id
            """, new { id }, ct));
    }

    // Parameters common to insert and update, plus extra ones (DynamicParameters merges both).
    private DynamicParameters DocumentParameters(SaveDocumentRequest r, long senderId, object extra)
    {
        var p = new DynamicParameters(extra);
        p.AddDynamicParams(new
        {
            DocumentNumber = Clean(r.DocumentNumber),
            DocumentDate = r.DocumentDate is null ? (DateOnly?)null : DateOnly.FromDateTime(r.DocumentDate.Value),
            ReceivedAt = r.ReceivedAt?.UtcDateTime,
            Summary = Clean(r.Summary),
            AdditionalInfo = Clean(r.AdditionalInfo),
            senderId,
            r.RecipientId,
            r.PriorityId,
            r.RegionId,
            r.MunicipalityId,
            Locality = Clean(r.Locality),
            r.SectorId,
            r.RequestTypeId,
            RequestTypeDetail = Clean(r.RequestTypeDetail),
            r.RequestKindId,
            r.ReceptionChannelId,
            r.ReceptionTypeId,
            r.AnnexPages,
            AnnexNote = Clean(r.AnnexNote),
            r.MarkReviewed,
            userId = currentUser.Id,
        });
        return p;
    }

    private CommandDefinition Cmd(string sql, object? parameters, CancellationToken ct) =>
        new(sql, parameters, session.Transaction, cancellationToken: ct);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? Utc(DateTime? value) => value is null ? null : Utc(value.Value);

    // ---------------------------------------------------------------- row shapes
    // Npgsql returns timestamptz as DateTime (UTC); these rows receive the raw values
    // and convert them to the DateTimeOffset the DTOs use.

    private sealed class DocumentRow
    {
        public long Id { get; set; }
        public int Year { get; set; }
        public int? TurnNumber { get; set; }
        public string? Folio { get; set; }
        public string? DocumentNumber { get; set; }
        public DateTime? DocumentDate { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public DateTime? AssignedAt { get; set; }
        public string? Summary { get; set; }
        public string? AdditionalInfo { get; set; }
        public long? SenderId { get; set; }
        public int? RecipientId { get; set; }
        public int? PriorityId { get; set; }
        public int? RegionId { get; set; }
        public int? MunicipalityId { get; set; }
        public string? Locality { get; set; }
        public int? SectorId { get; set; }
        public int? RequestTypeId { get; set; }
        public string? RequestTypeDetail { get; set; }
        public int? RequestKindId { get; set; }
        public int? ReceptionChannelId { get; set; }
        public int? ReceptionTypeId { get; set; }
        public int? AnnexPages { get; set; }
        public string? AnnexNote { get; set; }
        public string Status { get; set; } = "";
        public bool NeedsReview { get; set; }
        public string? ReviewNote { get; set; }
        public string? LegacyFolio { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public DocumentDto ToDto() => new()
        {
            Id = Id, Year = Year, TurnNumber = TurnNumber, Folio = Folio, DocumentNumber = DocumentNumber,
            DocumentDate = DocumentDate, ReceivedAt = Utc(ReceivedAt), AssignedAt = Utc(AssignedAt),
            Summary = Summary, AdditionalInfo = AdditionalInfo, RecipientId = RecipientId, PriorityId = PriorityId,
            RegionId = RegionId, MunicipalityId = MunicipalityId, Locality = Locality, SectorId = SectorId,
            RequestTypeId = RequestTypeId, RequestTypeDetail = RequestTypeDetail, RequestKindId = RequestKindId,
            ReceptionChannelId = ReceptionChannelId, ReceptionTypeId = ReceptionTypeId, AnnexPages = AnnexPages,
            AnnexNote = AnnexNote, Status = Status, NeedsReview = NeedsReview, ReviewNote = ReviewNote,
            LegacyFolio = LegacyFolio, CreatedAt = Utc(CreatedAt), UpdatedAt = Utc(UpdatedAt),
        };
    }

    private sealed class ListRow
    {
        public long Id { get; set; }
        public int Year { get; set; }
        public int? TurnNumber { get; set; }
        public string? Folio { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public string? DocumentNumber { get; set; }
        public string? Summary { get; set; }
        public string Status { get; set; } = "";
        public int? PriorityId { get; set; }
        public bool NeedsReview { get; set; }
        public string? ExternalEntityName { get; set; }
        public string? SenderName { get; set; }
        public string? Units { get; set; }

        public DocumentListItemDto ToDto() => new()
        {
            Id = Id, Year = Year, TurnNumber = TurnNumber, Folio = Folio, ReceivedAt = Utc(ReceivedAt),
            DocumentNumber = DocumentNumber, Summary = Summary, Status = Status, PriorityId = PriorityId,
            NeedsReview = NeedsReview, ExternalEntityName = ExternalEntityName, SenderName = SenderName, Units = Units,
        };
    }

    private sealed class AssignmentRow
    {
        public long Id { get; set; }
        public int OrganizationalUnitId { get; set; }
        public string OrganizationalUnitName { get; set; } = "";
        public string? Instruction { get; set; }
        public DateTime AssignedAt { get; set; }

        public AssignmentDto ToDto() => new()
        {
            Id = Id, OrganizationalUnitId = OrganizationalUnitId, OrganizationalUnitName = OrganizationalUnitName,
            Instruction = Instruction, AssignedAt = Utc(AssignedAt),
        };
    }

    private sealed class FileRow
    {
        public long Id { get; set; }
        public string Kind { get; set; } = "";
        public string? OriginalName { get; set; }
        public long? SizeBytes { get; set; }
        public bool IsReachable { get; set; }
        public DateTime CreatedAt { get; set; }

        public DocumentFileDto ToDto() => new()
        {
            Id = Id, Kind = Kind, OriginalName = OriginalName, SizeBytes = SizeBytes,
            IsReachable = IsReachable, CreatedAt = Utc(CreatedAt),
        };
    }
}
