namespace Oficialia.Migrator.Cleaning;

// Ids that exist in each target catalog table. Loaded from PostgreSQL before cleaning
// (the seed in V002 kept the legacy ids), so CatalogIdsRule can tell valid legacy ids
// from unknown ones. Tests build it by hand.
public sealed class KnownCatalogIds
{
    private readonly Dictionary<string, HashSet<int>> _idsByTable = [];

    public void Add(string table, IEnumerable<int> ids) => _idsByTable[table] = [.. ids];

    public bool Contains(string table, int id) => _idsByTable.TryGetValue(table, out var ids) && ids.Contains(id);
}
