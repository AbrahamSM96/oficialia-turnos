using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Oficialia.Api.Features.Users;
using Oficialia.Shared.Auth;

namespace Oficialia.Api.Features.Auth;

// Settings from the "Jwt" section of appsettings.json. On the server the signing key
// comes from an environment variable (Jwt__SigningKey), never from a committed file.
public sealed class JwtOptions
{
    public string Issuer { get; set; } = "oficialia-api";
    public string Audience { get; set; } = "oficialia-desktop";
    public string SigningKey { get; set; } = "";

    // A workday: users log in once in the morning.
    public int LifetimeHours { get; set; } = 10;

    // HS256 needs a key of at least 256 bits (32 bytes).
    public SymmetricSecurityKey SecurityKey()
    {
        var bytes = Encoding.UTF8.GetBytes(SigningKey);
        if (bytes.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 characters. Set it with the Jwt__SigningKey environment variable.");
        }

        return new SymmetricSecurityKey(bytes);
    }
}

// Creates the signed token returned by the login endpoint. A JWT is a small signed
// text containing the user's id, name and role; the API trusts it on later requests
// because only the API knows the signing key (no database lookup per request).
public sealed class TokenService(JwtOptions options, TimeProvider clock)
{
    public LoginResponse Create(UserRecord user)
    {
        var now = clock.GetUtcNow();
        var expires = now.AddHours(options.LifetimeHours);

        var claims = new Dictionary<string, object>
        {
            [Infrastructure.Claims.UserId] = user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [Infrastructure.Claims.Username] = user.Username,
            [Infrastructure.Claims.FullName] = user.FullName,
            [Infrastructure.Claims.Role] = user.Role,
        };
        if (user.MustChangePassword)
        {
            // While present, the default authorization policy blocks everything except
            // /api/auth/me and /api/auth/change-password.
            claims[Infrastructure.Claims.MustChangePassword] = "true";
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(options.SecurityKey(), SecurityAlgorithms.HmacSha256),
        });

        return new LoginResponse { AccessToken = token, ExpiresAt = expires, User = user.ToCurrentUser() };
    }
}
