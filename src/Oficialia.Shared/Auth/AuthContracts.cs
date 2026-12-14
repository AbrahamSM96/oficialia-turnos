using System;

namespace Oficialia.Shared.Auth
{
    // DTOs ("data transfer objects") = the JSON shapes the API and the desktop client
    // exchange. They live in Shared so both sides compile against the same definition.
    // Plain classes with { get; set; } (not records) because this library also targets
    // .NET Framework 4.8 for the WPF client.

    // The two roles (user decision). "code" values stored in the role table.
    public static class Roles
    {
        public const string Admin = "admin";
        public const string Capturista = "capturista";
    }

    // POST /api/auth/login
    public sealed class LoginRequest
    {
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
    }

    // Answer to a successful login. The client sends AccessToken in every request
    // ("Authorization: Bearer <token>") until ExpiresAt.
    public sealed class LoginResponse
    {
        public string AccessToken { get; set; } = "";
        public DateTimeOffset ExpiresAt { get; set; }
        public CurrentUserDto User { get; set; } = new CurrentUserDto();
    }

    // Who is logged in. When MustChangePassword is true the client must show the
    // change-password screen: every other endpoint answers 403 until it is changed.
    public sealed class CurrentUserDto
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
        public bool MustChangePassword { get; set; }
    }

    // POST /api/auth/change-password
    public sealed class ChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = "";
        public string NewPassword { get; set; } = "";
    }
}
