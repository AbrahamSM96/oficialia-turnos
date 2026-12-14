using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Documents;

namespace Oficialia.Api.Features.Documents;

// Decorator pattern (named in CLAUDE.md): wraps DocumentRepository and records every
// change in audit_log with the full document before and after, so any change can be
// traced to a user and, if needed, undone by hand.
public sealed class AuditingDocumentRepository(IDocumentRepository inner, AuditWriter audit) : IDocumentRepository
{
    private const string Entity = "document";

    public Task<DocumentDto?> GetAsync(long id, CancellationToken ct) => inner.GetAsync(id, ct);

    public Task<PagedResult<DocumentListItemDto>> SearchAsync(DocumentQuery query, CancellationToken ct) => inner.SearchAsync(query, ct);

    public Task<StoredFile?> GetFileAsync(long documentId, long fileId, CancellationToken ct) => inner.GetFileAsync(documentId, fileId, ct);

    public async Task<long> CreateAsync(SaveDocumentRequest request, int year, int turnNumber, CancellationToken ct)
    {
        var id = await inner.CreateAsync(request, year, turnNumber, ct);
        await audit.WriteAsync(AuditWriter.Insert, Entity, id, null, await inner.GetAsync(id, ct), ct);
        return id;
    }

    public async Task<bool> UpdateAsync(long id, SaveDocumentRequest request, CancellationToken ct)
    {
        var before = await inner.GetAsync(id, ct);
        var updated = await inner.UpdateAsync(id, request, ct);
        if (updated)
        {
            await audit.WriteAsync(AuditWriter.Update, Entity, id, before, await inner.GetAsync(id, ct), ct);
        }

        return updated;
    }

    public async Task<bool> ChangeStatusAsync(long id, string status, CancellationToken ct)
    {
        var before = await inner.GetAsync(id, ct);
        var changed = await inner.ChangeStatusAsync(id, status, ct);
        if (changed)
        {
            var after = await inner.GetAsync(id, ct);
            await audit.WriteAsync(AuditWriter.Update, Entity, id, new { before?.Status }, new { after?.Status }, ct);
        }

        return changed;
    }

    public async Task<DocumentFileDto> AddFileAsync(long documentId, NewFile file, CancellationToken ct)
    {
        var added = await inner.AddFileAsync(documentId, file, ct);
        await audit.WriteAsync(AuditWriter.Insert, "document_file", added.Id, null,
            new { documentId, file.Kind, file.StoragePath, file.SizeBytes, file.Sha256 }, ct);
        return added;
    }

    public async Task<bool> RemoveFileAsync(long documentId, long fileId, CancellationToken ct)
    {
        var stored = await inner.GetFileAsync(documentId, fileId, ct);
        var removed = await inner.RemoveFileAsync(documentId, fileId, ct);
        if (removed)
        {
            await audit.WriteAsync(AuditWriter.Delete, "document_file", fileId, new { documentId, stored?.StoragePath }, null, ct);
        }

        return removed;
    }
}
