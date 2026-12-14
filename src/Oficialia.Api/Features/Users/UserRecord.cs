using Oficialia.Shared.Auth;
using Oficialia.Shared.Users;

namespace Oficialia.Api.Features.Users;

// A row of app_user as the API sees it internally (includes the password hash).
// Never returned to clients directly: ToDto()/ToCurrentUser() drop the hash.
public sealed class UserRecord
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "";
    public bool IsActive { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime? LastLoginAt { get; set; }   // UTC

    public UserDto ToDto() => new()
    {
        Id = Id,
        Username = Username,
        FullName = FullName,
        Role = Role,
        IsActive = IsActive,
        MustChangePassword = MustChangePassword,
        LastLoginAt = LastLoginAt is null ? null : new DateTimeOffset(DateTime.SpecifyKind(LastLoginAt.Value, DateTimeKind.Utc)),
    };

    public CurrentUserDto ToCurrentUser() => new()
    {
        Id = Id,
        Username = Username,
        FullName = FullName,
        Role = Role,
        MustChangePassword = MustChangePassword,
    };
}
