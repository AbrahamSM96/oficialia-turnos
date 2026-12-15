// Entry point of the HTTP API. Runs top to bottom when the process starts.
//
// Modes (first argument):
//   (none)        start the web server (applies pending migrations first)
//   migrate       apply pending database migrations and exit
//   create-admin  create the first admin user and exit:
//                   OFICIALIA_ADMIN_PASSWORD=<temporary> dotnet run -- create-admin --username admin --full-name "Nombre"
//                 (password from an environment variable so it is not kept in the shell history)

using System.Reflection;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Hosting.WindowsServices;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Oficialia.Api.Features.Auth;
using Oficialia.Api.Features.Catalogs;
using Oficialia.Api.Features.Dashboard;
using Oficialia.Api.Features.Documents;
using Oficialia.Api.Features.Files;
using Oficialia.Api.Features.Users;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Auth;

// On the server the API runs as the Windows service "OficialiaApi" (see deploy/). Windows
// starts services in C:\Windows\System32, so the folder with appsettings*.json must be given
// HERE: the content root cannot be changed after the builder exists (doing it later stops
// the service at start). Outside a service (dotnet run, tests) nothing changes.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null,
});
builder.Services.AddWindowsService(options => options.ServiceName = "OficialiaApi");

// ---------------------------------------------------------------------------
// 1. Services (Dependency Injection). "Register" = tell ASP.NET Core how to create
//    each class; endpoints then just ask for them as parameters.
//    Lifetimes: Singleton = one for the whole process; Scoped = one per request.
// ---------------------------------------------------------------------------

// Dapper: map snake_case columns (full_name) to PascalCase properties (FullName).
DefaultTypeMap.MatchNamesWithUnderscores = true;

// Singleton: one connection pool shared by every request.
var connectionString = builder.Configuration.GetConnectionString("Oficialia")
    ?? throw new InvalidOperationException("Missing connection string 'ConnectionStrings:Oficialia'.");
builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<OfficeClock>();
builder.Services.AddSingleton<MigrationRunner>();

// Scanned PDFs: folder from "Files:RootPath" (the share on the server).
var files = builder.Configuration.GetSection("Files").Get<FileStorageOptions>() ?? new FileStorageOptions();
if (files.RootPath.Length > 0 && !Path.IsPathRooted(files.RootPath))
{
    // A relative path (development) is relative to the project folder, not to
    // wherever the command was started from.
    files.RootPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, files.RootPath));
}

builder.Services.AddSingleton(files);
builder.Services.AddSingleton<IFileStorage, FileSystemStorage>();

// Scoped: one database session per request, shared by repositories and the audit log.
builder.Services.AddScoped<DbSession>();
builder.Services.AddScoped<AuditWriter>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

// Repositories wrapped in their auditing decorators: whoever asks for
// IUserRepository gets AuditingUserRepository(UserRepository).
builder.Services.AddScoped<UserRepository>();
builder.Services.AddScoped<IUserRepository>(sp =>
    new AuditingUserRepository(sp.GetRequiredService<UserRepository>(), sp.GetRequiredService<AuditWriter>()));
builder.Services.AddScoped<CatalogRepository>();
builder.Services.AddScoped<ICatalogRepository>(sp =>
    new AuditingCatalogRepository(sp.GetRequiredService<CatalogRepository>(), sp.GetRequiredService<AuditWriter>()));
builder.Services.AddScoped<DocumentRepository>();
builder.Services.AddScoped<IDocumentRepository>(sp =>
    new AuditingDocumentRepository(sp.GetRequiredService<DocumentRepository>(), sp.GetRequiredService<AuditWriter>()));

// Strategy for numbering documents (turn number + folio).
builder.Services.AddScoped<IFolioGenerator, SequentialFolioGenerator>();

// Passwords: PBKDF2 hashing from ASP.NET Core Identity.
builder.Services.AddSingleton<IPasswordHasher<UserRecord>, PasswordHasher<UserRecord>>();

// Authentication: every request (except login) must carry a valid JWT token.
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddAuthentication().AddJwtBearer(options =>
{
    options.MapInboundClaims = false; // keep our short claim names ("sub", "role")
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = jwt.SecurityKey(),
        NameClaimType = Claims.Username,
        RoleClaimType = Claims.Role,
        ClockSkew = TimeSpan.FromMinutes(1),
    };
});

// Authorization policies (see Infrastructure/Policies.cs).
var loggedInWithValidPassword = new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .RequireAssertion(ctx => !ctx.User.HasClaim(Claims.MustChangePassword, "true"))
    .Build();
builder.Services.AddAuthorizationBuilder()
    .SetDefaultPolicy(loggedInWithValidPassword)
    .AddPolicy(Policies.Admin, p => p.Combine(loggedInWithValidPassword).RequireRole(Roles.Admin))
    .AddPolicy(Policies.PasswordChange, p => p.RequireAuthenticatedUser());

// Rate limit on login: N attempts per minute per client IP.
var loginPerMinute = builder.Configuration.GetValue("RateLimit:LoginPerMinute", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimits.Login, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = loginPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

// Errors as standard JSON "problem details"; PostgreSQL constraint errors -> 409.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

// API description at /openapi/v1.json (development only).
builder.Services.AddOpenApi();

var app = builder.Build();

// ---------------------------------------------------------------------------
// 2. Command modes: run once and exit, without starting the web server.
// ---------------------------------------------------------------------------
if (args.Length > 0 && args[0] == "migrate")
{
    var applied = await app.Services.GetRequiredService<MigrationRunner>().RunAsync(CancellationToken.None);
    Console.WriteLine(applied.Count == 0 ? "Database already up to date." : $"Applied: {string.Join(", ", applied)}");
    return;
}

if (args.Length > 0 && args[0] == "create-admin")
{
    await app.Services.GetRequiredService<MigrationRunner>().RunAsync(CancellationToken.None);
    await CreateAdminCommand.RunAsync(app.Services, args);
    return;
}

// ---------------------------------------------------------------------------
// 3. Web server: apply pending migrations, then configure the HTTP pipeline.
//    Order matters: each middleware runs for every request, top to bottom.
// ---------------------------------------------------------------------------
if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    await app.Services.GetRequiredService<MigrationRunner>().RunAsync(CancellationToken.None);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Health check: lets the desktop client (and monitoring) see the API is up, and tells IT
// which version is installed after an update (deploy/update-api.ps1 checks it).
var apiVersion = typeof(Program).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev";
app.MapGet("/health", () => Results.Ok(new { status = "ok", version = apiVersion })).AllowAnonymous();

app.MapAuthEndpoints();
app.MapUserEndpoints();
app.MapCatalogEndpoints();
app.MapDocumentEndpoints();
app.MapSenderEndpoints();
app.MapDashboardEndpoints();

app.Run();

// Makes the auto-generated Program class visible to the test project
// (WebApplicationFactory<Program> starts the whole API in memory for tests).
public partial class Program;
