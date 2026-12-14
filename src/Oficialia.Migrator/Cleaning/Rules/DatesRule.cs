using System.Globalization;

namespace Oficialia.Migrator.Cleaning.Rules;

// Access stored local Mexico City dates/times. The new DB stores UTC (CLAUDE.md),
// so each value is interpreted in America/Mexico_City and converted to UTC.
// The document date stays a plain date (no time, no conversion).
public sealed class DatesRule(TimeZoneInfo officeTimeZone) : ICleaningRule
{
    private const string Format = "yyyy-MM-dd HH:mm:ss"; // forced by MdbExportSource

    public void Apply(RowContext row)
    {
        var draft = row.Draft;

        var documentDate = Parse(row.Raw.FechaDocumento);
        draft.DocumentDate = documentDate is null ? null : DateOnly.FromDateTime(documentDate.Value);

        var received = Parse(row.Raw.FechaRecibido);
        var assigned = Parse(row.Raw.FechaTurnado);
        draft.ReceivedAtUtc = ToUtc(received);
        draft.AssignedAtUtc = ToUtc(assigned);

        if (received is null)
        {
            row.Review("date.received_missing", "Sin fecha de recepción.");
        }
        else if (received.Value.Year != draft.Year)
        {
            row.Info("date.received_other_year",
                $"Recibido el {received.Value:dd/MM/yyyy}, fuera del año {draft.Year} del archivo.");
        }

        if (received is not null && assigned is not null && assigned.Value.Date < received.Value.Date)
        {
            row.Review("date.assigned_before_received",
                $"Fecha de turnado ({assigned:dd/MM/yyyy}) anterior a la de recepción ({received:dd/MM/yyyy}).");
        }
    }

    private static DateTime? Parse(string value)
    {
        var text = Text.Clean(value);
        return text is not null && DateTime.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result)
            ? result
            : null;
    }

    private DateTime? ToUtc(DateTime? local) =>
        local is null ? null : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local.Value, DateTimeKind.Unspecified), officeTimeZone);
}
