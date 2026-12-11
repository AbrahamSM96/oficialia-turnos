// Entry point of the HTTP API. ASP.NET Core runs this file top to bottom when the server starts
// ("top-level statements": no Main method or class needed).

// 1. The builder collects configuration (appsettings.json, environment variables) and lets us
//    register services (database access, authentication...) before the app is created.
var builder = WebApplication.CreateBuilder(args);

// 2. Build the app from everything registered above. From here on we configure the HTTP pipeline.
var app = builder.Build();

// 3. Endpoints: map a URL + HTTP verb to code. GET /health lets us (and the desktop client)
//    check that the API is up. Real endpoints (login, documents, catalogs) arrive in phase 3.
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// 4. Start listening for HTTP requests. This call blocks until the process is stopped.
app.Run();
