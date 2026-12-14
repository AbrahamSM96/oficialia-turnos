using Oficialia.Migrator.Cleaning.Rules;

namespace Oficialia.Migrator.Cleaning;

// Factory pattern: the one place that knows which rules exist, in which order they
// run and what each one needs. The rest of the migrator just asks for "the rules".
public static class CleaningRuleFactory
{
    public static IReadOnlyList<ICleaningRule> Create(short year, TimeZoneInfo officeTimeZone, KnownCatalogIds catalogs) =>
    [
        // Order matters: DatesRule reads the Year set by TurnAndFolioRule.
        new TurnAndFolioRule(year),
        new DatesRule(officeTimeZone),
        new CatalogIdsRule(catalogs),
        new SenderRule(),
        new AssignmentRule(),
        new AnnexRule(),
        new FileLinksRule(),
        new TextFieldsRule(),
    ];
}
