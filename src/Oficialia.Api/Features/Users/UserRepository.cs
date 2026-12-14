using Dapper;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Users;

namespace Oficialia.Api.Features.Users;

// Data access for app_user. The interface is what endpoints depend on; Program.cs
// decides which implementation they get (the auditing decorator wrapping this one).
public interface IUserRepository
{
    Task<UserRecord?> FindByUsernameAsync(string username, CancellationToken ct);
    Task<UserRecord?> GetAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<UserRecord>> ListAsync(CancellationToken ct);
    Task<UserRecord> CreateAsync(string username, string fullName, string role, string passwordHash, CancellationToken ct);
    Task<UserRecord?> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct);
    Task SetPasswordAsync(int id, string passwordHash, bool mustChange, CancellationToken ct);
    Task RecordLoginAsync(int id, CancellationToken ct);
}

public sealed class UserRepository(DbSession session) : IUserRepository
{
    // Shared SELECT: joins role to return its code ("admin"/"capturista") as Role.
    // Column aliases are not needed for snake_case -> PascalCase because Program.cs sets
    // Dapper's MatchNamesWithUnderscores (password_hash -> PasswordHash).
    private const string Select =
        """
        SELECT u.id, u.username, u.full_name, u.password_hash, r.code AS role,
               u.is_active, u.must_change_password, u.last_login_at
        FROM app_user u JOIN role r ON r.id = u.role_id
        """;

    public async Task<UserRecord?> FindByUsernameAsync(string username, CancellationToken ct)
    {
        var conn = await session.ConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<UserRecord>(
            new CommandDefinition($"{Select} WHERE lower(u.username) = lower(@username)", new { username }, session.Transaction, cancellationToken: ct));
    }

    public async Task<UserRecord?> GetAsync(int id, CancellationToken ct)
    {
        var conn = await session.ConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<UserRecord>(
            new CommandDefinition($"{Select} WHERE u.id = @id", new { id }, session.Transaction, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<UserRecord>> ListAsync(CancellationToken ct)
    {
        var conn = await session.ConnectionAsync(ct);
        var users = await conn.QueryAsync<UserRecord>(
            new CommandDefinition($"{Select} ORDER BY u.full_name", transaction: session.Transaction, cancellationToken: ct));
        return users.AsList();
    }

    public async Task<UserRecord> CreateAsync(string username, string fullName, string role, string passwordHash, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        var id = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT INTO app_user (username, full_name, password_hash, role_id, must_change_password)
            VALUES (@username, @fullName, @passwordHash, (SELECT id FROM role WHERE code = @role), true)
            RETURNING id
            """,
            new { username = username.Trim(), fullName = fullName.Trim(), passwordHash, role },
            session.Transaction, cancellationToken: ct));
        return (await GetAsync(id, ct))!;
    }

    public async Task<UserRecord?> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        var rows = await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE app_user
            SET full_name = @FullName, is_active = @IsActive, role_id = (SELECT id FROM role WHERE code = @Role)
            WHERE id = @id
            """,
            new { id, FullName = request.FullName.Trim(), request.IsActive, request.Role },
            session.Transaction, cancellationToken: ct));
        return rows == 0 ? null : await GetAsync(id, ct);
    }

    public async Task SetPasswordAsync(int id, string passwordHash, bool mustChange, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE app_user SET password_hash = @passwordHash, must_change_password = @mustChange WHERE id = @id",
            new { id, passwordHash, mustChange }, session.Transaction, cancellationToken: ct));
    }

    public async Task RecordLoginAsync(int id, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE app_user SET last_login_at = now() WHERE id = @id", new { id }, session.Transaction, cancellationToken: ct));
    }
}
