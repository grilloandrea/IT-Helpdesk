using System.Net;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class TicketsTests : WebTestContext
{
    [Fact]
    public void Tickets_LoadingThenEmpty_ShowsLoadingAndEmptyState()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (_, _) => release.Task;

        var cut = Render<Tickets>();

        Assert.Contains("Caricamento ticket...", cut.Markup);
        release.SetResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<TicketSummary>()));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nessun ticket", cut.Markup);
            Assert.Contains("Apri il primo ticket", cut.Markup);
        });
    }

    [Fact]
    public void Tickets_ErrorThenRetry_ShowsErrorAndRecovers()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var fail = true;
        Http.Handler = (_, _) =>
        {
            if (fail)
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                new[] { TestData.TicketSummary(title: "Ticket recuperato") }));
        };

        var cut = Render<Tickets>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Impossibile contattare l'API", cut.Markup);
            Assert.Contains("Riprova", cut.Markup);
        });

        fail = false;
        cut.FindAll("button").First(button => button.TextContent.Contains("Riprova")).Click();

        cut.WaitForAssertion(() => Assert.Contains("Ticket recuperato", cut.Markup));
    }

    [Fact]
    public void Tickets_Transient401_ShowsErrorInsteadOfEmptyOrBlankState()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        SetStoredSession(TestData.Session(
            TestData.EndUserProfile(),
            accessToken: "secret-access-token",
            refreshToken: "secret-refresh-token"));
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        };

        var cut = Render<Tickets>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Impossibile rinnovare la sessione", cut.Markup);
            Assert.DoesNotContain("secret-access-token", cut.Markup);
            Assert.DoesNotContain("secret-refresh-token", cut.Markup);
        });
        Assert.DoesNotContain("Nessun ticket", cut.Markup);
    }

    [Fact]
    public void Tickets_FiltersAndReset_BuildQueryStringsAndClearControls()
    {
        UseTestAuthorization("Tina Tecnico", AppRoles.Technician);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            new[] { TestData.TicketSummary() }));
        var cut = Render<Tickets>();
        Assert.Equal("api/tickets", Http.Requests[^1].PathAndQuery);

        cut.Find("#status-filter").Change("InProgress");
        Assert.Equal("api/tickets?status=InProgress", Http.Requests[^1].PathAndQuery);

        cut.Find("#priority-filter").Change("High");
        Assert.Equal(
            "api/tickets?status=InProgress&priority=High",
            Http.Requests[^1].PathAndQuery);

        cut.Find("#assigned-filter").Change(true);
        Assert.Equal(
            "api/tickets?status=InProgress&priority=High&assignedToMe=true",
            Http.Requests[^1].PathAndQuery);

        cut.Find("#search-filter").Change(" stampante ");
        cut.Find("form").Submit();
        Assert.Equal(
            "api/tickets?status=InProgress&priority=High&assignedToMe=true&search=stampante",
            Http.Requests[^1].PathAndQuery);

        cut.FindAll("button").First(button => button.TextContent.Contains("Azzera filtri")).Click();

        Assert.Equal("api/tickets", Http.Requests[^1].PathAndQuery);
        Assert.Equal(string.Empty, cut.Find("#status-filter").GetAttribute("value") ?? string.Empty);
        Assert.False(cut.Find("#assigned-filter").HasAttribute("checked"));
        Assert.Equal(string.Empty, cut.Find("#search-filter").GetAttribute("value") ?? string.Empty);
    }

    [Fact]
    public void Tickets_EndUser_DoesNotSeeAssignedToMeFilter()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<TicketSummary>()));

        var cut = Render<Tickets>();

        Assert.Empty(cut.FindAll("#assigned-filter"));
    }

    [Fact]
    public void Tickets_EmptyFilteredResult_ShowsResetActionAndResetsFilters()
    {
        UseTestAuthorization("Tina Tecnico", AppRoles.Technician);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<TicketSummary>()));
        var cut = Render<Tickets>();

        cut.Find("#status-filter").Change("Closed");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nessun ticket corrisponde ai filtri selezionati.", cut.Markup);
            Assert.Contains(cut.FindAll("button"), button => button.TextContent.Contains("Azzera i filtri"));
        });

        cut.FindAll("button").First(button => button.TextContent.Contains("Azzera i filtri")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Non ci sono ancora ticket da mostrare.", cut.Markup);
            Assert.Equal("api/tickets", Http.Requests[^1].PathAndQuery);
        });
    }

    [Fact]
    public async Task Tickets_OutOfOrderResponses_KeepLatestResult()
    {
        UseTestAuthorization("Tina Tecnico", AppRoles.Technician);
        var releaseNew = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseProgress = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var startedNew = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startedProgress = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/tickets")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<TicketSummary>()));
            }

            if (request.ApiPath().Contains("status=New"))
            {
                startedNew.TrySetResult();
                return releaseNew.Task;
            }

            if (request.ApiPath().Contains("status=InProgress"))
            {
                startedProgress.TrySetResult();
                return releaseProgress.Task;
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<TicketSummary>()));
        };
        var cut = Render<Tickets>();
        var statusSelect = cut.Find("#status-filter");

        var firstChange = statusSelect.ChangeAsync("New");
        await startedNew.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var secondChange = statusSelect.ChangeAsync("InProgress");
        await startedProgress.Task.WaitAsync(TimeSpan.FromSeconds(5));

        releaseProgress.SetResult(TestResponses.Json(
            HttpStatusCode.OK,
            new[] { TestData.TicketSummary(title: "Risposta più recente") }));
        cut.WaitForAssertion(() => Assert.Contains("Risposta più recente", cut.Markup));

        releaseNew.SetResult(TestResponses.Json(
            HttpStatusCode.OK,
            new[] { TestData.TicketSummary(title: "Risposta obsoleta") }));
        await Task.WhenAll(firstChange, secondChange).WaitAsync(TimeSpan.FromSeconds(5));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Risposta più recente", cut.Markup);
            Assert.DoesNotContain("Risposta obsoleta", cut.Markup);
        });
    }
}
