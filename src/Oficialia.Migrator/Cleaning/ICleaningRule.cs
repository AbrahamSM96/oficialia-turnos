namespace Oficialia.Migrator.Cleaning;

// One cleaning rule from docs/legacy-analysis.md. Each rule reads part of the raw
// row, writes the clean value into the draft and reports issues.
//
// Strategy pattern: the migrator runs a list of ICleaningRule without knowing what
// each one does, so rules can be added, removed or tested one at a time.
public interface ICleaningRule
{
    void Apply(RowContext row);
}
