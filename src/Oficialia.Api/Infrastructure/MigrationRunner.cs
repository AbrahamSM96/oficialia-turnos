using System.Reflection;
using Dapper;
using Npgsql;

namespace Oficialia.Api.Infrastructure;

// Applies the SQL files from db/migrations (compiled into this assembly, see the
// .csproj) that the database does not have yet, in name order. Each applied file is
// recorded in schema_migration, so running it again does nothing.
// Used on API startup, by "dotnet run -- migrate", and by the tests.
public sealed class MigrationRunner(NpgsqlDataSource dataSource, ILogger<MigrationRunner> logger)
{
    // Arbitrary number shared by all API instances: a PostgreSQL "advisory lock" makes
    // a second instance wait instead of applying the same migration twice.
    private const long LockId = 727_001;

    private const string ResourcePrefix = "migrations/";

    // Returns the names of the migrations applied in this run (empty = already up to date).
    public async Task<IReadOnlyList<string>> RunAsync(CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync("SELECT pg_advisory_lock(@LockId)", new { LockId });
        try
        {
            await connection.ExecuteAsync(
                """
                CREATE TABLE IF NOT EXISTS schema_migration (
                    version     text PRIMARY KEY,
                    applied_at  timestamptz NOT NULL DEFAULT now()
                )
                """);

            var applied = (await connection.QueryAsync<string>("SELECT version FROM schema_migration")).ToHashSet();
            var newlyApplied = new List<string>();

            foreach (var (version, sql) in LoadScripts())
            {
                if (applied.Contains(version))
                {
                    continue;
                }

                // The script and its schema_migration row commit together.
                await using var tx = await connection.BeginTransactionAsync(ct);
                await connection.ExecuteAsync(new CommandDefinition(sql, transaction: tx, cancellationToken: ct));
                await connection.ExecuteAsync("INSERT INTO schema_migration (version) VALUES (@version)", new { version }, tx);
                await tx.CommitAsync(ct);

                logger.LogInformation("Applied migration {Version}", version);
                newlyApplied.Add(version);
            }

            return newlyApplied;
        }
        finally
        {
            await connection.ExecuteAsync("SELECT pg_advisory_unlock(@LockId)", new { LockId });
        }
    }

    // Reads every embedded "migrations/Vxxx__name.sql", sorted by name.
    private static IEnumerable<(string Version, string Sql)> LoadScripts()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var names = assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            // "migrations/V001__init.sql" -> "V001__init"
            yield return (Path.GetFileNameWithoutExtension(name[ResourcePrefix.Length..]), reader.ReadToEnd());
        }
    }
}
