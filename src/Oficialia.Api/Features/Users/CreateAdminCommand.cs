using Microsoft.AspNetCore.Identity;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Users;
using Oficialia.Shared.Validation;

namespace Oficialia.Api.Features.Users;

// "create-admin" command: creates the FIRST admin on a fresh server, since no user
// exists yet to do it from the app. The password is temporary (must be changed on
// first login) and is read from the OFICIALIA_ADMIN_PASSWORD environment variable.
public static class CreateAdminCommand
{
    public static async Task RunAsync(IServiceProvider services, string[] args)
    {
        string? Arg(string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        var request = new CreateUserRequest
        {
            Username = Arg("--username") ?? "",
            FullName = Arg("--full-name") ?? "",
            Role = Roles.Admin,
            TemporaryPassword = Environment.GetEnvironmentVariable("OFICIALIA_ADMIN_PASSWORD") ?? "",
        };

        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            Console.Error.WriteLine("Usage: OFICIALIA_ADMIN_PASSWORD=<min 8 chars> create-admin --username <user> --full-name \"<name>\"");
            foreach (var (field, messages) in errors)
            {
                Console.Error.WriteLine($"  {field}: {string.Join(" ", messages)}");
            }

            Environment.ExitCode = 1;
            return;
        }

        // A scope = what one HTTP request would get (its own DbSession, etc.).
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var session = scope.ServiceProvider.GetRequiredService<DbSession>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<UserRecord>>();

        if (await users.FindByUsernameAsync(request.Username, CancellationToken.None) is not null)
        {
            Console.Error.WriteLine($"User '{request.Username}' already exists.");
            Environment.ExitCode = 1;
            return;
        }

        var hash = hasher.HashPassword(new UserRecord(), request.TemporaryPassword);
        var user = await users.CreateAsync(request.Username, request.FullName, Roles.Admin, hash, CancellationToken.None);
        await session.CommitAsync(CancellationToken.None);
        Console.WriteLine($"Admin '{user.Username}' created (id {user.Id}). The password must be changed at first login.");
    }
}
