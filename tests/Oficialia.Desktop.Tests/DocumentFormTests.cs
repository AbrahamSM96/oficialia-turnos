using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Core.ViewModels;
using Oficialia.Desktop.Core.ViewModels.Forms;
using Oficialia.Desktop.Core.ViewModels.Pages;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Documents;

namespace Oficialia.Desktop.Tests;

// The document form: what it sends to the server, and that nobody loses work by accident.
public sealed class DocumentFormTests
{
    private readonly FakeApi _api = new();
    private readonly FakeDialogs _dialogs = new();
    private readonly FakePdfs _pdfs = new();
    private readonly FakeVolantes _volantes = new();
    private readonly IMessenger _messenger = new StrongReferenceMessenger();
    private readonly CatalogCache _catalogs;

    public DocumentFormTests() => _catalogs = new CatalogCache(_api);

    private DocumentFormViewModel NewForm() =>
        new(_api, _catalogs, _messenger, _dialogs, _pdfs, TimeProvider.System,
            new VolanteBuilder(_catalogs, new YearMottos(new Dictionary<string, string> { ["2026"] = "Lema 2026" })), _volantes) { SearchDelay = TimeSpan.Zero };

    private async Task<DocumentFormViewModel> OpenAsync(long? id = null)
    {
        var form = NewForm();
        form.Open(id);
        await form.LoadAsync();
        return form;
    }

    private static void FillRequired(DocumentFormViewModel form)
    {
        form.Summary = "Solicitud de prueba";
        form.FirstName = "Persona";
        form.PaternalSurname = "Ficticia";
    }

    // An existing document as the server would return it.
    private void ServerHasDocument(Action<DocumentDto>? change = null)
    {
        var document = new DocumentDto
        {
            Id = 7, Year = 2026, TurnNumber = 12, Folio = "0012-2026", Status = DocumentStatus.Assigned,
            ReceivedAt = new DateTimeOffset(2026, 3, 5, 16, 30, 0, TimeSpan.Zero),
            Summary = "Asunto", AnnexPages = 2, PriorityId = 9,
            Sender = new SenderDto { Id = 3, FirstName = "Ana", PaternalSurname = "Prueba", Position = "Directora", Phone = "555" },
            Assignments = [new AssignmentDto { OrganizationalUnitId = 1, OrganizationalUnitName = "Jurídico" }],
            Files = [new DocumentFileDto { Id = 4, Kind = FileKind.Scan, OriginalName = "0012-2026.pdf", IsReachable = true }],
        };
        change?.Invoke(document);
        _api.OnGetDocument = _ => document;
    }

    [Fact]
    public async Task New_form_starts_today_with_the_first_priority_and_nothing_to_save()
    {
        var form = await OpenAsync();

        Assert.Equal(OfficeTime.ToLocal(DateTimeOffset.UtcNow).Date, form.ReceivedDate);
        Assert.Equal("Normal", form.Priority.Selected!.Name);
        Assert.Equal(UiText.NewDocument, form.Title);
        Assert.False(form.HasChanges);
        Assert.True(form.IsReady);
    }

    [Fact]
    public async Task Missing_fields_are_marked_without_calling_the_server()
    {
        var form = await OpenAsync();
        form.AnnexPages = "dos";

        await form.SaveCommand.ExecuteAsync(null);

        Assert.NotNull(form.Errors["Summary"]);
        Assert.NotNull(form.Errors["Sender"]);
        Assert.Equal(UiText.OnlyNumbers, form.Errors["AnnexPages"]);
        Assert.NotNull(form.ErrorMessage);
        Assert.Null(_api.LastSaved);
        Assert.True(form.IsReady);
    }

    [Fact]
    public async Task Saving_a_new_document_shows_its_folio_and_the_next_save_edits_it()
    {
        var form = await OpenAsync();
        FillRequired(form);
        form.UnitToAdd = form.AvailableUnits.Single(u => u.Id == 1);

        await form.SaveCommand.ExecuteAsync(null);

        Assert.Equal("Oficio registrado con el folio 0131-2026.", form.SuccessMessage);
        Assert.Equal("Oficio 0131-2026", form.Title);
        Assert.Equal(1, Assert.Single(_api.LastSaved!.Assignments).OrganizationalUnitId);
        Assert.False(form.HasChanges);

        form.Summary = "Otro asunto";
        await form.SaveCommand.ExecuteAsync(null);

        Assert.Equal((1, 1), (_api.CreateCalls, _api.UpdateCalls));
        Assert.Equal(UiText.ChangesSaved, form.SuccessMessage);
    }

