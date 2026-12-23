using System.Net;
using Helpdesk.Application.Assets.Dtos;
using Helpdesk.Domain.Enums;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class AssetEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task Assets_EndUserSeesOnlyAssignedAssets()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");

        var assetId = await CreateAssetAsync(client, admin.Token);

        var assignResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{assetId}/assign",
            new { userId = endUser.User.Id },
            admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, assignResponse.StatusCode);

        var ownAssets = await GetAssetsAsync(client, endUser.Token);
        var asset = Assert.Single(ownAssets);
        Assert.Equal(assetId, asset.Id);
        Assert.Equal(AssetStatus.Assigned, asset.Status);
        Assert.Equal(endUser.User.Id, asset.AssignedToUserId);

        var technicianAssets = await GetAssetsAsync(client, technician.Token);
        Assert.Contains(technicianAssets, item => item.Id == assetId);

        var otherEndUser = await client.LoginAsync("utente@helpdesk.local", "Utente123!");
        var forbidden = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/assets/{assetId}",
            null,
            otherEndUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Assets_CreateDuplicateTagOrSerial_ReturnsBadRequestWithoutPersisting()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var assetTag = $"DUP-{Guid.NewGuid():N}";
        var serialNumber = $"SN-DUP-{Guid.NewGuid():N}";

        var first = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag,
                name = "Primo asset",
                category = (int)AssetCategory.Laptop,
                serialNumber
            },
            admin.Token);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var duplicateTag = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag = $"  {assetTag.ToLowerInvariant()}  ",
                name = "Asset duplicato per tag",
                category = (int)AssetCategory.Laptop,
                serialNumber = $"SN-OTHER-{Guid.NewGuid():N}"
            },
            admin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, duplicateTag.StatusCode);
        var duplicateTagRaw = await duplicateTag.Content.ReadAsStringAsync();
        Assert.Contains("codice asset", duplicateTagRaw);

        var duplicateSerial = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag = $"DUP-OTHER-{Guid.NewGuid():N}",
                name = "Asset duplicato per seriale",
                category = (int)AssetCategory.Laptop,
                serialNumber = $"  {serialNumber}  "
            },
            admin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, duplicateSerial.StatusCode);
        var duplicateSerialRaw = await duplicateSerial.Content.ReadAsStringAsync();
        Assert.Contains("numero di serie", duplicateSerialRaw);

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await dbContext.Assets.CountAsync(asset => asset.AssetTag == assetTag.ToUpperInvariant()));
        Assert.Equal(1, await dbContext.Assets.CountAsync(asset => asset.SerialNumber == serialNumber));
    }

    [Fact]
    public async Task Assets_CreateAsNonAdmin_ReturnsForbidden()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            NewAssetPayload(),
            endUser.Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Assets_CreateWithInvalidInput_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag = $"INT-{Guid.NewGuid():N}",
                name = string.Empty,
                category = (int)AssetCategory.Laptop
            },
            admin.Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Assets_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.GetAsync("/api/assets");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Assets_NotFound_ReturnsNotFound()
    {
        using var client = host.Factory.CreateClient();
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");

        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/assets/{Guid.NewGuid()}",
            null,
            technician.Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<Guid> CreateAssetAsync(HttpClient client, string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            NewAssetPayload(),
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.ReadAsync<CreatedResponse>();
        return created.Id;
    }

    private static object NewAssetPayload()
        => new
        {
            assetTag = $"INT-{Guid.NewGuid():N}",
            name = "Asset di integrazione",
            category = (int)AssetCategory.Laptop,
            manufacturer = "Test",
            model = "Integration",
            serialNumber = $"SN-{Guid.NewGuid():N}"
        };

    private static async Task<List<AssetDto>> GetAssetsAsync(HttpClient client, string token)
    {
        var response = await client.SendJsonAsync(HttpMethod.Get, "/api/assets", null, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<List<AssetDto>>();
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";

    private sealed record CreatedResponse(Guid Id);
}
