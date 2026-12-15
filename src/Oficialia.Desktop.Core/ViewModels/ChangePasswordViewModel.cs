using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Validation;

namespace Oficialia.Desktop.Core.ViewModels;

// Shown right after login when the user still has the temporary password an admin
// gave them. The API blocks everything else until it is changed.
public sealed partial class ChangePasswordViewModel(IApiClient api, SessionContext session, IMessenger messenger) : ViewModelBase
{
    [ObservableProperty]
    private string _currentPassword = "";

    [ObservableProperty]
    private string _newPassword = "";

    [ObservableProperty]
    private string _confirmPassword = "";

    public string FullName => session.User?.FullName ?? "";

    [RelayCommand]
    private async Task ChangeAsync()
    {
        var request = new ChangePasswordRequest { CurrentPassword = CurrentPassword, NewPassword = NewPassword };

        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            ErrorMessage = errors.Values.First()[0];
            return;
        }

        if (NewPassword != ConfirmPassword)
        {
            ErrorMessage = UiText.PasswordsDoNotMatch;
            return;
        }

        await RunAsync(async () =>
        {
            // The API returns a new token without the "must change password" mark.
            session.Start(await api.ChangePasswordAsync(request));
            CurrentPassword = NewPassword = ConfirmPassword = "";
            messenger.Send(new PasswordChangedMessage());
        });
    }

    // "Salir": back to the login screen without changing the password.
    [RelayCommand]
    private void Cancel() => messenger.Send(new LoggedOutMessage());
}
