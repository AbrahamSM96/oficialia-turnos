using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels.Pages;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Documents;
using Oficialia.Shared.Validation;

namespace Oficialia.Desktop.Core.ViewModels.Forms;

// Form to register or edit one oficio (replaces the Access form "volante_complemento").
//
// Flow: Open(id) -> LoadAsync fills the fields -> the person types -> Save:
//   BuildRequest (fields -> JSON) -> Validator (same rules as the API) -> API
//   -> upload chosen PDFs -> Apply (what the server saved goes back to the fields).
public sealed partial class DocumentFormViewModel : PageViewModel
{
    private readonly IApiClient _api;
    private readonly CatalogCache _catalogs;
    private readonly IMessenger _messenger;
    private readonly IDialogService _dialogs;
    private readonly IPdfService _pdfs;
    private readonly TimeProvider _clock;
    private readonly VolanteBuilder _volantes;
    private readonly IVolanteService _volanteService;

    private long? _id;

    // Reception moment as saved (or when the form was opened). The form only edits the
    // day; the original time is kept while the day does not change.
    private DateTimeOffset _receivedAt;

    // The registered sender in use, or null for a new one.
    private SenderDto? _sender;

    // The document as the server has it: the routing slip prints this, never unsaved text.
    private DocumentDto? _saved;

    // The fields as they were last saved, to know if there is something unsaved.
    private string _savedSnapshot = "";

    private CancellationTokenSource? _senderSearch;

