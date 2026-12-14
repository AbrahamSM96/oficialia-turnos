namespace Oficialia.Migrator.Legacy;

// Where legacy rows come from. An interface (a contract with no code) lets the
// migrator work with any source: the real .accdb in production, a fake list of rows
// in tests. Strategy pattern: the reading algorithm can be swapped without touching
// the rest of the migrator.
public interface ILegacySource
{
    Task<IReadOnlyList<LegacyRow>> ReadRowsAsync(CancellationToken cancellationToken);
}
