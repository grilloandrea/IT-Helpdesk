using System.Net;
using Helpdesk.Web;
using Helpdesk.Web.Models;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Routing;

public sealed class AppRouteTests : WebTestContext
{
    [Fact]
    public void App_UnauthenticatedProtectedRoute_RedirectsToLoginWithReturnUrl()
    {
        Navigation.NavigateTo("/tickets?status=New");

        var cut = Render<App>();

        cut.WaitForAssertion(() =>
            Assert.Equal(
                "http://localhost/login?returnUrl=%2Ftickets%3Fstatus%3DNew",
                Navigation.Uri));
        Assert.Empty(Http.Requests);
    }

    [Fact]
    public void App_EndUserDashboardRoute_ShowsAccessDenied()
    {
        SetupAuthenticatedSession(TestData.EndUserProfile());
        Navigation.NavigateTo("/dashboard");

        var cut = Render<App>();

        cut.WaitForAssertion(() => Assert.Contains("Accesso negato", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.StartsWith("api/dashboard"));
    }

    [Fact]
    public void App_EndUserAssetCreateRoute_ShowsAccessDenied()
    {
        SetupAuthenticatedSession(TestData.EndUserProfile());
        Navigation.NavigateTo("/assets/new");

        var cut = Render<App>();

        cut.WaitForAssertion(() => Assert.Contains("Accesso negato", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.StartsWith("api/assets"));
    }

    [Fact]
    public void App_TechnicianAuditRoute_ShowsAccessDenied()
    {
        SetupAuthenticatedSession(TestData.TechnicianProfile());
        Navigation.NavigateTo("/audit");

        var cut = Render<App>();

        cut.WaitForAssertion(() => Assert.Contains("Accesso negato", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.StartsWith("api/audit"));
    }

    [Fact]
    public void App_TechnicianUsersRoute_ShowsAccessDenied()
    {
        SetupAuthenticatedSession(TestData.TechnicianProfile());
        Navigation.NavigateTo("/users");

        var cut = Render<App>();

        cut.WaitForAssertion(() => Assert.Contains("Accesso negato", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.StartsWith("api/users"));
    }

    [Fact]
    public void App_EndUserUsersRoute_ShowsAccessDenied()
    {
        SetupAuthenticatedSession(TestData.EndUserProfile());
        Navigation.NavigateTo("/users");

        var cut = Render<App>();

        cut.WaitForAssertion(() => Assert.Contains("Accesso negato", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.StartsWith("api/users"));
    }

    [Fact]
    public void App_AdminUsersRoute_RendersUsers()
    {
        SetupAuthenticatedSession(TestData.AdminProfile());
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/me")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, TestData.AdminProfile()));
            }

            Assert.Equal("api/users", request.ApiPath());
            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                new[]
                {
                    new UserSummary(
                        TestData.AdminId,
                        "admin@helpdesk.local",
                        "Ada",
                        "Admin",
                        "IT",
                        [AppRoles.Admin])
                }));
        };
        Navigation.NavigateTo("/users");

        var cut = Render<App>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Utenti", cut.Markup);
            Assert.Contains("admin@helpdesk.local", cut.Markup);
            Assert.Contains("Nuovo utente", cut.Markup);
            Assert.DoesNotContain("Accesso negato", cut.Markup);
        });
    }

    [Fact]
    public void App_TechnicianDashboardRoute_RendersDashboard()
    {
        SetupAuthenticatedSession(TestData.TechnicianProfile());
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/me")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, TestData.TechnicianProfile()));
            }

            Assert.StartsWith("api/dashboard/summary", request.ApiPath());
            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                new DashboardSummary(4, 2, 1, 0, 3, 5, 1, [])));
        };
        Navigation.NavigateTo("/dashboard");

        var cut = Render<App>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Dashboard", cut.Markup);
            Assert.Contains("Ticket aperti", cut.Markup);
            Assert.DoesNotContain("Accesso negato", cut.Markup);
        });
    }

    [Fact]
    public void App_AdminAuditRoute_RendersAudit()
    {
        SetupAuthenticatedSession(TestData.AdminProfile());
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/me")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, TestData.AdminProfile()));
            }

            if (request.ApiPath() == "api/users")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
            }

            Assert.StartsWith("api/audit", request.ApiPath());
            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                new AuditEventPage([], 1, 50, 0)));
        };
        Navigation.NavigateTo("/audit");

        var cut = Render<App>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Audit trail", cut.Markup);
            Assert.Contains("Nessun evento", cut.Markup);
            Assert.DoesNotContain("Accesso negato", cut.Markup);
        });
    }

    private void SetupAuthenticatedSession(UserProfile profile)
    {
        SetStoredSession(TestData.Session(profile));
        Http.Handler = (request, _) =>
        {
            Assert.Equal("api/auth/me", request.ApiPath());
            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, profile));
        };
    }
}
