using System.Text.RegularExpressions;

namespace Oficialia.Migrator.Cleaning.Rules;

// Turns the Access hyperlink columns into document_file rows:
//   Hipervinculo   -> kind "scan"           (the oficio)
//   Link a volante -> kind "acknowledgment" (the stamped "acuse")
// Access stores hyperlinks as "display#address#"; the address is the real path.
// Paths on one PC's own disk (C:\Users\...\Desktop) cannot be opened by anyone else:
// they are kept but marked unreachable and flagged.
public sealed partial class FileLinksRule : ICleaningRule
{
    public void Apply(RowContext row)
    {
        Add(row, "scan", row.Raw.Hipervinculo);
        Add(row, "acknowledgment", row.Raw.LinkAVolante);
    }

    // "static": does not depend on the object's state. Public so tests can call it directly.
    public static string? ParseAddress(string hyperlink)
    {
        var parts = hyperlink.Split('#');
        // "display#address#" -> parts[1]; a bare path without '#' -> parts[0].
        var address = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1] : parts[0];
        return Text.Clean(address);
    }

    private static void Add(RowContext row, string kind, string hyperlink)
    {
        var path = ParseAddress(hyperlink);
        if (path is null)
        {
            return;
        }

        var reachable = !LocalDrive().IsMatch(path);
        row.Draft.Files.Add(new FileDraft(kind, path, reachable));

        if (!reachable)
        {
            var what = kind == "scan" ? "El oficio escaneado" : "El acuse";
            row.Review($"file.local_{kind}", $"{what} está en el disco local de una PC, no en el servidor: {path}");
        }
    }

    // "C:\..." style path = a drive of one computer (the share starts with "\\").
    [GeneratedRegex(@"^[A-Za-z]:\\")]
    private static partial Regex LocalDrive();
}
