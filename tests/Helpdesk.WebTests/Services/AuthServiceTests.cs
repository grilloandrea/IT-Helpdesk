using System.Net;
using System.Text.Json;
using Helpdesk.Web.Models;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Services;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task LoginAsync_Success_SavesSessionLoadsProfileAndNotifies()
    {
        var harness = new WebServiceHarness();
        var profile = TestData.AdminProfile();
        var stateNotifications = 0;
        harness.AuthenticationStateProvider.AuthenticationStateChanged += _ => stateNotifications++;
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/login")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "access-1", "refresh-1")));
            }

            Assert.Equal("api/auth/me", request.ApiPath());
            Assert.Equal("Bearer access-1", request.Headers.Authorization?.ToString());
            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
        };

        var result = await harness.AuthService.LoginAsync("admin@helpdesk.local", "Admin123!");

        Assert.True(result.Succeeded);
        Assert.Equal(profile.Email, result.User?.Email);
        var session = await harness.TokenStore.GetSessionAsync();
        Assert.NotNull(session);
        Assert.Equal("access-1", session.AccessToken);
        Assert.Equal("refresh-1", session.RefreshToken);
        Assert.Equal(profile.Roles, session.User.Roles);
        Assert.Equal(["api/auth/login", "api/auth/me"], harness.Http.Requests.Select(item => item.PathAndQuery));
        Assert.True(stateNotifications > 0);
    }

    [Fact]
    public async Task LoginAsync_InvalidCredentials_ReturnsFailureWithoutSession()
    {
        var harness = new WebServiceHarness();
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));

        var result = await harness.AuthService.LoginAsync("utente@helpdesk.local", "wrong");

        Assert.False(result.Succeeded);
        Assert.Equal("Email o password non corretti.", result.Error);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
    }

    [Fact]
    public async Task LoginAsync_ProfileNetworkError_ClearsSessionAndReturnsActionableMessage()
    {
        var harness = new WebServiceHarness();
        var profile = TestData.EndUserProfile();
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/login")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile)));
            }

            throw new HttpRequestException("rete non disponibile");
        };

        var result = await harness.AuthService.LoginAsync("utente@helpdesk.local", "Utente123!");

        Assert.False(result.Succeeded);
        Assert.Equal(
            "Login riuscito, ma il profilo non è raggiungibile. Verifica che l'API sia avviata.",
            result.Error);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
    }

    [Fact]
    public async Task InitializeAsync_NoSession_NotifiesAnonymous()
    {
        var harness = new WebServiceHarness();
        var stateNotifications = 0;
        harness.AuthenticationStateProvider.AuthenticationStateChanged += _ => stateNotifications++;

        await harness.AuthService.InitializeAsync();

        Assert.True(stateNotifications > 0);
        var state = await harness.AuthenticationStateProvider.GetAuthenticationStateAsync();
        Assert.False(state.User.Identity?.IsAuthenticated);
        Assert.Empty(harness.Http.Requests);
    }

    [Fact]
    public async Task InitializeAsync_ExpiredAccessToken_RefreshesThenLoadsProfile()
    {
        var harness = new WebServiceHarness();
        var profile = TestData.TechnicianProfile();
        harness.SetStoredSession(TestData.Session(
            profile,
            accessToken: "old-access",
            refreshToken: "old-refresh",
            accessTokenExpiresAtUtc: TestData.Past));
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "new-access", "new-refresh")));
            }

            Assert.Equal("api/auth/me", request.ApiPath());
            Assert.Equal("Bearer new-access", request.Headers.Authorization?.ToString());
            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
        };

        await harness.AuthService.InitializeAsync();

        var session = await harness.TokenStore.GetSessionAsync();
        Assert.NotNull(session);
        Assert.Equal("new-access", session.AccessToken);
        Assert.Equal("new-refresh", session.RefreshToken);
        Assert.Equal(
            ["api/auth/refresh", "api/auth/me"],
            harness.Http.Requests.Select(item => item.PathAndQuery));
        var state = await harness.AuthenticationStateProvider.GetAuthenticationStateAsync();
        Assert.True(state.User.IsInRole("Tecnico"));
    }

    [Fact]
    public async Task InitializeAsync_ExpiredRefreshToken_ClearsSessionAndMarksExpired()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(
            TestData.AdminProfile(),
            refreshTokenExpiresAtUtc: TestData.Past));

        await harness.AuthService.InitializeAsync();

        Assert.Null(await harness.TokenStore.GetSessionAsync());
        Assert.True(harness.AuthenticationStateProvider.SessionExpired);
        Assert.Empty(harness.Http.Requests);
    }

    [Fact]
    public async Task InitializeAsync_ApiUnavailable_KeepsStoredSession()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(TestData.EndUserProfile()));
        harness.Http.Handler = (_, _) => throw new HttpRequestException("rete non disponibile");

        await harness.AuthService.InitializeAsync();

        Assert.NotNull(await harness.TokenStore.GetSessionAsync());
        Assert.False(harness.AuthenticationStateProvider.SessionExpired);
    }

    [Fact]
    public async Task LogoutAsync_RevokesRefreshTokenAndClearsSession()
    {
        var harness = new WebServiceHarness();
        var session = TestData.Session(TestData.TechnicianProfile(), refreshToken: "logout-refresh");
        harness.SetStoredSession(session);
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.NoContent));

        await harness.AuthService.LogoutAsync();

        Assert.Null(await harness.TokenStore.GetSessionAsync());
        Assert.False(harness.AuthenticationStateProvider.SessionExpired);
        var request = Assert.Single(harness.Http.Requests);
        Assert.Equal("api/auth/logout", request.PathAndQuery);
        using var document = JsonDocument.Parse(request.Body!);
        Assert.Equal("logout-refresh", document.RootElement.GetProperty("refreshToken").GetString());
        var state = await harness.AuthenticationStateProvider.GetAuthenticationStateAsync();
        Assert.False(state.User.Identity?.IsAuthenticated);
    }

    [Fact]
    public async Task LogoutAsync_ApiUnreachable_StillClearsLocalSession()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(TestData.EndUserProfile()));
        harness.Http.Handler = (_, _) => throw new HttpRequestException("rete non disponibile");

        await harness.AuthService.LogoutAsync();

        Assert.Null(await harness.TokenStore.GetSessionAsync());
    }

    [Fact]
    public async Task RegisterAsync_Success_SavesSessionLoadsProfileAndSendsNoRole()
    {
        var harness = new WebServiceHarness();
        var profile = RegisteredProfile();
        var stateNotifications = 0;
        harness.AuthenticationStateProvider.AuthenticationStateChanged += _ => stateNotifications++;
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/register")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "access-register", "refresh-register")));
            }

            Assert.Equal("api/auth/me", request.ApiPath());
            Assert.Equal("Bearer access-register", request.Headers.Authorization?.ToString());
            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
        };

        var result = await harness.AuthService.RegisterAsync(NewRegisterRequest());

        Assert.True(result.Succeeded);
        Assert.Equal(profile.Email, result.User?.Email);
        var session = await harness.TokenStore.GetSessionAsync();
        Assert.NotNull(session);
        Assert.Equal("access-register", session.AccessToken);
        Assert.Equal("refresh-register", session.RefreshToken);
        Assert.Equal([AppRoles.EndUser], session.User.Roles);
        Assert.Equal(
            ["api/auth/register", "api/auth/me"],
            harness.Http.Requests.Select(item => item.PathAndQuery));
        Assert.True(stateNotifications > 0);

        var registerRequest = harness.Http.Requests[0];
        Assert.Equal("POST", registerRequest.Method);
        var body = registerRequest.Body;
        Assert.NotNull(body);
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal("nuovo@example.com", root.GetProperty("email").GetString());
        Assert.Equal("Nuova123!", root.GetProperty("password").GetString());
        Assert.Equal("Nuovo", root.GetProperty("firstName").GetString());
        Assert.Equal("Utente", root.GetProperty("lastName").GetString());
        Assert.Equal("QA", root.GetProperty("department").GetString());
        Assert.False(root.TryGetProperty("role", out _));
    }

    [Fact]
    public async Task RegisterAsync_DuplicateEmail_ReturnsServerMessageWithoutSession()
    {
        var harness = new WebServiceHarness();
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Problem(
            HttpStatusCode.BadRequest,
            title: "Richiesta non valida",
            detail: "Si sono verificati uno o più errori di validazione.",
            errors: new Dictionary<string, string[]>
            {
                ["Registration"] = ["Esiste già un utente con questa email."]
            }));

        var result = await harness.AuthService.RegisterAsync(NewRegisterRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("Controlla i campi evidenziati e riprova.", result.Error);
        Assert.NotNull(result.FieldErrors);
        Assert.Equal(
            ["Esiste già un utente con questa email."],
            result.FieldErrors["Registration"]);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
        Assert.Single(harness.Http.Requests);
    }

    [Fact]
    public async Task RegisterAsync_ValidationErrors_ReturnsFieldErrorsWithoutSession()
    {
        var harness = new WebServiceHarness();
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Problem(
            HttpStatusCode.BadRequest,
            title: "Richiesta non valida",
            detail: "Si sono verificati uno o più errori di validazione.",
            errors: new Dictionary<string, string[]>
            {
                ["Email"] = ["L'email non è valida."],
                ["Password"] = ["La password deve contenere almeno 8 caratteri."],
                ["FirstName"] = ["Il nome è obbligatorio."],
                ["LastName"] = ["Il cognome è obbligatorio."],
                ["Department"] = ["Il reparto è obbligatorio."]
            }));

        var result = await harness.AuthService.RegisterAsync(NewRegisterRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("Controlla i campi evidenziati e riprova.", result.Error);
        Assert.NotNull(result.FieldErrors);
        Assert.Equal(["L'email non è valida."], result.FieldErrors["Email"]);
        Assert.Equal(
            ["La password deve contenere almeno 8 caratteri."],
            result.FieldErrors["Password"]);
        Assert.Equal(["Il nome è obbligatorio."], result.FieldErrors["FirstName"]);
        Assert.Equal(["Il cognome è obbligatorio."], result.FieldErrors["LastName"]);
        Assert.Equal(["Il reparto è obbligatorio."], result.FieldErrors["Department"]);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
    }

    [Fact]
    public async Task RegisterAsync_Unauthorized_ReturnsFailureWithoutSession()
    {
        var harness = new WebServiceHarness();
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));

        var result = await harness.AuthService.RegisterAsync(NewRegisterRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("Registrazione non riuscita. Riprova.", result.Error);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
        Assert.Single(harness.Http.Requests);
    }

    [Fact]
    public async Task RegisterAsync_NetworkError_ReturnsActionableMessageWithoutSession()
    {
        var harness = new WebServiceHarness();
        harness.Http.Handler = (_, _) => throw new HttpRequestException("rete non disponibile");

        var result = await harness.AuthService.RegisterAsync(NewRegisterRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("Impossibile contattare l'API. Verifica che sia avviata.", result.Error);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
    }

    [Fact]
    public async Task RegisterAsync_ProfileUnauthorized_ClearsSessionAndReturnsFailure()
    {
        var harness = new WebServiceHarness();
        var profile = RegisteredProfile();
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/register")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "access-register", "refresh-register")));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        };

        var result = await harness.AuthService.RegisterAsync(NewRegisterRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("La sessione non è valida. Riprova.", result.Error);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
        var state = await harness.AuthenticationStateProvider.GetAuthenticationStateAsync();
        Assert.False(state.User.Identity?.IsAuthenticated);
    }

    [Fact]
    public async Task RegisterAsync_ProfileNetworkError_ClearsSessionAndReturnsActionableMessage()
    {
        var harness = new WebServiceHarness();
        var profile = RegisteredProfile();
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/register")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "access-register", "refresh-register")));
            }

            throw new HttpRequestException("rete non disponibile");
        };

        var result = await harness.AuthService.RegisterAsync(NewRegisterRequest());

        Assert.False(result.Succeeded);
        Assert.Equal(
            "Registrazione riuscita, ma il profilo non è raggiungibile. Verifica che l'API sia avviata.",
            result.Error);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
        var state = await harness.AuthenticationStateProvider.GetAuthenticationStateAsync();
        Assert.False(state.User.Identity?.IsAuthenticated);
    }

    [Fact]
    public async Task RegisterAsync_ProfileApiError_ClearsSessionAndReturnsActionableMessage()
    {
        var harness = new WebServiceHarness();
        var profile = RegisteredProfile();
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/register")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "access-register", "refresh-register")));
            }

            return Task.FromResult(TestResponses.Problem(
                HttpStatusCode.InternalServerError,
                detail: "Errore temporaneo."));
        };

        var result = await harness.AuthService.RegisterAsync(NewRegisterRequest());

        Assert.False(result.Succeeded);
        Assert.Equal(
            "Registrazione riuscita, ma il profilo non è raggiungibile. Riprova.",
            result.Error);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
    }

    [Fact]
    public async Task GetSessionInfoAsync_ReturnsSessionExpirations()
    {
        var harness = new WebServiceHarness();
        var session = TestData.Session(TestData.AdminProfile());
        harness.SetStoredSession(session);

        var info = await harness.AuthService.GetSessionInfoAsync();

        Assert.NotNull(info);
        Assert.Equal(session.AccessTokenExpiresAtUtc, info.AccessTokenExpiresAtUtc);
        Assert.Equal(session.RefreshTokenExpiresAtUtc, info.RefreshTokenExpiresAtUtc);
    }

    private static RegisterRequest NewRegisterRequest()
        => new("nuovo@example.com", "Nuova123!", "Nuovo", "Utente", "QA");

    private static UserProfile RegisteredProfile()
        => TestData.Profile(
            Guid.NewGuid(),
            "nuovo@example.com",
            "Nuovo",
            "Utente",
            "QA",
            AppRoles.EndUser);
}
