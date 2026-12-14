namespace Oficialia.Api.Infrastructure;

// Names of the authorization policies configured in Program.cs.
//   (default)       logged in AND not forced to change the password
//   Admin           default + role "admin"
//   PasswordChange  only logged in (used by /me and /change-password)
public static class Policies
{
    public const string Admin = "Admin";
    public const string PasswordChange = "PasswordChange";
}

// Names of the rate-limiting policies configured in Program.cs.
public static class RateLimits
{
    public const string Login = "login";
}
