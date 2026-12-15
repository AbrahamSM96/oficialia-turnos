using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dapper;
using Oficialia.Api.Tests.Database;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Dashboard;
using Oficialia.Shared.Documents;

namespace Oficialia.Api.Tests.Api;

// Documents, files, senders and dashboard. All data is synthetic.
// The database is shared by every test of the run, so each test works in its OWN
// year (2100, 2101, ...) or with a unique search token: tests never see each
// other's documents, turn numbers or counts.
[Collection(DatabaseCollection.Name)]
public sealed class DocumentTests(PostgresFixture db) : ApiTestBase(db)
{
    private static int _nextYear = 2100;

    private static int NewYear() => Interlocked.Increment(ref _nextYear);

    // Noon in Mexico City on March 15 of the given year.
    private static DateTimeOffset ReceivedIn(int year) => new(year, 3, 15, 12, 0, 0, TimeSpan.FromHours(-6));

    private static SaveDocumentRequest NewDocument(int year, string summary = "Solicitud de prueba", params int[] unitIds) => new()
    {
        ReceivedAt = ReceivedIn(year),
        DocumentNumber = "OF-123/2026",
        Summary = summary,
        PriorityId = 1,
        SectorId = 18,
        Sender = new SenderInput { FirstName = "Persona", PaternalSurname = "Ficticia", Position = "Director" },
        Assignments = unitIds.Select(id => new AssignmentInput { OrganizationalUnitId = id }).ToList(),
    };

    private async Task<int> CreateUnitAsync()
    {
        await using var conn = await Db.DataSource.OpenConnectionAsync();
        return await conn.ExecuteScalarAsync<int>(
            "INSERT INTO organizational_unit (name) VALUES (@name) RETURNING id", new { name = Unique("Área") });
    }

    private static async Task<DocumentDto> CreateAsync(HttpClient client, SaveDocumentRequest request)
    {
        var response = await client.PostAsJsonAsync("/api/documents", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>())!;
    }

    // ------------------------------------------------------------ create / edit

    [Fact]
    public async Task Turn_numbers_are_consecutive_per_year_and_folio_follows_them()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var year = NewYear();

        var first = await CreateAsync(client, NewDocument(year));
        var second = await CreateAsync(client, NewDocument(year));

