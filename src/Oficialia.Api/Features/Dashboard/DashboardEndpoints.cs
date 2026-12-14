using Dapper;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Dashboard;

namespace Oficialia.Api.Features.Dashboard;

// GET /api/dashboard?year=2026 : numbers for the dashboard screen. All periods are
// computed in office local time (OfficeClock). Cancelled documents are excluded.
public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", GetAsync).WithTags("Dashboard").RequireAuthorization();
    }

    private static async Task<IResult> GetAsync(int? year, OfficeClock clock, DbSession session, CancellationToken ct)
    {
        var today = clock.LocalNow.Date;
        var selectedYear = year ?? today.Year;
        var p = new
        {
            year = (short)selectedYear,
            todayUtc = OfficeClock.StartOfDayUtc(today),
            monthUtc = OfficeClock.StartOfDayUtc(new DateTime(today.Year, today.Month, 1)),
            zone = OfficeClock.Zone.Id,
        };
        var conn = await session.ConnectionAsync(ct);

        // One pass over the year's documents: FILTER counts several things at once.
        var dto = await conn.QuerySingleAsync<DashboardDto>(Cmd(
            """
            SELECT @year::int AS year,
                   count(*) FILTER (WHERE received_at >= @todayUtc) AS received_today,
                   count(*) FILTER (WHERE received_at >= @monthUtc) AS received_this_month,
                   count(*) AS received_this_year,
                   count(*) FILTER (WHERE status = 'received') AS pending_assignment,
                   count(*) FILTER (WHERE needs_review) AS needs_review
            FROM document
            WHERE year = @year AND status <> 'cancelled'
            """, p, session, ct));

        dto.ByUnit = (await conn.QueryAsync<CountItem>(Cmd(
            """
            SELECT u.name AS label, count(*) AS count
            FROM document d
            JOIN document_assignment a ON a.document_id = d.id
            JOIN organizational_unit u ON u.id = a.organizational_unit_id
            WHERE d.year = @year AND d.status <> 'cancelled'
            GROUP BY u.name ORDER BY count DESC, u.name
            """, p, session, ct))).AsList();

        dto.BySector = (await conn.QueryAsync<CountItem>(Cmd(
            """
            SELECT coalesce(s.name, 'Sin sector') AS label, count(*) AS count
            FROM document d LEFT JOIN sector s ON s.id = d.sector_id
            WHERE d.year = @year AND d.status <> 'cancelled'
            GROUP BY 1 ORDER BY count DESC, 1
            """, p, session, ct))).AsList();

        // Month of reception in local time, "01".."12".
        dto.ByMonth = (await conn.QueryAsync<CountItem>(Cmd(
            """
            SELECT to_char(received_at AT TIME ZONE @zone, 'MM') AS label, count(*) AS count
            FROM document
            WHERE year = @year AND status <> 'cancelled' AND received_at IS NOT NULL
            GROUP BY 1 ORDER BY 1
            """, p, session, ct))).AsList();

        return Results.Ok(dto);
    }

    private static CommandDefinition Cmd(string sql, object parameters, DbSession session, CancellationToken ct) =>
        new(sql, parameters, session.Transaction, cancellationToken: ct);
}
