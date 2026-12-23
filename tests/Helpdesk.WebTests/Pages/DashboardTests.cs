using System.Net;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class DashboardTests : WebTestContext
{
    [Fact]
    public void Dashboard_LoadingThenSuccess_ShowsKpisAndOldestTickets()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (_, _) => release.Task;
        var summary = new DashboardSummary(
            OpenTickets: 7,
            UnassignedTickets: 3,
            ResolvedLast24Hours: 2,
            InactiveTickets: 1,
            AssignedAssets: 5,
            AvailableAssets: 4,
            UnderRepairAssets: 2,
            OldestOpenTickets: [TestData.TicketSummary(title: "Ticket più vecchio")]);

        var cut = Render<Dashboard>();

        Assert.Contains("Caricamento dashboard...", cut.Markup);
        release.SetResult(TestResponses.Json(HttpStatusCode.OK, summary));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ticket aperti", cut.Markup);
            Assert.Contains("7", cut.Markup);
            Assert.Contains("Ticket più vecchio", cut.Markup);
            Assert.Contains("In riparazione", cut.Markup);
        });
    }

    [Fact]
    public void Dashboard_EmptyOldestTickets_ShowsEmptyMessage()
    {
        UseTestAuthorization("Tina Tecnico", AppRoles.Technician);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            new DashboardSummary(0, 0, 0, 0, 0, 0, 0, [])));

        var cut = Render<Dashboard>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nessun ticket aperto al momento.", cut.Markup);
            Assert.Contains("Disponibili", cut.Markup);
        });
    }

    [Fact]
    public void Dashboard_ErrorThenRetryAndRefresh_RecoversAndReloads()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var fail = true;
        var calls = 0;
        Http.Handler = (_, _) =>
        {
            calls++;
            if (fail)
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                new DashboardSummary(calls, 0, 0, 0, 0, 0, 0, [])));
        };

        var cut = Render<Dashboard>();

        cut.WaitForAssertion(() => Assert.Contains("Impossibile contattare l'API", cut.Markup));

        fail = false;
        cut.FindAll("button").First(button => button.TextContent.Contains("Riprova")).Click();
        cut.WaitForAssertion(() => Assert.Contains("Ticket aperti", cut.Markup));

        cut.FindAll("button").First(button => button.TextContent.Contains("Aggiorna")).Click();
        cut.WaitForAssertion(() => Assert.Equal(3, calls));
    }
}
