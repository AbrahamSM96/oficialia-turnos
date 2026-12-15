// Entry point of the one-off migration tool: Access (.accdb) -> PostgreSQL.
//
// Usage (from the repo root):
//   dotnet run --project src/Oficialia.Migrator -- \
//       --accdb legacy/oficialiaBienestar-2026.accdb --year 2026 \
//       --connection "Host=localhost;Port=5435;Database=oficialia;Username=oficialia;Password=oficialia_dev" \
//       [--report reports] [--dry-run]
//
// --dry-run cleans everything and writes the report, but does not touch the database
// beyond reading the catalog ids. Always run it first and review the report.

using Oficialia.Migrator.Cleaning;
using Oficialia.Migrator.Legacy;
using Oficialia.Migrator.Loading;
using Oficialia.Migrator.Planning;
using Oficialia.Migrator.Reporting;

var options = ParseArgs(args);
if (options is null)
{
    Console.Error.WriteLine("Usage: --accdb <file> --year <yyyy> --connection <conn string> [--report <dir>] [--dry-run]");
    return 1;
}

using var cancel = new CancellationTokenSource();
// Ctrl+C cancels cleanly instead of killing the process mid-transaction.
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };

var loader = new PostgresLoader(options.Connection);
var officeTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

Console.WriteLine($"Reading {options.Accdb}...");
// Strategy pattern: same rows, read with the tool each operating system has.
ILegacySource source = OperatingSystem.IsWindows()
    ? new AccessDriverSource(options.Accdb)
    : new MdbExportSource(options.Accdb);
var legacyRows = await source.ReadRowsAsync(cancel.Token);
Console.WriteLine($"  {legacyRows.Count} rows.");

Console.WriteLine("Cleaning...");
var catalogs = await loader.ReadCatalogIdsAsync(cancel.Token);
var rules = CleaningRuleFactory.Create(options.Year, officeTimeZone, catalogs);
var plan = new MigrationPlanner(rules).Plan(legacyRows);
Console.WriteLine($"  {plan.Rows.Count(r => r.NeedsReview)} rows need review.");

if (!options.DryRun)
{
    Console.WriteLine("Loading into PostgreSQL (one transaction)...");
    await loader.LoadAsync(plan, cancel.Token);
}

await ReportWriter.WriteAsync(plan, options.ReportDir, loaded: !options.DryRun);
Console.WriteLine($"Report written to {Path.GetFullPath(options.ReportDir)}");
return 0;

// Minimal "--name value" parser; returns null when a required option is missing.
static Options? ParseArgs(string[] args)
{
    string? Value(string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    var accdb = Value("--accdb");
    var connection = Value("--connection");
    if (accdb is null || connection is null || !short.TryParse(Value("--year"), out var year))
    {
        return null;
    }

    return new Options(accdb, year, connection, Value("--report") ?? "reports", args.Contains("--dry-run"));
}

internal sealed record Options(string Accdb, short Year, string Connection, string ReportDir, bool DryRun);
