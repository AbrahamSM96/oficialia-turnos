using System.Net;
using CommunityToolkit.Mvvm.Messaging;
using Oficialia.Desktop.Core.Messages;
using Oficialia.Desktop.Core.Services;
using Oficialia.Shared.Auth;

namespace Oficialia.Desktop.Tests;

public sealed class ApiClientTests
{
    private static (ApiClient Client, StubHandler Handler, SessionContext Session, IMessenger Messenger) Create(
        HttpStatusCode status, string json, bool networkError = false)
    {
        var handler = new StubHandler(status, json) { ThrowNetworkError = networkError };
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://servidor/") };
        var session = new SessionContext();
        var messenger = new StrongReferenceMessenger();
        return (new ApiClient(http, session, messenger), handler, session, messenger);
    }

    [Fact]
    public async Task Successful_login_is_read_from_camelCase_json()
    {
        var (client, _, _, _) = Create(HttpStatusCode.OK,
            """{"accessToken":"abc","expiresAt":"2026-12-14T20:00:00Z","user":{"id":7,"username":"ana","fullName":"Ana","role":"admin","mustChangePassword":false}}""");

        var login = await client.LoginAsync(new LoginRequest { Username = "ana", Password = "x" });

        Assert.Equal("abc", login.AccessToken);
        Assert.Equal(7, login.User.Id);
        Assert.Equal(Roles.Admin, login.User.Role);
    }

    [Fact]
    public async Task Token_of_the_session_is_sent_in_the_authorization_header()
    {
        var (client, handler, session, _) = Create(HttpStatusCode.OK, "{}");
        session.Start(FakeApi.Login(Roles.Capturista));

        await client.GetCatalogsAsync();

        Assert.Equal("Bearer", handler.LastRequest!.Headers.Authorization!.Scheme);
        Assert.Equal("token-de-prueba", handler.LastRequest.Headers.Authorization.Parameter);
    }

    [Fact]
    public async Task Validation_errors_keep_their_fields_and_first_message()
    {
        var (client, _, _, _) = Create(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","errors":{"Summary":["Escribe el resumen del asunto."]}}""");

        var error = await Assert.ThrowsAsync<ApiException>(() => client.GetCatalogsAsync());

        Assert.Equal(400, error.StatusCode);
        Assert.Equal("Escribe el resumen del asunto.", error.Message);
        Assert.True(error.Errors.ContainsKey("Summary"));
    }

    [Fact]
    public async Task Wrong_login_shows_the_api_message()
    {
        var (client, _, _, _) = Create(HttpStatusCode.Unauthorized, """{"title":"Usuario o contraseña incorrectos."}""");

        var error = await Assert.ThrowsAsync<ApiException>(() => client.LoginAsync(new LoginRequest()));

        Assert.Equal("Usuario o contraseña incorrectos.", error.Message);
    }

    [Fact]
    public async Task Unauthorized_while_logged_in_announces_expired_session()
    {
        var (client, _, session, messenger) = Create(HttpStatusCode.Unauthorized, "");
        session.Start(FakeApi.Login(Roles.Capturista));
        var expired = false;
        messenger.Register<SessionExpiredMessage>(this, (_, _) => expired = true);

        var error = await Assert.ThrowsAsync<ApiException>(() => client.GetCatalogsAsync());

        Assert.True(expired);
        Assert.Equal(UiText.SessionExpired, error.Message);
    }

    [Fact]
    public async Task Server_down_gives_a_friendly_message()
    {
        var (client, _, _, _) = Create(HttpStatusCode.OK, "", networkError: true);

        var error = await Assert.ThrowsAsync<ApiException>(() => client.GetCatalogsAsync());

        Assert.Equal(0, error.StatusCode);
        Assert.Equal(UiText.ServerUnreachable, error.Message);
    }

    [Fact]
    public async Task Server_errors_do_not_show_technical_details()
    {
        var (client, _, _, _) = Create(HttpStatusCode.InternalServerError, """{"title":"NullReferenceException at line 42"}""");

        var error = await Assert.ThrowsAsync<ApiException>(() => client.GetCatalogsAsync());

        Assert.Equal(UiText.UnexpectedError, error.Message);
    }
}
