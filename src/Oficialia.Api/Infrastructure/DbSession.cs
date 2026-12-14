using Npgsql;

namespace Oficialia.Api.Infrastructure;

// One database connection (and at most one transaction) per HTTP request.
// Registered as "scoped" in Program.cs: ASP.NET Core creates one per request and
// disposes it when the request ends. Every repository and the audit writer of that
// request share it, so a change and its audit_log row are saved in the SAME
// transaction: both or neither (Unit of Work idea).
public sealed class DbSession(NpgsqlDataSource dataSource) : IAsyncDisposable
{
    private NpgsqlConnection? _connection;

    public NpgsqlTransaction? Transaction { get; private set; }

    // Opens the connection the first time it is needed (requests that never touch
    // the database never open one).
    public async Task<NpgsqlConnection> ConnectionAsync(CancellationToken ct)
    {
        _connection ??= await dataSource.OpenConnectionAsync(ct);
        return _connection;
    }

    // For writes: returns the connection with a transaction started.
    public async Task<NpgsqlConnection> BeginAsync(CancellationToken ct)
    {
        var connection = await ConnectionAsync(ct);
        Transaction ??= await connection.BeginTransactionAsync(ct);
        return connection;
    }

    // Saves everything done in this request. Endpoints call it once, at the end.
    public async Task CommitAsync(CancellationToken ct)
    {
        if (Transaction is not null)
        {
            await Transaction.CommitAsync(ct);
            await Transaction.DisposeAsync();
            Transaction = null;
        }
    }

    // If CommitAsync was never called (an error happened), disposing the transaction
    // rolls it back: nothing half-done is saved.
    public async ValueTask DisposeAsync()
    {
        if (Transaction is not null)
        {
            await Transaction.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}
