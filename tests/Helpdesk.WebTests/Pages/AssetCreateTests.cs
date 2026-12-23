using System.Net;
using System.Text.Json;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class AssetCreateTests : WebTestContext
{
    [Fact]
    public void AssetCreate_ClientValidation_EmptyForm_ShowsRequiredErrorsAndNoRequest()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var cut = Render<AssetCreate>();

        cut.Find("form").Submit();

        Assert.Contains("L'asset tag è obbligatorio.", cut.Markup);
        Assert.Contains("Il nome dell'asset è obbligatorio.", cut.Markup);
        Assert.Empty(Http.Requests);
    }

    [Fact]
    public void AssetCreate_ServerFieldErrors_ShowsFieldErrorsAndStaysOnPage()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("api/assets", request.ApiPath());
            return Task.FromResult(TestResponses.Problem(
                HttpStatusCode.BadRequest,
                title: "Validation failed",
                errors: new Dictionary<string, string[]>
                {
                    ["AssetTag"] = ["Esiste già un asset con questo tag."],
                    ["SerialNumber"] = ["Esiste già un asset con questo numero di serie."],
                    ["PurchaseDate"] = ["La data di acquisto non può essere futura."]
                }));
        };
        var cut = Render<AssetCreate>();
        FillAsset(cut, "lap-001", "Dell Latitude", AssetCategory.Laptop);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Esiste già un asset con questo tag.", cut.Markup);
            Assert.Contains("Esiste già un asset con questo numero di serie.", cut.Markup);
            Assert.Contains("La data di acquisto non può essere futura.", cut.Markup);
            Assert.Contains("Controlla i campi evidenziati e riprova.", cut.Markup);
            Assert.Equal("http://localhost/", Navigation.Uri);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        Assert.Single(Http.Requests);
    }

    [Fact]
    public async Task AssetCreate_DoubleSubmit_SendsOneRequestAndNavigatesOnce()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var assetId = TestData.AssetId;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (_, _) =>
        {
            started.TrySetResult();
            return release.Task;
        };
        var cut = Render<AssetCreate>();
        FillAsset(cut, "LAP-001", "Dell Latitude", AssetCategory.Laptop);

        var form = cut.Find("form");
        var firstSubmit = form.SubmitAsync(new EventArgs());
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cut.WaitForAssertion(() => Assert.True(cut.Find("button[type=submit]").HasAttribute("disabled")));
        var secondSubmit = form.SubmitAsync(new EventArgs());
        release.SetResult(TestResponses.Json(HttpStatusCode.Created, new CreatedId(assetId)));

        await Task.WhenAll(firstSubmit, secondSubmit).WaitAsync(TimeSpan.FromSeconds(5));

        cut.WaitForAssertion(() => Assert.Equal($"http://localhost/assets/{assetId}", Navigation.Uri));
        Assert.Single(Http.Requests);
        var body = Http.Requests[0].Body;
        Assert.NotNull(body);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("LAP-001", document.RootElement.GetProperty("assetTag").GetString());
        Assert.Equal("Dell Latitude", document.RootElement.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("manufacturer").ValueKind);
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("serialNumber").ValueKind);
    }

    [Fact]
    public void AssetCreate_BlankOptionalFields_AreNormalizedToNull()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.Created,
            new CreatedId(TestData.AssetId)));
        var cut = Render<AssetCreate>();
        FillAsset(cut, "LAP-002", "Monitor", AssetCategory.Monitor);
        cut.Find("#asset-manufacturer").Change("   ");
        cut.Find("#asset-model").Change("  U2720Q  ");
        cut.Find("#asset-serial").Change("  ");
        cut.Find("#asset-purchase-date").Change("2026-01-15");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal($"http://localhost/assets/{TestData.AssetId}", Navigation.Uri));
        var body = Assert.Single(Http.Requests).Body;
        Assert.NotNull(body);
        using var document = JsonDocument.Parse(body);
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("manufacturer").ValueKind);
        Assert.Equal("U2720Q", document.RootElement.GetProperty("model").GetString());
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("serialNumber").ValueKind);
        Assert.Equal("2026-01-15", document.RootElement.GetProperty("purchaseDate").GetString());
    }

    private static void FillAsset(
        IRenderedComponent<AssetCreate> cut,
        string assetTag,
        string name,
        AssetCategory category)
    {
        cut.Find("#asset-tag").Change(assetTag);
        cut.Find("#asset-name").Change(name);
        cut.Find("#asset-category").Change(category.ToString());
    }
}
