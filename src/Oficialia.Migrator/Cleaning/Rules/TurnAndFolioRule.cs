using System.Globalization;
using System.Text.RegularExpressions;

namespace Oficialia.Migrator.Cleaning.Rules;

// Turn and folio are the same number (user decision). Legacy "Turno" matched the
// folio number in 99.5% of rows; the mismatches were mistyped folios. So:
//   * turn_number comes from Turno; the new folio is generated from it by PostgreSQL
//   * year comes from the migration parameter (one .accdb per year), because the
//     typed folio years have typos ("206O", "2022")
//   * the folio as typed is kept in legacy_folio, and any disagreement is flagged
public sealed partial class TurnAndFolioRule(short year) : ICleaningRule
{
    public void Apply(RowContext row)
    {
        var draft = row.Draft;
        draft.Year = year;
        draft.LegacyFolio = Text.Clean(row.Raw.Folio);

        var turnText = Text.Clean(row.Raw.Turno);
        if (turnText is not null && decimal.TryParse(turnText, NumberStyles.Number, CultureInfo.InvariantCulture, out var turn))
        {
            draft.LegacyTurn = turn;
            if (turn > 0 && turn == decimal.Truncate(turn))
            {
                draft.TurnNumber = (int)turn;
            }
        }

        if (draft.TurnNumber is null)
        {
            row.Review("turn.invalid", $"Turno vacío o inválido ('{row.Raw.Turno}'); el oficio queda sin folio.");
            return;
        }

        if (draft.LegacyFolio is null)
        {
            row.Info("folio.empty", $"Folio vacío; se asignó el folio del Turno {draft.TurnNumber}.");
            return;
        }

        var match = FolioPattern().Match(draft.LegacyFolio);
        if (!match.Success)
        {
            row.Review("folio.format", $"Folio con formato inválido ('{draft.LegacyFolio}'); se usó el Turno {draft.TurnNumber}.");
            return;
        }

        var folioNumber = int.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture);
        if (folioNumber != draft.TurnNumber)
        {
            row.Review("folio.turn_mismatch",
                $"El folio capturado ({draft.LegacyFolio}) no coincide con el Turno {draft.TurnNumber}; se usó el Turno.");
        }

        if (match.Groups["year"].Value != year.ToString(CultureInfo.InvariantCulture))
        {
            row.Info("folio.year_typo", $"Año del folio mal capturado ('{draft.LegacyFolio}'); se usó {year}.");
        }
    }

    // 1-4 digits, dash, 3-4 digit year, optional letter suffix (the "O"/"P" typos).
    [GeneratedRegex(@"^(?<number>\d{1,4})-(?<year>\d{3,4})[A-Za-z]?$")]
    private static partial Regex FolioPattern();
}
