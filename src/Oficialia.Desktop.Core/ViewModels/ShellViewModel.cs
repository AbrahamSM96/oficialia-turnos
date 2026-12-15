using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Navigation;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.Updates;
using Oficialia.Desktop.Core.ViewModels.Forms;
using Oficialia.Desktop.Core.ViewModels.Pages;

namespace Oficialia.Desktop.Core.ViewModels;

// One entry of the sidebar. Glyph = icon character of the "Segoe MDL2 Assets" font,
// built into Windows 10 (no image files needed).
public sealed record NavItem(string Title, string Glyph, Type PageType);

// The main screen after login: sidebar on the left, current page on the right.
public sealed partial class ShellViewModel : ViewModelBase,
    IRecipient<OpenDocumentMessage>, IRecipient<DocumentClosedMessage>, IRecipient<DocumentSavedMessage>
{
    private readonly IViewModelFactory _factory;
    private readonly CatalogCache _catalogs;
    private readonly IMessenger _messenger;
    private readonly IThemeService _theme;

    // While the form is open: the page to go back to (keeps its filters and page number),
    // and whether something was saved meanwhile.
    private PageViewModel? _pageBehindForm;
    private bool _documentsChanged;

    // True while putting the sidebar selection back after "stay here".
    private bool _restoringSelection;

    public ShellViewModel(
        SessionContext session, IViewModelFactory factory, CatalogCache catalogs, IMessenger messenger, IThemeService theme,
        UpdatesViewModel? updates = null)
    {
        Session = session;
        // Optional so tests that do not care about updates can leave it out.
        Updates = updates;
        if (updates is not null)
        {
            // "Reiniciar ahora" must not lose a half-captured document.
            updates.CanRestart = CanLeave;
        }

        _factory = factory;
        _catalogs = catalogs;
        _messenger = messenger;
        _theme = theme;
        messenger.RegisterAll(this);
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

    // Update notices and the version number (see Updates/UpdatesViewModel).
    public UpdatesViewModel? Updates { get; }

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
    partial void OnSelectedNavItemChanged(NavItem? oldValue, NavItem? newValue)
    {
        if (newValue is null || _restoringSelection)
        {
            return;
        }

        if (!CanLeave())
        {
            RestoreSelection(oldValue);
            return;
        }

        _pageBehindForm = null;
        Show((PageViewModel)_factory.Create(newValue.PageType));
    }

    // false = the open page has unsaved changes and the person chose to stay.
    public bool CanLeave() => CurrentPage?.CanLeave() ?? true;

    // The sidebar ignores a change made while it is still reporting the click, so on screen
    // this waits until that finishes (SynchronizationContext = the UI thread's queue).
    private void RestoreSelection(NavItem? previous)
    {
        void Restore()
        {
            _restoringSelection = true;
            SelectedNavItem = previous;
            _restoringSelection = false;
        }

        if (SynchronizationContext.Current is { } ui)
        {
            ui.Post(_ => Restore(), null);
        }
        else
        {
            Restore();
        }
    }

    private void Show(PageViewModel page)
    {
        CurrentPage = page;
        _ = page.LoadAsync();
    }

    // ---- document form ----

    public void Receive(OpenDocumentMessage message)
    {
        // "Nuevo oficio" inside the form keeps the original page to return to.
        if (CurrentPage is not DocumentFormViewModel)
        {
            _pageBehindForm = CurrentPage;
            _documentsChanged = false;
        }

        var form = _factory.Create<DocumentFormViewModel>();
        form.Open(message.DocumentId);
        Show(form);
    }

    public void Receive(DocumentSavedMessage message) => _documentsChanged = true;

    public void Receive(DocumentClosedMessage message)
    {
        var page = _pageBehindForm ?? _factory.Create<DocumentsPageViewModel>();
        _pageBehindForm = null;
        CurrentPage = page;
        if (_documentsChanged && page is DocumentsPageViewModel list)
        {
            _ = list.RefreshAsync();
        }
    }

    // ---- light / dark mode ----

    // Names what the button will do, not the current state.
    public string ThemeText => _theme.IsDark ? UiText.LightMode : UiText.DarkMode;

    [RelayCommand]
    private void ToggleTheme()
    {
        _theme.SetDark(!_theme.IsDark);
        OnPropertyChanged(nameof(ThemeText));
    }

    // Called when this shell is replaced by the login screen: an old shell must not keep
    // reacting to messages meant for the new one.
    public void Detach() => _messenger.UnregisterAll(this);

    [RelayCommand]
    private void Logout()
    {
        if (CanLeave())
        {
            _messenger.Send(new LoggedOutMessage());
        }
    }
}
