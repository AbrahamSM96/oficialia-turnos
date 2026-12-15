using System.Net;
using System.Text;
using Oficialia.Desktop.Core.Navigation;
using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Dashboard;
using Oficialia.Shared.Documents;
using Oficialia.Shared.Users;

namespace Oficialia.Desktop.Tests;

// Test doubles: simple hand-written stand-ins for the server and the DI container.

// Fake API: each test sets what the "server" answers.
public sealed class FakeApi : IApiClient
{
    public Func<LoginRequest, LoginResponse> OnLogin { get; set; } = _ => throw new ApiException(401, "Usuario o contraseña incorrectos.");
    public Func<ChangePasswordRequest, LoginResponse> OnChangePassword { get; set; } = _ => Login(Roles.Capturista);
    public int LoginCalls { get; private set; }
    public int CatalogCalls { get; private set; }

    public Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        LoginCalls++;
        return Task.FromResult(OnLogin(request));
    }

    public Task<LoginResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default) =>
        Task.FromResult(OnChangePassword(request));

    public Task<Dictionary<string, List<CatalogItemDto>>> GetCatalogsAsync(CancellationToken ct = default)
    {
        CatalogCalls++;
        return Task.FromResult(new Dictionary<string, List<CatalogItemDto>>
        {
            [CatalogNames.Priority] =
            [
                new() { Id = 1, Name = "Normal", IsActive = true },
                new() { Id = 9, Name = "Vieja", IsActive = false },
            ],
            [CatalogNames.OrganizationalUnit] =
            [
                new() { Id = 1, Name = "Jurídico", IsActive = true },
                new() { Id = 2, Name = "Administración", IsActive = true },
            ],
        });
    }

    public Task<DashboardDto> GetDashboardAsync(int? year, CancellationToken ct = default) =>
        Task.FromResult(Dashboard);

    public DashboardDto Dashboard { get; set; } = new() { ReceivedToday = 3 };

    // ---- administration ----
    public (string Catalog, int? Id, SaveCatalogItemRequest Request)? SavedItem { get; private set; }
    public List<UserDto> Users { get; } = [];
    public CreateUserRequest? CreatedUser { get; private set; }
    public UpdateUserRequest? UpdatedUser { get; private set; }
    public string? ResetPassword { get; private set; }

    public Task<CatalogItemDto> SaveCatalogItemAsync(string catalog, int? id, SaveCatalogItemRequest request, CancellationToken ct = default)
    {
        SavedItem = (catalog, id, request);
        return Task.FromResult(new CatalogItemDto { Id = id ?? 50, Name = request.Name });
    }

    public Task<List<UserDto>> GetUsersAsync(CancellationToken ct = default) => Task.FromResult(Users.ToList());

    public Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        CreatedUser = request;
        return Task.FromResult(new UserDto());
    }

    public Task<UserDto> UpdateUserAsync(int id, UpdateUserRequest request, CancellationToken ct = default)
    {
        UpdatedUser = request;
        return Task.FromResult(new UserDto());
    }

    public Task ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken ct = default)
    {
        ResetPassword = request.TemporaryPassword;
        return Task.CompletedTask;
    }

    // Every document search received, in order, and what to answer (default: 120 documents).
    public List<DocumentQuery> DocumentQueries { get; } = [];
    public Func<DocumentQuery, Task<PagedResult<DocumentListItemDto>>> OnGetDocuments { get; set; } =
        q => Task.FromResult(Documents(q, total: 120));

    public Task<PagedResult<DocumentListItemDto>> GetDocumentsAsync(DocumentQuery query, CancellationToken ct = default)
    {
        DocumentQueries.Add(query);
        return OnGetDocuments(query);
    }

    // ---- document form ----
    public Func<long, DocumentDto> OnGetDocument { get; set; } = id =>
        new DocumentDto { Id = id, Folio = "0001-2026", Status = DocumentStatus.Received, ReceivedAt = DateTimeOffset.UtcNow };
    public SaveDocumentRequest? LastSaved { get; private set; }
    public int CreateCalls { get; private set; }
    public int UpdateCalls { get; private set; }
    public List<SenderDto> Senders { get; set; } = [];
    public List<string> Uploads { get; } = [];
    public ApiException? UploadError { get; set; }

    // async so that an exception in OnGetDocument arrives through the Task, like a real call.
    public async Task<DocumentDto> GetDocumentAsync(long id, CancellationToken ct = default)
    {
        await Task.CompletedTask;
        return OnGetDocument(id);
    }

    public Task<DocumentDto> CreateDocumentAsync(SaveDocumentRequest request, CancellationToken ct = default)
    {
        CreateCalls++;
        return Task.FromResult(Saved(131, request));
    }

    public Task<DocumentDto> UpdateDocumentAsync(long id, SaveDocumentRequest request, CancellationToken ct = default)
    {
        UpdateCalls++;
        return Task.FromResult(Saved(id, request));
    }

    // What the server would answer after saving: the same data plus folio and ids.
    private DocumentDto Saved(long id, SaveDocumentRequest r)
    {
        LastSaved = r;
        return new DocumentDto
        {
            Id = id, Folio = $"{id:0000}-2026", ReceivedAt = r.ReceivedAt, Summary = r.Summary, PriorityId = r.PriorityId,
            Status = r.Assignments.Count > 0 ? DocumentStatus.Assigned : DocumentStatus.Received,
            Sender = new SenderDto { Id = r.Sender.Id ?? 99, FirstName = r.Sender.FirstName, PaternalSurname = r.Sender.PaternalSurname, Position = r.Sender.Position },
            Assignments = r.Assignments.ConvertAll(a => new AssignmentDto { OrganizationalUnitId = a.OrganizationalUnitId, Instruction = a.Instruction }),
        };
    }

    public Task<DocumentDto> ChangeStatusAsync(long id, string status, CancellationToken ct = default) =>
        Task.FromResult(new DocumentDto { Id = id, Folio = $"{id:0000}-2026", Status = status });

    public Task<List<SenderDto>> SearchSendersAsync(string search, CancellationToken ct = default) => Task.FromResult(Senders);

    public Task<DocumentFileDto> UploadFileAsync(long documentId, string kind, string fileName, Stream content, CancellationToken ct = default)
    {
        if (UploadError is not null)
        {
            throw UploadError;
        }

        Uploads.Add(kind);
        return Task.FromResult(new DocumentFileDto { Id = 50, Kind = kind, OriginalName = fileName, IsReachable = true });
    }

    // Set it to keep a download waiting, or to make it fail.
    public Task Download { get; set; } = Task.CompletedTask;

    public Task DownloadFileAsync(long documentId, long fileId, Stream target, CancellationToken ct = default) => Download;

    public Task RemoveFileAsync(long documentId, long fileId, CancellationToken ct = default) => Task.CompletedTask;

    // One-row page that remembers the requested page and the given total.
    public static PagedResult<DocumentListItemDto> Documents(DocumentQuery q, int total, string folio = "0001-2026") => new()
    {
        Items = total == 0 ? [] : [new() { Id = 1, Folio = folio, Status = DocumentStatus.Received }],
        Page = q.Page ?? 1,
        PageSize = q.PageSize ?? 50,
        TotalCount = total,
    };

    // A typical successful login answer.
    public static LoginResponse Login(string role, bool mustChangePassword = false) => new()
    {
        AccessToken = "token-de-prueba",
        ExpiresAt = DateTimeOffset.UtcNow.AddHours(10),
        User = new CurrentUserDto { Id = 1, Username = "ana", FullName = "Ana Prueba", Role = role, MustChangePassword = mustChangePassword },
    };
}

