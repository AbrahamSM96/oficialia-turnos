using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Shared.Auth;
using Oficialia.Shared.Catalogs;
using Oficialia.Shared.Dashboard;
using Oficialia.Shared.Documents;
using Oficialia.Shared.Users;

namespace Oficialia.Desktop.Core.Services;

// Everything the desktop client asks the API. An interface so ViewModel tests can use
// a fake API without a server.
public interface IApiClient
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<LoginResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default);
    Task<Dictionary<string, List<CatalogItemDto>>> GetCatalogsAsync(CancellationToken ct = default);
    Task<DashboardDto> GetDashboardAsync(int? year, CancellationToken ct = default);
    Task<PagedResult<DocumentListItemDto>> GetDocumentsAsync(DocumentQuery query, CancellationToken ct = default);
    Task<DocumentDto> GetDocumentAsync(long id, CancellationToken ct = default);
    Task<DocumentDto> CreateDocumentAsync(SaveDocumentRequest request, CancellationToken ct = default);
    Task<DocumentDto> UpdateDocumentAsync(long id, SaveDocumentRequest request, CancellationToken ct = default);
    Task<DocumentDto> ChangeStatusAsync(long id, string status, CancellationToken ct = default);
    Task<List<SenderDto>> SearchSendersAsync(string search, CancellationToken ct = default);
    Task<DocumentFileDto> UploadFileAsync(long documentId, string kind, string fileName, Stream content, CancellationToken ct = default);
    Task DownloadFileAsync(long documentId, long fileId, Stream target, CancellationToken ct = default);
    Task RemoveFileAsync(long documentId, long fileId, CancellationToken ct = default);

    // Administration (admin role). id null = create.
    Task<CatalogItemDto> SaveCatalogItemAsync(string catalog, int? id, SaveCatalogItemRequest request, CancellationToken ct = default);
    Task<List<UserDto>> GetUsersAsync(CancellationToken ct = default);
    Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default);
    Task<UserDto> UpdateUserAsync(int id, UpdateUserRequest request, CancellationToken ct = default);
    Task ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken ct = default);
}