        Assert.Equal(1, first.TurnNumber);
        Assert.Equal(2, second.TurnNumber);
        Assert.Equal($"0002-{year}", second.Folio);
        Assert.Equal(year, second.Year);
    }

    [Fact]
    public async Task Document_with_areas_is_assigned_and_its_creation_is_audited()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var unit = await CreateUnitAsync();

        var document = await CreateAsync(client, NewDocument(NewYear(), "Con área", unit));

        Assert.Equal(DocumentStatus.Assigned, document.Status);
        Assert.NotNull(document.AssignedAt);
        Assert.Equal(unit, Assert.Single(document.Assignments).OrganizationalUnitId);
        await using var conn = await Db.DataSource.OpenConnectionAsync();
        var audited = await conn.ExecuteScalarAsync<int>(
            "SELECT count(*) FROM audit_log WHERE entity = 'document' AND entity_id = @id AND action = 'insert' AND app_user_id IS NOT NULL",
            new { id = document.Id });
        Assert.Equal(1, audited);
    }

    [Fact]
    public async Task Invalid_document_returns_validation_errors()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);

        var response = await client.PostAsJsonAsync("/api/documents", new SaveDocumentRequest());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("ReceivedAt", body, StringComparison.Ordinal);
        Assert.Contains("Summary", body, StringComparison.Ordinal);
        Assert.Contains("Sender", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unknown_catalog_value_returns_400()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var request = NewDocument(NewYear());
        request.SectorId = 99_999;

        var response = await client.PostAsJsonAsync("/api/documents", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Edit_replaces_areas_and_never_changes_the_folio()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var (a, b, c) = (await CreateUnitAsync(), await CreateUnitAsync(), await CreateUnitAsync());
        var year = NewYear();
        var created = await CreateAsync(client, NewDocument(year, "Original", a, b));

        var edit = NewDocument(year, "Editado", b, c);
        var response = await client.PutAsJsonAsync($"/api/documents/{created.Id}", edit);
        var updated = (await response.Content.ReadFromJsonAsync<DocumentDto>())!;

        Assert.Equal("Editado", updated.Summary);
        Assert.Equal(created.Folio, updated.Folio);
        Assert.Equal(new[] { b, c }.Order(), updated.Assignments.Select(x => x.OrganizationalUnitId).Order());
    }

    [Fact]
    public async Task Existing_sender_is_reused_and_its_contact_data_updated()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var year = NewYear();
        var first = await CreateAsync(client, NewDocument(year));

        var second = NewDocument(year);
        second.Sender = new SenderInput { Id = first.Sender!.Id, FirstName = "Persona", PaternalSurname = "Ficticia", Phone = "7711234567" };
        var created = await CreateAsync(client, second);

        Assert.Equal(first.Sender.Id, created.Sender!.Id);
        Assert.Equal("7711234567", created.Sender.Phone);
    }

    // ------------------------------------------------------------ status / review

    [Fact]
    public async Task Document_can_be_closed_and_reopened()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var unit = await CreateUnitAsync();
        var document = await CreateAsync(client, NewDocument(NewYear(), "Cerrar", unit));

        var closed = await (await client.PostAsJsonAsync($"/api/documents/{document.Id}/status",
            new ChangeStatusRequest { Status = DocumentStatus.Closed })).Content.ReadFromJsonAsync<DocumentDto>();
        var reopened = await (await client.PostAsJsonAsync($"/api/documents/{document.Id}/status",
            new ChangeStatusRequest { Status = DocumentStatus.Open })).Content.ReadFromJsonAsync<DocumentDto>();

        Assert.Equal(DocumentStatus.Closed, closed!.Status);
        Assert.Equal(DocumentStatus.Assigned, reopened!.Status); // it has an area
    }

    [Fact]
    public async Task Review_flag_is_kept_on_edit_and_cleared_only_when_marked_reviewed()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var year = NewYear();
        var created = await CreateAsync(client, NewDocument(year));
        await using (var conn = await Db.DataSource.OpenConnectionAsync())
        {
            // Simulates a migrated document flagged for review.
            await conn.ExecuteAsync("UPDATE document SET needs_review = true WHERE id = @id", new { id = created.Id });
        }

        var edit = NewDocument(year, "Sin marcar");
        var stillFlagged = await (await client.PutAsJsonAsync($"/api/documents/{created.Id}", edit)).Content.ReadFromJsonAsync<DocumentDto>();
        edit.MarkReviewed = true;
        var reviewed = await (await client.PutAsJsonAsync($"/api/documents/{created.Id}", edit)).Content.ReadFromJsonAsync<DocumentDto>();

        Assert.True(stillFlagged!.NeedsReview);
        Assert.False(reviewed!.NeedsReview);
    }

    // ------------------------------------------------------------ list / search

    [Fact]
    public async Task Search_ignores_accents_and_results_are_paged()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var token = Unique("tok");
        var year = NewYear();
        for (var i = 0; i < 3; i++)
        {
            await CreateAsync(client, NewDocument(year, $"Petición de Ángel {token}"));
        }

        var search = Uri.EscapeDataString($"angel {token}");
        var page1 = await client.GetFromJsonAsync<PagedResult<DocumentListItemDto>>($"/api/documents?search={search}&pageSize=2&page=1");
        var page2 = await client.GetFromJsonAsync<PagedResult<DocumentListItemDto>>($"/api/documents?search={search}&pageSize=2&page=2");

        Assert.Equal(3, page1!.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Single(page2!.Items);
        Assert.Equal("Persona Ficticia", page1.Items[0].SenderName);
    }

    // Many real documents name the institution only in the sender's area or position.
    [Fact]
    public async Task Search_also_covers_the_sender_area_and_position()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var token = Unique("tribunal");
        var byArea = NewDocument(NewYear());
        byArea.Sender.Area = $"Área {token}";
        var byPosition = NewDocument(NewYear());
        byPosition.Sender.Position = $"Secretario {token}";
        await CreateAsync(client, byArea);
        await CreateAsync(client, byPosition);

        var result = await client.GetFromJsonAsync<PagedResult<DocumentListItemDto>>(
            $"/api/documents?search={Uri.EscapeDataString(token)}");

        Assert.Equal(2, result!.TotalCount);
    }

    [Fact]
    public async Task List_can_be_filtered_by_area_and_year()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var unit = await CreateUnitAsync();
        var year = NewYear();
        await CreateAsync(client, NewDocument(year, "Con área", unit));
        await CreateAsync(client, NewDocument(year, "Sin área"));

        var result = await client.GetFromJsonAsync<PagedResult<DocumentListItemDto>>(
            $"/api/documents?organizationalUnitId={unit}&year={year}");

        var item = Assert.Single(result!.Items);
        Assert.Equal("Con área", item.Summary);
    }

    [Fact]
    public async Task Sender_search_ignores_accents()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var surname = "Núñez" + Guid.NewGuid().ToString("N")[..6];
        var request = NewDocument(NewYear());
        request.Sender = new SenderInput { FirstName = "Prueba", PaternalSurname = surname };
        await CreateAsync(client, request);

        var found = await client.GetFromJsonAsync<List<SenderDto>>($"/api/senders?search={Uri.EscapeDataString(surname.Replace('ú', 'u'))}");

        Assert.Equal(surname, Assert.Single(found!).PaternalSurname);
    }

    // ------------------------------------------------------------ files

    [Fact]
    public async Task Pdf_upload_is_stored_with_the_folio_name_and_can_be_downloaded()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var document = await CreateAsync(client, NewDocument(NewYear()));
        var pdf = "%PDF-1.4\n% contenido de prueba\n"u8.ToArray();

        var upload = await client.PostAsync($"/api/documents/{document.Id}/files", PdfForm(FileKind.Scan, pdf));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var file = (await upload.Content.ReadFromJsonAsync<DocumentFileDto>())!;

        Assert.Equal($"{document.Folio}.pdf", file.OriginalName);
        Assert.True(File.Exists(Path.Combine(Factory.StorageRoot, document.Year.ToString(), "OFICIOS", file.OriginalName!)));
        var downloaded = await client.GetByteArrayAsync($"/api/documents/{document.Id}/files/{file.Id}");
        Assert.Equal(pdf, downloaded);
    }

    [Fact]
    public async Task Non_pdf_upload_is_rejected()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var document = await CreateAsync(client, NewDocument(NewYear()));

        var response = await client.PostAsync($"/api/documents/{document.Id}/files", PdfForm(FileKind.Scan, "no soy un pdf"u8.ToArray()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static MultipartFormDataContent PdfForm(string kind, byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent
        {
            { new StringContent(kind), "kind" },
            { file, "file", "escaneo.pdf" },
        };
    }

    // ------------------------------------------------------------ dashboard

    [Fact]
    public async Task Dashboard_counts_the_documents_of_the_year()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);
        var unit = await CreateUnitAsync();
        var year = NewYear();
        await CreateAsync(client, NewDocument(year, "Asignado", unit));
        await CreateAsync(client, NewDocument(year, "Pendiente"));

        var dashboard = await client.GetFromJsonAsync<DashboardDto>($"/api/dashboard?year={year}");

        Assert.Equal(2, dashboard!.ReceivedThisYear);
        Assert.Equal(1, dashboard.PendingAssignment);
        Assert.Equal(1, Assert.Single(dashboard.ByUnit).Count);
        Assert.Equal("PETICIONES CIUDADANAS", Assert.Single(dashboard.BySector).Label);
        var month = Assert.Single(dashboard.ByMonth);
        Assert.Equal(("03", 2), (month.Label, month.Count));
    }
}
