using Oficialia.Migrator.Cleaning;

namespace Oficialia.Migrator.Planning;

// The complete, cleaned result of the migration before anything is written:
// what the loader will insert and what the report will show.
public sealed class MigrationPlan
{
    public required IReadOnlyList<RowContext> Rows { get; init; }

    // Distinct canonical names to insert into organizational_unit / external_entity.
    public required IReadOnlyList<string> Units { get; init; }
    public required IReadOnlyList<string> Entities { get; init; }

    // Unique senders after merging repeated ones. Each row's Draft.Sender points to
    // one of these objects.
    public required IReadOnlyList<SenderDraft> Senders { get; init; }

    // How many rows had a sender before merging (to report how many were duplicates).
    public required int SenderMentions { get; init; }

    // Pairs of names that look like the same thing typed differently, for a person
    // to confirm (they are NOT merged automatically).
    public required IReadOnlyList<NearDuplicate> NearDuplicates { get; init; }
}

// Kind = "Área" or "Dependencia"; Distance = number of letters that differ.
public sealed record NearDuplicate(string Kind, string NameA, string NameB, int Distance);
