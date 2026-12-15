using CommunityToolkit.Mvvm.ComponentModel;
using Oficialia.Shared.Auth;

namespace Oficialia.Desktop.Core.Services;

// Who is logged in and their token. Singleton: one per running app, shared by the
// API client (adds the token to requests) and the ViewModels (show the user's name,
// hide admin menus).
//
// ObservableObject = notifies the screen when a property changes (Observer pattern):
// e.g. the user name in the sidebar updates by itself after login.
public sealed partial class SessionContext : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoggedIn), nameof(IsAdmin), nameof(RoleDisplayName))]
    private CurrentUserDto? _user;

    public string? Token { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public bool IsLoggedIn => User is not null;

    public bool IsAdmin => User?.Role == Roles.Admin;

    public string RoleDisplayName => User?.Role == Roles.Admin ? UiText.RoleAdmin : UiText.RoleCapturista;

    public void Start(LoginResponse login)
    {
        Token = login.AccessToken;
        ExpiresAt = login.ExpiresAt;
        User = login.User;
    }

    public void Clear()
    {
        Token = null;
        ExpiresAt = default;
        User = null;
    }
}
