using System.Net;
using System.Text;
using Oficialia.Desktop.Core.Navigation;
using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Dashboard;
using Oficialia.Shared.Documents;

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
        });
    }

    public Task<DashboardDto> GetDashboardAsync(int? year, CancellationToken ct = default) =>
        Task.FromResult(new DashboardDto { ReceivedToday = 3 });

    // Every document search received, in order, and what to answer (default: 120 documents).
    public List<DocumentQuery> DocumentQueries { get; } = [];
    public Func<DocumentQuery, Task<PagedResult<DocumentListItemDto>>> OnGetDocuments { get; set; } =
        q => Task.FromResult(Documents(q, total: 120));

    public Task<PagedResult<DocumentListItemDto>> GetDocumentsAsync(DocumentQuery query, CancellationToken ct = default)
    {
        DocumentQueries.Add(query);
        return OnGetDocuments(query);
    }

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
