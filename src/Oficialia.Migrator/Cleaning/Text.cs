using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Oficialia.Migrator.Cleaning;

// Small text helpers used by every cleaning rule.
// "static" = no object needed: call them as Text.Clean(value).
// "partial" is required by [GeneratedRegex], which builds the regex at compile time.
public static partial class Text
{
    // Values the capturistas typed to mean "no data". They become NULL in the new DB.
    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "S/D", "S/A", "SD", "S//D", "S/AA", "*", ".", "-", "N/A",
    };

    // Trims, collapses repeated spaces/newlines into one space and turns empty
    // strings and placeholders into null.
    public static string? Clean(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var collapsed = Whitespace().Replace(value, " ").Trim();
        return collapsed.Length == 0 || Placeholders.Contains(collapsed) ? null : collapsed;
    }

    // Comparison key: no accents, lower case, single spaces.
    // "Unidad de Asuntos  JURIDICOS" and "Unidad de Asuntos Jurídicos" get the same key,
    // which is how duplicates typed in different ways are detected.
    public static string Key(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            // FormD splits "í" into "i" + accent mark; we keep only the letter.
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return Whitespace().Replace(builder.ToString(), " ").Trim().ToLowerInvariant();
    }

    // Number of single-letter edits to turn a into b. Used to spot near-duplicate
    // names ("Asunto Jurídicos" vs "Asuntos Jurídicos" = 1) for human review.
    public static int EditDistance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