    public DocumentFormViewModel(
        IApiClient api, CatalogCache catalogs, IMessenger messenger, IDialogService dialogs, IPdfService pdfs, TimeProvider clock,
        VolanteBuilder volantes, IVolanteService volanteService)
    {
        _api = api;
        _catalogs = catalogs;
        _messenger = messenger;
        _dialogs = dialogs;
        _pdfs = pdfs;
        _clock = clock;
        _volantes = volantes;
        _volanteService = volanteService;

        CatalogPicker Picker(string catalog) => new(catalogs, catalog);
        Priority = Picker(CatalogNames.Priority);
        Recipient = Picker(CatalogNames.Recipient);
        Entity = Picker(CatalogNames.ExternalEntity);
        Sector = Picker(CatalogNames.Sector);
        RequestType = Picker(CatalogNames.RequestType);
        Region = Picker(CatalogNames.Region);
        Municipality = Picker(CatalogNames.Municipality);
        RequestKind = Picker(CatalogNames.RequestKind);
        ReceptionChannel = Picker(CatalogNames.ReceptionChannel);
        ReceptionType = Picker(CatalogNames.ReceptionType);

        // Choosing another institution may turn a registered sender into a new one.
        Entity.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsKnownSender));
    }

    // ---- what is being edited ----

    public override string Title => _id is null ? UiText.NewDocument : string.Format(CultureInfo.InvariantCulture, UiText.EditDocument, Folio);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private string _folio = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(CanFinish), nameof(CanReopen))]
    private string _status = DocumentStatus.Received;

    public string StatusText => UiText.StatusName(Status);

    public bool IsSaved => _id is not null;

    public bool CanFinish => IsSaved && Status is DocumentStatus.Received or DocumentStatus.Assigned;

    public bool CanReopen => IsSaved && Status is DocumentStatus.Closed or DocumentStatus.Cancelled;

    // false while loading, or if loading failed: the fields stay disabled.
    [ObservableProperty]
    private bool _isReady;

    // Green message after saving ("Registrado con el folio 0131-2026").
    [ObservableProperty]
    private string? _successMessage;

    [ObservableProperty]
    private FieldErrors _errors = FieldErrors.Empty;

    // Migrated documents with problems show why, and can be marked as reviewed.
    [ObservableProperty]
    private string? _reviewNote;

    [ObservableProperty]
    private bool _markReviewed;

    // ---- fields ----

    [ObservableProperty]
    private string _documentNumber = "";

    [ObservableProperty]
    private DateTime? _documentDate;

    [ObservableProperty]
    private DateTime? _receivedDate;

    [ObservableProperty]
    private string _summary = "";

    [ObservableProperty]
    private string _additionalInfo = "";

    [ObservableProperty]
    private string _locality = "";

    [ObservableProperty]
    private string _requestTypeDetail = "";

    // Text, not a number: lets us explain "Escribe solo números" instead of ignoring letters.
    [ObservableProperty]
    private string _annexPages = "";

    [ObservableProperty]
    private string _annexNote = "";

    public CatalogPicker Priority { get; }

    public CatalogPicker Recipient { get; }

    public CatalogPicker Sector { get; }

    public CatalogPicker RequestType { get; }

    public CatalogPicker Region { get; }

    public CatalogPicker Municipality { get; }

    public CatalogPicker RequestKind { get; }

    public CatalogPicker ReceptionChannel { get; }

    public CatalogPicker ReceptionType { get; }

    // ---- sender ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKnownSender))]
    private string _paternalSurname = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKnownSender))]
    private string _maternalSurname = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKnownSender))]
    private string _firstName = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKnownSender))]
    private string _position = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKnownSender))]
    private string _senderArea = "";

    [ObservableProperty]
    private string _phone = "";

    public CatalogPicker Entity { get; }

    [ObservableProperty]
    private string _senderSearchText = "";

    [ObservableProperty]
    private IReadOnlyList<SenderResult> _senderResults = [];

    public TimeSpan SearchDelay { get; init; } = TimeSpan.FromMilliseconds(400);

    public Task LastSenderSearch { get; private set; } = Task.CompletedTask;

    // true = saving reuses the registered sender. Changing the name, position, area or
    // institution makes it a NEW sender: the server updates a reused sender in place, which
    // would also rewrite that person's data in all their previous documents.
    public bool IsKnownSender =>
        _sender is not null
        && Same(_sender.PaternalSurname, PaternalSurname)
        && Same(_sender.MaternalSurname, MaternalSurname)
        && Same(_sender.FirstName, FirstName)
        && Same(_sender.Position, Position)
        && Same(_sender.Area, SenderArea)
        && _sender.ExternalEntityId == Entity.SelectedId;

    // ---- assignments and files ----

    public ObservableCollection<AssignmentItem> Assignments { get; } = [];

    // Areas not assigned yet.
    [ObservableProperty]
    private IReadOnlyList<CatalogOption> _availableUnits = [];

    // Choosing an area in the combo box adds it right away.
    [ObservableProperty]
    private CatalogOption? _unitToAdd;

    public ObservableCollection<FileItem> Files { get; } = [];

    // ================= opening =================

    // id null = new document. Call before LoadAsync.
    public void Open(long? id) => _id = id;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        IsReady = false;
        // Normally already in memory; downloads them if that failed after login.
        await _catalogs.LoadAsync();
        if (_id is null)
        {
            Apply(new DocumentDto { ReceivedAt = _clock.GetUtcNow(), PriorityId = DefaultPriority() });
        }
        else
        {
            Apply(await _api.GetDocumentAsync(_id.Value));
        }

        IsReady = true;
    });

    // New documents start with the first priority of the catalog ("Normal").
    private int? DefaultPriority() => _catalogs.Active(CatalogNames.Priority).FirstOrDefault()?.Id;

    // Document from the server -> fields.
    private void Apply(DocumentDto d)
    {
        _saved = d;
        Folio = d.Folio ?? UiText.NoFolio;
        Status = _id is null ? DocumentStatus.Received : d.Status;
        ReviewNote = d.NeedsReview ? d.ReviewNote ?? UiText.NeedsReview : null;
        MarkReviewed = false;

        _receivedAt = d.ReceivedAt ?? _clock.GetUtcNow();
        ReceivedDate = d.ReceivedAt is null ? null : OfficeTime.ToLocal(d.ReceivedAt.Value).Date;
        DocumentNumber = d.DocumentNumber ?? "";
        DocumentDate = d.DocumentDate;
        Summary = d.Summary ?? "";
        AdditionalInfo = d.AdditionalInfo ?? "";
        Locality = d.Locality ?? "";
        RequestTypeDetail = d.RequestTypeDetail ?? "";
        AnnexPages = d.AnnexPages?.ToString(CultureInfo.InvariantCulture) ?? "";
        AnnexNote = d.AnnexNote ?? "";

        Priority.Select(d.PriorityId);
        Recipient.Select(d.RecipientId);
        Sector.Select(d.SectorId);
        RequestType.Select(d.RequestTypeId);
        Region.Select(d.RegionId);
        Municipality.Select(d.MunicipalityId);
        RequestKind.Select(d.RequestKindId);
        ReceptionChannel.Select(d.ReceptionChannelId);
        ReceptionType.Select(d.ReceptionTypeId);
        UseSender(d.Sender);

        Assignments.Clear();
        foreach (var a in d.Assignments)
        {
            Assignments.Add(new AssignmentItem(a.OrganizationalUnitId, a.OrganizationalUnitName, a.Instruction));
        }

        RefreshAvailableUnits();

        // PDFs still waiting to be uploaded stay in the list.
        var pending = Files.Where(f => f.LocalPath is not null).ToList();
        Files.Clear();
        foreach (var file in d.Files.Select(FileItem.Saved).Concat(pending))
        {
            Files.Add(file);
        }

        Errors = FieldErrors.Empty;
        _savedSnapshot = Snapshot();

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsSaved));
        OnPropertyChanged(nameof(CanFinish));
        OnPropertyChanged(nameof(CanReopen));
    }

    // ================= saving =================

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!IsReady)
        {
            return;
        }

        SuccessMessage = null;
        ErrorMessage = null;
        var request = BuildRequest();

        // Same rules as the API (Shared/Validator), plus the one only the form can check.
        var errors = Validator.Validate(request);
        if (AnnexPages.Trim().Length > 0 && request.AnnexPages is null)
        {
            errors[nameof(request.AnnexPages)] = [UiText.OnlyNumbers];
        }

        Errors = new FieldErrors(errors);
        if (Errors.Count > 0)
        {
            ErrorMessage = Errors.First;
            return;
        }

        IsReady = false;
        BusyText = UiText.Saving;
        IsBusy = true;
        try
        {
            var isNew = _id is null;
            var saved = isNew ? await _api.CreateDocumentAsync(request) : await _api.UpdateDocumentAsync(_id!.Value, request);
            // From here the document exists: if an upload fails, saving again must EDIT it.
            _id = saved.Id;
            Apply(saved);
            _messenger.Send(new DocumentSavedMessage());

            await UploadPendingFilesAsync(saved.Id);
            SuccessMessage = isNew
                ? string.Format(CultureInfo.InvariantCulture, UiText.DocumentCreated, Folio)
                : UiText.ChangesSaved;
        }
        catch (ApiException ex)
        {
            Errors = new FieldErrors(ex.Errors);
            ErrorMessage = ex.FirstMessage;
        }
        catch (IOException)
        {
            ErrorMessage = UiText.FileUnreadable;
        }
        catch (UnauthorizedAccessException)
        {
            ErrorMessage = UiText.FileUnreadable;
        }
        finally
        {
            IsBusy = false;
            IsReady = true;
        }
    }

    // Each uploaded PDF replaces its "pending" row, so a retry only sends the missing ones.
    private async Task UploadPendingFilesAsync(long documentId)
    {
        for (var i = 0; i < Files.Count; i++)
        {
            if (Files[i].LocalPath is { } path)
            {
                BusyText = UiText.UploadingPdf;
                await using var content = File.OpenRead(path);
                Files[i] = FileItem.Saved(await _api.UploadFileAsync(documentId, Files[i].Kind, Files[i].Name, content));
            }
        }
    }

    // Fields -> request. Always gives the same result for the same fields (see HasChanges).
    private SaveDocumentRequest BuildRequest() => new()
    {
        DocumentNumber = DocumentNumber.Trim(),
        DocumentDate = DocumentDate?.Date,
        ReceivedAt = ReceivedDate is null ? null
            : ReceivedDate.Value.Date == OfficeTime.ToLocal(_receivedAt).Date ? _receivedAt
            : OfficeTime.Noon(ReceivedDate.Value),
        Summary = Summary.Trim(),
        AdditionalInfo = AdditionalInfo.Trim(),
        Sender = new SenderInput
        {
            Id = IsKnownSender ? _sender!.Id : null,
            PaternalSurname = PaternalSurname.Trim(),
            MaternalSurname = MaternalSurname.Trim(),
            FirstName = FirstName.Trim(),
            Position = Position.Trim(),
            Area = SenderArea.Trim(),
            Phone = Phone.Trim(),
            ExternalEntityId = Entity.SelectedId,
        },
        RecipientId = Recipient.SelectedId,
        PriorityId = Priority.SelectedId,
        RegionId = Region.SelectedId,
        MunicipalityId = Municipality.SelectedId,
        Locality = Locality.Trim(),
        SectorId = Sector.SelectedId,
        RequestTypeId = RequestType.SelectedId,
        RequestTypeDetail = RequestTypeDetail.Trim(),
        RequestKindId = RequestKind.SelectedId,
        ReceptionChannelId = ReceptionChannel.SelectedId,
        ReceptionTypeId = ReceptionType.SelectedId,
        AnnexPages = int.TryParse(AnnexPages.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var pages) ? pages : null,
        AnnexNote = AnnexNote.Trim(),
        Assignments = Assignments
            .Select(a => new AssignmentInput { OrganizationalUnitId = a.UnitId, Instruction = a.Instruction.Trim() }).ToList(),
        MarkReviewed = MarkReviewed,
    };

    private string Snapshot() => JsonSerializer.Serialize(BuildRequest()) + "|" + AnnexPages.Trim();

    // Something typed or a PDF chosen that is not on the server yet.
    public bool HasChanges =>
        _savedSnapshot.Length > 0 && (Snapshot() != _savedSnapshot || Files.Any(f => f.LocalPath is not null));

    // ================= leaving =================

    public override bool CanLeave() => !HasChanges || _dialogs.Confirm(UiText.ConfirmDiscard);

    [RelayCommand]
    private void Close()
    {
        if (CanLeave())
        {
            _messenger.Send(new DocumentClosedMessage());
        }
    }

    // "Nuevo oficio" after saving, to register the next one without going to the list.
    [RelayCommand]
    private void New()
    {
        if (CanLeave())
        {
            _messenger.Send(new OpenDocumentMessage(null));
        }
    }

    // ================= routing slip =================

    [RelayCommand]
    private void ShowVolante()
    {
        SuccessMessage = null;
        ErrorMessage = HasChanges ? UiText.SaveBeforeVolante : null;
        if (!HasChanges && IsSaved && _saved is not null)
        {
            _volanteService.Show(_volantes.Build(_saved));
        }
    }

    // ================= status =================

    [RelayCommand]
    private Task FinishAsync() => ChangeStatusAsync(DocumentStatus.Closed, UiText.ConfirmFinish);

    [RelayCommand]
    private Task CancelDocumentAsync() => ChangeStatusAsync(DocumentStatus.Cancelled, UiText.ConfirmCancel);

    [RelayCommand]
    private Task ReopenAsync() => ChangeStatusAsync(DocumentStatus.Open, UiText.ConfirmReopen);

    private async Task ChangeStatusAsync(string status, string question)
    {
        SuccessMessage = null;
        // The answer replaces every field, which would erase unsaved edits.
        if (HasChanges)
        {
            ErrorMessage = UiText.SaveFirst;
            return;
        }

        if (_id is null || !_dialogs.Confirm(question))
        {
            return;
        }

        await RunAsync(async () =>
        {
            Apply(await _api.ChangeStatusAsync(_id.Value, status));
            _messenger.Send(new DocumentSavedMessage());
        });
    }

    // ================= sender search =================

    partial void OnSenderSearchTextChanged(string value) => LastSenderSearch = SearchSendersAsync(value);

    private async Task SearchSendersAsync(string text)
    {
        _senderSearch?.Cancel();
        using var request = new CancellationTokenSource();
        _senderSearch = request;
        try
        {
            if (text.Trim().Length < 2)
            {
                SenderResults = [];
                return;
            }

            await Task.Delay(SearchDelay, request.Token);
            var found = await _api.SearchSendersAsync(text.Trim(), request.Token);
            request.Token.ThrowIfCancellationRequested();
            SenderResults = found.ConvertAll(s => new SenderResult(s));
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // The person kept typing: a newer search is running.
        }
        catch (ApiException ex)
        {
            if (_senderSearch == request)
            {
                ErrorMessage = ex.FirstMessage;
            }
        }
        finally
        {
            if (_senderSearch == request)
            {
                _senderSearch = null;
            }
        }
    }

    [RelayCommand]
    private void ChooseSender(SenderResult result)
    {
        UseSender(result.Sender);
        SenderSearchText = "";
    }

    private void UseSender(SenderDto? sender)
    {
        _sender = sender;
        PaternalSurname = sender?.PaternalSurname ?? "";
        MaternalSurname = sender?.MaternalSurname ?? "";
        FirstName = sender?.FirstName ?? "";
        Position = sender?.Position ?? "";
        SenderArea = sender?.Area ?? "";
        Phone = sender?.Phone ?? "";
        Entity.Select(sender?.ExternalEntityId);
        OnPropertyChanged(nameof(IsKnownSender));
    }

    private static bool Same(string? saved, string typed) => (saved ?? "").Trim() == typed.Trim();

    // ================= assignments =================

    partial void OnUnitToAddChanged(CatalogOption? value)
    {
        if (value?.Id is not { } unitId || Assignments.Any(a => a.UnitId == unitId))
        {
            return;
        }

        Assignments.Add(new AssignmentItem(unitId, value.Name, null));
        RefreshAvailableUnits();
    }

    [RelayCommand]
    private void RemoveAssignment(AssignmentItem item)
    {
        Assignments.Remove(item);
        RefreshAvailableUnits();
    }

    private void RefreshAvailableUnits()
    {
        AvailableUnits =
        [
            new(null, UiText.AddUnit),
            .. _catalogs.Active(CatalogNames.OrganizationalUnit)
                .Where(u => Assignments.All(a => a.UnitId != u.Id))
                .Select(u => new CatalogOption(u.Id, u.Name)),
        ];
        UnitToAdd = AvailableUnits[0];
    }

    // ================= files =================

    [RelayCommand]
    private void AttachScan() => Attach(FileKind.Scan);

    [RelayCommand]
    private void AttachAcknowledgment() => Attach(FileKind.Acknowledgment);

    private void Attach(string kind)
    {
        if (_pdfs.PickPdf() is { } path)
        {
            Files.Add(FileItem.Pending(kind, path));
            SuccessMessage = null;
        }
    }

    [RelayCommand]
    private async Task OpenFileAsync(FileItem file)
    {
        SuccessMessage = null;
        try
        {
            await RunAsync(() => _pdfs.OpenAsync(file.Name, async target =>
            {
                if (file.LocalPath is not null)
                {
                    await using var local = File.OpenRead(file.LocalPath);
                    await local.CopyToAsync(target);
                }
                else
                {
                    await _api.DownloadFileAsync(_id!.Value, file.Id!.Value, target);
                }
            }), UiText.OpeningPdf);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = UiText.FileUnreadable;
        }
    }

    [RelayCommand]
    private async Task RemoveFileAsync(FileItem file)
    {
        if (file.Id is null)
        {
            Files.Remove(file);
            return;
        }

        if (!_dialogs.Confirm(string.Format(CultureInfo.InvariantCulture, UiText.ConfirmRemoveFile, file.Name)))
        {
            return;
        }

        await RunAsync(async () =>
        {
            await _api.RemoveFileAsync(_id!.Value, file.Id.Value);
            Files.Remove(file);
        });
    }
}
