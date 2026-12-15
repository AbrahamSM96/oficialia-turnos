using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Navigation;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels.Pages;

namespace Oficialia.Desktop.Core.ViewModels;

// One entry of the sidebar. Glyph = icon character of the "Segoe MDL2 Assets" font,
// built into Windows 10 (no image files needed).
public sealed record NavItem(string Title, string Glyph, Type PageType);

// The main screen after login: sidebar on the left, current page on the right.
public sealed partial class ShellViewModel : ViewModelBase
{
    private readonly IViewModelFactory _factory;
    private readonly CatalogCache _catalogs;
    private readonly IMessenger _messenger;

    public ShellViewModel(SessionContext session, IViewModelFactory factory, CatalogCache catalogs, IMessenger messenger)
    {
        Session = session;
        _factory = factory;
        _catalogs = catalogs;
        _messenger = messenger;

        NavItems.Add(new NavItem(UiText.NavDashboard, "", typeof(DashboardPageViewModel)));
        NavItems.Add(new NavItem(UiText.NavDocuments, "", typeof(DocumentsPageViewModel)));
        // Admin-only screens are not even listed for capturistas (the API also blocks them).
        if (session.IsAdmin)
        {
            NavItems.Add(new NavItem(UiText.NavCatalogs, "", typeof(CatalogsPageViewModel)));
            NavItems.Add(new NavItem(UiText.NavUsers, "", typeof(UsersPageViewModel)));
        }
    }

    // Exposed so the sidebar can bind to the user's name and role.
    public SessionContext Session { get; }

    public ObservableCollection<NavItem> NavItems { get; } = [];

    [ObservableProperty]
    private NavItem? _selectedNavItem;

    [ObservableProperty]
    private PageViewModel? _currentPage;

    // Loads the catalogs once, then opens the first page.
    public async Task InitializeAsync()
    {
        await RunAsync(() => _catalogs.LoadAsync());
        SelectedNavItem ??= NavItems[0];
    }

    // Generated hook: runs every time SelectedNavItem changes (a sidebar click).
    partial void OnSelectedNavItemChanged(NavItem? value)
    {
        if (value is null)
        {
            return;
        }

        var page = (PageViewModel)_factory.Create(value.PageType);
        CurrentPage = page;
        _ = page.LoadAsync();
    }

    [RelayCommand]
    private void Logout() => _messenger.Send(new LoggedOutMessage());
}
