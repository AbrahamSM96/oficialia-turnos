using Npgsql;
using Testcontainers.PostgreSql;

namespace Oficialia.Api.Tests.Database;

// A "fixture" is setup shared by many tests. This one starts ONE PostgreSQL 17
// container in Docker, applies every migration from db/migrations, and stops the
// container when all database tests have finished. Starting it once (instead of per
// test) keeps the test run fast.
//
// IAsyncLifetime = xUnit calls InitializeAsync before the first test and
// DisposeAsync after the last one.
public sealed class PostgresFixture : IAsyncLifetime
{
    // Same image as docker-compose.yml and production, so tests match reality.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // Apply V001, V002, ... in name order, exactly like db/reset-dev.sh does.
        var migrations = Directory.GetFiles(FindMigrationsDirectory(), "V*.sql").Order(StringComparer.Ordinal);
        foreach (var file in migrations)
        {
            // Runs the file with psql inside the container (psql understands BEGIN/COMMIT
            // and $$ function bodies, so the file runs unchanged).
            var result = await _container.ExecScriptAsync(await File.ReadAllTextAsync(file));
            if (result.ExitCode != 0 || result.Stderr.Contains("ERROR", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Migration {Path.GetFileName(file)} failed:\n{result.Stderr}");
            }
        }
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    // Opens a connection with a transaction already started. Tests do their inserts
    // inside it and it is rolled back on dispose, so every test starts from the clean
    // seeded database and tests cannot affect each other.
    public async Task<(NpgsqlConnection Connection, NpgsqlTransaction Transaction)> OpenTransactionAsync()
    {
        var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var transaction = await connection.BeginTransactionAsync();
        return (connection, transaction);
    }

    // Tests run from tests/Oficialia.Api.Tests/bin/Debug/net10.0, so walk up the
    // folders until we find the repo root (the one containing Oficialia.sln).
    private static string FindMigrationsDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Oficialia.sln")))
        {
            dir = dir.Parent;
        }

        return dir is null
            ? throw new DirectoryNotFoundException("Repo root (Oficialia.sln) not found.")
            : Path.Combine(dir.FullName, "db", "migrations");
    }
}

// Lets several test classes share the same fixture (one container for all of them).
// Any class marked [Collection(DatabaseCollection.Name)] receives the PostgresFixture.
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Database";
}
