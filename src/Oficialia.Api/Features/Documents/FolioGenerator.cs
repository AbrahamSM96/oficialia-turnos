using Dapper;
using Oficialia.Api.Infrastructure;

namespace Oficialia.Api.Features.Documents;

// How the next turn number (and therefore folio) is obtained. Strategy pattern: the
// document endpoints only know this interface, so the numbering rule could change
// (e.g. a different sequence per office) without touching them.
public interface IFolioGenerator
{
    Task<int> NextTurnAsync(int year, CancellationToken ct);
}

// Sequential per year using the turn_counter table, inside the request's transaction:
//   * two users saving at the same moment get different numbers (the row is locked
//     until the first transaction finishes)
//   * if saving the document fails, the counter change is rolled back too, so no
//     numbers are skipped
public sealed class SequentialFolioGenerator(DbSession session) : IFolioGenerator
{
    public async Task<int> NextTurnAsync(int year, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO turn_counter (year, last_value) VALUES (@year, 1)
            ON CONFLICT (year) DO UPDATE SET last_value = turn_counter.last_value + 1
            RETURNING last_value
            """,
            new { year = (short)year }, session.Transaction, cancellationToken: ct));
    }
}
