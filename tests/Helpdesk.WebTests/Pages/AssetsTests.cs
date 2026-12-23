using System.Net;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class AssetsTests : WebTestContext
{
    [Fact]
    public void Assets_LoadingThenEmpty_ShowsLoadingAndEmptyState()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (_, _) => release.Task;

        var cut = Render<Assets>();

        Assert.Contains("Caricamento asset...", cut.Markup);
        release.SetResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<AssetRecord>()));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nessun asset", cut.Markup);
            Assert.Contains("Non ci sono asset da mostrare per il tuo ruolo.", cut.Markup);
        });
    }

    [Fact]
    public void Assets_ErrorThenRetry_ShowsErrorAndRecovers()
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
                new[] { TestData.AssetRecord(name: "Asset recuperato") }));
        };

        var cut = Render<Assets>();

        cut.WaitForAssertion(() => Assert.Contains("Impossibile contattare l'API", cut.Markup));

        fail = false;
        cut.FindAll("button").First(button => button.TextContent.Contains("Riprova")).Click();

        cut.WaitForAssertion(() => Assert.Contains("Asset recuperato", cut.Markup));
    }

    [Fact]
    public void Assets_RoleSpecificControls_AreHiddenForEndUserAndVisibleForAdmin()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<AssetRecord>()));

        var endUserCut = Render<Assets>();

        Assert.Empty(endUserCut.FindAll("a[href='/assets/new']"));
        Assert.Empty(endUserCut.FindAll("#asset-assignment-filter"));
    }

    [Fact]
    public void Assets_Admin_SeesCreateLinkAndAssignmentFilter()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<AssetRecord>()));

        var cut = Render<Assets>();

        Assert.NotEmpty(cut.FindAll("a[href='/assets/new']"));
        Assert.NotEmpty(cut.FindAll("#asset-assignment-filter"));
    }

    [Fact]
    public void Assets_FiltersAndReset_BuildQueryStringsAndClearControls()
    {
        UseTestAuthorization("Tina Tecnico", AppRoles.Technician);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            new[] { TestData.AssetRecord() }));
        var cut = Render<Assets>();
        Assert.Equal("api/assets", Http.Requests[^1].PathAndQuery);

        cut.Find("#asset-status-filter").Change("Assigned");
        Assert.Equal("api/assets?status=Assigned", Http.Requests[^1].PathAndQuery);

        cut.Find("#asset-category-filter").Change("Laptop");
        Assert.Equal(
            "api/assets?status=Assigned&category=Laptop",
            Http.Requests[^1].PathAndQuery);

        cut.Find("#asset-assignment-filter").Change("mine");
        Assert.Equal(
            "api/assets?status=Assigned&category=Laptop&assignedToMe=true",
            Http.Requests[^1].PathAndQuery);

        cut.Find("#asset-search-filter").Change(" LAP-001 ");
        cut.Find("form").Submit();
        Assert.Equal(
            "api/assets?status=Assigned&category=Laptop&assignedToMe=true&search=LAP-001",
            Http.Requests[^1].PathAndQuery);

        cut.FindAll("button").First(button => button.TextContent.Contains("Azzera filtri")).Click();

        Assert.Equal("api/assets", Http.Requests[^1].PathAndQuery);
        Assert.Equal("all", cut.Find("#asset-assignment-filter").GetAttribute("value") ?? "all");
        Assert.Equal(string.Empty, cut.Find("#asset-search-filter").GetAttribute("value") ?? string.Empty);
    }

    [Fact]
    public void Assets_EmptyFilteredResult_ShowsResetActionAndResetsFilters()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            Array.Empty<AssetRecord>()));
        var cut = Render<Assets>();

        cut.Find("#asset-status-filter").Change("Retired");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nessun asset corrisponde ai filtri selezionati.", cut.Markup);
            Assert.Contains(cut.FindAll("button"), button => button.TextContent.Contains("Azzera i filtri"));
        });

        cut.FindAll("button").First(button => button.TextContent.Contains("Azzera i filtri")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Non ci sono asset da mostrare per il tuo ruolo.", cut.Markup);
            Assert.Equal("api/assets", Http.Requests[^1].PathAndQuery);
        });
    }

    [Fact]
    public async Task Assets_OutOfOrderResponses_KeepLatestResult()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var releaseAvailable = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRetired = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var startedAvailable = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startedRetired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/assets")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<AssetRecord>()));
            }

            if (request.ApiPath().Contains("status=Available"))
            {
                startedAvailable.TrySetResult();
                return releaseAvailable.Task;
            }

            if (request.ApiPath().Contains("status=Retired"))
            {
                startedRetired.TrySetResult();
                return releaseRetired.Task;
            }

            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<AssetRecord>()));
        };
        var cut = Render<Assets>();
        var statusSelect = cut.Find("#asset-status-filter");

        var firstChange = statusSelect.ChangeAsync("Available");
        await startedAvailable.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var secondChange = statusSelect.ChangeAsync("Retired");
        await startedRetired.Task.WaitAsync(TimeSpan.FromSeconds(5));

        releaseRetired.SetResult(TestResponses.Json(
            HttpStatusCode.OK,
            new[] { TestData.AssetRecord(name: "Risposta più recente") }));
        cut.WaitForAssertion(() => Assert.Contains("Risposta più recente", cut.Markup));

        releaseAvailable.SetResult(TestResponses.Json(
            HttpStatusCode.OK,
            new[] { TestData.AssetRecord(name: "Risposta obsoleta") }));
        await Task.WhenAll(firstChange, secondChange).WaitAsync(TimeSpan.FromSeconds(5));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Risposta più recente", cut.Markup);
            Assert.DoesNotContain("Risposta obsoleta", cut.Markup);
        });
    }
}
