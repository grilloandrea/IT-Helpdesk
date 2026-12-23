using System.Net;
using Helpdesk.Web.Layout;
using Helpdesk.Web.Models;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Layout;

public sealed class LoginDisplayTests : WebTestContext
{
    [Fact]
    public void LoginDisplay_Anonymous_ShowsLoginLink()
    {
        UseTestAuthorization();

        var cut = Render<LoginDisplay>();

        Assert.Contains("Accedi", cut.Markup);
        Assert.DoesNotContain("Esci", cut.Markup);
    }

    [Fact]
    public void LoginDisplay_Logout_RevokesRefreshTokenClearsSessionAndNavigatesHome()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        SetStoredSession(TestData.Session(TestData.EndUserProfile(), refreshToken: "refresh-to-revoke"));
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.NoContent));
        var cut = Render<LoginDisplay>();

        cut.Find("button").Click();

        cut.WaitForAssertion(() => Assert.Equal("http://localhost/", Navigation.Uri));
        var request = Assert.Single(Http.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("api/auth/logout", request.PathAndQuery);
        Assert.Contains("refresh-to-revoke", request.Body);
        Assert.Null(Js["helpdesk.session"]);
    }
}
