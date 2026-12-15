using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels.Forms;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Validation;

namespace Oficialia.Desktop.Core.ViewModels.Pages;

// A catalog the admin can edit: Code = name in the API, Name = what people read.
public sealed record CatalogChoice(string Code, string Name);

// Catálogos (admin only): the options of the form's combo boxes.
// [ table of items | editor of one item ]. Choosing a row loads it in the editor; "Nuevo"
// empties it. Nothing is deleted: old documents use those items, so they are deactivated.
public sealed partial class CatalogsPageViewModel : PageViewModel
{
    private readonly IApiClient _api;
    private readonly CatalogCache _cache;
    private readonly IDialogService _dialogs;

    public CatalogsPageViewModel(IApiClient api, CatalogCache cache, IDialogService dialogs)
    {
        _api = api;
        _cache = cache;
        _dialogs = dialogs;
        _selectedCatalog = Catalogs[0];
    }

    public override string Title => UiText.NavCatalogs;

    // "program" is not here: no screen uses it.
    public IReadOnlyList<CatalogChoice> Catalogs { get; } =
    [
        new(CatalogNames.OrganizationalUnit, "Áreas a las que se turna"),
        new(CatalogNames.ExternalEntity, "Unidades administrativas que envían"),
        new(CatalogNames.Recipient, "Destinatarios"),
        new(CatalogNames.Priority, "Prioridades"),
        new(CatalogNames.Sector, "Sectores"),
        new(CatalogNames.RequestType, "Tipos de solicitud"),
        new(CatalogNames.Region, "Regiones"),
        new(CatalogNames.Municipality, "Municipios"),
        new(CatalogNames.ReceptionChannel, "Vías de recepción"),
        new(CatalogNames.ReceptionType, "Tipos de recepción"),
        new(CatalogNames.RequestKind, "Peticiones"),
    ];

    [ObservableProperty]
    private CatalogChoice _selectedCatalog;

    [ObservableProperty]
    private IReadOnlyList<CatalogItemDto> _items = [];

    // The row being edited; null = a new item.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorTitle))]
    private CatalogItemDto? _selectedItem;

    public string EditorTitle => SelectedItem is null ? UiText.NewItem : UiText.EditItem;

    // ---- editor fields ----

    [ObservableProperty]
    private string _name = "";

    [ObservableProperty]
    private string _sortOrder = "0";

    [ObservableProperty]
    private bool _isActive = true;

    [ObservableProperty]
    private FieldErrors _errors = FieldErrors.Empty;

    [ObservableProperty]
    private string? _successMessage;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        await _cache.LoadAsync(force: true);
        ShowItems();
    });

    partial void OnSelectedCatalogChanged(CatalogChoice value)
    {
        SuccessMessage = null;
        ShowItems();
        New();
    }

    partial void OnSelectedItemChanged(CatalogItemDto? value)
    {
        SuccessMessage = null;
        FillEditor();
    }

    private void ShowItems() => Items = _cache.All(SelectedCatalog.Code);

    private void FillEditor()
    {
        Name = SelectedItem?.Name ?? "";
        SortOrder = (SelectedItem?.SortOrder ?? 0).ToString(CultureInfo.InvariantCulture);
        IsActive = SelectedItem?.IsActive ?? true;
        Errors = FieldErrors.Empty;
        ErrorMessage = null;
    }

    [RelayCommand]
    private void New()
    {
        SelectedItem = null;
        FillEditor();   // also clears text typed for an item that was already "new"
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        SuccessMessage = null;
        var isNumber = int.TryParse(SortOrder.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var order);
        var request = new SaveCatalogItemRequest { Name = Name.Trim(), SortOrder = order, IsActive = IsActive };
        var errors = Validator.Validate(request);
        if (!isNumber)
        {
            errors[nameof(request.SortOrder)] = [UiText.OnlyNumbers];
        }

        Errors = new FieldErrors(errors);
        if (Errors.Count > 0)
        {
            return;
        }

        await RunAsync(async () =>
        {
            await _api.SaveCatalogItemAsync(SelectedCatalog.Code, SelectedItem?.Id, request);
            // Every combo box of the app reads from the cache.
            await _cache.LoadAsync(force: true);
            ShowItems();
            New();
            SuccessMessage = string.Format(CultureInfo.InvariantCulture, UiText.ItemSaved, request.Name);
        }, UiText.Saving);
    }

    private bool HasChanges =>
        Name.Trim() != (SelectedItem?.Name ?? "")
        || SortOrder.Trim() != (SelectedItem?.SortOrder ?? 0).ToString(CultureInfo.InvariantCulture)
        || IsActive != (SelectedItem?.IsActive ?? true);

    public override bool CanLeave() => !HasChanges || _dialogs.Confirm(UiText.ConfirmDiscard);
}
