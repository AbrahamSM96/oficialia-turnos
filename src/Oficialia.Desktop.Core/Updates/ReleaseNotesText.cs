using System.Text.RegularExpressions;

namespace Oficialia.Desktop.Core.Updates;

// Turns the Markdown of CHANGELOG.md into plain text for the "Novedades" panel
// (WPF has no Markdown viewer, and a full one would be heavy for these PCs):
//   "### Corregido"            -> "Corregido"
//   "- **Lista** más rápida"   -> "•  Lista más rápida"
//   "[ver detalle](https://…)" -> "ver detalle"
public static partial class ReleaseNotesText
{
    public static string ToPlain(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Select(line =>
            {
                var text = Heading().Replace(line, "");
                text = Bullet().Replace(text, "•  ");
                text = Link().Replace(text, "$1");
                return Emphasis().Replace(text, "").TrimEnd();
            });

        // No more than one blank line in a row, none at the start or the end.
        var result = Regex.Replace(string.Join("\n", lines), @"\n{3,}", "\n\n");
        return result.Trim();
    }

    [GeneratedRegex(@"^\s{0,3}#{1,6}\s*")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s*[-*+]\s+")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"\*\*|__|`")]
    private static partial Regex Emphasis();
}
