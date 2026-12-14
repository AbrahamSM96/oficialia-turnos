namespace Oficialia.Api.Infrastructure;

// Who is making the current request, read from the JWT token's claims.
// An interface so tests or background jobs could provide another implementation.
public interface ICurrentUser
{
    // null when the request is anonymous (e.g. the login request itself).
    int? Id { get; }
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    // "sub" (subject) is the claim where TokenService stores the user id.
    public int? Id =>
        int.TryParse(accessor.HttpContext?.User.FindFirst(Claims.UserId)?.Value, out var id) ? id : null;
}

// Names of the claims (fields) inside our JWT tokens, in one place.
public static class Claims
{
    public const string UserId = "sub";
    public const string Username = "unique_name";
    public const string FullName = "name";
    public const string Role = "role";
    public const string MustChangePassword = "must_change_password";
}
