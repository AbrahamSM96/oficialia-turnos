using System.Globalization;
using System.Text;
using Oficialia.Migrator.Legacy;
using Oficialia.Migrator.Cleaning;
using Oficialia.Migrator.Planning;

namespace Oficialia.Migrator.Reporting;

// Writes the files a person uses to review the migration (all in Spanish, for the
// office staff). The folder must be gitignored: the CSV contains personal data.
//   migration-report.md  summary: counts, issues grouped by type
//   flagged-rows.csv     one line per issue, pointing to the Access row and folio
//   names-review.csv     area / entity names that look like duplicates
public static class ReportWriter
{
    public static async Task WriteAsync(MigrationPlan plan, string directory, bool loaded)
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "migration-report.md"), BuildSummary(plan, loaded));

        // "Revisar" issues first, then by Access row.
        var flagged = plan.Rows
            .SelectMany(r => r.Issues.Select(i => (Row: r, Issue: i)))
            .OrderBy(x => x.Issue.Severity == IssueSeverity.Review ? 0 : 1)
            .ThenBy(x => x.Row.Raw.RowNumber)
            .Select(x => new object?[]
            {
                x.Row.Raw.RowNumber,
                x.Row.Draft.LegacyFolio,
                x.Row.Draft.TurnNumber,
                x.Issue.Severity == IssueSeverity.Review ? "Revisar" : "Info",
                x.Issue.Code,
                x.Issue.Message,
            });
        await Csv.WriteAsync(
            Path.Combine(directory, "flagged-rows.csv"),
            ["Fila_Access", "Folio_Access", "Turno", "Severidad", "Codigo", "Detalle"],
            flagged);

        // Last column is left empty for the reviewer to write "sí" or "no".
        await Csv.WriteAsync(
            Path.Combine(directory, "names-review.csv"),
            ["Tipo", "Nombre_A", "Nombre_B", "Letras_distintas", "Unir"],
            plan.NearDuplicates.Select(n => new object?[] { n.Kind, n.NameA, n.NameB, n.Distance, "" }));
    }

    private static string BuildSummary(MigrationPlan plan, bool loaded)
    {
        var rows = plan.Rows;
        var issues = rows.SelectMany(r => r.Issues).ToList();
        var sb = new StringBuilder();

        sb.AppendLine("# Reporte de migración del Access");
        sb.AppendLine();
        sb.AppendLine(loaded ? "Datos **cargados** en PostgreSQL." : "**Simulación** (--dry-run): no se escribió nada en la base de datos.");
        sb.AppendLine();
        sb.AppendLine("| Concepto | Cantidad |");
        sb.AppendLine("|---|---|");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Oficios leídos | {rows.Count} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Oficios sin problemas | {rows.Count(r => r.Issues.Count == 0)} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Oficios corregidos automáticamente (solo Info) | {rows.Count(r => r.Issues.Count > 0 && !r.NeedsReview)} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Oficios para revisar | {rows.Count(r => r.NeedsReview)} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Remitentes (de {plan.SenderMentions} capturas) | {plan.Senders.Count} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Dependencias que envían | {plan.Entities.Count} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Áreas internas | {plan.Units.Count} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Asignaciones (oficio → área) | {rows.Sum(r => r.Draft.Units.Count)} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Archivos escaneados enlazados | {rows.Sum(r => r.Draft.Files.Count)} |");
        sb.AppendLine(CultureInfo.InvariantCulture, $"| Nombres parecidos para confirmar | {plan.NearDuplicates.Count} |");
        sb.AppendLine();

        sb.AppendLine("## Problemas por tipo");
        sb.AppendLine();
        sb.AppendLine("| Severidad | Código | Oficios | Ejemplo |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var group in issues.GroupBy(i => (i.Severity, i.Code)).OrderBy(g => g.Key.Severity).ThenByDescending(g => g.Count()))
        {
            var severity = group.Key.Severity == IssueSeverity.Review ? "Revisar" : "Info";
            sb.AppendLine(CultureInfo.InvariantCulture, $"| {severity} | `{group.Key.Code}` | {group.Count()} | {group.First().Message.Replace("|", "/", StringComparison.Ordinal)} |");
        }

        sb.AppendLine();
        sb.AppendLine("## Áreas internas resultantes");
        sb.AppendLine();
        foreach (var unit in plan.Units)
        {
            var count = rows.Count(r => r.Draft.Units.Contains(unit));
            sb.AppendLine(CultureInfo.InvariantCulture, $"- {unit} ({count})");
        }

        sb.AppendLine();
        sb.AppendLine("Detalle por oficio: `flagged-rows.csv`. Nombres a confirmar: `names-review.csv`.");
        return sb.ToString();
    }
}
