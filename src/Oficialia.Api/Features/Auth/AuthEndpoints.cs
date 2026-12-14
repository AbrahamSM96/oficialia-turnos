using Microsoft.AspNetCore.Identity;
using Oficialia.Api.Features.Users;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Validation;

namespace Oficialia.Api.Features.Auth;

// /api/auth/... : login, who am I, change my password.
// Minimal APIs: each MapPost/MapGet links a URL to a function. The parameters of that
// function are filled by ASP.NET Core: the JSON body, services from DI, the
// CancellationToken (cancelled if the client disconnects).
public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimits.Login); // slows down password guessing

        // These two must work while must_change_password is set, so they use the
        // PasswordChange policy instead of the default one.
        group.MapGet("/me", MeAsync).RequireAuthorization(Policies.PasswordChange);
        group.MapPost("/change-password", ChangePasswordAsync).RequireAuthorization(Policies.PasswordChange);
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request, IUserRepository users, IPasswordHasher<UserRecord> hasher,
        TokenService tokens, AuditWriter audit, DbSession session, CancellationToken ct)
    {
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var user = await users.FindByUsernameAsync(request.Username.Trim(), ct);
        var valid = user is { IsActive: true }
            && hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) != PasswordVerificationResult.Failed;

        if (!valid)
        {
            // Same answer for "unknown user", "wrong password" and "inactive user", so an
            // attacker cannot learn which usernames exist.
            await audit.WriteAsync(AuditWriter.LoginFailed, "app_user", user?.Id, null, new { username = request.Username }, ct, user?.Id);
            await session.CommitAsync(ct);
            return Results.Problem(title: "Usuario o contraseña incorrectos.", statusCode: StatusCodes.Status401Unauthorized);
        }

        await users.RecordLoginAsync(user!.Id, ct);
        await audit.WriteAsync(AuditWriter.Login, "app_user", user.Id, null, null, ct, user.Id);
        await session.CommitAsync(ct);
        return Results.Ok(tokens.Create(user));
    }

    private static async Task<IResult> MeAsync(ICurrentUser current, IUserRepository users, CancellationToken ct)
    {
        var user = await users.GetAsync(current.Id!.Value, ct);
        return user is null ? Results.NotFound() : Results.Ok(user.ToCurrentUser());
    }

    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordRequest request, ICurrentUser current, IUserRepository users,
        IPasswordHasher<UserRecord> hasher, TokenService tokens, DbSession session, CancellationToken ct)
    {
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var user = await users.GetAsync(current.Id!.Value, ct);
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.CurrentPassword)] = ["La contraseña actual no es correcta."],
            });
        }

        await users.SetPasswordAsync(user.Id, hasher.HashPassword(user, request.NewPassword), mustChange: false, ct);
        await session.CommitAsync(ct);

        // New token without the must_change_password claim, so the client can continue.
        user.MustChangePassword = false;
        return Results.Ok(tokens.Create(user));
    }
}
