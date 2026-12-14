using Dapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Oficialia.Api.Features.Users;
using Oficialia.Api.Infrastructure;
using Testcontainers.PostgreSql;

namespace Oficialia.Api.Tests.Database;

// A "fixture" is setup shared by many tests. This one starts ONE PostgreSQL 17
// container in Docker, applies the migrations with the API's own MigrationRunner
// (so the runner is tested too), and stops the container when all database tests
// have finished.
//
// IAsyncLifetime = xUnit calls InitializeAsync before the first test and
// DisposeAsync after the last one.
public sealed class PostgresFixture : IAsyncLifetime
{
    // Same image as docker-compose.yml and production, so tests match reality.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public string ConnectionString => _container.GetConnectionString();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        DataSource = NpgsqlDataSource.Create(ConnectionString);
        await NewMigrationRunner().RunAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await _container.DisposeAsync();
    }

    public MigrationRunner NewMigrationRunner() => new(DataSource, NullLogger<MigrationRunner>.Instance);

    // Opens a connection with a transaction already started. Tests do their inserts
    // inside it and it is rolled back on dispose, so every test starts from the clean
    // seeded database and tests cannot affect each other.
    public async Task<(NpgsqlConnection Connection, NpgsqlTransaction Transaction)> OpenTransactionAsync()
    {
        var connection = await DataSource.OpenConnectionAsync();
        var transaction = await connection.BeginTransactionAsync();
        return (connection, transaction);
    }

    // Inserts a user directly (committed) with a real password hash. Usernames must be
    // unique per test, because the database is shared by all tests of the run.
    public async Task CreateUserAsync(string username, string password, string role, bool mustChangePassword = false)
    {
        var hash = new PasswordHasher<UserRecord>().HashPassword(new UserRecord(), password);
        await using var connection = await DataSource.OpenConnectionAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO app_user (username, full_name, password_hash, role_id, must_change_password)
            VALUES (@username, 'Usuario de prueba', @hash, (SELECT id FROM role WHERE code = @role), @mustChangePassword)
            """,
            new { username, hash, role, mustChangePassword });
    }
}

// Lets several test classes share the same fixture (one container for all of them).
// Any class marked [Collection(DatabaseCollection.Name)] receives the PostgresFixture.
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Database";
}
