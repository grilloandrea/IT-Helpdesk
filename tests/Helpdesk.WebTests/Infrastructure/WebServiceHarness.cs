using System.Text.Json;
using Helpdesk.Web.Models;
using Helpdesk.Web.Services;

namespace Helpdesk.WebTests.Infrastructure;

public sealed class WebServiceHarness
{
    public WebServiceHarness()
    {
        HttpClient = new HttpClient(Http) { BaseAddress = new Uri("http://localhost/") };
        TokenStore = new TokenStore(Js);
        AuthenticationStateProvider = new TokenAuthenticationStateProvider(TokenStore);
        AuthApiClient = new AuthApiClient(HttpClient);
        TokenRefresher = new TokenRefresher(AuthApiClient, TokenStore, AuthenticationStateProvider);
        HelpdeskApiClient = new HelpdeskApiClient(HttpClient, TokenStore, TokenRefresher);
        AuthService = new AuthService(
            AuthApiClient,
            HelpdeskApiClient,
            TokenStore,
            TokenRefresher,
            AuthenticationStateProvider);
    }

    public FakeJsRuntime Js { get; } = new();

    public FakeHttpMessageHandler Http { get; } = new();

    public HttpClient HttpClient { get; }

    public TokenStore TokenStore { get; }

    public TokenAuthenticationStateProvider AuthenticationStateProvider { get; }

    public TokenRefresher TokenRefresher { get; }

    public AuthApiClient AuthApiClient { get; }

    public HelpdeskApiClient HelpdeskApiClient { get; }

    public AuthService AuthService { get; }

    public void SetStoredSession(StoredSession session)
    {
        Js["helpdesk.session"] = JsonSerializer.Serialize(
            session,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }
}
