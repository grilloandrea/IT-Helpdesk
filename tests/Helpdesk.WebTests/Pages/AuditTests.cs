using System.Net;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class AuditTests : WebTestContext
{
    private static readonly Guid ResourceId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public void Audit_LoadingThenEmpty_ShowsLoadingAndEmptyState()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/users")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
            }

            return release.Task;
        };

        var cut = Render<Audit>();

        Assert.Contains("Caricamento audit...", cut.Markup);
        release.SetResult(TestResponses.Json(HttpStatusCode.OK, new AuditEventPage([], 1, 50, 0)));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nessun evento", cut.Markup);
            Assert.Contains("Azzera i filtri", cut.Markup);
        });
    }

    [Fact]
    public void Audit_ErrorThenRetry_ShowsErrorAndLoadsEvents()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var fail = true;
        var auditEvent = new AuditEventRecord(
            Guid.NewGuid(),
            TestData.Past,
            TestData.AdminId,
            "admin@helpdesk.local",
            AuditAction.TicketCreated,
            AuditResourceType.Ticket,
            TestData.TicketId,
            "{\"ticketId\":\"44444444-4444-4444-4444-444444444444\"}");
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/users")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
            }

            if (fail)
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                new AuditEventPage([auditEvent], 1, 50, 1)));
        };

        var cut = Render<Audit>();

        cut.WaitForAssertion(() => Assert.Contains("Impossibile contattare l'API", cut.Markup));

        fail = false;
        cut.FindAll("button").First(button => button.TextContent.Contains("Riprova")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ticket creato", cut.Markup);
            Assert.Contains("admin@helpdesk.local", cut.Markup);
            Assert.Contains($"href=\"/tickets/{TestData.TicketId}\"", cut.Markup);
            Assert.Contains("ticketId", cut.Markup);
        });
    }

    [Fact]
    public void Audit_FiltersAndReset_BuildQueryStringAndClearControls()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/users")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    new[]
                    {
                        new UserSummary(
                            TestData.EndUserId,
                            "utente@helpdesk.local",
                            "Ugo",
                            "Utente",
                            "Amministrazione",
                            [AppRoles.EndUser])
                    }));
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, new AuditEventPage([], 1, 50, 0)));
        };
        var cut = Render<Audit>();
        Assert.Equal("api/audit?page=1&pageSize=50", Http.Requests.Last(request => request.PathAndQuery.StartsWith("api/audit")).PathAndQuery);

        cut.Find("#audit-action-filter").Change("LoginFailed");
        cut.Find("#audit-resource-filter").Change("Authentication");
        cut.Find("#audit-actor-filter").Change(TestData.EndUserId.ToString());
        cut.Find("#audit-resource-id").Change(ResourceId.ToString());
        cut.Find("#audit-from").Change("2026-01-01");
        cut.Find("#audit-to").Change("2026-01-31");
        cut.Find("form").Submit();

        var filteredPath = Http.Requests.Last(request => request.PathAndQuery.StartsWith("api/audit")).PathAndQuery;
        Assert.Contains("page=1", filteredPath);
        Assert.Contains("pageSize=50", filteredPath);
        Assert.Contains("action=9", filteredPath);
        Assert.Contains("resourceType=3", filteredPath);
        Assert.Contains($"actorUserId={TestData.EndUserId}", filteredPath);
        Assert.Contains($"resourceId={ResourceId}", filteredPath);
        Assert.Contains("fromUtc=", filteredPath);
        Assert.Contains("toUtc=", filteredPath);

        cut.FindAll("button").First(button => button.TextContent.Contains("Azzera filtri")).Click();

        Assert.Equal(
            "api/audit?page=1&pageSize=50",
            Http.Requests.Last(request => request.PathAndQuery.StartsWith("api/audit")).PathAndQuery);
        Assert.Equal(string.Empty, cut.Find("#audit-action-filter").GetAttribute("value") ?? string.Empty);
        Assert.Equal(string.Empty, cut.Find("#audit-resource-id").GetAttribute("value") ?? string.Empty);
    }

    [Fact]
    public void Audit_InvalidFilters_ShowValidationErrorsWithoutRequest()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/users")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, new AuditEventPage([], 1, 50, 0)));
        };
        var cut = Render<Audit>();
        var auditRequestsBefore = Http.Requests.Count(request => request.PathAndQuery.StartsWith("api/audit"));

        cut.Find("#audit-resource-id").Change("not-a-guid");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
            Assert.Contains("L'ID risorsa deve essere un GUID valido.", cut.Markup));
        Assert.Equal(
            auditRequestsBefore,
            Http.Requests.Count(request => request.PathAndQuery.StartsWith("api/audit")));

        cut.Find("#audit-resource-id").Change(string.Empty);
        cut.Find("#audit-from").Change("2026-02-01");
        cut.Find("#audit-to").Change("2026-01-01");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
            Assert.Contains("La data iniziale non può essere successiva alla data finale.", cut.Markup));
        Assert.Equal(
            auditRequestsBefore,
            Http.Requests.Count(request => request.PathAndQuery.StartsWith("api/audit")));
    }

    [Fact]
    public void Audit_PaginationAndPageSize_UpdateQueryAndButtons()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var auditEvent = new AuditEventRecord(
            Guid.NewGuid(),
            TestData.Past,
            null,
            null,
            AuditAction.LoginFailed,
            AuditResourceType.Authentication,
            null,
            null);
        Http.Handler = (request, _) =>
        {
            var path = request.ApiPath();
            if (path == "api/users")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
            }

            var page = path.Contains("page=2") ? 2 : 1;
            var pageSize = path.Contains("pageSize=10") ? 10 : 50;
            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                new AuditEventPage([auditEvent], page, pageSize, 120)));
        };
        var cut = Render<Audit>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Pagina 1 di 3", cut.Markup);
            Assert.True(cut.FindAll("button").First(button => button.TextContent.Contains("Precedente")).HasAttribute("disabled"));
        });

        cut.FindAll("button").First(button => button.TextContent.Contains("Successiva")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Pagina 2 di 3", cut.Markup);
            Assert.Contains(
                "api/audit?page=2&pageSize=50",
                Http.Requests.Last(request => request.PathAndQuery.StartsWith("api/audit")).PathAndQuery);
        });

        cut.FindAll("button").First(button => button.TextContent.Contains("Precedente")).Click();
        cut.WaitForAssertion(() => Assert.Contains("Pagina 1 di 3", cut.Markup));

        cut.Find("#audit-page-size").Change("10");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Pagina 1 di 12", cut.Markup);
            Assert.Contains(
                "api/audit?page=1&pageSize=10",
                Http.Requests.Last(request => request.PathAndQuery.StartsWith("api/audit")).PathAndQuery);
        });
    }

    [Fact]
    public void Audit_UsersLoadError_ShowsHintAndStillLoadsEvents()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/users")
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, new AuditEventPage([], 1, 50, 0)));
        };

        var cut = Render<Audit>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Elenco attori non disponibile.", cut.Markup);
            Assert.Contains("Nessun evento", cut.Markup);
        });
    }
}
