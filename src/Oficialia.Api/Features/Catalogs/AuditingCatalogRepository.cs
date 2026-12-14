using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Catalogs;

namespace Oficialia.Api.Features.Catalogs;

// Decorator pattern: same interface as CatalogRepository, wraps it and records every
// change in audit_log (entity = the catalog table name).
public sealed class AuditingCatalogRepository(ICatalogRepository inner, AuditWriter audit) : ICatalogRepository
{
    public Task<Dictionary<string, List<CatalogItemDto>>> GetAllAsync(CancellationToken ct) => inner.GetAllAsync(ct);

    public Task<CatalogItemDto?> GetAsync(string catalog, int id, CancellationToken ct) => inner.GetAsync(catalog, id, ct);

    public async Task<CatalogItemDto> CreateAsync(string catalog, SaveCatalogItemRequest request, CancellationToken ct)
    {
        var created = await inner.CreateAsync(catalog, request, ct);
        await audit.WriteAsync(AuditWriter.Insert, catalog, created.Id, null, created, ct);
        return created;
    }

    public async Task<CatalogItemDto?> UpdateAsync(string catalog, int id, SaveCatalogItemRequest request, CancellationToken ct)
    {
        var before = await inner.GetAsync(catalog, id, ct);
        var after = await inner.UpdateAsync(catalog, id, request, ct);
        if (after is not null)
        {
            await audit.WriteAsync(AuditWriter.Update, catalog, id, before, after, ct);
        }

        return after;
    }
}
