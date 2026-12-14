using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Oficialia.Api.Tests.Database;
using Oficialia.Shared.Auth;

namespace Oficialia.Api.Tests.Api;

// Starts the real API in memory (WebApplicationFactory), connected to the test
// PostgreSQL container. Requests go through the whole pipeline (auth, validation,
// database) without opening a network port.
public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Oficialia", connectionString);
        builder.UseSetting("Jwt:SigningKey", "test-only-signing-key-0123456789abcdef");
        // Many logins happen in a few seconds during the test run.
        builder.UseSetting("RateLimit:LoginPerMinute", "1000");
        // Uploaded test PDFs go to a throwaway temp folder.
        builder.UseSetting("Files:RootPath", StorageRoot);
    }

    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "oficialia-tests", Guid.NewGuid().ToString("N"));
}

// Base class for API tests: one ApiFactory per test class, plus login helpers.
public abstract class ApiTestBase(PostgresFixture db) : IDisposable
{
    protected PostgresFixture Db { get; } = db;

    protected ApiFactory Factory { get; } = new(db.ConnectionString);

    // Unique suffix so usernames/names created by different tests never collide.
    protected static string Unique(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..20];

    // Creates a user, logs in and returns an HttpClient that sends its token.
    protected async Task<HttpClient> LoggedInClientAsync(string role)
    {
        var username = Unique(role);
        await Db.CreateUserAsync(username, "Secreta123", role);
        var login = await LoginAsync(username, "Secreta123");
        return ClientWithToken(login.AccessToken);
    }

    protected async Task<LoginResponse> LoginAsync(string username, string password)
    {
        using var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = username, Password = password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
    }

    protected HttpClient ClientWithToken(string token)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public void Dispose()
    {
        Factory.Dispose();
        GC.SuppressFinalize(this);
    }
}
