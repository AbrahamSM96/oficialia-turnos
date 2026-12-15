using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Documents;

namespace Oficialia.Desktop.Core.ViewModels.Pages;

// One choice of a filter combo box. Id/Code null = "no filter" ("Todos").
public sealed record CatalogOption(int? Id, string Name);

public sealed record StatusOption(string? Code, string Name);

// Oficios: search, filters, sorting and paging. All of it runs on the server; this class
// only keeps ONE page of rows in memory (CLAUDE.md performance rules).
//
// Flow: the user changes a filter -> the property changes -> OnXxxChanged -> ReloadAsync(1)
// -> the API answers -> Rows changes -> the grid redraws.
public sealed partial class DocumentsPageViewModel : PageViewModel
{
    public const int PageSize = 50;

    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-MX");

    private readonly IApiClient _api;

    // Cancels the request in progress when a newer one starts, so a slow old answer can
    // never replace a newer one.
    private CancellationTokenSource? _current;

    // True while several filters change at once ("Limpiar filtros"): one request, not eight.
    private bool _pauseReload;

    private int _page = 1;

    private readonly IMessenger _messenger;

    public DocumentsPageViewModel(IApiClient api, CatalogCache catalogs, IMessenger messenger)
    {
        _api = api;
        _messenger = messenger;

        Units = Options(catalogs, CatalogNames.OrganizationalUnit, UiText.AllFeminine);
        Sectors = Options(catalogs, CatalogNames.Sector, UiText.AllMasculine);
        Municipalities = Options(catalogs, CatalogNames.Municipality, UiText.AllMasculine);
        Priorities = Options(catalogs, CatalogNames.Priority, UiText.AllFeminine);
        Statuses =
        [
            new(null, UiText.AllMasculine),
            .. new[] { DocumentStatus.Received, DocumentStatus.Assigned, DocumentStatus.Closed, DocumentStatus.Cancelled }
                .Select(code => new StatusOption(code, UiText.StatusName(code))),
        ];

        // Assigning the fields (not the properties) avoids triggering a reload here.
        _selectedUnit = Units[0];
        _selectedSector = Sectors[0];
        _selectedMunicipality = Municipalities[0];
        _selectedPriority = Priorities[0];
        _selectedStatus = Statuses[0];
    }

    public override string Title => UiText.NavDocuments;

    // How long to wait after the last key before searching (tests set it to zero).
    public TimeSpan SearchDelay { get; init; } = TimeSpan.FromMilliseconds(400);

    // The last load started. Property changes cannot be awaited, so tests await this.
    public Task LastLoad { get; private set; } = Task.CompletedTask;

    public IReadOnlyList<CatalogOption> Units { get; }

    public IReadOnlyList<CatalogOption> Sectors { get; }

    public IReadOnlyList<CatalogOption> Municipalities { get; }

    public IReadOnlyList<CatalogOption> Priorities { get; }

    public IReadOnlyList<StatusOption> Statuses { get; }

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private DateTime? _from;

    [ObservableProperty]
    private DateTime? _to;

    [ObservableProperty]
    private CatalogOption _selectedUnit;

    [ObservableProperty]
    private CatalogOption _selectedSector;

    [ObservableProperty]
    private CatalogOption _selectedMunicipality;

    [ObservableProperty]
    private CatalogOption _selectedPriority;

    [ObservableProperty]
    private StatusOption _selectedStatus;