    [Fact]
    public async Task Opening_and_saving_keeps_everything_as_it_was()
    {
        ServerHasDocument();
        var form = await OpenAsync(7);
        Assert.False(form.HasChanges);

        await form.SaveCommand.ExecuteAsync(null);

        var sent = _api.LastSaved!;
        Assert.Equal(new DateTimeOffset(2026, 3, 5, 16, 30, 0, TimeSpan.Zero), sent.ReceivedAt);
        Assert.Equal(9, sent.PriorityId);   // a deactivated priority is not lost
        Assert.Equal(2, sent.AnnexPages);
        Assert.Equal(3, sent.Sender.Id);
    }

    [Fact]
    public async Task Changing_the_received_day_sends_that_day_in_office_time()
    {
        ServerHasDocument();
        var form = await OpenAsync(7);

        form.ReceivedDate = new DateTime(2026, 3, 9);
        await form.SaveCommand.ExecuteAsync(null);

        Assert.Equal(new DateTime(2026, 3, 9), OfficeTime.ToLocal(_api.LastSaved!.ReceivedAt!.Value).Date);
    }

    [Fact]
    public async Task Changing_the_position_registers_a_new_sender_but_the_phone_does_not()
    {
        ServerHasDocument();
        var form = await OpenAsync(7);

        form.Phone = "777";
        Assert.True(form.IsKnownSender);

        form.Position = "Subsecretaria";
        Assert.False(form.IsKnownSender);
        await form.SaveCommand.ExecuteAsync(null);

        Assert.Null(_api.LastSaved!.Sender.Id);
        Assert.Equal("Subsecretaria", _api.LastSaved.Sender.Position);
    }

    [Fact]
    public async Task Choosing_a_found_sender_fills_the_fields()
    {
        _api.Senders = [new SenderDto { Id = 8, FirstName = "Luis", PaternalSurname = "Muestra", Position = "Juez" }];
        var form = await OpenAsync();

        form.SenderSearchText = "muestra";
        await form.LastSenderSearch;
        var result = Assert.Single(form.SenderResults);
        Assert.Equal("Luis Muestra", result.Name);
        form.ChooseSenderCommand.Execute(result);

        Assert.Equal(("Luis", "Juez"), (form.FirstName, form.Position));
        Assert.True(form.IsKnownSender);
        Assert.Empty(form.SenderResults);
    }

    [Fact]
    public async Task Areas_cannot_be_repeated_and_return_to_the_choices_when_removed()
    {
        var form = await OpenAsync();

        form.UnitToAdd = form.AvailableUnits.Single(u => u.Id == 1);

        var item = Assert.Single(form.Assignments);
        Assert.DoesNotContain(form.AvailableUnits, u => u.Id == 1);
        Assert.Null(form.UnitToAdd!.Id);

        form.RemoveAssignmentCommand.Execute(item);
        Assert.Empty(form.Assignments);
        Assert.Contains(form.AvailableUnits, u => u.Id == 1);
    }

