using CommunityToolkit.Mvvm.ComponentModel;
using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Dashboard;

namespace Oficialia.Desktop.Core.ViewModels.Pages;

// Base for the pages shown inside the shell (right side of the window).
public abstract class PageViewModel : ViewModelBase
{
    public abstract string Title { get; }

    // Called every time the page is opened from the sidebar.
    public virtual Task LoadAsync() => Task.CompletedTask;
}

// Inicio: KPI cards. Charts per area/sector/month arrive in phase 5.
public sealed partial class DashboardPageViewModel(IApiClient api) : PageViewModel
{
    public override string Title => UiText.NavDashboard;

    [ObservableProperty]
    private DashboardDto? _dashboard;

    public override Task LoadAsync() => RunAsync(async () => Dashboard = await api.GetDashboardAsync(null));
}

// Placeholders: their content is built in phase 5.
public sealed class DocumentsPageViewModel : PageViewModel
{
    public override string Title => UiText.NavDocuments;
}

public sealed class CatalogsPageViewModel : PageViewModel
{
    public override string Title => UiText.NavCatalogs;
}

public sealed class UsersPageViewModel : PageViewModel
{
    public override string Title => UiText.NavUsers;
}
