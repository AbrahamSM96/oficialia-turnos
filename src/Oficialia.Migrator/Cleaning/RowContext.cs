using Oficialia.Migrator.Legacy;

namespace Oficialia.Migrator.Cleaning;

// Everything about one row while it travels through the cleaning rules:
// the raw input, the clean output being built, and the problems found on the way.
public sealed class RowContext(LegacyRow raw)
{
    public LegacyRow Raw { get; } = raw;
    public DocumentDraft Draft { get; } = new();
    public List<Issue> Issues { get; } = [];

    // True when at least one issue needs a person to look at it.
    public bool NeedsReview => Issues.Exists(i => i.Severity == IssueSeverity.Review);

    public void Info(string code, string message) => Issues.Add(new Issue(IssueSeverity.Info, code, message));

    public void Review(string code, string message) => Issues.Add(new Issue(IssueSeverity.Review, code, message));
}
