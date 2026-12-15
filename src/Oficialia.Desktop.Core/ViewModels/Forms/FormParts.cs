using CommunityToolkit.Mvvm.ComponentModel;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels.Pages;
using Oficialia.Shared.Documents;

namespace Oficialia.Desktop.Core.ViewModels.Forms;

// Small pieces the document form is built from.

// One combo box fed by a catalog: its options and the chosen one.
public sealed partial class CatalogPicker(CatalogCache catalogs, string catalog) : ObservableObject
{
    private static readonly CatalogOption None = new(null, UiText.NoSelection);

    [ObservableProperty]
    private IReadOnlyList<CatalogOption> _options = Build(catalogs, catalog, null);

    [ObservableProperty]
    private CatalogOption? _selected = None;

    public int? SelectedId => Selected?.Id;

    // false for catalogs nobody has filled yet: the form hides their field.
    public bool HasOptions => Options.Count > 1;

    // Chooses the saved value. A value deactivated since then is still offered, so
    // opening and saving an old document never loses it.
    public void Select(int? id)
    {
        Options = Build(catalogs, catalog, id);
        Selected = Options.FirstOrDefault(o => o.Id == id) ?? None;
    }

    private static List<CatalogOption> Build(CatalogCache catalogs, string catalog, int? currentId) =>
    [
        None,
        .. catalogs.All(catalog).Where(i => i.IsActive || i.Id == currentId).Select(i => new CatalogOption(i.Id, i.Name)),
    ];
}

// Error text of each field. XAML reads it with {Binding Errors[Summary]}; a field without
// errors gives null. Replacing the whole object refreshes every field at once.
public sealed class FieldErrors(IEnumerable<KeyValuePair<string, string[]>> errors)
{
    public static readonly FieldErrors Empty = new([]);

    private readonly Dictionary<string, string> _messages = errors
        .Where(e => e.Value.Length > 0)
        .ToDictionary(e => e.Key, e => e.Value[0], StringComparer.OrdinalIgnoreCase);

    public string? this[string field] => _messages.GetValueOrDefault(field);

    public int Count => _messages.Count;

    public string? First => _messages.Values.FirstOrDefault();
}

// One area the document is assigned ("turnado") to.
public sealed partial class AssignmentItem(int unitId, string name, string? instruction) : ObservableObject
{
    public int UnitId { get; } = unitId;

    public string Name { get; } = name;

    [ObservableProperty]
    private string _instruction = instruction ?? "";
}

// A PDF of the document: already on the server (Id) or chosen and waiting for "Guardar" (LocalPath).
public sealed class FileItem
{
    private FileItem(string kind, string name) => (Kind, Name) = (kind, name);

    public string Kind { get; }

    public string Name { get; }

    public long? Id { get; private init; }

    public string? LocalPath { get; private init; }

    public bool IsReachable { get; private init; } = true;

    public string KindText => Kind == FileKind.Scan ? UiText.FileScan : UiText.FileAcknowledgment;

    public string Note => LocalPath is not null ? UiText.FilePending : IsReachable ? "" : UiText.FileUnreachable;

    public static FileItem Saved(DocumentFileDto file) =>
        new(file.Kind, file.OriginalName ?? UiText.FileUnnamed) { Id = file.Id, IsReachable = file.IsReachable };

    public static FileItem Pending(string kind, string path) => new(kind, Path.GetFileName(path)) { LocalPath = path };
}

// A registered sender offered by the search.
public sealed class SenderResult(SenderDto sender)
{
    public SenderDto Sender { get; } = sender;

    public string Name { get; } = UiText.Join(" ", sender.FirstName, sender.PaternalSurname, sender.MaternalSurname);

    public string Detail { get; } = UiText.Join(" · ", sender.Position, sender.ExternalEntityName, sender.Area);
}
