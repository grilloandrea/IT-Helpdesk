using System.Net;
using System.Text.Json;
using Helpdesk.Web;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class RegisterTests : WebTestContext
{
    [Fact]
    public void Register_ClientValidation_EmptyForm_ShowsRequiredErrorsAndNoRequest()
    {
        var cut = Render<Register>();

        cut.Find("form").Submit();

        Assert.Contains("Inserisci l'email.", cut.Markup);
        Assert.Contains("Inserisci la password.", cut.Markup);
        Assert.Contains("Il nome è obbligatorio.", cut.Markup);
        Assert.Contains("Il cognome è obbligatorio.", cut.Markup);
        Assert.Contains("Il reparto è obbligatorio.", cut.Markup);
        Assert.Empty(Http.Requests);
    }

    [Fact]
    public void Register_ValidForm_SendsNoRoleSavesSessionAndNavigatesToLocalReturnUrl()
    {
        var profile = RegisteredProfile();
        SetupSuccessfulRegister(profile);
        var cut = RenderRegisterPage(returnUrl: "/tickets?status=New");
        FillRegister(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
            Assert.Equal("http://localhost/tickets?status=New", Navigation.Uri));
        Assert.Equal("api/auth/register", Http.Requests[0].PathAndQuery);
        Assert.Equal("api/auth/me", Http.Requests[1].PathAndQuery);
        var storedSession = Js["helpdesk.session"];
        Assert.NotNull(storedSession);
        Assert.Contains(profile.Email, storedSession);
        var body = Http.Requests[0].Body;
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

    [Theory]
    [InlineData("https://evil.example/steal")]
    [InlineData("http://evil.example/steal")]
    [InlineData("//evil.example/steal")]
    [InlineData("/\\evil.example/steal")]
    [InlineData("\\\\evil.example\\steal")]
    public void Register_UnsafeReturnUrl_NavigatesToAccount(string returnUrl)
    {
        SetupSuccessfulRegister(RegisteredProfile());
        var cut = RenderRegisterPage(returnUrl);
        FillRegister(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/account", Navigation.Uri));
    }

    [Fact]
    public void Register_ServerFieldErrors_ShowsFieldErrorsAndStaysOnPage()
    {
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Problem(
            HttpStatusCode.BadRequest,
            title: "Richiesta non valida",
            detail: "Si sono verificati uno o più errori di validazione.",
            errors: new Dictionary<string, string[]>
            {
                ["Email"] = ["L'email non è valida."],
                ["Password"] = ["La password deve contenere almeno 8 caratteri."],
                ["FirstName"] = ["Il nome non è valido."],
                ["LastName"] = ["Il cognome non è valido."],
                ["Department"] = ["Il reparto non è valido."]
            }));
        var cut = Render<Register>();
        FillRegister(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("L'email non è valida.", cut.Markup);
            Assert.Contains("La password deve contenere almeno 8 caratteri.", cut.Markup);
            Assert.Contains("Il nome non è valido.", cut.Markup);
            Assert.Contains("Il cognome non è valido.", cut.Markup);
            Assert.Contains("Il reparto non è valido.", cut.Markup);
            Assert.Contains("Controlla i campi evidenziati e riprova.", cut.Markup);
            Assert.Equal("http://localhost/", Navigation.Uri);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        Assert.Single(Http.Requests);
        Assert.Null(Js["helpdesk.session"]);
    }

    [Fact]
    public void Register_DuplicateEmail_ShowsServerMessageAndStaysOnPage()
    {
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Problem(
            HttpStatusCode.BadRequest,
            title: "Richiesta non valida",
            detail: "Si sono verificati uno o più errori di validazione.",
            errors: new Dictionary<string, string[]>
            {
                ["Registration"] = ["Esiste già un utente con questa email."]
            }));
        var cut = Render<Register>();
        FillRegister(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Esiste già un utente con questa email.", cut.Markup);
            Assert.DoesNotContain("Controlla i campi evidenziati e riprova.", cut.Markup);
            Assert.Equal("http://localhost/", Navigation.Uri);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        Assert.Single(Http.Requests);
        Assert.Null(Js["helpdesk.session"]);
    }

    [Fact]
    public void Register_Unauthorized_ShowsFailureAndStaysOnPage()
    {
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        var cut = Render<Register>();
        FillRegister(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Registrazione non riuscita. Riprova.", cut.Markup);
            Assert.Equal("http://localhost/", Navigation.Uri);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        Assert.Null(Js["helpdesk.session"]);
    }

    [Fact]
    public void Register_NetworkError_ShowsActionableMessageAndStaysOnPage()
    {
        Http.Handler = (_, _) => throw new HttpRequestException("rete non disponibile");
        var cut = Render<Register>();
        FillRegister(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Impossibile contattare l'API. Verifica che sia avviata.", cut.Markup);
            Assert.Equal("http://localhost/", Navigation.Uri);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        Assert.Null(Js["helpdesk.session"]);
    }

    [Fact]
    public void Register_ProfileFailure_ClearsSessionAndShowsError()
    {
        var profile = RegisteredProfile();
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/register")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "access-register", "refresh-register")));
            }

            throw new HttpRequestException("rete non disponibile");
        };
        var cut = Render<Register>();
        FillRegister(cut);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains(
                "Registrazione riuscita, ma il profilo non è raggiungibile. Verifica che l'API sia avviata.",
                cut.Markup);
            Assert.Equal("http://localhost/", Navigation.Uri);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        Assert.Null(Js["helpdesk.session"]);
    }

    [Fact]
    public async Task Register_DoubleSubmit_SendsOneRequestAndNavigatesOnce()
    {
        var profile = RegisteredProfile();
        var registerCalls = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/register")
            {
                Interlocked.Increment(ref registerCalls);
                started.TrySetResult();
                return release.Task;
            }

            if (request.ApiPath() == "api/auth/me")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
        var cut = Render<Register>();
        FillRegister(cut);

        var form = cut.Find("form");
        var firstSubmit = form.SubmitAsync(new EventArgs());
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cut.WaitForAssertion(() =>
        {
            Assert.True(cut.Find("button[type=submit]").HasAttribute("disabled"));
            Assert.Contains("Registrazione in corso...", cut.Markup);
        });
        var secondSubmit = form.SubmitAsync(new EventArgs());
        release.SetResult(TestResponses.Json(
            HttpStatusCode.OK,
            TestData.AuthResponse(profile, "access-register", "refresh-register")));

        await Task.WhenAll(firstSubmit, secondSubmit).WaitAsync(TimeSpan.FromSeconds(5));

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/account", Navigation.Uri));
        Assert.Equal(1, registerCalls);
        Assert.Single(Http.Requests, request => request.PathAndQuery == "api/auth/register");
    }

    [Fact]
    public void Register_AlreadyAuthenticated_RedirectsToAccount()
    {
        var profile = TestData.AdminProfile();
        SetStoredSession(TestData.Session(profile));
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/me")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
        Navigation.NavigateTo("/register");

        var cut = Render<App>();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/account", Navigation.Uri));
    }

    [Fact]
    public void Register_LoginLink_IsVisibleAndPreservesReturnUrl()
    {
        Navigation.NavigateTo("/register?returnUrl=%2Ftickets");
        var app = Render<App>();
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("#register-email")));

        var link = Assert.Single(
            app.FindAll(".auth-card a"),
            anchor => anchor.TextContent.Trim() == "Accedi");
        Assert.Equal("/login?returnUrl=%2Ftickets", link.GetAttribute("href"));
    }

    [Fact]
    public void Login_RegisterLink_IsVisibleAndPreservesReturnUrl()
    {
        Navigation.NavigateTo("/login?returnUrl=%2Ftickets");
        var app = Render<App>();
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("#email")));

        var link = Assert.Single(
            app.FindAll(".auth-card a"),
            anchor => anchor.TextContent.Trim() == "Registrati");
        Assert.Equal("/register?returnUrl=%2Ftickets", link.GetAttribute("href"));
    }

    private IRenderedComponent<Register> RenderRegisterPage(string? returnUrl = null)
    {
        var uri = "/register";
        if (!string.IsNullOrWhiteSpace(returnUrl))
        {
            uri += $"?returnUrl={Uri.EscapeDataString(returnUrl)}";
        }

        Navigation.NavigateTo(uri);
        var app = Render<App>();
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("#register-email")));
        return app.FindComponent<Register>();
    }

    private void SetupSuccessfulRegister(UserProfile profile)
    {
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/register")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "access-register", "refresh-register")));
            }

            if (request.ApiPath() == "api/auth/me")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
    }

    private static void FillRegister(
        IRenderedComponent<Register> cut,
        string email = "nuovo@example.com",
        string password = "Nuova123!",
        string firstName = "Nuovo",
        string lastName = "Utente",
        string department = "QA")
    {
        cut.Find("#register-email").Change(email);
        cut.Find("#register-password").Change(password);
        cut.Find("#register-first-name").Change(firstName);
        cut.Find("#register-last-name").Change(lastName);
        cut.Find("#register-department").Change(department);
    }

    private static UserProfile RegisteredProfile()
        => TestData.Profile(
            Guid.NewGuid(),
            "nuovo@example.com",
            "Nuovo",
            "Utente",
            "QA",
            AppRoles.EndUser);
}
