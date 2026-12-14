using Oficialia.Migrator.Cleaning;
using Oficialia.Migrator.Legacy;

namespace Oficialia.Migrator.Planning;

// Runs the cleaning rules on every row, then applies the rules that need to look at
// ALL rows at once (a single row cannot know it is a duplicate):
//   1. repeated Turno within the year
//   2. one spelling per area / external entity
//   3. merge repeated senders
//   4. list near-duplicate names for human review
public sealed class MigrationPlanner(IReadOnlyList<ICleaningRule> rules)
{
    // Names this close (letters of difference) are listed for review. Short names
    // ("FAIS", "UAJ") are skipped: 3 letters of difference is most of the word.
    private const int MaxNearDuplicateDistance = 3;
    private const int MinNearDuplicateLength = 8;

    public MigrationPlan Plan(IReadOnlyList<LegacyRow> legacyRows)
    {
        var rows = new List<RowContext>(legacyRows.Count);
        foreach (var legacyRow in legacyRows)
        {
            var row = new RowContext(legacyRow);
            foreach (var rule in rules)
            {
                rule.Apply(row);
            }

            rows.Add(row);
        }

        FlagDuplicateTurns(rows);

        var units = UnifySpelling(rows, r => r.Draft.Units);
        var entities = UnifySpelling(rows, r => r.Draft.Sender?.EntityName is { } name ? [name] : []);
        ApplyEntitySpelling(rows, entities);

        var senderMentions = rows.Count(r => r.Draft.Sender is not null);
        var senders = MergeSenders(rows);

        var canonicalUnits = units.Values.Distinct().Order(StringComparer.Ordinal).ToList();
        var canonicalEntities = entities.Values.Distinct().Order(StringComparer.Ordinal).ToList();

        return new MigrationPlan
        {
            Rows = rows,
            Units = canonicalUnits,
            Entities = canonicalEntities,
            Senders = senders,
            SenderMentions = senderMentions,
            NearDuplicates = [.. FindNearDuplicates("Área", canonicalUnits), .. FindNearDuplicates("Dependencia", canonicalEntities)],
        };
    }

    // The first row with a given turn keeps it; later ones lose it and are flagged
    // (turn_number must be unique per year).
    private static void FlagDuplicateTurns(List<RowContext> rows)
    {
        var duplicates = rows
            .Where(r => r.Draft.TurnNumber is not null)
            .GroupBy(r => r.Draft.TurnNumber)
            .Where(g => g.Count() > 1);

        foreach (var group in duplicates)
        {
            var first = group.OrderBy(r => r.Raw.RowNumber).First();
            foreach (var row in group.Where(r => r != first))
            {
                row.Review("turn.duplicate",
                    $"Turno {row.Draft.TurnNumber} repetido (también en la fila {first.Raw.RowNumber}); el oficio queda sin folio.");
                row.Draft.TurnNumber = null;
            }
        }
    }

    // Groups names by Text.Key (ignores accents/case/spaces) and picks the most used
    // spelling of each group. Rewrites unit names in the rows to that spelling.
    // Returns: key -> canonical spelling.
    private static Dictionary<string, string> UnifySpelling(List<RowContext> rows, Func<RowContext, IEnumerable<string>> names)
    {
        var canonical = rows
            .SelectMany(names)
            .GroupBy(Text.Key)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(n => n)
                      .OrderByDescending(spelling => spelling.Count())
                      .ThenBy(spelling => spelling.Key, StringComparer.Ordinal)
                      .First().Key);

        foreach (var row in rows)
        {
            var units = row.Draft.Units;
            for (var i = 0; i < units.Count; i++)
            {
                if (canonical.TryGetValue(Text.Key(units[i]), out var name))
                {
                    units[i] = name;
                }
            }
        }

        return canonical;
    }

    private static void ApplyEntitySpelling(List<RowContext> rows, Dictionary<string, string> entities)
    {
        foreach (var sender in rows.Select(r => r.Draft.Sender))
        {
            if (sender?.EntityName is { } name)
            {
                sender.EntityName = entities[Text.Key(name)];
            }
        }
    }

    // Same person + same position typed in many rows becomes one sender. Contact data
    // (phone, area, entity) is taken from the most recent row that has it.
    private static List<SenderDraft> MergeSenders(List<RowContext> rows)
    {
        var merged = new List<SenderDraft>();
        var groups = rows.Where(r => r.Draft.Sender is not null).GroupBy(r => r.Draft.Sender!.Key);

        foreach (var group in groups)
        {
            var newestFirst = group
                .OrderByDescending(r => r.Draft.ReceivedAtUtc)
                .ThenByDescending(r => r.Raw.RowNumber)
                .Select(r => r.Draft.Sender!)
                .ToList();

            var newest = newestFirst[0];
            var sender = new SenderDraft
            {
                PaternalSurname = newest.PaternalSurname,
                MaternalSurname = newest.MaternalSurname,
                FirstName = newest.FirstName,
                Position = newest.Position,
                Phone = newestFirst.Select(s => s.Phone).FirstOrDefault(p => p is not null),
                Area = newestFirst.Select(s => s.Area).FirstOrDefault(a => a is not null),
                EntityName = newestFirst.Select(s => s.EntityName).FirstOrDefault(e => e is not null),
            };

            foreach (var row in group)
            {
                row.Draft.Sender = sender;
            }

            merged.Add(sender);
        }

        return merged;
    }

    private static IEnumerable<NearDuplicate> FindNearDuplicates(string kind, List<string> names)
    {
        for (var i = 0; i < names.Count; i++)
        {
            for (var j = i + 1; j < names.Count; j++)
            {
                var a = Text.Key(names[i]);
                var b = Text.Key(names[j]);
                if (a.Length < MinNearDuplicateLength || b.Length < MinNearDuplicateLength)
                {
                    continue;
                }

                var distance = Text.EditDistance(a, b);
                if (distance <= MaxNearDuplicateDistance)
                {
                    yield return new NearDuplicate(kind, names[i], names[j], distance);
                }
            }
        }
    }
}
