using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Validation;

namespace Oficialia.Api.Features.Catalogs;

// /api/catalogs/... : read all catalogs (any logged-in user), add/edit items (admin).
// There is no DELETE: items used by old documents are deactivated (IsActive = false).
public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/catalogs").WithTags("Catalogs").RequireAuthorization();

        group.MapGet("/", async (ICatalogRepository catalogs, CancellationToken ct) =>
            Results.Ok(await catalogs.GetAllAsync(ct)));

        group.MapPost("/{catalog}", CreateAsync).RequireAuthorization(Policies.Admin);
        group.MapPut("/{catalog}/{id:int}", UpdateAsync).RequireAuthorization(Policies.Admin);
    }

    private static async Task<IResult> CreateAsync(
        string catalog, SaveCatalogItemRequest request, ICatalogRepository catalogs, DbSession session, CancellationToken ct)
    {
        if (!CatalogNames.All.Contains(catalog))
        {
            return Results.NotFound();
        }

        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var created = await catalogs.CreateAsync(catalog, request, ct);
        await session.CommitAsync(ct);
        return Results.Created($"/api/catalogs/{catalog}/{created.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        string catalog, int id, SaveCatalogItemRequest request, ICatalogRepository catalogs, DbSession session, CancellationToken ct)
    {
        if (!CatalogNames.All.Contains(catalog))
        {
            return Results.NotFound();
        }

        var errors = Validator.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var updated = await catalogs.UpdateAsync(catalog, id, request, ct);
        if (updated is null)
        {
            return Results.NotFound();
        }

        await session.CommitAsync(ct);
        return Results.Ok(updated);
    }
}
