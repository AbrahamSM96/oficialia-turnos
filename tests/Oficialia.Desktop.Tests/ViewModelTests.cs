using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels;
using Oficialia.Desktop.Core.ViewModels.Pages;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Catalogs;

namespace Oficialia.Desktop.Tests;

// The whole screen flow without any window: fake API + real ViewModels + real messenger.
public sealed class ViewModelTests
{
    private readonly FakeApi _api = new();
    private readonly SessionContext _session = new();
    private readonly IMessenger _messenger = new StrongReferenceMessenger();
    private readonly CatalogCache _catalogs;
    private readonly FakeFactory _factory = new();

    public ViewModelTests()
    {
        _catalogs = new CatalogCache(_api);
        _factory
            .Register(() => new LoginViewModel(_api, _session, _messenger))
            .Register(() => new ChangePasswordViewModel(_api, _session, _messenger))
            .Register(() => new ShellViewModel(_session, _factory, _catalogs, _messenger, new FakeTheme()))
            .Register(() => new DashboardPageViewModel(_api))
            .Register(() => new DocumentsPageViewModel(_api, _catalogs, _messenger))
            .Register(() => new CatalogsPageViewModel(_api, _catalogs, new FakeDialogs()))
            .Register(() => new UsersPageViewModel(_api, new FakeDialogs()));
    }

    private MainViewModel StartApp()
    {
        var main = new MainViewModel(_factory, _messenger, _session, _catalogs);
        main.Start();
        return main;
    }

    [Fact]
    public void App_starts_on_the_login_screen()
    {
        var main = StartApp();

        Assert.IsType<LoginViewModel>(main.Current);
    }

    [Fact]
    public async Task Empty_login_shows_an_error_without_calling_the_server()
    {
        var login = new LoginViewModel(_api, _session, _messenger);

        await login.LoginCommand.ExecuteAsync(null);

        Assert.Equal("Escribe el usuario.", login.ErrorMessage);
        Assert.Equal(0, _api.LoginCalls);
    }

    [Fact]
    public async Task Wrong_password_shows_the_server_message()
    {
        var login = new LoginViewModel(_api, _session, _messenger) { Username = "ana", Password = "mala" };

        await login.LoginCommand.ExecuteAsync(null);

        Assert.Equal("Usuario o contraseña incorrectos.", login.ErrorMessage);
        Assert.False(_session.IsLoggedIn);
        Assert.False(login.IsBusy);
    }

    [Fact]
    public async Task Successful_login_opens_the_shell_and_clears_the_password()
    {
        _api.OnLogin = _ => FakeApi.Login(Roles.Capturista);
        var main = StartApp();
        var login = (LoginViewModel)main.Current!;
        login.Username = "ana";
        login.Password = "Secreta123";

        await login.LoginCommand.ExecuteAsync(null);

        Assert.IsType<ShellViewModel>(main.Current);
        Assert.Equal("", login.Password);
        Assert.Equal("Ana Prueba", _session.User!.FullName);
    }

    [Fact]
    public async Task Temporary_password_leads_to_change_password_then_to_the_shell()
    {
        _api.OnLogin = _ => FakeApi.Login(Roles.Capturista, mustChangePassword: true);
        var main = StartApp();
        var login = (LoginViewModel)main.Current!;
        login.Username = "ana";
        login.Password = "Temporal123";
        await login.LoginCommand.ExecuteAsync(null);

        var change = Assert.IsType<ChangePasswordViewModel>(main.Current);
        change.CurrentPassword = "Temporal123";
        change.NewPassword = change.ConfirmPassword = "Definitiva123";
        await change.ChangeCommand.ExecuteAsync(null);

        Assert.IsType<ShellViewModel>(main.Current);
    }

    [Fact]
    public async Task Mismatched_confirmation_is_rejected_locally()
    {
        var change = new ChangePasswordViewModel(_api, _session, _messenger)
        {
            CurrentPassword = "Temporal123",
            NewPassword = "Definitiva123",
            ConfirmPassword = "Otra123456",
        };

        await change.ChangeCommand.ExecuteAsync(null);

        Assert.Equal(UiText.PasswordsDoNotMatch, change.ErrorMessage);
    }

    [Fact]
    public void Capturista_does_not_see_admin_menus()
    {
        _session.Start(FakeApi.Login(Roles.Capturista));

        var shell = new ShellViewModel(_session, _factory, _catalogs, _messenger, new FakeTheme());

        Assert.Equal([UiText.NavDashboard, UiText.NavDocuments], shell.NavItems.Select(n => n.Title));
    }

    [Fact]
    public async Task Admin_sees_all_menus_and_first_page_opens_after_loading_catalogs()
    {
        _session.Start(FakeApi.Login(Roles.Admin));
        var shell = new ShellViewModel(_session, _factory, _catalogs, _messenger, new FakeTheme());

        await shell.InitializeAsync();

        Assert.Equal(4, shell.NavItems.Count);
        Assert.IsType<DashboardPageViewModel>(shell.CurrentPage);
        Assert.True(_catalogs.IsLoaded);
    }

    [Fact]
    public void Clicking_a_menu_item_opens_its_page()
    {
        _session.Start(FakeApi.Login(Roles.Admin));
        var shell = new ShellViewModel(_session, _factory, _catalogs, _messenger, new FakeTheme());

        shell.SelectedNavItem = shell.NavItems.Single(n => n.Title == UiText.NavUsers);

        Assert.IsType<UsersPageViewModel>(shell.CurrentPage);
    }

    [Fact]
    public async Task Logout_returns_to_login_and_forgets_the_session()
    {
        _api.OnLogin = _ => FakeApi.Login(Roles.Admin);
        var main = StartApp();
        var login = (LoginViewModel)main.Current!;
        login.Username = "ana";
        login.Password = "Secreta123";
        await login.LoginCommand.ExecuteAsync(null);

        ((ShellViewModel)main.Current!).LogoutCommand.Execute(null);

        Assert.IsType<LoginViewModel>(main.Current);
        Assert.False(_session.IsLoggedIn);
        Assert.False(_catalogs.IsLoaded);
    }

    [Fact]
    public async Task Catalogs_are_downloaded_once_and_inactive_items_hidden_from_choices()
    {
        await _catalogs.LoadAsync();
        await _catalogs.LoadAsync();

        Assert.Equal(1, _api.CatalogCalls);
        Assert.Equal(2, _catalogs.All(CatalogNames.Priority).Count);
        Assert.Equal("Normal", Assert.Single(_catalogs.Active(CatalogNames.Priority)).Name);
        Assert.Equal("Vieja", _catalogs.NameOf(CatalogNames.Priority, 9));
    }

    [Fact]
    public async Task Dashboard_page_loads_its_numbers()
    {
        var page = new DashboardPageViewModel(_api);

        await page.LoadAsync();

        Assert.Equal(3, page.Dashboard!.ReceivedToday);
    }
}