    [Fact]
    public async Task Failed_upload_keeps_the_document_and_retries_only_the_file()
    {
        var path = Path.GetTempFileName();
        try
        {
            _pdfs.Picked = path;
            var form = await OpenAsync();
            FillRequired(form);
            form.AttachScanCommand.Execute(null);
            _api.UploadError = new ApiException(0, UiText.ServerUnreachable);

            await form.SaveCommand.ExecuteAsync(null);
            Assert.Equal(UiText.ServerUnreachable, form.ErrorMessage);
            Assert.True(form.IsSaved);
            Assert.True(form.HasChanges);

            _api.UploadError = null;
            await form.SaveCommand.ExecuteAsync(null);

            Assert.Equal(1, _api.CreateCalls);   // not registered twice
            Assert.Equal(FileKind.Scan, Assert.Single(_api.Uploads));
            Assert.NotNull(Assert.Single(form.Files).Id);
            Assert.False(form.HasChanges);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Opening_a_pdf_shows_progress_and_then_the_error()
    {
        ServerHasDocument();
        var form = await OpenAsync(7);
        var download = new TaskCompletionSource();
        _api.Download = download.Task;

        var opening = form.OpenFileCommand.ExecuteAsync(form.Files[0]);
        Assert.True(form.IsBusy);
        Assert.Equal(UiText.OpeningPdf, form.BusyText);

        download.SetException(new ApiException(503, "Sin conexión"));
        await opening;
        Assert.False(form.IsBusy);
        Assert.Equal("Sin conexión", form.ErrorMessage);
    }

    [Fact]
    public async Task Volante_prints_the_saved_document_only()
    {
        ServerHasDocument(d => { d.PriorityId = 1; d.AnnexNote = "1 CD"; });
        var form = await OpenAsync(7);

        form.ShowVolanteCommand.Execute(null);

        var slip = _volantes.Shown!;
        Assert.Equal(("0012-2026", "0012", "Normal"), (slip.Folio, slip.Turn, slip.Priority));
        Assert.Equal(("05/03/2026", "Ana Prueba", "2 fojas · 1 CD"), (slip.ReceivedDate, slip.SenderName, slip.Annexes));
        Assert.Equal("Jurídico", Assert.Single(slip.Units).Name);
        Assert.Equal("Lema 2026", slip.Motto);

        form.Summary = "Sin guardar";
        form.ShowVolanteCommand.Execute(null);
        Assert.Same(slip, _volantes.Shown);
        Assert.Equal(UiText.SaveBeforeVolante, form.ErrorMessage);
    }

    [Fact]
    public async Task Status_change_asks_first_and_never_discards_unsaved_edits()
    {
        ServerHasDocument();
        var form = await OpenAsync(7);

        _dialogs.Answer = false;
        await form.FinishCommand.ExecuteAsync(null);
        Assert.Equal(DocumentStatus.Assigned, form.Status);

        _dialogs.Answer = true;
        form.Summary = "Sin guardar";
        await form.FinishCommand.ExecuteAsync(null);
        Assert.Equal(UiText.SaveFirst, form.ErrorMessage);
        Assert.Equal("Sin guardar", form.Summary);
    }

    [Fact]
    public async Task Failed_load_leaves_the_form_disabled()
    {
        _api.OnGetDocument = _ => throw new ApiException(0, UiText.ServerUnreachable);

        var form = await OpenAsync(7);

        Assert.False(form.IsReady);
        Assert.Equal(UiText.ServerUnreachable, form.ErrorMessage);
        Assert.False(form.HasChanges);
    }

    // ---- inside the shell ----

    private (ShellViewModel Shell, DocumentsPageViewModel List) OpenShellOnList()
    {
        var session = new SessionContext();
        session.Start(FakeApi.Login(Roles.Capturista));
        var factory = new FakeFactory()
            .Register(() => new DashboardPageViewModel(_api))
            .Register(() => new DocumentsPageViewModel(_api, _catalogs, _messenger))
            .Register(NewForm);
        var shell = new ShellViewModel(session, factory, _catalogs, _messenger, new FakeTheme());
        shell.SelectedNavItem = shell.NavItems[1];
        return (shell, (DocumentsPageViewModel)shell.CurrentPage!);
    }

    [Fact]
    public async Task Closing_the_form_returns_to_the_same_list_and_refreshes_it_only_if_something_was_saved()
    {
        var (shell, list) = OpenShellOnList();
        await list.NextPageCommand.ExecuteAsync(null);
        var queries = _api.DocumentQueries.Count;

        list.NewDocumentCommand.Execute(null);
        var form = Assert.IsType<DocumentFormViewModel>(shell.CurrentPage);
        form.CloseCommand.Execute(null);
        Assert.Same(list, shell.CurrentPage);
        Assert.Equal(queries, _api.DocumentQueries.Count);

        list.OpenDocumentCommand.Execute(list.Rows[0]);
        form = (DocumentFormViewModel)shell.CurrentPage!;
        FillRequired(form);
        await form.SaveCommand.ExecuteAsync(null);
        form.CloseCommand.Execute(null);
        Assert.Same(list, shell.CurrentPage);
        Assert.Equal(2, _api.DocumentQueries[^1].Page);
        Assert.Equal(queries + 1, _api.DocumentQueries.Count);
    }

    [Fact]
    public void Leaving_with_unsaved_changes_can_be_refused()
    {
        var (shell, list) = OpenShellOnList();
        list.NewDocumentCommand.Execute(null);
        var form = (DocumentFormViewModel)shell.CurrentPage!;
        form.Summary = "A medias";

        _dialogs.Answer = false;
        shell.SelectedNavItem = shell.NavItems[0];
        Assert.Same(form, shell.CurrentPage);
        // The sidebar selection is put back a moment later (see RestoreSelection).
        Assert.True(SpinWait.SpinUntil(() => shell.SelectedNavItem == shell.NavItems[1], TimeSpan.FromSeconds(2)));

        _dialogs.Answer = true;
        shell.SelectedNavItem = shell.NavItems[0];
        Assert.IsType<DashboardPageViewModel>(shell.CurrentPage);
    }
}
