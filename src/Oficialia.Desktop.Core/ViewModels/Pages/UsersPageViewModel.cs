using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels.Forms;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Users;
using Oficialia.Shared.Validation;

namespace Oficialia.Desktop.Core.ViewModels.Pages;

public sealed record RoleChoice(string Code, string Name);

// One row of the users table, with texts ready to display.
public sealed class UserRow(UserDto user)
{
    public UserDto User { get; } = user;

    public string FullName => User.FullName;

    public string Username => User.Username;

    public string RoleText => User.Role == Roles.Admin ? UiText.RoleAdmin : UiText.RoleCapturista;

    public string ActiveText => User.IsActive ? UiText.Active : UiText.Inactive;

    public string LastLoginText => User.LastLoginAt is null ? UiText.Never : OfficeTime.FormatDate(User.LastLoginAt);
}

// Usuarios (admin only): who can enter and with which role. Same layout as Catálogos.
// Users are never deleted, only deactivated: the history says who changed what.
// Passwords set here are temporary; each person must choose their own when they enter.
public sealed partial class UsersPageViewModel(IApiClient api, IDialogService dialogs) : PageViewModel
{
    public override string Title => UiText.NavUsers;

    public IReadOnlyList<RoleChoice> RoleChoices { get; } =
    [
        new(Roles.Capturista, UiText.RoleCapturista),
        new(Roles.Admin, UiText.RoleAdmin),
    ];

    [ObservableProperty]
    private IReadOnlyList<UserRow> _users = [];

    // The row being edited; null = a new user.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorTitle), nameof(IsNew), nameof(PasswordLabel))]
    private UserRow? _selectedUser;

    public bool IsNew => SelectedUser is null;

    public string EditorTitle => IsNew ? UiText.NewUser : UiText.EditUser;

    public string PasswordLabel => IsNew ? UiText.TemporaryPassword : UiText.NewTemporaryPassword;

    // ---- editor fields ----

    [ObservableProperty]
    private string _fullName = "";

    [ObservableProperty]
    private string _username = "";

    [ObservableProperty]
    private RoleChoice? _role;

    [ObservableProperty]
    private bool _isActive = true;

    // Required for a new user. For an existing one, text here resets their password.
    [ObservableProperty]
    private string _password = "";

    [ObservableProperty]
    private FieldErrors _errors = FieldErrors.Empty;

    [ObservableProperty]
    private string? _successMessage;

    public override Task LoadAsync()
    {
        New();
        return RunAsync(ReloadAsync);
    }

    private async Task ReloadAsync() => Users = (await api.GetUsersAsync()).ConvertAll(u => new UserRow(u));

    partial void OnSelectedUserChanged(UserRow? value)
    {
        SuccessMessage = null;
        FillEditor();
    }

    private void FillEditor()
    {
        var user = SelectedUser?.User;
        FullName = user?.FullName ?? "";
        Username = user?.Username ?? "";
        Role = RoleChoices.First(r => r.Code == (user?.Role ?? Roles.Capturista));
        IsActive = user?.IsActive ?? true;
        Password = "";
        Errors = FieldErrors.Empty;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void New()
    {
        SelectedUser = null;
        FillEditor();
    }

    [RelayCommand]
    private Task SaveAsync()
    {
        SuccessMessage = null;
        return SelectedUser is null ? CreateAsync() : UpdateAsync(SelectedUser.User.Id);
    }

    private async Task CreateAsync()
    {
        var request = new CreateUserRequest
        {
            FullName = FullName.Trim(), Username = Username.Trim(), Role = Role!.Code, TemporaryPassword = Password,
        };
        if (Accept(Validator.Validate(request)))
        {
            await SendAsync(() => api.CreateUserAsync(request));
        }
    }

    private async Task UpdateAsync(int id)
    {
        var request = new UpdateUserRequest { FullName = FullName.Trim(), Role = Role!.Code, IsActive = IsActive };
        var reset = Password.Length > 0 ? new ResetPasswordRequest { TemporaryPassword = Password } : null;
        var errors = Validator.Validate(request);
        if (reset is not null)
        {
            foreach (var (field, messages) in Validator.Validate(reset))
            {
                errors[field] = messages;
            }
        }

        if (!Accept(errors))
        {
            return;
        }

        await SendAsync(async () =>
        {
            await api.UpdateUserAsync(id, request);
            if (reset is not null)
            {
                await api.ResetPasswordAsync(id, reset);
            }
        });
    }

    private bool Accept(Dictionary<string, string[]> errors)
    {
        Errors = new FieldErrors(errors);
        return Errors.Count == 0;
    }

    private Task SendAsync(Func<Task> save) => RunAsync(async () =>
    {
        var name = FullName.Trim();
        await save();
        await ReloadAsync();
        New();
        SuccessMessage = string.Format(CultureInfo.InvariantCulture, UiText.ItemSaved, name);
    }, UiText.Saving);

    private bool HasChanges =>
        FullName.Trim() != (SelectedUser?.User.FullName ?? "")
        || Username.Trim() != (SelectedUser?.User.Username ?? "")
        || Password.Length > 0
        || (SelectedUser is not null && (Role?.Code != SelectedUser.User.Role || IsActive != SelectedUser.User.IsActive));

    public override bool CanLeave() => !HasChanges || dialogs.Confirm(UiText.ConfirmDiscard);
}
