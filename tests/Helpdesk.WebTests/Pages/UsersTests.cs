using System.Net;
using System.Text.Json;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class UsersTests : WebTestContext
{
    [Fact]
    public void Users_LoadingThenList_ShowsUsersAndRoles()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (_, _) => release.Task;

        var cut = Render<Users>();

        Assert.Contains("Caricamento utenti...", cut.Markup);
        release.SetResult(TestResponses.Json(
            HttpStatusCode.OK,
            new[]
            {
                User("ada@example.com", "Ada", "Admin", "IT", AppRoles.Admin),
                User("tina@example.com", "Tina", "Tecnico", "Supporto", AppRoles.Technician)
            }));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ada Admin", cut.Markup);
            Assert.Contains("ada@example.com", cut.Markup);
            Assert.Contains("Tina Tecnico", cut.Markup);
            Assert.Contains("tina@example.com", cut.Markup);
            Assert.Contains("2 utenti", cut.Markup);
        });
    }

    [Fact]
    public void Users_Empty_ShowsEmptyState()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<UserSummary>()));

        var cut = Render<Users>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nessun utente", cut.Markup);
            Assert.Contains("Non ci sono utenti da mostrare.", cut.Markup);
            Assert.Contains("0 utenti", cut.Markup);
        });
    }

    [Fact]
    public void Users_ErrorThenRetry_ShowsErrorAndRecovers()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var fail = true;
        Http.Handler = (_, _) =>
        {
            if (fail)
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                new[] { User("recuperato@example.com", "Utente", "Recuperato", "QA", AppRoles.EndUser) }));
        };

        var cut = Render<Users>();

        cut.WaitForAssertion(() => Assert.Contains("Impossibile contattare l'API", cut.Markup));

        fail = false;
        cut.FindAll("button").First(button => button.TextContent.Contains("Riprova")).Click();

        cut.WaitForAssertion(() => Assert.Contains("recuperato@example.com", cut.Markup));
    }

    [Fact]
    public void Users_RoleFilterAndReset_BuildsQueryAndClearsSelection()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<UserSummary>()));
        var cut = Render<Users>();
        Assert.Equal("api/users", Http.Requests[^1].PathAndQuery);

        cut.Find("#users-role-filter").Change(AppRoles.Technician);

        Assert.Equal("api/users?role=Tecnico", Http.Requests[^1].PathAndQuery);

        cut.FindAll("button").First(button => button.TextContent.Contains("Azzera filtro")).Click();

        Assert.Equal("api/users", Http.Requests[^1].PathAndQuery);
        Assert.Equal(string.Empty, cut.Find("#users-role-filter").GetAttribute("value") ?? string.Empty);
    }

    [Fact]
    public void Users_EmptyFilteredResult_ShowsResetAction()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<UserSummary>()));
        var cut = Render<Users>();

        cut.Find("#users-role-filter").Change(AppRoles.Admin);

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nessun utente corrisponde al ruolo selezionato.", cut.Markup);
            Assert.Contains(cut.FindAll("button"), button => button.TextContent.Contains("Azzera il filtro"));
        });
    }

    [Fact]
    public void Users_ClientValidation_EmptyForm_ShowsRequiredErrorsAndNoPostRequest()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<UserSummary>()));
        var cut = Render<Users>();

        cut.Find("#create-user-form").Submit();

        Assert.Contains("Inserisci l'email.", cut.Markup);
        Assert.Contains("Inserisci la password.", cut.Markup);
        Assert.Contains("Il nome è obbligatorio.", cut.Markup);
        Assert.Contains("Il cognome è obbligatorio.", cut.Markup);
        Assert.Contains("Il reparto è obbligatorio.", cut.Markup);
        Assert.DoesNotContain(Http.Requests, request => request.Method == "POST");
    }

    [Fact]
    public void Users_CreateUser_SendsPayloadShowsSuccessClearsPasswordAndKeepsSession()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        SetStoredSession(TestData.Session(TestData.AdminProfile()));
        var created = User("nuovo@example.com", "Nuovo", "Utente", "QA", AppRoles.Technician);
        Http.Handler = (request, _) =>
        {
            if (request.Method == HttpMethod.Post && request.ApiPath() == "api/users")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.Created, created));
            }

            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                request.ApiPath() == "api/users?role=Tecnico"
                    ? new[] { created }
                    : Array.Empty<UserSummary>()));
        };
        var cut = Render<Users>();
        FillCreateUser(cut, role: AppRoles.Technician);

        cut.FindAll("button").First(button => button.TextContent.Contains("Crea utente")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Utente nuovo@example.com creato con ruolo Tecnico.", cut.Markup);
            Assert.Contains("nuovo@example.com", cut.Markup);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        var post = Assert.Single(Http.Requests, request => request.Method == "POST");
        Assert.Equal("api/users", post.PathAndQuery);
        Assert.Equal("Bearer access-token", post.Authorization);
        var body = post.Body;
        Assert.NotNull(body);
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal("nuovo@example.com", root.GetProperty("email").GetString());
        Assert.Equal("Nuova123!", root.GetProperty("password").GetString());
        Assert.Equal("Nuovo", root.GetProperty("firstName").GetString());
        Assert.Equal("Utente", root.GetProperty("lastName").GetString());
        Assert.Equal("QA", root.GetProperty("department").GetString());
        Assert.Equal("Tecnico", root.GetProperty("role").GetString());
        Assert.True(string.IsNullOrEmpty(cut.Find("#user-password").GetAttribute("value")));
        var storedSession = Js["helpdesk.session"];
        Assert.NotNull(storedSession);
        Assert.Contains("admin@helpdesk.local", storedSession);
        Assert.DoesNotContain("nuovo@example.com", storedSession);
    }

    [Fact]
    public void Users_CreateUser_FieldErrors_ShowsFieldErrorsAndStaysOnPage()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (request, _) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                return Task.FromResult(TestResponses.Problem(
                    HttpStatusCode.BadRequest,
                    title: "Richiesta non valida",
                    detail: "Si sono verificati uno o più errori di validazione.",
                    errors: new Dictionary<string, string[]>
                    {
                        ["Email"] = ["L'email non è valida."],
                        ["Password"] = ["La password deve contenere almeno 8 caratteri."],
                        ["Role"] = ["Il ruolo deve essere uno tra: Admin, Tecnico, UtenteBase."]
                    }));
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
        };
        var cut = Render<Users>();
        FillCreateUser(cut);

        cut.FindAll("button").First(button => button.TextContent.Contains("Crea utente")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("L'email non è valida.", cut.Markup);
            Assert.Contains("La password deve contenere almeno 8 caratteri.", cut.Markup);
            Assert.Contains("Il ruolo deve essere uno tra: Admin, Tecnico, UtenteBase.", cut.Markup);
            Assert.Contains("Controlla i campi evidenziati e riprova.", cut.Markup);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        Assert.DoesNotContain("creato con ruolo", cut.Markup);
    }

    [Fact]
    public void Users_CreateUser_DuplicateEmail_ShowsServerMessageAndDoesNotLeakPassword()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        const string password = "Segreta123!";
        Http.Handler = (request, _) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                return Task.FromResult(TestResponses.Problem(
                    HttpStatusCode.BadRequest,
                    title: "Richiesta non valida",
                    detail: "Si sono verificati uno o più errori di validazione.",
                    errors: new Dictionary<string, string[]>
                    {
                        ["UserCreation"] = ["Esiste già un utente con questa email."]
                    }));
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
        };
        var cut = Render<Users>();
        FillCreateUser(cut, password: password);

        cut.FindAll("button").First(button => button.TextContent.Contains("Crea utente")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Esiste già un utente con questa email.", cut.Markup);
            Assert.DoesNotContain("Controlla i campi evidenziati e riprova.", cut.Markup);
            Assert.DoesNotContain(password, cut.Markup);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
    }

    [Fact]
    public async Task Users_CreateUser_DoubleSubmit_SendsOnePostRequest()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var created = User("nuovo@example.com", "Nuovo", "Utente", "QA", AppRoles.Technician);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (request, _) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                started.TrySetResult();
                return release.Task;
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
        };
        var cut = Render<Users>();
        FillCreateUser(cut);

        var form = cut.Find("#create-user-form");
        var firstSubmit = form.SubmitAsync(new EventArgs());
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cut.WaitForAssertion(() =>
        {
            Assert.True(cut.Find("button[type=submit]").HasAttribute("disabled"));
            Assert.Contains("Creazione in corso...", cut.Markup);
        });
        var secondSubmit = form.SubmitAsync(new EventArgs());
        release.SetResult(TestResponses.Json(HttpStatusCode.Created, created));

        await Task.WhenAll(firstSubmit, secondSubmit).WaitAsync(TimeSpan.FromSeconds(5));

        cut.WaitForAssertion(() => Assert.Contains("creato con ruolo Tecnico", cut.Markup));
        Assert.Equal(1, Http.Requests.Count(request => request.Method == "POST"));
    }

    private static void FillCreateUser(
        IRenderedComponent<Users> cut,
        string email = "nuovo@example.com",
        string password = "Nuova123!",
        string role = AppRoles.Technician)
    {
        cut.Find("#user-email").Change(email);
        cut.Find("#user-password").Change(password);
        cut.Find("#user-first-name").Change("Nuovo");
        cut.Find("#user-last-name").Change("Utente");
        cut.Find("#user-department").Change("QA");
        cut.Find("#user-role").Change(role);
    }

    private static UserSummary User(
        string email,
        string firstName,
        string lastName,
        string department,
        params string[] roles)
        => new(Guid.NewGuid(), email, firstName, lastName, department, roles);
}
