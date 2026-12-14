using System;

namespace Oficialia.Shared.Users
{
    // User administration (admin role only). The password hash never leaves the API.

    public sealed class UserDto
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public bool IsActive { get; set; }
        public bool MustChangePassword { get; set; }
        public DateTimeOffset? LastLoginAt { get; set; }
    }

    // POST /api/users. The admin sets a temporary password; the user must change it
    // on first login.
    public sealed class CreateUserRequest
    {
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public string TemporaryPassword { get; set; } = "";
    }

    // PUT /api/users/{id}
    public sealed class UpdateUserRequest
    {
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public bool IsActive { get; set; }
    }

    // POST /api/users/{id}/reset-password
    public sealed class ResetPasswordRequest
    {
        public string TemporaryPassword { get; set; } = "";
    }
}
