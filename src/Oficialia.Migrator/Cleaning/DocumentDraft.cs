namespace Oficialia.Migrator.Cleaning;

// The clean version of one legacy row, shaped like the new tables. The cleaning
// rules fill it in step by step; the loader then writes it to PostgreSQL.
// Plain mutable properties ({ get; set; }) because several rules each fill a part.
public sealed class DocumentDraft
{
    public short Year { get; set; }
    public int? TurnNumber { get; set; }
    public string? LegacyFolio { get; set; }
    public decimal? LegacyTurn { get; set; }

    public string? DocumentNumber { get; set; }
    public DateOnly? DocumentDate { get; set; }
    public DateTime? ReceivedAtUtc { get; set; }
    public DateTime? AssignedAtUtc { get; set; }
    public string? Summary { get; set; }

    // Joined with line breaks into document.additional_info when loading.
    public List<string> AdditionalInfo { get; } = [];

    public int? PriorityId { get; set; }
    public int? RecipientId { get; set; }
    public int? RegionId { get; set; }
    public int? MunicipalityId { get; set; }
    public int? SectorId { get; set; }
    public int? RequestTypeId { get; set; }
    public string? RequestTypeDetail { get; set; }
    public string? Locality { get; set; }

    public int? AnnexPages { get; set; }
    public string? AnnexNote { get; set; }

    public SenderDraft? Sender { get; set; }

    // Canonical names of the areas the document was assigned to (see AssignmentRule).
    public List<string> Units { get; } = [];
    public string? Instruction { get; set; }

    public List<FileDraft> Files { get; } = [];

    // Every legacy document was already assigned when captured.
    public string Status => Units.Count > 0 ? "assigned" : "received";
}

// Sender as typed in the row. Repeated senders are merged later by MigrationPlanner.
public sealed class SenderDraft
{
    public string? PaternalSurname { get; set; }
    public string? MaternalSurname { get; set; }
    public string? FirstName { get; set; }
    public string? Position { get; set; }
    public string? Area { get; set; }
    public string? Phone { get; set; }
    public string? EntityName { get; set; }

    // Same person + same position = same sender, ignoring accents, case and spaces.
    public string Key => Text.Key($"{PaternalSurname}|{MaternalSurname}|{FirstName}|{Position}");
}

// A scanned file linked from the row. Kind is "scan" or "acknowledgment".
public sealed record FileDraft(string Kind, string StoragePath, bool IsReachable)
{
    public string OriginalName => StoragePath[(StoragePath.LastIndexOf('\\') + 1)..];
}
