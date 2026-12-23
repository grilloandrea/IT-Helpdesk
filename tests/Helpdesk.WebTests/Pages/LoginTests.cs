using System.Net;
using Helpdesk.Web;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class LoginTests : WebTestContext
{
    [Fact]
    public void Login_ValidCredentials_NavigatesToLocalReturnUrl()
    {
        SetupSuccessfulLogin(TestData.AdminProfile());
        var cut = RenderLoginPage(returnUrl: "/tickets?status=New");
        FillCredentials(cut, "admin@helpdesk.local", "Admin123!");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/tickets?status=New", Navigation.Uri));
        Assert.Contains(Http.Requests, request => request.PathAndQuery == "api/auth/login");
        Assert.Contains(Http.Requests, request => request.PathAndQuery == "api/auth/me");
    }

    [Theory]
    [InlineData("https://evil.example/steal")]
    [InlineData("http://evil.example/steal")]
    [InlineData("//evil.example/steal")]
    [InlineData("/\\evil.example/steal")]
    [InlineData("\\\\evil.example\\steal")]
    public void Login_UnsafeReturnUrl_NavigatesToAccount(string returnUrl)
    {
        SetupSuccessfulLogin(TestData.EndUserProfile());
        var cut = RenderLoginPage(returnUrl);
        FillCredentials(cut, "utente@helpdesk.local", "Utente123!");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/account", Navigation.Uri));
    }

    [Fact]
    public void Login_InvalidCredentials_ShowsErrorAndDoesNotNavigate()
    {
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        var cut = RenderLoginPage();
        FillCredentials(cut, "utente@helpdesk.local", "sbagliata");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Email o password non corretti.", cut.Markup);
            Assert.Equal("http://localhost/login", Navigation.Uri);
        });
    }

    [Fact]
    public void Login_ClientValidation_EmptyForm_ShowsRequiredErrorsAndNoRequest()
    {
        var cut = RenderLoginPage();

        cut.Find("form").Submit();

        Assert.Contains("Inserisci l'email.", cut.Markup);
        Assert.Contains("Inserisci la password.", cut.Markup);
        Assert.Empty(Http.Requests);
    }

    [Fact]
    public void Login_ExpiredQuery_ShowsSessionExpiredBanner()
    {
        var cut = RenderLoginPage(expired: true);

        Assert.Contains("La sessione è scaduta. Effettua di nuovo l'accesso.", cut.Markup);
    }

    [Fact]
    public void Login_AlreadyAuthenticated_RedirectsToAccount()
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
        Navigation.NavigateTo("/login");

        var cut = Render<App>();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/account", Navigation.Uri));
    }

    private IRenderedComponent<Login> RenderLoginPage(string? returnUrl = null, bool expired = false)
    {
        var uri = "/login";
        if (!string.IsNullOrWhiteSpace(returnUrl))
        {
            uri += $"?returnUrl={Uri.EscapeDataString(returnUrl)}";
        }
        else if (expired)
        {
            uri += "?expired=true";
        }

        Navigation.NavigateTo(uri);
        var app = Render<App>();
        app.WaitForAssertion(() => Assert.NotEmpty(app.FindAll("#email")));
        return app.FindComponent<Login>();
    }

    private void SetupSuccessfulLogin(UserProfile profile)
    {
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/login")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "access-login", "refresh-login")));
            }

            if (request.ApiPath() == "api/auth/me")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
    }

    private static void FillCredentials(IRenderedComponent<Login> cut, string email, string password)
    {
        cut.Find("#email").Change(email);
        cut.Find("#password").Change(password);
    }
}
