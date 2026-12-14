using System.Globalization;
using System.Text.RegularExpressions;

namespace Oficialia.Migrator.Cleaning.Rules;

// "Anexos" was free text: "2 Fojas", "S/A", "01 anexo", "Copia de sentencia"...
//   * annex_note keeps the cleaned original text
//   * annex_pages gets the number only when the text starts with "N Foja(s)"
//     ("foja" = sheet of paper). "3 anexos" is not a page count, so it stays in the note.
public sealed partial class AnnexRule : ICleaningRule
{
    public void Apply(RowContext row)
    {
        var text = Text.Clean(row.Raw.Anexos);
        if (text is null || NoAnnex().IsMatch(text))
        {
            return;
        }

        var draft = row.Draft;
        draft.AnnexNote = text;

        var pages = Pages().Match(text);
        if (pages.Success)
        {
            draft.AnnexPages = int.Parse(pages.Groups["n"].Value, CultureInfo.InvariantCulture);
        }

        // A long bare number here is almost certainly a phone typed in the wrong field.
        if (LongNumber().IsMatch(text))
        {
            row.Review("annex.looks_like_phone", "El campo Anexos contiene solo un número largo (¿teléfono capturado ahí?).");
        }
    }

    [GeneratedRegex(@"^sin anexos?$", RegexOptions.IgnoreCase)]
    private static partial Regex NoAnnex();

    [GeneratedRegex(@"^(?<n>\d+)\s*fojas?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Pages();

    [GeneratedRegex(@"^\d{7,}$")]
    private static partial Regex LongNumber();
}
