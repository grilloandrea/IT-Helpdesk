using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class AssetDetailTests : WebTestContext
{
    private const string AssetPath = "api/assets/55555555-5555-5555-5555-555555555555";

    [Fact]
    public void AssetDetail_LoadingErrorAndRetry_ShowsStates()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fail = true;
        Http.Handler = (request, _) =>
        {
            if (fail)
            {
                return request.ApiPath() == AssetPath
                    ? release.Task
                    : Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
            }

            return request.ApiPath() == AssetPath
                ? Task.FromResult(TestResponses.Json(HttpStatusCode.OK, TestData.AssetRecord()))
                : Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };

        var cut = Render<AssetDetail>(parameters => parameters.Add(page => page.Id, TestData.AssetId));

        Assert.Contains("Caricamento asset...", cut.Markup);
        release.SetResult(TestResponses.Problem(HttpStatusCode.NotFound, detail: "Asset non trovato."));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Asset non disponibile", cut.Markup);
            Assert.Contains("Asset non trovato.", cut.Markup);
        });

        fail = false;
        cut.FindAll("button").First(button => button.TextContent.Contains("Riprova")).Click();

        cut.WaitForAssertion(() => Assert.Contains("Dell Latitude", cut.Markup));
    }

    [Fact]
    public void AssetDetail_RetiredAsset_IsReadOnlyForAdmin()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var asset = TestData.AssetRecord(status: AssetStatus.Retired);
        Http.Handler = (request, _) =>
        {
            Assert.Equal(AssetPath, request.ApiPath());
            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, asset));
        };
        var cut = Render<AssetDetail>(parameters => parameters.Add(page => page.Id, TestData.AssetId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("L'asset è dismesso", cut.Markup);
            Assert.Contains("Dismesso", cut.Markup);
            Assert.Empty(cut.FindAll("form"));
            Assert.Empty(cut.FindAll("#asset-assignee"));
            Assert.Empty(cut.FindAll("#asset-status"));
            Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.StartsWith("api/assets/assignees"));
        });
    }

    [Fact]
    public void AssetDetail_EndUser_IsReadOnly()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var asset = TestData.AssetRecord();
        Http.Handler = (request, _) =>
        {
            Assert.Equal(AssetPath, request.ApiPath());
            return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, asset));
        };
        var cut = Render<AssetDetail>(parameters => parameters.Add(page => page.Id, TestData.AssetId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Sola lettura", cut.Markup);
            Assert.Empty(cut.FindAll("form"));
            Assert.Empty(cut.FindAll("#asset-assignee"));
            Assert.Empty(cut.FindAll("#asset-status"));
            Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.StartsWith("api/assets/assignees"));
        });
    }

    [Fact]
    public void AssetDetail_Manager_AssignmentAndUnassignFlow()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var currentAsset = TestData.AssetRecord();
        var assignee = TestData.Assignee();
        Http.Handler = (request, _) =>
        {
            var path = request.ApiPath();
            if (path == AssetPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, currentAsset));
            }

            if (path == "api/assets/assignees")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, new[] { assignee }));
            }

            if (path == $"{AssetPath}/assign")
            {
                currentAsset = currentAsset with
                {
                    AssignedToUserId = TestData.EndUserId,
                    AssignedToName = "Ugo Utente",
                    AssignedAtUtc = TestData.Past,
                    Status = AssetStatus.Assigned
                };
                return Task.FromResult(TestResponses.Empty(HttpStatusCode.NoContent));
            }

            if (path == $"{AssetPath}/unassign")
            {
                currentAsset = currentAsset with
                {
                    AssignedToUserId = null,
                    AssignedToName = null,
                    AssignedAtUtc = null,
                    Status = AssetStatus.Available
                };
                return Task.FromResult(TestResponses.Empty(HttpStatusCode.NoContent));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
        var cut = Render<AssetDetail>(parameters => parameters.Add(page => page.Id, TestData.AssetId));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#asset-assignee")));
        Assert.Contains("Ugo Utente — utente@helpdesk.local", cut.Find("#asset-assignee").TextContent);

        var assignmentForm = FindForm(cut, "#asset-assignee");
        assignmentForm.Submit();
        cut.WaitForAssertion(() => Assert.Contains("Seleziona un dipendente.", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.EndsWith("/assign", StringComparison.Ordinal));

        cut.Find("#asset-assignee").Change(TestData.EndUserId.ToString());
        assignmentForm.Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Asset assegnato a Ugo Utente.", cut.Markup);
            Assert.Contains("Attualmente assegnato a", cut.Markup);
        });
        var assignRequest = Http.Requests.Last(request => request.PathAndQuery.EndsWith("/assign", StringComparison.Ordinal));
        Assert.Equal("PUT", assignRequest.Method);
        using (var document = JsonDocument.Parse(assignRequest.Body!))
        {
            Assert.Equal(TestData.EndUserId.ToString(), document.RootElement.GetProperty("userId").GetString());
        }

        cut.FindAll("button").First(button => button.TextContent.Contains("Rimuovi assegnazione")).Click();

        cut.WaitForAssertion(() => Assert.Contains("Assegnazione rimossa.", cut.Markup));
        Assert.Contains(Http.Requests, request =>
            request.Method == "PUT" && request.PathAndQuery == $"{AssetPath}/unassign");
    }

    [Fact]
    public void AssetDetail_StatusForm_ExcludesAssignedAndUpdatesStatus()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var currentAsset = TestData.AssetRecord();
        Http.Handler = (request, _) =>
        {
            var path = request.ApiPath();
            if (path == AssetPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, currentAsset));
            }

            if (path == "api/assets/assignees")
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, new[] { TestData.Assignee() }));
            }

            if (path == $"{AssetPath}/status")
            {
                currentAsset = currentAsset with { Status = AssetStatus.UnderRepair };
                return Task.FromResult(TestResponses.Empty(HttpStatusCode.NoContent));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
        var cut = Render<AssetDetail>(parameters => parameters.Add(page => page.Id, TestData.AssetId));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#asset-status")));

        var statusOptions = cut.Find("#asset-status").QuerySelectorAll("option")
            .Select(option => option.GetAttribute("value"))
            .ToArray();
        Assert.DoesNotContain("Assigned", statusOptions);
        Assert.Contains("Available", statusOptions);
        Assert.Contains("UnderRepair", statusOptions);
        Assert.Contains("Retired", statusOptions);

        var statusForm = FindForm(cut, "#asset-status");
        cut.Find("#asset-status").Change(string.Empty);
        statusForm.Submit();
        cut.WaitForAssertion(() => Assert.Contains("Seleziona uno stato valido.", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.EndsWith("/status", StringComparison.Ordinal));

        cut.Find("#asset-status").Change("Available");
        statusForm.Submit();
        cut.WaitForAssertion(() =>
            Assert.Contains("Seleziona uno stato diverso da quello attuale.", cut.Markup));

        cut.Find("#asset-status").Change("UnderRepair");
        statusForm.Submit();

        cut.WaitForAssertion(() => Assert.Contains("Stato aggiornato: In riparazione.", cut.Markup));
        var statusRequest = Http.Requests.Last(request => request.PathAndQuery.EndsWith("/status", StringComparison.Ordinal));
        using var document = JsonDocument.Parse(statusRequest.Body!);
        Assert.Equal(2, document.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public void AssetDetail_AssigneesError_ShowsReloadActionAndRecovers()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var failAssignees = true;
        Http.Handler = (request, _) =>
        {
            var path = request.ApiPath();
            if (path == AssetPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, TestData.AssetRecord()));
            }

            if (path == "api/assets/assignees")
            {
                if (failAssignees)
                {
                    throw new HttpRequestException("rete non disponibile");
                }

                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, new[] { TestData.Assignee() }));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
        var cut = Render<AssetDetail>(parameters => parameters.Add(page => page.Id, TestData.AssetId));
        cut.WaitForAssertion(() => Assert.Contains("Ricarica utenti", cut.Markup));

        failAssignees = false;
        cut.FindAll("button").First(button => button.TextContent.Contains("Ricarica utenti")).Click();

        cut.WaitForAssertion(() => Assert.Contains("Ugo Utente — utente@helpdesk.local", cut.Find("#asset-assignee").TextContent));
    }

    private static IElement FindForm<TComponent>(IRenderedComponent<TComponent> cut, string selector)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
        => cut.FindAll("form").First(form => form.QuerySelector(selector) is not null);
}