// Fake message boxes: the test decides the answer.
public sealed class FakeDialogs : IDialogService
{
    public bool Answer { get; set; } = true;

    public bool Confirm(string message) => Answer;
}

// Fake theme: only remembers the choice.
public sealed class FakeTheme : IThemeService
{
    public bool IsDark { get; private set; }

    public void SetDark(bool dark) => IsDark = dark;
}

// Fake preview: remembers the slip instead of opening a window.
public sealed class FakeVolantes : IVolanteService
{
    public Volante? Shown { get; private set; }

    public void Show(Volante volante) => Shown = volante;
}

// Fake file picker and PDF viewer.
public sealed class FakePdfs : IPdfService
{
    public string? Picked { get; set; }

    public string? PickPdf() => Picked;

    public Task OpenAsync(string fileName, Func<Stream, Task> write) => write(Stream.Null);
}

// Fake factory: builds ViewModels with a function per type.
public sealed class FakeFactory : IViewModelFactory
{
    private readonly Dictionary<Type, Func<object>> _builders = [];

    public FakeFactory Register<T>(Func<T> build) where T : class
    {
        _builders[typeof(T)] = build;
        return this;
    }

    public T Create<T>() where T : class => (T)Create(typeof(T));

    public object Create(Type viewModelType) => _builders[viewModelType]();
}

// Fake HTTP server for ApiClient tests: returns a fixed response and records the request.
public sealed class StubHandler(HttpStatusCode status, string json) : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    public bool ThrowNetworkError { get; init; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        if (ThrowNetworkError)
        {
            throw new HttpRequestException("connection refused");
        }

        return Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
    }
}
