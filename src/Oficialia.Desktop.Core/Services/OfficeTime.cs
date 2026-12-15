using System.Globalization;

namespace Oficialia.Desktop.Core.Services;

// The API sends every date in UTC; people must see office time (Mexico City), no matter
// how the PC's own clock zone is configured. All screens convert dates here.
public static class OfficeTime
{
    public const string DateFormat = "dd/MM/yyyy";

    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

    public static DateTime ToLocal(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Zone).DateTime;

    // A day picked in a calendar -> noon of that day at the office.
    public static DateTimeOffset Noon(DateTime day)
    {
        var noon = DateTime.SpecifyKind(day.Date.AddHours(12), DateTimeKind.Unspecified);
        return new DateTimeOffset(noon, Zone.GetUtcOffset(noon));
    }

    // "14/12/2026", or "" when there is no date.
    public static string FormatDate(DateTimeOffset? value) =>
        value is null ? "" : ToLocal(value.Value).ToString(DateFormat, CultureInfo.InvariantCulture);
}
