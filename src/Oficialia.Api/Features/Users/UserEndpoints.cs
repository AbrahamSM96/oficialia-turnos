using Microsoft.AspNetCore.Identity;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Users;
using Oficialia.Shared.Validation;

namespace Oficialia.Api.Features.Users;

// /api/users/... : user administration, admin role only.
public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/users").WithTags("Users").RequireAuthorization(Policies.Admin);

        group.MapGet("/", async (IUserRepository users, CancellationToken ct) =>
            Results.Ok((await users.ListAsync(ct)).Select(u => u.ToDto())));

        group.MapPost("/", CreateAsync);
        group.MapPut("/{id:int}", UpdateAsync);
        group.MapPost("/{id:int}/reset-password", ResetPasswordAsync);
    }

    private static async Task<IResult> CreateAsync(
        CreateUserRequest request, IUserRepository users, IPasswordHasher<UserRecord> hasher,
        DbSession session, CancellationToken ct)
    {
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        // A duplicated username raises a unique violation -> 409 (DatabaseExceptionHandler).
        var hash = hasher.HashPassword(new UserRecord(), request.TemporaryPassword);
        var created = await users.CreateAsync(request.Username, request.FullName, request.Role, hash, ct);
        await session.CommitAsync(ct);
        return Results.Created($"/api/users/{created.Id}", created.ToDto());
    }

    private static async Task<IResult> UpdateAsync(
        int id, UpdateUserRequest request, IUserRepository users, ICurrentUser current,
        DbSession session, CancellationToken ct)
    {
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        // An admin must not lock themselves out (deactivate or demote their own account).
        if (id == current.Id && (!request.IsActive || request.Role != Roles.Admin))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.IsActive)] = ["No puedes desactivar ni quitar el rol de administrador a tu propio usuario."],
            });
        }

        var updated = await users.UpdateAsync(id, request, ct);
        if (updated is null)
        {
            return Results.NotFound();
        }

        await session.CommitAsync(ct);
        return Results.Ok(updated.ToDto());
    }

    private static async Task<IResult> ResetPasswordAsync(
        int id, ResetPasswordRequest request, IUserRepository users, IPasswordHasher<UserRecord> hasher,
        DbSession session, CancellationToken ct)
    {
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var user = await users.GetAsync(id, ct);
        if (user is null)
        {
            return Results.NotFound();
        }

        // The user must choose a new password at next login.
        await users.SetPasswordAsync(id, hasher.HashPassword(user, request.TemporaryPassword), mustChange: true, ct);
        await session.CommitAsync(ct);
        return Results.NoContent();
    }
}
