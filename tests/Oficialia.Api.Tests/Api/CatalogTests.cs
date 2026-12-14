using System.Net;
using System.Net.Http.Json;
using Dapper;
using Oficialia.Api.Tests.Database;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Catalogs;

namespace Oficialia.Api.Tests.Api;

// Note: these tests only CREATE items in organizational_unit, because SchemaTests
// count the seeded rows of the other catalogs in the same shared database.
[Collection(DatabaseCollection.Name)]
public sealed class CatalogTests(PostgresFixture db) : ApiTestBase(db)
{
    [Fact]
    public async Task Any_logged_in_user_gets_every_catalog_in_one_call()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);

        var catalogs = await client.GetFromJsonAsync<Dictionary<string, List<CatalogItemDto>>>("/api/catalogs");

        Assert.NotNull(catalogs);
        Assert.Equal(CatalogNames.All.Count, catalogs.Count);
        Assert.Equal(84, catalogs[CatalogNames.Municipality].Count);
        Assert.Equal(["Normal", "Alta", "Muy alta"], catalogs[CatalogNames.Priority].Select(p => p.Name)); // sort_order
    }

    [Fact]
    public async Task Capturista_cannot_add_catalog_items()
    {
        using var client = await LoggedInClientAsync(Roles.Capturista);

        var response = await client.PostAsJsonAsync($"/api/catalogs/{CatalogNames.OrganizationalUnit}", new SaveCatalogItemRequest { Name = "Área X" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Admin_adds_and_edits_an_item_and_both_changes_are_audited()
    {
        using var admin = await LoggedInClientAsync(Roles.Admin);
        var name = Unique("Área");

        var created = await (await admin.PostAsJsonAsync($"/api/catalogs/{CatalogNames.OrganizationalUnit}",
            new SaveCatalogItemRequest { Name = name })).Content.ReadFromJsonAsync<CatalogItemDto>();
        var updated = await (await admin.PutAsJsonAsync($"/api/catalogs/{CatalogNames.OrganizationalUnit}/{created!.Id}",
            new SaveCatalogItemRequest { Name = name, IsActive = false })).Content.ReadFromJsonAsync<CatalogItemDto>();

        Assert.False(updated!.IsActive);
        await using var conn = await Db.DataSource.OpenConnectionAsync();
        var actions = await conn.QueryAsync<string>(
            "SELECT action FROM audit_log WHERE entity = 'organizational_unit' AND entity_id = @id ORDER BY id", new { id = created.Id });
        Assert.Equal(["insert", "update"], actions);
    }

    [Fact]
    public async Task Duplicate_name_ignoring_case_returns_409()
    {
        using var admin = await LoggedInClientAsync(Roles.Admin);
        var name = Unique("Área");
        var url = $"/api/catalogs/{CatalogNames.OrganizationalUnit}";

        (await admin.PostAsJsonAsync(url, new SaveCatalogItemRequest { Name = name })).EnsureSuccessStatusCode();
        var second = await admin.PostAsJsonAsync(url, new SaveCatalogItemRequest { Name = name.ToUpperInvariant() });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Unknown_catalog_returns_404()
    {
        using var admin = await LoggedInClientAsync(Roles.Admin);

        var response = await admin.PostAsJsonAsync("/api/catalogs/app_user", new SaveCatalogItemRequest { Name = "x" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Running_migrations_again_applies_nothing()
    {
        var applied = await Db.NewMigrationRunner().RunAsync(CancellationToken.None);

        Assert.Empty(applied);
    }
}
