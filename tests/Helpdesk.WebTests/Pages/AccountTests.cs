using System.Net;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class AccountTests : WebTestContext
{
    [Fact]
    public void Account_Authenticated_ShowsProfileRolesAndSessionWithoutTokens()
    {
        var profile = TestData.AdminProfile();
        var session = TestData.Session(profile, accessToken: "hidden-access-token", refreshToken: "hidden-refresh-token");
        SetStoredSession(session);
        Http.Handler = (request, _) =>
        {
            Assert.Equal("api/auth/me", request.ApiPath());
            Assert.Equal("Bearer hidden-access-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
        };

        var cut = Render<Account>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ada Admin", cut.Markup);
            Assert.Contains("admin@helpdesk.local", cut.Markup);
            Assert.Contains("IT", cut.Markup);
            Assert.Contains("Admin", cut.Markup);
            Assert.Contains("scade", cut.Markup);
            Assert.DoesNotContain("hidden-access-token", cut.Markup);
            Assert.DoesNotContain("hidden-refresh-token", cut.Markup);
        });
    }

    [Fact]
    public void Account_NetworkError_ShowsErrorAndRetryRecovers()
    {
        var profile = TestData.TechnicianProfile();
        SetStoredSession(TestData.Session(profile));
        var fail = true;
        Http.Handler = (request, _) =>
        {
            if (fail)
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
        };

        var cut = Render<Account>();
        cut.WaitForAssertion(() => Assert.Contains("Profilo non disponibile", cut.Markup));
        Assert.Contains("Impossibile contattare l'API", cut.Markup);

        fail = false;
        cut.Find("button").Click();

        cut.WaitForAssertion(() => Assert.Contains("Tina Tecnico", cut.Markup));
    }

    [Fact]
    public void Account_Transient401_ShowsErrorInsteadOfBlankPageAndKeepsSession()
    {
        var session = TestData.Session(
            TestData.EndUserProfile(),
            accessToken: "secret-access-token",
            refreshToken: "secret-refresh-token");
        SetStoredSession(session);
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        };

        var cut = Render<Account>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Profilo non disponibile", cut.Markup);
            Assert.Contains("Impossibile rinnovare la sessione", cut.Markup);
            Assert.DoesNotContain("secret-access-token", cut.Markup);
            Assert.DoesNotContain("secret-refresh-token", cut.Markup);
        });
        Assert.NotNull(Js["helpdesk.session"]);
    }

    [Fact]
    public void Account_RefreshRejected_ClearsSessionAndRedirectsToExpiredLogin()
    {
        SetStoredSession(TestData.Session(TestData.EndUserProfile()));
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));

        var cut = Render<Account>();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/login?expired=true", Navigation.Uri));
        Assert.Null(Js["helpdesk.session"]);
    }
}
