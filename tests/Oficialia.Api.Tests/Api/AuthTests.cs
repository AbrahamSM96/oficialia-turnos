using System.Net;
using System.Net.Http.Json;
using Dapper;
using Oficialia.Api.Tests.Database;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Users;

namespace Oficialia.Api.Tests.Api;

[Collection(DatabaseCollection.Name)]
public sealed class AuthTests(PostgresFixture db) : ApiTestBase(db)
{
    [Fact]
    public async Task Login_with_valid_credentials_returns_token_and_user()
    {
        var username = Unique("ana");
        await Db.CreateUserAsync(username, "Secreta123", Roles.Capturista);

        var login = await LoginAsync(username, "Secreta123");

        Assert.False(string.IsNullOrEmpty(login.AccessToken));
        Assert.Equal(username, login.User.Username);
        Assert.Equal(Roles.Capturista, login.User.Role);
        Assert.True(login.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Wrong_password_returns_401_and_is_audited()
    {
        var username = Unique("bad");
        await Db.CreateUserAsync(username, "Secreta123", Roles.Capturista);

        using var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = username, Password = "otra-cosa" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await using var conn = await Db.DataSource.OpenConnectionAsync();
        var failures = await conn.ExecuteScalarAsync<int>(
            "SELECT count(*) FROM audit_log WHERE action = 'login_failed' AND after->>'username' = @username", new { username });
        Assert.Equal(1, failures);
    }

    [Fact]
    public async Task Health_answers_without_login_and_reports_the_version()
    {
        using var client = Factory.CreateClient();

        var health = await client.GetFromJsonAsync<Dictionary<string, string>>("/health");

        Assert.Equal("ok", health!["status"]);
        Assert.False(string.IsNullOrWhiteSpace(health["version"])); // "0.0.0-dev" locally, "X.Y.Z" in releases
    }

    [Fact]
    public async Task Requests_without_token_are_rejected()
    {
        using var client = Factory.CreateClient();

        var response = await client.GetAsync("/api/catalogs");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task User_who_must_change_password_is_blocked_until_changing_it()
    {
        var username = Unique("new");
        await Db.CreateUserAsync(username, "Temporal123", Roles.Capturista, mustChangePassword: true);
        var login = await LoginAsync(username, "Temporal123");
        Assert.True(login.User.MustChangePassword);

        using var blocked = ClientWithToken(login.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await blocked.GetAsync("/api/catalogs")).StatusCode);

        var change = await blocked.PostAsJsonAsync("/api/auth/change-password",
            new ChangePasswordRequest { CurrentPassword = "Temporal123", NewPassword = "Definitiva123" });
        change.EnsureSuccessStatusCode();
        var renewed = (await change.Content.ReadFromJsonAsync<LoginResponse>())!;

        using var unblocked = ClientWithToken(renewed.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await unblocked.GetAsync("/api/catalogs")).StatusCode);
        Assert.False(renewed.User.MustChangePassword);
    }

    [Fact]
    public async Task Change_password_with_wrong_current_password_is_rejected()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);

        var response = await client.PostAsJsonAsync("/api/auth/change-password",
            new ChangePasswordRequest { CurrentPassword = "incorrecta", NewPassword = "Definitiva123" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Capturista_cannot_manage_users()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);

        var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Admin_creates_user_who_must_change_password_and_hash_is_not_exposed()
    {
        using var admin = await LoggedInClientAsync(Roles.Admin);
        var username = Unique("luis");

        var response = await admin.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            Username = username,
            FullName = "Luis Prueba",
            Role = Roles.Capturista,
            TemporaryPassword = "Temporal123",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("hash", body, StringComparison.OrdinalIgnoreCase);
        var created = (await response.Content.ReadFromJsonAsync<UserDto>())!;
        Assert.True(created.MustChangePassword);

        // The audit entry exists and does not contain the password hash either.
        await using var conn = await Db.DataSource.OpenConnectionAsync();
        var audit = await conn.ExecuteScalarAsync<string>(
            "SELECT after::text FROM audit_log WHERE entity = 'app_user' AND entity_id = @id AND action = 'insert'", new { id = created.Id });
        Assert.NotNull(audit);
        Assert.DoesNotContain("hash", audit, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Duplicate_username_returns_409()
    {
        using var admin = await LoggedInClientAsync(Roles.Admin);
        var request = new CreateUserRequest { Username = Unique("dup"), FullName = "Dup", Role = Roles.Capturista, TemporaryPassword = "Temporal123" };

        (await admin.PostAsJsonAsync("/api/users", request)).EnsureSuccessStatusCode();
        var second = await admin.PostAsJsonAsync("/api/users", request);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Invalid_user_data_returns_validation_errors()
    {
        using var admin = await LoggedInClientAsync(Roles.Admin);

        var response = await admin.PostAsJsonAsync("/api/users", new CreateUserRequest { Username = "con espacio", Role = "jefe", TemporaryPassword = "corta" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Username", body, StringComparison.Ordinal);
        Assert.Contains("Role", body, StringComparison.Ordinal);
        Assert.Contains("TemporaryPassword", body, StringComparison.Ordinal);
    }
}
