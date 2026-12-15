using Microsoft.AspNetCore.Mvc;
using Oficialia.Api.Features.Files;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Documents;
using Oficialia.Shared.Validation;

namespace Oficialia.Api.Features.Documents;

// /api/documents/... : the oficios. Both roles (capturista and admin) can use them.
public static class DocumentEndpoints
{
    public static void MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/documents").WithTags("Documents").RequireAuthorization();

        // [AsParameters] fills a DocumentQuery from the query string: ?search=x&page=2
        group.MapGet("/", async ([AsParameters] DocumentQuery query, IDocumentRepository documents, CancellationToken ct) =>
            Results.Ok(await documents.SearchAsync(query, ct)));

        group.MapGet("/{id:long}", async (long id, IDocumentRepository documents, CancellationToken ct) =>
            await documents.GetAsync(id, ct) is { } document ? Results.Ok(document) : Results.NotFound());

        group.MapPost("/", CreateAsync);
        group.MapPut("/{id:long}", UpdateAsync);
        group.MapPost("/{id:long}/status", ChangeStatusAsync);

        // Files. Antiforgery protects cookie-based HTML forms; this API uses tokens in a
        // header, so it does not apply and is disabled for the upload.
        group.MapPost("/{id:long}/files", UploadFileAsync).DisableAntiforgery();
        group.MapGet("/{id:long}/files/{fileId:long}", DownloadFileAsync);
        group.MapDelete("/{id:long}/files/{fileId:long}", RemoveFileAsync);
    }

    private static async Task<IResult> CreateAsync(
        SaveDocumentRequest request, IDocumentRepository documents, IFolioGenerator folios,
        DbSession session, CancellationToken ct)
    {
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        // The folio year is the local year in which the document was received.
        var year = OfficeClock.LocalYear(request.ReceivedAt!.Value);
        var turn = await folios.NextTurnAsync(year, ct);
        var id = await documents.CreateAsync(request, year, turn, ct);
        await session.CommitAsync(ct);

        return Results.Created($"/api/documents/{id}", await documents.GetAsync(id, ct));
    }

    private static async Task<IResult> UpdateAsync(
        long id, SaveDocumentRequest request, IDocumentRepository documents, DbSession session, CancellationToken ct)
    {
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (!await documents.UpdateAsync(id, request, ct))
        {
            return Results.NotFound();
        }

        await session.CommitAsync(ct);
        return Results.Ok(await documents.GetAsync(id, ct));
    }

    private static async Task<IResult> ChangeStatusAsync(
        long id, ChangeStatusRequest request, IDocumentRepository documents, DbSession session, CancellationToken ct)
    {
        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (!await documents.ChangeStatusAsync(id, request.Status, ct))
        {
            return Results.NotFound();
        }

        await session.CommitAsync(ct);
        return Results.Ok(await documents.GetAsync(id, ct));
    }

    // multipart/form-data with fields "kind" (scan | acknowledgment) and "file" (PDF).
    private static async Task<IResult> UploadFileAsync(
        long id, [FromForm] string kind, IFormFile file, IDocumentRepository documents, IFileStorage storage,
        FileStorageOptions options, DbSession session, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (kind != FileKind.Scan && kind != FileKind.Acknowledgment)
        {
            errors["kind"] = ["Tipo de archivo no válido."];
        }

        if (file.Length == 0 || file.Length > options.MaxSizeMb * 1024L * 1024L)
        {
            errors["file"] = [$"El archivo debe pesar entre 1 byte y {options.MaxSizeMb} MB."];
        }

        await using var stream = file.OpenReadStream();
        if (errors.Count == 0 && !await IsPdfAsync(stream, ct))
        {
            errors["file"] = ["Solo se aceptan archivos PDF."];
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var document = await documents.GetAsync(id, ct);
        if (document is null)
        {
            return Results.NotFound();
        }

        // Same folder layout as the legacy share: 2026\OFICIOS\0037-2026.pdf, 2026\ACUSES\0037-2026A.pdf
        var baseName = document.Folio ?? $"oficio-{document.Id}";
        var (folder, fileName) = kind == FileKind.Scan
            ? (Path.Combine(document.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), "OFICIOS"), $"{baseName}.pdf")
            : (Path.Combine(document.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), "ACUSES"), $"{baseName}A.pdf");

        var saved = await storage.SaveAsync(stream, folder, fileName, ct);
        var added = await documents.AddFileAsync(
            id, new NewFile(kind, saved.StoragePath, Path.GetFileName(saved.StoragePath), "application/pdf", saved.SizeBytes, saved.Sha256), ct);
        await session.CommitAsync(ct);

        return Results.Created($"/api/documents/{id}/files/{added.Id}", added);
    }

    private static async Task<IResult> DownloadFileAsync(
        long id, long fileId, IDocumentRepository documents, IFileStorage storage, CancellationToken ct)
    {
        // Only paths registered in document_file can be served: the client never sends a
        // path, so it cannot ask for arbitrary files on the server.
        var stored = await documents.GetFileAsync(id, fileId, ct);
        if (stored is null)
        {
            return Results.NotFound();
        }

        var stream = await storage.OpenReadAsync(stored.StoragePath, ct);
        return stream is null
            ? Results.Problem(title: "El archivo no está disponible en el servidor.", statusCode: StatusCodes.Status404NotFound)
            : Results.File(stream, stored.ContentType ?? "application/pdf", stored.OriginalName);
    }

    private static async Task<IResult> RemoveFileAsync(
        long id, long fileId, IDocumentRepository documents, DbSession session, CancellationToken ct)
    {
        if (!await documents.RemoveFileAsync(id, fileId, ct))
        {
            return Results.NotFound();
        }

        await session.CommitAsync(ct);
        return Results.NoContent();
    }

    // Every PDF starts with "%PDF-". Checking the content (not just the file name)
    // stops other file types renamed to .pdf. Rewinds the stream afterwards.
    private static async Task<bool> IsPdfAsync(Stream stream, CancellationToken ct)
    {
        var header = new byte[5];
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        stream.Position = 0;
        return read == 5 && header.AsSpan().SequenceEqual("%PDF-"u8);
    }
}
