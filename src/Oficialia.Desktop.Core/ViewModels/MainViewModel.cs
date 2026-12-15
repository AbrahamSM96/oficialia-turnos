using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Navigation;
using Oficialia.Desktop.Core.Services;

namespace Oficialia.Desktop.Core.ViewModels;

// Root of the app window. Decides which big screen is visible:
//   Login -> (Change password, if required) -> Shell (sidebar + pages)
// and goes back to Login on logout or expired session. It reacts to messages
// (Observer pattern), so the screens never reference each other.
//
// The window shows "Current"; App.xaml maps each ViewModel type to its view
// (DataTemplates), so setting Current = a LoginViewModel displays the LoginPage.
public sealed partial class MainViewModel : ObservableObject,
    IRecipient<LoggedInMessage>, IRecipient<PasswordChangedMessage>,
    IRecipient<LoggedOutMessage>, IRecipient<SessionExpiredMessage>
{
    private readonly IViewModelFactory _factory;
    private readonly SessionContext _session;
    private readonly CatalogCache _catalogs;

    [ObservableProperty]
    private object? _current;

    public MainViewModel(IViewModelFactory factory, IMessenger messenger, SessionContext session, CatalogCache catalogs)
    {
        _factory = factory;
        _session = session;
        _catalogs = catalogs;
        // Subscribes to every message type this class implements IRecipient<> for.
        messenger.RegisterAll(this);
    }

    public void Start() => ShowLogin(null);

    public void Receive(LoggedInMessage message)
    {
        if (message.Login.User.MustChangePassword)
        {
            Current = _factory.Create<ChangePasswordViewModel>();
        }
        else
        {
            ShowShell();
        }
    }

    public void Receive(PasswordChangedMessage message) => ShowShell();

    public void Receive(LoggedOutMessage message) => ShowLogin(null);

    public void Receive(SessionExpiredMessage message) => ShowLogin(UiText.SessionExpired);

    private void ShowShell()
    {
        var shell = _factory.Create<ShellViewModel>();
        Current = shell;
        // Loads catalogs and opens the first page; errors are shown inside the shell.
        _ = shell.InitializeAsync();
    }

    // Asked by the window before closing the app.
    public bool CanClose() => (Current as ShellViewModel)?.CanLeave() ?? true;

    private void ShowLogin(string? notice)
    {
        (Current as ShellViewModel)?.Detach();
        _session.Clear();
        _catalogs.Clear();
        var login = _factory.Create<LoginViewModel>();
        login.InfoMessage = notice;
        Current = login;
    }
}