    // The whole list is replaced on each load: one redraw instead of one per row.
    [ObservableProperty]
    private IReadOnlyList<DocumentRow> _rows = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText))]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
    private int _totalCount;

    // True only after the server answered "nothing found" (not while loading or on error).
    [ObservableProperty]
    private bool _isEmpty;

    // Current order; the grid reads both to draw the arrow on the right column.
    public string SortBy { get; private set; } = "receivedAt";

    public bool SortDescending { get; private set; } = true;

    // "51–100 de 1,427"
    public string PageText => TotalCount == 0
        ? ""
        : string.Format(Spanish, UiText.PageRange, ((_page - 1) * PageSize) + 1, Math.Min(_page * PageSize, TotalCount), TotalCount);

    public override Task LoadAsync() => Reload(1);

    // Same page and filters again, after a document changed.
    public Task RefreshAsync() => Reload(_page);

    [RelayCommand]
    private void NewDocument() => _messenger.Send(new OpenDocumentMessage(null));

    [RelayCommand]
    private void OpenDocument(DocumentRow? row)
    {
        if (row is not null)
        {
            _messenger.Send(new OpenDocumentMessage(row.Id));
        }
    }

    // ---- filters: each change goes back to page 1 ----

    partial void OnSearchTextChanged(string value) => Reload(1, SearchDelay);

    partial void OnFromChanged(DateTime? value) => Reload(1);

    partial void OnToChanged(DateTime? value) => Reload(1);

    partial void OnSelectedUnitChanged(CatalogOption value) => Reload(1);

    partial void OnSelectedSectorChanged(CatalogOption value) => Reload(1);

    partial void OnSelectedMunicipalityChanged(CatalogOption value) => Reload(1);

    partial void OnSelectedPriorityChanged(CatalogOption value) => Reload(1);

    partial void OnSelectedStatusChanged(StatusOption value) => Reload(1);

    [RelayCommand]
    private Task ClearFiltersAsync()
    {
        _pauseReload = true;
        SearchText = "";
        From = null;
        To = null;
        SelectedUnit = Units[0];
        SelectedSector = Sectors[0];
        SelectedMunicipality = Municipalities[0];
        SelectedPriority = Priorities[0];
        SelectedStatus = Statuses[0];
        _pauseReload = false;
        return Reload(1);
    }

    // Click on a column header. column = a name the API accepts ("folio", "receivedAt").
    // Same column again flips the direction; a new column starts with the newest first.
    [RelayCommand]
    private Task SortAsync(string column)
    {
        SortDescending = column != SortBy || !SortDescending;
        SortBy = column;
        return Reload(1);
    }

    // ---- paging ----

    private bool HasPreviousPage => _page > 1;

    private bool HasNextPage => _page * PageSize < TotalCount;

    [RelayCommand(CanExecute = nameof(HasPreviousPage))]
    private Task PreviousPageAsync() => Reload(_page - 1);

    [RelayCommand(CanExecute = nameof(HasNextPage))]
    private Task NextPageAsync() => Reload(_page + 1);

    // ---- loading ----

    private Task Reload(int page, TimeSpan delay = default) =>
        _pauseReload ? Task.CompletedTask : LastLoad = ReloadAsync(page, delay);

    private async Task ReloadAsync(int page, TimeSpan delay)
    {
        _current?.Cancel();
        using var request = new CancellationTokenSource();
        _current = request;
        IsBusy = true;
        ErrorMessage = null;
        IsEmpty = false;
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, request.Token);
            }

            var result = await _api.GetDocumentsAsync(BuildQuery(page), request.Token);
            // Throws if a newer load started while this answer was on its way.
            request.Token.ThrowIfCancellationRequested();

            _page = result.Page;
            Rows = result.Items.ConvertAll(item => new DocumentRow(item));
            TotalCount = result.TotalCount;
            IsEmpty = result.TotalCount == 0;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // Replaced by a newer load, which now owns the screen.
        }
        catch (ApiException ex) when (!request.IsCancellationRequested)
        {
            ErrorMessage = ex.FirstMessage;
        }
        catch (ApiException)
        {
            // An old load failed after being replaced: nothing to show.
        }
        finally
        {
            if (_current == request)
            {
                _current = null;
                IsBusy = false;
                // _page may have changed without TotalCount changing: refresh both.
                OnPropertyChanged(nameof(PageText));
                PreviousPageCommand.NotifyCanExecuteChanged();
                NextPageCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private DocumentQuery BuildQuery(int page) => new()
    {
        Search = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
        From = From,
        To = To,
        OrganizationalUnitId = SelectedUnit.Id,
        SectorId = SelectedSector.Id,
        MunicipalityId = SelectedMunicipality.Id,
        PriorityId = SelectedPriority.Id,
        Status = SelectedStatus.Code,
        SortBy = SortBy,
        SortDescending = SortDescending,
        Page = page,
        PageSize = PageSize,
    };

    // "Todos" + every item, including inactive ones: old documents still use them.
    private static List<CatalogOption> Options(CatalogCache catalogs, string catalog, string allText) =>
        [new(null, allText), .. catalogs.All(catalog).Select(i => new CatalogOption(i.Id, i.Name))];
}
