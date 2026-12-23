using System.Net;
using System.Text.Json;
using Helpdesk.Application.Assets.Dtos;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using Helpdesk.IntegrationTests.Infrastructure;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class AssetAssigneeEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task AssetAssignees_TechnicianFindsEndUserAndAssignsAsset()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var endUser = await client.LoginAsync("utente@helpdesk.local", "Utente123!");

        var assignees = await GetAssigneesAsync(client, technician.Token);
        var assignee = Assert.Single(assignees, user => user.Id == endUser.User.Id);
        Assert.Equal("Luca Utente", assignee.FullName);
        Assert.Equal("utente@helpdesk.local", assignee.Email);

        var assetId = await CreateAssetAsync(client, admin.Token);
        var assignResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{assetId}/assign",
            new { userId = endUser.User.Id },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, assignResponse.StatusCode);

        var assetResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/assets/{assetId}",
            null,
            technician.Token);
        Assert.Equal(HttpStatusCode.OK, assetResponse.StatusCode);

        var asset = await assetResponse.ReadAsync<AssetDto>();
        Assert.Equal(AssetStatus.Assigned, asset.Status);
        Assert.Equal(endUser.User.Id, asset.AssignedToUserId);
    }

    [Fact]
    public async Task AssetAssignees_AdminGetsAllUsersWithMinimalFields()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        var response = await client.SendJsonAsync(HttpMethod.Get, "/api/assets/assignees", null, admin.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
        Assert.NotEqual(0, document.RootElement.GetArrayLength());

        foreach (var item in document.RootElement.EnumerateArray())
        {
            var properties = item.EnumerateObject().Select(property => property.Name).OrderBy(name => name);
            Assert.Equal(["email", "fullName", "id"], properties);
        }

        var assignees = await response.ReadAsync<List<AssetAssigneeDto>>();
        Assert.Contains(assignees, user => user.Email == "admin@helpdesk.local");
        Assert.Contains(assignees, user => user.Email == "tecnico@helpdesk.local");
        Assert.Contains(assignees, user => user.Email == "utente@helpdesk.local");
    }

    [Fact]
    public async Task AssetAssignees_EndUser_ReturnsForbidden()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            "/api/assets/assignees",
            null,
            endUser.Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AssetAssignees_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.GetAsync("/api/assets/assignees");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<IReadOnlyList<AssetAssigneeDto>> GetAssigneesAsync(
        HttpClient client,
        string token)
    {
        var response = await client.SendJsonAsync(HttpMethod.Get, "/api/assets/assignees", null, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.ReadAsync<List<AssetAssigneeDto>>();
    }

    private static async Task<Guid> CreateAssetAsync(HttpClient client, string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag = $"INT-{Guid.NewGuid():N}",
                name = "Asset di integrazione",
                category = (int)AssetCategory.Laptop,
                manufacturer = "Test",
                model = "Integration",
                serialNumber = $"SN-{Guid.NewGuid():N}"
            },
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.ReadAsync<CreatedResponse>();
        return created.Id;
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";

    private sealed record CreatedResponse(Guid Id);
}
