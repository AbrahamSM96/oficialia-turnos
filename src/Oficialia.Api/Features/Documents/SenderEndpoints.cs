using Dapper;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Documents;

namespace Oficialia.Api.Features.Documents;

// GET /api/senders?search=perez : senders already registered, for the autocomplete
// in the document form (so people are reused instead of retyped, as in Access).
public static class SenderEndpoints
{
    private const int MaxResults = 20;

    public static void MapSenderEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/senders", SearchAsync).WithTags("Senders").RequireAuthorization();
    }

    private static async Task<IResult> SearchAsync(string? search, DbSession session, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(search) || search.Trim().Length < 2)
        {
            return Results.Ok(Array.Empty<SenderDto>());
        }

        var conn = await session.ConnectionAsync(ct);
        var senders = await conn.QueryAsync<SenderDto>(new CommandDefinition(
            """
            SELECT s.id, s.paternal_surname, s.maternal_surname, s.first_name, s.position, s.area, s.phone,
                   s.external_entity_id, e.name AS external_entity_name
            FROM sender s LEFT JOIN external_entity e ON e.id = s.external_entity_id
            WHERE unaccent(lower(concat_ws(' ', s.first_name, s.paternal_surname, s.maternal_surname, s.position, e.name)))
                  LIKE unaccent(lower(@pattern))
            ORDER BY s.paternal_surname, s.maternal_surname, s.first_name
            LIMIT @limit
            """,
            new { pattern = $"%{search.Trim()}%", limit = MaxResults },
            session.Transaction, cancellationToken: ct));
        return Results.Ok(senders);
    }
}
