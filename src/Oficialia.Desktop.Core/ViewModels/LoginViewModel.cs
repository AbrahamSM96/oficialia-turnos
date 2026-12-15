using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Validation;

namespace Oficialia.Desktop.Core.ViewModels;

// Login screen: username + password -> token. On success it does NOT open the next
// screen itself; it announces LoggedInMessage and MainViewModel decides what follows.
public sealed partial class LoginViewModel(IApiClient api, SessionContext session, IMessenger messenger) : ViewModelBase
{
    [ObservableProperty]
    private string _username = "";

    [ObservableProperty]
    private string _password = "";

    // Neutral notice shown above the form (e.g. "Tu sesión expiró").
    [ObservableProperty]
    private string? _infoMessage;

    // [RelayCommand] generates "LoginCommand" for the button. While it runs, the command
    // is disabled, so a double click cannot send two logins.
    [RelayCommand]
    private async Task LoginAsync()
    {
        var request = new LoginRequest { Username = Username.Trim(), Password = Password };

        // Same rules as the API (Shared/Validator): instant feedback, no network call.
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            ErrorMessage = errors.Values.First()[0];
            return;
        }

        InfoMessage = null;
        await RunAsync(async () =>
        {
            var login = await api.LoginAsync(request);
            session.Start(login);
            Password = "";   // do not keep the password in memory longer than needed
            messenger.Send(new LoggedInMessage(login));
        });
    }
}
