using Dapper;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Catalogs;

namespace Oficialia.Api.Features.Catalogs;

public interface ICatalogRepository
{
    // Every catalog with ALL its items (active and inactive: old documents still show
    // inactive values; the client only offers active ones for new documents).
    Task<Dictionary<string, List<CatalogItemDto>>> GetAllAsync(CancellationToken ct);
    Task<CatalogItemDto?> GetAsync(string catalog, int id, CancellationToken ct);
    Task<CatalogItemDto> CreateAsync(string catalog, SaveCatalogItemRequest request, CancellationToken ct);
    Task<CatalogItemDto?> UpdateAsync(string catalog, int id, SaveCatalogItemRequest request, CancellationToken ct);
}

// All catalog tables share the same columns (see V001), so one class serves all of
// them. The table name is put into the SQL text, which is only safe because it is
// checked against the fixed list CatalogNames.All first (never raw user input).
public sealed class CatalogRepository(DbSession session) : ICatalogRepository
{
    private const string Columns = "id, name, sort_order, is_active";

    public async Task<Dictionary<string, List<CatalogItemDto>>> GetAllAsync(CancellationToken ct)
    {
        // One query for all catalogs: SELECT 'region' AS catalog, ... UNION ALL SELECT 'sector' ...
        var sql = string.Join("\nUNION ALL\n", CatalogNames.All.Select(t => $"SELECT '{t}' AS catalog, {Columns} FROM {t}"))
                  + "\nORDER BY catalog, sort_order, name";

        var conn = await session.ConnectionAsync(ct);
        var rows = await conn.QueryAsync<CatalogRow>(new CommandDefinition(sql, transaction: session.Transaction, cancellationToken: ct));

        // Every catalog appears in the result, even if it has no items yet.
        var result = CatalogNames.All.ToDictionary(c => c, _ => new List<CatalogItemDto>());
        foreach (var row in rows)
        {
            result[row.Catalog].Add(row.ToDto());
        }

        return result;
    }

    public async Task<CatalogItemDto?> GetAsync(string catalog, int id, CancellationToken ct)
    {
        var conn = await session.ConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<CatalogItemDto>(new CommandDefinition(
            $"SELECT {Columns} FROM {Table(catalog)} WHERE id = @id", new { id }, session.Transaction, cancellationToken: ct));
    }

    public async Task<CatalogItemDto> CreateAsync(string catalog, SaveCatalogItemRequest request, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        return await conn.QuerySingleAsync<CatalogItemDto>(new CommandDefinition(
            $"""
            INSERT INTO {Table(catalog)} (name, sort_order, is_active)
            VALUES (@Name, @SortOrder, @IsActive)
            RETURNING {Columns}
            """,
            new { Name = request.Name.Trim(), request.SortOrder, request.IsActive },
            session.Transaction, cancellationToken: ct));
    }

    public async Task<CatalogItemDto?> UpdateAsync(string catalog, int id, SaveCatalogItemRequest request, CancellationToken ct)
    {
        var conn = await session.BeginAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<CatalogItemDto>(new CommandDefinition(
            $"""
            UPDATE {Table(catalog)} SET name = @Name, sort_order = @SortOrder, is_active = @IsActive
            WHERE id = @id
            RETURNING {Columns}
            """,
            new { id, Name = request.Name.Trim(), request.SortOrder, request.IsActive },
            session.Transaction, cancellationToken: ct));
    }

    // Guard: only known catalog names can ever reach the SQL text.
    private static string Table(string catalog) =>
        CatalogNames.All.Contains(catalog) ? catalog : throw new ArgumentException($"Unknown catalog '{catalog}'.", nameof(catalog));

    // Row shape of the UNION query (catalog name + item).
    private sealed class CatalogRow
    {
        public string Catalog { get; set; } = "";
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }

        public CatalogItemDto ToDto() => new() { Id = Id, Name = Name, SortOrder = SortOrder, IsActive = IsActive };
    }
}
