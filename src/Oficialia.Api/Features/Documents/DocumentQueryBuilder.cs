using Dapper;
using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Documents;

namespace Oficialia.Api.Features.Documents;

// Builder pattern: turns the optional filters of a DocumentQuery into one SQL WHERE
// clause plus its parameters, step by step. Each filter is added only when present.
// User values ALWAYS travel as parameters (@search, @sectorId...), never inside the
// SQL text, so they cannot inject SQL. The ORDER BY comes from a fixed whitelist.
public sealed class DocumentQueryBuilder
{
    public const int MaxPageSize = 100;

    // Columns the client may sort by (anything else falls back to received_at).
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["receivedAt"] = "d.received_at",
        ["folio"] = "d.year, d.turn_number",
        ["documentDate"] = "d.document_date",
    };

    private readonly List<string> _conditions = [];
    private readonly DynamicParameters _parameters = new();
    private string _orderBy = "d.received_at DESC";
    private int _page = 1;
    private int _pageSize = 50;

    public static DocumentQueryBuilder From(DocumentQuery query) => new DocumentQueryBuilder()
        .Search(query.Search)
        .ReceivedBetween(query.From, query.To)
        .Equal("d.year", "year", query.Year)
        .Equal("d.sector_id", "sectorId", query.SectorId)
        .Equal("d.municipality_id", "municipalityId", query.MunicipalityId)
        .Equal("d.priority_id", "priorityId", query.PriorityId)
        .Equal("d.status", "status", query.Status)
        .Equal("d.needs_review", "needsReview", query.NeedsReview)
        .AssignedTo(query.OrganizationalUnitId)
        .OrderBy(query.SortBy, query.SortDescending ?? true)
        .Paging(query.Page ?? 1, query.PageSize ?? 50);

    // Free text over folio, document number, summary, sender (with position and area: many
    // legacy rows name the institution only there) and entity, ignoring
    // accents and case (unaccent, see V003).
    public DocumentQueryBuilder Search(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return this;
        }

        // Escape LIKE wildcards typed by the user so "50%" searches for "50%".
        var escaped = text.Trim().Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal).Replace("_", @"\_", StringComparison.Ordinal);
        _parameters.Add("search", $"%{escaped}%");
        _conditions.Add(
            """
            unaccent(lower(concat_ws(' ', d.folio, d.document_number, d.summary,
                s.first_name, s.paternal_surname, s.maternal_surname, s.position, s.area, e.name)))
            LIKE unaccent(lower(@search))
            """);
        return this;
    }

    // From/To are local calendar days; To includes the whole day.
    public DocumentQueryBuilder ReceivedBetween(DateTime? from, DateTime? to)
    {
        if (from is not null)
        {
            _parameters.Add("fromUtc", OfficeClock.StartOfDayUtc(from.Value));
            _conditions.Add("d.received_at >= @fromUtc");
        }

        if (to is not null)
        {
            _parameters.Add("toUtc", OfficeClock.StartOfDayUtc(to.Value.AddDays(1)));
            _conditions.Add("d.received_at < @toUtc");
        }

        return this;
    }

    // "column = @param" when the value is present.
    public DocumentQueryBuilder Equal<T>(string column, string parameter, T? value)
    {
        if (value is null || (value is string s && string.IsNullOrWhiteSpace(s)))
        {
            return this;
        }

        _parameters.Add(parameter, value);
        _conditions.Add($"{column} = @{parameter}");
        return this;
    }

    public DocumentQueryBuilder AssignedTo(int? organizationalUnitId)
    {
        if (organizationalUnitId is null)
        {
            return this;
        }

        _parameters.Add("unitId", organizationalUnitId);
        _conditions.Add(
            "EXISTS (SELECT 1 FROM document_assignment a WHERE a.document_id = d.id AND a.organizational_unit_id = @unitId)");
        return this;
    }

    public DocumentQueryBuilder OrderBy(string? sortBy, bool descending)
    {
        var columns = sortBy is not null && SortColumns.TryGetValue(sortBy, out var c) ? c : SortColumns["receivedAt"];
        var direction = descending ? "DESC" : "ASC";
        // Applies the direction to each column; NULLS LAST keeps empty values at the end.
        // d.id breaks ties so paging is stable.
        _orderBy = string.Join(", ", columns.Split(", ").Select(col => $"{col} {direction} NULLS LAST")) + $", d.id {direction}";
        return this;
    }

    public DocumentQueryBuilder Paging(int page, int pageSize)
    {
        _page = Math.Max(1, page);
        _pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        return this;
    }

    public int Page => _page;

    public int PageSize => _pageSize;

    public DynamicParameters Parameters => _parameters;

    public string Where => _conditions.Count == 0 ? "" : "WHERE " + string.Join("\n  AND ", _conditions);

    public string OrderByClause => $"ORDER BY {_orderBy}";

    public string Limit
    {
        get
        {
            _parameters.Add("limit", _pageSize);
            _parameters.Add("offset", (_page - 1) * _pageSize);
            return "LIMIT @limit OFFSET @offset";
        }
    }
}
