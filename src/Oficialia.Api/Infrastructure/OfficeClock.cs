namespace Oficialia.Api.Infrastructure;

// Converts between the office's local time (America/Mexico_City) and UTC.
// The database stores UTC (CLAUDE.md); "today", "this month" and the folio year are
// decided in local time, otherwise documents received after 6 p.m. would count as
// the next day. Singleton: one instance for the whole process.
public sealed class OfficeClock(TimeProvider time)
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

    // Current local date and time at the office.
    public DateTime LocalNow => TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone).DateTime;

    // UTC instant when the given local calendar day starts (00:00 at the office).
    public static DateTime StartOfDayUtc(DateTime localDate) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDate.Date, DateTimeKind.Unspecified), Zone);

    // Local calendar year of a UTC instant (decides the folio year).
    public static int LocalYear(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone).Year;
}