// Talks to the API over HTTP/JSON. Singleton: one HttpClient for the whole app (creating
// one per request exhausts network sockets).
public sealed class ApiClient(HttpClient http, SessionContext session, IMessenger messenger) : IApiClient
{
    // Same JSON conventions as ASP.NET Core (camelCase names).
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default) =>
        SendAsync<LoginResponse>(HttpMethod.Post, "api/auth/login", request, ct);

    public Task<LoginResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default) =>
        SendAsync<LoginResponse>(HttpMethod.Post, "api/auth/change-password", request, ct);

    public Task<Dictionary<string, List<CatalogItemDto>>> GetCatalogsAsync(CancellationToken ct = default) =>
        SendAsync<Dictionary<string, List<CatalogItemDto>>>(HttpMethod.Get, "api/catalogs", null, ct);

    public Task<DashboardDto> GetDashboardAsync(int? year, CancellationToken ct = default) =>
        SendAsync<DashboardDto>(HttpMethod.Get, year is null ? "api/dashboard" : $"api/dashboard?year={year}", null, ct);

    public Task<PagedResult<DocumentListItemDto>> GetDocumentsAsync(DocumentQuery query, CancellationToken ct = default) =>
        SendAsync<PagedResult<DocumentListItemDto>>(HttpMethod.Get, "api/documents" + ToQueryString(query), null, ct);

    public Task<DocumentDto> GetDocumentAsync(long id, CancellationToken ct = default) =>
        SendAsync<DocumentDto>(HttpMethod.Get, $"api/documents/{id}", null, ct);

    public Task<DocumentDto> CreateDocumentAsync(SaveDocumentRequest request, CancellationToken ct = default) =>
        SendAsync<DocumentDto>(HttpMethod.Post, "api/documents", request, ct);

    public Task<DocumentDto> UpdateDocumentAsync(long id, SaveDocumentRequest request, CancellationToken ct = default) =>
        SendAsync<DocumentDto>(HttpMethod.Put, $"api/documents/{id}", request, ct);

    public Task<DocumentDto> ChangeStatusAsync(long id, string status, CancellationToken ct = default) =>
        SendAsync<DocumentDto>(HttpMethod.Post, $"api/documents/{id}/status", new ChangeStatusRequest { Status = status }, ct);

    public Task<List<SenderDto>> SearchSendersAsync(string search, CancellationToken ct = default) =>
        SendAsync<List<SenderDto>>(HttpMethod.Get, $"api/senders?search={Uri.EscapeDataString(search)}", null, ct);

    // Files travel as "multipart/form-data", the format browsers use for uploads.
    public Task<DocumentFileDto> UploadFileAsync(long documentId, string kind, string fileName, Stream content, CancellationToken ct = default)
    {
        var file = new StreamContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        var form = new MultipartFormDataContent { { new StringContent(kind), "kind" }, { file, "file", fileName } };
        return SendAsync<DocumentFileDto>(HttpMethod.Post, $"api/documents/{documentId}/files", form, ct);
    }

    public async Task DownloadFileAsync(long documentId, long fileId, Stream target, CancellationToken ct = default)
    {
        using var response = await SendAsync(HttpMethod.Get, $"api/documents/{documentId}/files/{fileId}", null, ct);
        await response.Content.CopyToAsync(target, ct);
    }

    public async Task RemoveFileAsync(long documentId, long fileId, CancellationToken ct = default)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"api/documents/{documentId}/files/{fileId}", null, ct);
    }

    public Task<CatalogItemDto> SaveCatalogItemAsync(string catalog, int? id, SaveCatalogItemRequest request, CancellationToken ct = default) =>
        id is null
            ? SendAsync<CatalogItemDto>(HttpMethod.Post, $"api/catalogs/{catalog}", request, ct)
            : SendAsync<CatalogItemDto>(HttpMethod.Put, $"api/catalogs/{catalog}/{id}", request, ct);

    public Task<List<UserDto>> GetUsersAsync(CancellationToken ct = default) =>
        SendAsync<List<UserDto>>(HttpMethod.Get, "api/users", null, ct);

    public Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default) =>
        SendAsync<UserDto>(HttpMethod.Post, "api/users", request, ct);

    public Task<UserDto> UpdateUserAsync(int id, UpdateUserRequest request, CancellationToken ct = default) =>
        SendAsync<UserDto>(HttpMethod.Put, $"api/users/{id}", request, ct);

    public async Task ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken ct = default)
    {
        using var response = await SendAsync(HttpMethod.Post, $"api/users/{id}/reset-password", request, ct);
    }

    // "?search=agua%20potable&page=2": only filters that have a value. Names match the
    // properties of DocumentQuery, which the API fills from the URL.
    private static string ToQueryString(DocumentQuery q)
    {
        var parts = new List<string>();
        void Add(string name, object? value)
        {
            var text = value switch
            {
                null => null,
                DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                _ => Convert.ToString(value, CultureInfo.InvariantCulture),
            };
            if (!string.IsNullOrEmpty(text))
            {
                parts.Add($"{name}={Uri.EscapeDataString(text)}");
            }
        }

        Add("search", q.Search);
        Add("from", q.From);
        Add("to", q.To);
        Add("year", q.Year);
        Add("organizationalUnitId", q.OrganizationalUnitId);
        Add("sectorId", q.SectorId);
        Add("municipalityId", q.MunicipalityId);
        Add("priorityId", q.PriorityId);
        Add("status", q.Status);
        Add("needsReview", q.NeedsReview);
        Add("sortBy", q.SortBy);
        Add("sortDescending", q.SortDescending);
        Add("page", q.Page);
        Add("pageSize", q.PageSize);
        return parts.Count == 0 ? "" : "?" + string.Join("&", parts);
    }

    // Sends and reads the JSON answer.
    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var response = await SendAsync(method, path, body, ct);
        return (await response.Content.ReadFromJsonAsync<T>(Json, ct))!;
    }

    // One place for every request: adds the token, sends, and turns any failure into
    // an ApiException with a Spanish message the screen can show as is.
    // Returns only successful responses; the caller disposes them.
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        if (session.Token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        }

        if (body is not null)
        {
            request.Content = body as HttpContent ?? JsonContent.Create(body, body.GetType(), options: Json);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            // Network down, server stopped, or timeout.
            throw new ApiException(0, UiText.ServerUnreachable);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            // A logged-in user getting 401 means the token is no longer valid.
            if (response.StatusCode == HttpStatusCode.Unauthorized && session.IsLoggedIn)
            {
                messenger.Send(new SessionExpiredMessage());
                throw new ApiException(401, UiText.SessionExpired);
            }

            throw await ToApiExceptionAsync(response, ct);
        }
    }

    // The API answers errors as "problem details": { "title": "...", "errors": { field: [..] } }.
    private static async Task<ApiException> ToApiExceptionAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var status = (int)response.StatusCode;
        Problem? problem = null;
        try
        {
            problem = await response.Content.ReadFromJsonAsync<Problem>(Json, ct);
        }
        catch (JsonException)
        {
            // Not JSON (e.g. a proxy error page): fall back to a generic message.
        }

        var message = status switch
        {
            403 => UiText.Forbidden,
            _ when problem?.Errors is { Count: > 0 } => problem.Errors.Values.First().First(),
            _ when !string.IsNullOrWhiteSpace(problem?.Title) && status is < 500 or 503 => problem!.Title!,
            _ => UiText.UnexpectedError,
        };
        return new ApiException(status, message, problem?.Errors);
    }

    private sealed class Problem
    {
        public string? Title { get; set; }
        public Dictionary<string, string[]>? Errors { get; set; }
    }
}
