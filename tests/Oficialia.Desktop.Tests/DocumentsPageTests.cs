using System.Net;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels.Pages;
using Oficialia.Shared.Documents;

namespace Oficialia.Desktop.Tests;

// The document list: what it asks the server and how it reacts to the answers.
public sealed class DocumentsPageTests
{
    private readonly FakeApi _api = new();
    private readonly CatalogCache _catalogs;

    public DocumentsPageTests() => _catalogs = new CatalogCache(_api);

    private async Task<DocumentsPageViewModel> OpenAsync()
    {
        await _catalogs.LoadAsync();
        var page = new DocumentsPageViewModel(_api, _catalogs, new StrongReferenceMessenger()) { SearchDelay = TimeSpan.Zero };
        await page.LoadAsync();
        return page;
    }

    [Fact]
    public async Task Opening_loads_the_first_page_newest_first()
    {
        var page = await OpenAsync();

        var query = Assert.Single(_api.DocumentQueries);
        Assert.Equal((1, 50, "receivedAt", true), (query.Page, query.PageSize, query.SortBy, query.SortDescending));
        Assert.Equal("1–50 de 120", page.PageText);
        Assert.Equal("Por turnar", Assert.Single(page.Rows).StatusText);
        Assert.False(page.IsBusy);
    }

    [Fact]
    public async Task Paging_stops_at_both_ends()
    {
        var page = await OpenAsync();
        Assert.False(page.PreviousPageCommand.CanExecute(null));

        await page.NextPageCommand.ExecuteAsync(null);
        await page.NextPageCommand.ExecuteAsync(null);

        Assert.Equal("101–120 de 120", page.PageText);
        Assert.False(page.NextPageCommand.CanExecute(null));
        Assert.True(page.PreviousPageCommand.CanExecute(null));
    }

    [Fact]
    public async Task Changing_a_filter_goes_back_to_page_one()
    {
        var page = await OpenAsync();
        await page.NextPageCommand.ExecuteAsync(null);

        page.SelectedPriority = page.Priorities.Single(p => p.Id == 9);
        await page.LastLoad;

        Assert.Equal((1, 9), (_api.DocumentQueries[^1].Page, _api.DocumentQueries[^1].PriorityId));
    }

    [Fact]
    public async Task Clearing_filters_sends_one_request_without_filters()
    {
        var page = await OpenAsync();
        page.SearchText = "agua";
        page.From = new DateTime(2026, 1, 1);
        page.SelectedStatus = page.Statuses[1];
        await page.LastLoad;
        var before = _api.DocumentQueries.Count;

        await page.ClearFiltersCommand.ExecuteAsync(null);

        Assert.Equal(before + 1, _api.DocumentQueries.Count);
        var query = _api.DocumentQueries[^1];
        Assert.Null(query.Search);
        Assert.Null(query.From);
        Assert.Null(query.Status);
    }

    [Fact]
    public async Task Sorting_the_same_column_flips_the_direction()
    {
        var page = await OpenAsync();

        await page.SortCommand.ExecuteAsync("folio");
        Assert.Equal(("folio", true), (_api.DocumentQueries[^1].SortBy, _api.DocumentQueries[^1].SortDescending));

        await page.SortCommand.ExecuteAsync("folio");
        Assert.False(_api.DocumentQueries[^1].SortDescending);
    }

    [Fact]
    public async Task A_slow_old_answer_never_replaces_a_newer_one()
    {
        var page = await OpenAsync();
        var slow = new TaskCompletionSource<PagedResult<DocumentListItemDto>>();
        _api.OnGetDocuments = q => q.Search == "viejo"
            ? slow.Task
            : Task.FromResult(FakeApi.Documents(q, 1, "0002-2026"));

        page.SearchText = "viejo";
        var oldLoad = page.LastLoad;
        page.SearchText = "nuevo";
        await page.LastLoad;
        slow.SetResult(FakeApi.Documents(new DocumentQuery(), 1, "0001-2026"));
        await oldLoad;

        Assert.Equal("0002-2026", Assert.Single(page.Rows).Folio);
        Assert.False(page.IsBusy);
    }

    [Fact]
    public async Task Typing_quickly_searches_only_once()
    {
        await _catalogs.LoadAsync();
        var page = new DocumentsPageViewModel(_api, _catalogs, new StrongReferenceMessenger()) { SearchDelay = TimeSpan.FromMilliseconds(50) };

        page.SearchText = "a";
        page.SearchText = "ag";
        page.SearchText = "agua";
        await page.LastLoad;

        Assert.Equal("agua", Assert.Single(_api.DocumentQueries).Search);
    }

    [Fact]
    public async Task Server_error_is_shown_and_is_not_confused_with_no_results()
    {
        var page = await OpenAsync();
        _api.OnGetDocuments = _ => throw new ApiException(0, UiText.ServerUnreachable);

        await page.LoadAsync();
        Assert.Equal(UiText.ServerUnreachable, page.ErrorMessage);
        Assert.False(page.IsEmpty);

        _api.OnGetDocuments = q => Task.FromResult(FakeApi.Documents(q, 0));
        await page.LoadAsync();
        Assert.Null(page.ErrorMessage);
        Assert.True(page.IsEmpty);
    }

    [Fact]
    public async Task Query_is_sent_encoded_and_without_empty_filters()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":50,"totalCount":0}""");
        var client = new ApiClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://servidor/") }, new SessionContext(), new StrongReferenceMessenger());

        await client.GetDocumentsAsync(new DocumentQuery { Search = "agua & luz", From = new DateTime(2026, 3, 5), Page = 2 });

        Assert.Equal("/api/documents?search=agua%20%26%20luz&from=2026-03-05&page=2", handler.LastRequest!.RequestUri!.PathAndQuery);
    }

    [Fact]
    public void Dates_are_shown_in_office_time()
    {
        // 02:00 UTC on the 15th is still the 14th in Mexico City.
        var row = new DocumentRow(new DocumentListItemDto { ReceivedAt = new DateTimeOffset(2026, 12, 15, 2, 0, 0, TimeSpan.Zero) });

        Assert.Equal("14/12/2026", row.ReceivedDate);
    }
}
