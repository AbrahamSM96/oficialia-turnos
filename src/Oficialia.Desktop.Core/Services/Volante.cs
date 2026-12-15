using System.Globalization;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Documents;

namespace Oficialia.Desktop.Core.Services;

// The routing slip ("volante de turno"), as ready-to-print texts. Empty data is "".
public sealed record Volante
{
    public required string Folio { get; init; }
    public required string Turn { get; init; }
    public required string Priority { get; init; }
    public required string DocumentNumber { get; init; }
    public required string DocumentDate { get; init; }
    public required string ReceivedDate { get; init; }
    public required string AssignedDate { get; init; }
    public required string SenderName { get; init; }
    public required string SenderPosition { get; init; }
    public required string SenderEntity { get; init; }
    public required string SenderArea { get; init; }
    public required string SenderPhone { get; init; }
    public required string Summary { get; init; }
    public required string Annexes { get; init; }
    public required IReadOnlyList<VolanteUnit> Units { get; init; }

    public required int Year { get; init; }

    // Official phrase of the year ("2026, Año de…"); "" for years without one configured.
    public required string Motto { get; init; }
}

public sealed record VolanteUnit(string Name, string Instruction);

// Shows the slip on screen, to print it or save it as PDF. Implemented with WPF.
public interface IVolanteService
{
    void Show(Volante volante);
}

// Official phrase of each year, from appsettings.json: { "2026": "…" }.
public sealed record YearMottos(IReadOnlyDictionary<string, string> ByYear);

// Builds the slip from a saved document. Always generated on demand, so it never differs
// from the data (the Access version kept copies as PDF files).
public sealed class VolanteBuilder(CatalogCache catalogs, YearMottos mottos)
{
    public Volante Build(DocumentDto d) => new()
    {
        Folio = d.Folio ?? UiText.NoFolio,
        Turn = d.TurnNumber?.ToString("0000", CultureInfo.InvariantCulture) ?? "",
        Priority = catalogs.All(CatalogNames.Priority).FirstOrDefault(p => p.Id == d.PriorityId)?.Name ?? "",
        DocumentNumber = d.DocumentNumber ?? "",
        DocumentDate = d.DocumentDate?.ToString(OfficeTime.DateFormat, CultureInfo.InvariantCulture) ?? "",
        ReceivedDate = OfficeTime.FormatDate(d.ReceivedAt),
        AssignedDate = OfficeTime.FormatDate(d.AssignedAt),
        SenderName = UiText.Join(" ", d.Sender?.FirstName, d.Sender?.PaternalSurname, d.Sender?.MaternalSurname),
        SenderPosition = d.Sender?.Position ?? "",
        SenderEntity = d.Sender?.ExternalEntityName ?? "",
        SenderArea = d.Sender?.Area ?? "",
        SenderPhone = d.Sender?.Phone ?? "",
        Summary = d.Summary ?? "",
        Annexes = UiText.Join(" · ", d.AnnexPages is { } pages ? string.Format(CultureInfo.InvariantCulture, UiText.Pages, pages) : null, d.AnnexNote),
        Units = d.Assignments.ConvertAll(a => new VolanteUnit(a.OrganizationalUnitName, a.Instruction ?? "")),
        Year = d.Year,
        Motto = mottos.ByYear.GetValueOrDefault(d.Year.ToString(CultureInfo.InvariantCulture)) ?? "",
    };
}
