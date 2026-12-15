using Oficialia.Shared.Catalogs;

namespace Oficialia.Desktop.Core.Services;

// Keeps all catalogs in memory after login (CLAUDE.md: load catalogs once). Combo boxes
// read from here instantly instead of asking the server every time a form opens.
// Singleton: one per running app.
public sealed class CatalogCache(IApiClient api)
{
    private Dictionary<string, List<CatalogItemDto>> _catalogs = [];

    public bool IsLoaded { get; private set; }

    // Downloads every catalog in one request. force = true reloads (after an admin edits one).
    public async Task LoadAsync(bool force = false, CancellationToken ct = default)
    {
        if (IsLoaded && !force)
        {
            return;
        }

        _catalogs = await api.GetCatalogsAsync(ct);
        IsLoaded = true;
    }

    // All items, including inactive ones (needed to display old documents).
    public IReadOnlyList<CatalogItemDto> All(string catalog) =>
        _catalogs.TryGetValue(catalog, out var items) ? items : [];

    // Only active items, for choosing a value in a new or edited document.
    public IReadOnlyList<CatalogItemDto> Active(string catalog) => All(catalog).Where(i => i.IsActive).ToList();

    // Display name of an id, or "" if unknown.
    public string NameOf(string catalog, int? id) =>
        id is null ? "" : All(catalog).FirstOrDefault(i => i.Id == id)?.Name ?? "";

    public void Clear()
    {
        _catalogs = [];
        IsLoaded = false;
    }
}
