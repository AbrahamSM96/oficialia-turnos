using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Documents;

namespace Oficialia.Desktop.Core.ViewModels.Pages;

// One row of the document grid: the API's data already converted to the texts people read.
// Formatting here (and not in XAML) keeps it testable and the grid cheap to draw.
public sealed class DocumentRow(DocumentListItemDto item)
{
    public long Id { get; } = item.Id;

    public string Folio { get; } = item.Folio ?? "—";

    public string ReceivedDate { get; } = OfficeTime.FormatDate(item.ReceivedAt);

    public string DocumentNumber { get; } = item.DocumentNumber ?? "";

    // Person who sent it; some documents only have the institution.
    public string Sender { get; } =
        !string.IsNullOrWhiteSpace(item.SenderName) ? item.SenderName! : item.ExternalEntityName ?? "";

    public string Summary { get; } = item.Summary ?? "";

    public string Units { get; } = item.Units ?? "";

    // Code ("received") chooses the badge color; text ("Por turnar") is what people read.
    public string Status { get; } = item.Status;

    public string StatusText { get; } = UiText.StatusName(item.Status);

    public bool NeedsReview { get; } = item.NeedsReview;
}
