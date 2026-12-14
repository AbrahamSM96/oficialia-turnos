using Dapper;
using Npgsql;

namespace Oficialia.Api.Tests.Database;

// Verifies the rules written in db/migrations: seed data, turn/folio generation,
// uniqueness constraints and triggers. Each test follows Arrange / Act / Assert.
[Collection(DatabaseCollection.Name)]
public sealed class SchemaTests(PostgresFixture db)
{
    // PostgreSQL error code for "unique constraint violated".
    private const string UniqueViolation = "23505";

    // PostgreSQL error code for "check constraint violated".
    private const string CheckViolation = "23514";

    // [Theory] + [InlineData] = the same test runs once per data line.
    [Theory]
    [InlineData("region", 9)]
    [InlineData("municipality", 84)]
    [InlineData("sector", 24)]          // 25 legacy rows minus the "." placeholder
    [InlineData("request_type", 30)]
    [InlineData("program", 9)]
    [InlineData("priority", 3)]
    [InlineData("recipient", 2)]
    [InlineData("role", 2)]
    [InlineData("reception_channel", 0)] // lost catalogs start empty
    [InlineData("reception_type", 0)]
    [InlineData("request_kind", 0)]
    public async Task Seed_loads_expected_catalog_rows(string table, int expected)
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            // Table names cannot be SQL parameters; safe here because they come from the
            // attribute list above, never from user input.
            var count = await conn.ExecuteScalarAsync<int>($"SELECT count(*) FROM {table}", transaction: tx);

            Assert.Equal(expected, count);
        }
    }

    [Fact]
    public async Task Seed_keeps_legacy_ids_so_the_migrator_can_map_them()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            // Legacy Principal stored Sector = "25" and Área = "40" as text ids.
            var sector = await conn.ExecuteScalarAsync<string>("SELECT name FROM sector WHERE id = 25", transaction: tx);
            var requestType = await conn.ExecuteScalarAsync<string>("SELECT name FROM request_type WHERE id = 40", transaction: tx);
            var placeholder = await conn.ExecuteScalarAsync<int>("SELECT count(*) FROM sector WHERE id = 14", transaction: tx);

            Assert.Equal("QUEJA CIUDADANA", sector); // typo "CUIDADANA" fixed
            Assert.Equal("OTRO", requestType);
            Assert.Equal(0, placeholder);            // "." was not seeded
        }
    }

    [Fact]
    public async Task New_catalog_row_gets_id_after_the_seeded_ones()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            // If setval in V002 were missing, this would try id 1 and fail.
            var id = await conn.ExecuteScalarAsync<int>(
                "INSERT INTO sector (name) VALUES ('SECTOR DE PRUEBA') RETURNING id", transaction: tx);

            Assert.True(id > 25);
        }
    }

    [Fact]
    public async Task Catalog_names_are_unique_ignoring_case()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            // "SALUD" is already seeded.
            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                conn.ExecuteAsync("INSERT INTO sector (name) VALUES ('salud')", transaction: tx));

            Assert.Equal(UniqueViolation, error.SqlState);
        }
    }

    [Fact]
    public async Task Folio_is_the_turn_number_plus_the_year()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            var folio = await conn.ExecuteScalarAsync<string>(
                "INSERT INTO document (year, turn_number) VALUES (2027, 37) RETURNING folio", transaction: tx);

            Assert.Equal("0037-2027", folio);
        }
    }

    [Fact]
    public async Task Turn_and_folio_cannot_repeat_in_the_same_year()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            await conn.ExecuteAsync("INSERT INTO document (year, turn_number) VALUES (2027, 1)", transaction: tx);

            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                conn.ExecuteAsync("INSERT INTO document (year, turn_number) VALUES (2027, 1)", transaction: tx));

            Assert.Equal(UniqueViolation, error.SqlState);
        }
    }

    [Fact]
    public async Task Same_turn_number_is_allowed_in_different_years()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            var inserted = await conn.ExecuteAsync(
                "INSERT INTO document (year, turn_number) VALUES (2026, 1), (2027, 1)", transaction: tx);

            Assert.Equal(2, inserted);
        }
    }

    [Fact]
    public async Task Legacy_rows_without_turn_are_allowed_and_can_be_flagged()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            // Legacy rows that cannot be numbered (e.g. a repeated Turno) get turn_number = NULL.
            await conn.ExecuteAsync(
                """
                INSERT INTO document (year, turn_number, legacy_folio, needs_review, review_note)
                VALUES (2026, NULL, '0011-2026O', true, 'Duplicate folio'),
                       (2026, NULL, NULL,         true, 'Empty folio')
                """,
                transaction: tx);

            var flagged = await conn.ExecuteScalarAsync<int>(
                "SELECT count(*) FROM document WHERE needs_review AND folio IS NULL", transaction: tx);

            Assert.Equal(2, flagged);
        }
    }

    [Fact]
    public async Task Turn_counter_returns_consecutive_numbers_per_year()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            // The exact statement the API will use to get the next turn number.
            const string next = """
                INSERT INTO turn_counter (year, last_value) VALUES (@year, 1)
                ON CONFLICT (year) DO UPDATE SET last_value = turn_counter.last_value + 1
                RETURNING last_value
                """;

            var first = await conn.ExecuteScalarAsync<int>(next, new { year = (short)2027 }, tx);
            var second = await conn.ExecuteScalarAsync<int>(next, new { year = (short)2027 }, tx);
            var otherYear = await conn.ExecuteScalarAsync<int>(next, new { year = (short)2028 }, tx);

            Assert.Equal(1, first);
            Assert.Equal(2, second);
            Assert.Equal(1, otherYear); // every year starts again at 1
        }
    }

    [Fact]
    public async Task Document_status_only_accepts_known_values()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                conn.ExecuteAsync("INSERT INTO document (year, status) VALUES (2027, 'lost')", transaction: tx));

            Assert.Equal(CheckViolation, error.SqlState);
        }
    }

    [Fact]
    public async Task Updated_at_is_refreshed_on_update()
    {
        var (conn, tx) = await db.OpenTransactionAsync();
        await using (conn)
        await using (tx)
        {
            // Start with timestamps in the past; now() inside one transaction is fixed,
            // so this is how we can see the trigger move updated_at forward.
            var id = await conn.ExecuteScalarAsync<long>(
                """
                INSERT INTO document (year, created_at, updated_at)
                VALUES (2027, '2020-01-01', '2020-01-01') RETURNING id
                """,
                transaction: tx);

            var changed = await conn.ExecuteScalarAsync<bool>(
                "UPDATE document SET summary = 'x' WHERE id = @id RETURNING updated_at > created_at",
                new { id }, tx);

            Assert.True(changed);
        }
    }
}
