using System.Net;
using System.Text.Json;
using Helpdesk.Application.Assets.Dtos;
using Helpdesk.Application.Audit.Dtos;
using Helpdesk.Domain.Enums;
using Helpdesk.IntegrationTests.Infrastructure;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class AssetWorkflowEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task AssetCreation_OnlyAdminCanCreate()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var anonymousResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            NewAssetPayload());
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        var technicianResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            NewAssetPayload(),
            technician.Token);
        Assert.Equal(HttpStatusCode.Forbidden, technicianResponse.StatusCode);

        var endUserResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            NewAssetPayload(),
            endUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, endUserResponse.StatusCode);

        var adminResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            NewAssetPayload(),
            admin.Token);
        Assert.Equal(HttpStatusCode.Created, adminResponse.StatusCode);

        var created = await adminResponse.ReadAsync<CreatedResponse>();
        var asset = await GetAssetAsync(client, created.Id, admin.Token);
        Assert.Equal(AssetStatus.Available, asset.Status);
        Assert.Null(asset.AssignedToUserId);
        Assert.Equal("Asset di integrazione", asset.Name);

        var anonymousDetail = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/assets/{created.Id}",
            null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousDetail.StatusCode);

        var anonymousAssign = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{created.Id}/assign",
            new { userId = admin.User.Id });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAssign.StatusCode);

        var anonymousStatus = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{created.Id}/status",
            new { status = (int)AssetStatus.UnderRepair });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousStatus.StatusCode);
    }

    [Fact]
    public async Task AssetCreation_NormalizesOptionalFieldsAndValidatesPurchaseDate()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var normalizedTag = $"NORM-{Guid.NewGuid():N}";

        var firstResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag = $"  {normalizedTag.ToLowerInvariant()}  ",
                name = "  Notebook normalizzato  ",
                category = (int)AssetCategory.Laptop,
                manufacturer = "   ",
                model = string.Empty,
                serialNumber = "   ",
                purchaseDate = today
            },
            admin.Token);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var firstId = (await firstResponse.ReadAsync<CreatedResponse>()).Id;
        var first = await GetAssetAsync(client, firstId, admin.Token);
        Assert.Equal(normalizedTag.ToUpperInvariant(), first.AssetTag);
        Assert.Equal("Notebook normalizzato", first.Name);
        Assert.Null(first.Manufacturer);
        Assert.Null(first.Model);
        Assert.Null(first.SerialNumber);
        Assert.Equal(today, first.PurchaseDate);

        var secondResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag = $"NORM2-{Guid.NewGuid():N}",
                name = "Asset senza campi opzionali",
                category = (int)AssetCategory.Desktop,
                serialNumber = " \t "
            },
            admin.Token);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var secondId = (await secondResponse.ReadAsync<CreatedResponse>()).Id;
        var second = await GetAssetAsync(client, secondId, admin.Token);
        Assert.Null(second.Manufacturer);
        Assert.Null(second.Model);
        Assert.Null(second.SerialNumber);
        Assert.Null(second.PurchaseDate);

        var trimmedSerial = $"  SER-{Guid.NewGuid():N}  ";
        var thirdResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag = $"NORM3-{Guid.NewGuid():N}",
                name = "Asset con seriale",
                category = (int)AssetCategory.Monitor,
                manufacturer = "  Dell  ",
                model = "  P2422H  ",
                serialNumber = trimmedSerial,
                purchaseDate = today.AddDays(-10)
            },
            admin.Token);
        Assert.Equal(HttpStatusCode.Created, thirdResponse.StatusCode);
        var thirdId = (await thirdResponse.ReadAsync<CreatedResponse>()).Id;
        var third = await GetAssetAsync(client, thirdId, admin.Token);
        Assert.Equal("Dell", third.Manufacturer);
        Assert.Equal("P2422H", third.Model);
        Assert.Equal(trimmedSerial.Trim(), third.SerialNumber);
        Assert.Equal(today.AddDays(-10), third.PurchaseDate);

        var futureTag = $"FUTURE-{Guid.NewGuid():N}";
        var futureResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag = futureTag,
                name = "Asset con data futura",
                category = (int)AssetCategory.Laptop,
                purchaseDate = today.AddDays(1)
            },
            admin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, futureResponse.StatusCode);
        var futureRaw = await futureResponse.Content.ReadAsStringAsync();
        Assert.Contains("errors", futureRaw);
        Assert.Contains("futuro", futureRaw);
        Assert.Empty(await GetAssetsAsync(
            client,
            admin.Token,
            $"?search={Uri.EscapeDataString(futureTag)}"));
    }

    [Fact]
    public async Task Assets_FiltersSearchAndVisibility_RespectRoles()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var endUser1 = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var endUser2 = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var common = Guid.NewGuid().ToString("N");
        var nameToken = $"NAME{Guid.NewGuid():N}";
        var serialToken = $"SERIAL{Guid.NewGuid():N}";
        var tagToken = $"TAG{Guid.NewGuid():N}";

        var asset1 = await CreateAssetAsync(
            client,
            admin.Token,
            $"A-{common}",
            $"Alpha {nameToken}",
            AssetCategory.Laptop,
            $"SN-A-{common}");
        var asset2 = await CreateAssetAsync(
            client,
            admin.Token,
            $"B-{common}",
            "Beta Monitor",
            AssetCategory.Monitor,
            $"{serialToken}-B");
        var asset3 = await CreateAssetAsync(
            client,
            admin.Token,
            $"{tagToken}-C",
            "Gamma Dock",
            AssetCategory.Peripheral,
            $"SN-C-{common}");
        var asset4 = await CreateAssetAsync(
            client,
            admin.Token,
            $"D-{common}",
            "Delta Phone",
            AssetCategory.Phone,
            $"SN-D-{common}");

        await AssignAssetAsync(client, asset1, endUser1.User.Id, admin.Token);
        await AssignAssetAsync(client, asset2, technician.User.Id, admin.Token);
        await AssignAssetAsync(client, asset4, endUser2.User.Id, admin.Token);

        AssertAssetIds(
            await GetAssetsAsync(client, admin.Token, $"?search={common}"),
            asset1,
            asset2,
            asset3,
            asset4);
        AssertAssetIds(
            await GetAssetsAsync(client, technician.Token, $"?search={common}"),
            asset1,
            asset2,
            asset3,
            asset4);
        AssertAssetIds(
            await GetAssetsAsync(client, admin.Token, $"?status=Assigned&search={common}"),
            asset1,
            asset2,
            asset4);
        AssertAssetIds(
            await GetAssetsAsync(client, admin.Token, $"?status=Available&search={common}"),
            asset3);
        AssertAssetIds(
            await GetAssetsAsync(client, admin.Token, $"?category=Monitor&search={common}"),
            asset2);
        AssertAssetIds(
            await GetAssetsAsync(
                client,
                admin.Token,
                $"?status=Assigned&category=Laptop&search={common}"),
            asset1);
        AssertAssetIds(
            await GetAssetsAsync(
                client,
                technician.Token,
                $"?assignedToMe=true&search={common}"),
            asset2);
        AssertAssetIds(
            await GetAssetsAsync(
                client,
                admin.Token,
                $"?assignedToMe=true&search={common}"));
        AssertAssetIds(
            await GetAssetsAsync(client, admin.Token, $"?search={nameToken.ToLowerInvariant()}"),
            asset1);
        AssertAssetIds(
            await GetAssetsAsync(client, admin.Token, $"?search={serialToken.ToLowerInvariant()}"),
            asset2);
        AssertAssetIds(
            await GetAssetsAsync(client, admin.Token, $"?search={tagToken.ToLowerInvariant()}"),
            asset3);
        AssertAssetIds(
            await GetAssetsAsync(
                client,
                admin.Token,
                $"?search={Uri.EscapeDataString($"  {nameToken.ToLowerInvariant()}  ")}"),
            asset1);
        AssertAssetIds(
            await GetAssetsAsync(client, admin.Token, "?search=termine-che-non-esiste"));

        AssertAssetIds(
            await GetAssetsAsync(client, endUser1.Token, $"?search={common}"),
            asset1);
        AssertAssetIds(
            await GetAssetsAsync(client, endUser1.Token, $"?assignedToMe=false&search={common}"),
            asset1);
        AssertAssetIds(
            await GetAssetsAsync(
                client,
                endUser1.Token,
                $"?status=Assigned&category=Laptop&search={common}"),
            asset1);
        AssertAssetIds(
            await GetAssetsAsync(client, endUser1.Token, $"?category=Monitor&search={common}"));
        AssertAssetIds(
            await GetAssetsAsync(client, endUser2.Token, $"?search={common}"),
            asset4);

        var ownDetail = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/assets/{asset1}",
            null,
            endUser1.Token);
        Assert.Equal(HttpStatusCode.OK, ownDetail.StatusCode);

        var otherDetail = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/assets/{asset4}",
            null,
            endUser1.Token);
        Assert.Equal(HttpStatusCode.Forbidden, otherDetail.StatusCode);
    }

    [Fact]
    public async Task Assets_AssignAndUnassign_WorkForAdminAndTechnician()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var endUser = await client.LoginAsync("utente@helpdesk.local", "Utente123!");

        var asset1 = await CreateAssetAsync(
            client,
            admin.Token,
            $"ASSIGN-A-{Guid.NewGuid():N}",
            "Asset assegnabile A",
            AssetCategory.Laptop);
        var asset2 = await CreateAssetAsync(
            client,
            admin.Token,
            $"ASSIGN-B-{Guid.NewGuid():N}",
            "Asset assegnabile B",
            AssetCategory.Laptop);

        await AssignAssetAsync(client, asset1, endUser.User.Id, admin.Token);
        var assigned = await GetAssetAsync(client, asset1, admin.Token);
        Assert.Equal(AssetStatus.Assigned, assigned.Status);
        Assert.Equal(endUser.User.Id, assigned.AssignedToUserId);
        Assert.Equal("Luca Utente", assigned.AssignedToName);
        Assert.NotNull(assigned.AssignedAtUtc);

        await AssignAssetAsync(client, asset1, technician.User.Id, admin.Token);
        var reassigned = await GetAssetAsync(client, asset1, admin.Token);
        Assert.Equal(AssetStatus.Assigned, reassigned.Status);
        Assert.Equal(technician.User.Id, reassigned.AssignedToUserId);
        Assert.Equal("Marco Tecnico", reassigned.AssignedToName);

        await UnassignAssetAsync(client, asset1, admin.Token);
        var unassigned = await GetAssetAsync(client, asset1, admin.Token);
        Assert.Equal(AssetStatus.Available, unassigned.Status);
        Assert.Null(unassigned.AssignedToUserId);
        Assert.Null(unassigned.AssignedAtUtc);

        await AssignAssetAsync(client, asset2, endUser.User.Id, technician.Token);
        var technicianAssigned = await GetAssetAsync(client, asset2, technician.Token);
        Assert.Equal(AssetStatus.Assigned, technicianAssigned.Status);
        Assert.Equal(endUser.User.Id, technicianAssigned.AssignedToUserId);

        await UnassignAssetAsync(client, asset2, technician.Token);
        Assert.Equal(1, await CountAssetAuditAsync(client, admin.Token, "AssetUnassigned", asset2));

        await UnassignAssetAsync(client, asset2, technician.Token);
        Assert.Equal(1, await CountAssetAuditAsync(client, admin.Token, "AssetUnassigned", asset2));

        var assignedAuditCount = await CountAssetAuditAsync(client, admin.Token, "AssetAssigned", asset2);
        var unknownUserResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset2}/assign",
            new { userId = Guid.NewGuid() },
            technician.Token);
        Assert.Equal(HttpStatusCode.BadRequest, unknownUserResponse.StatusCode);
        var unknownUserDetail = await ReadProblemDetailAsync(unknownUserResponse);
        Assert.Contains("non esiste", unknownUserDetail);
        Assert.Equal(AssetStatus.Available, (await GetAssetAsync(client, asset2, admin.Token)).Status);
        Assert.Equal(
            assignedAuditCount,
            await CountAssetAuditAsync(client, admin.Token, "AssetAssigned", asset2));

        var emptyUserResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset2}/assign",
            new { userId = Guid.Empty },
            technician.Token);
        Assert.Equal(HttpStatusCode.BadRequest, emptyUserResponse.StatusCode);
        Assert.Contains("errors", await emptyUserResponse.Content.ReadAsStringAsync());
        Assert.Equal(AssetStatus.Available, (await GetAssetAsync(client, asset2, admin.Token)).Status);

        var missingId = Guid.NewGuid();
        var missingAssign = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{missingId}/assign",
            new { userId = endUser.User.Id },
            admin.Token);
        Assert.Equal(HttpStatusCode.NotFound, missingAssign.StatusCode);

        var missingUnassign = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{missingId}/unassign",
            null,
            admin.Token);
        Assert.Equal(HttpStatusCode.NotFound, missingUnassign.StatusCode);

        var forbiddenAssign = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset2}/assign",
            new { userId = endUser.User.Id },
            endUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAssign.StatusCode);

        var forbiddenUnassign = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset2}/unassign",
            null,
            endUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUnassign.StatusCode);

        var forbiddenStatus = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset2}/status",
            new { status = (int)AssetStatus.UnderRepair },
            endUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStatus.StatusCode);

        var anonymousUnassign = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset2}/unassign",
            null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousUnassign.StatusCode);
    }

    [Fact]
    public async Task Assets_StatusTransitions_EnforceDomainAndAvoidMisleadingAudit()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var endUser = await client.LoginAsync("utente@helpdesk.local", "Utente123!");

        var asset = await CreateAssetAsync(
            client,
            admin.Token,
            $"STATUS-{Guid.NewGuid():N}",
            "Asset transizioni",
            AssetCategory.Desktop);

        var assignedViaStatus = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset}/status",
            new { status = (int)AssetStatus.Assigned },
            technician.Token);
        Assert.Equal(HttpStatusCode.BadRequest, assignedViaStatus.StatusCode);
        Assert.Contains("endpoint di assegnazione", await assignedViaStatus.Content.ReadAsStringAsync());
        Assert.Equal(AssetStatus.Available, (await GetAssetAsync(client, asset, admin.Token)).Status);
        Assert.Equal(0, await CountAssetAuditAsync(client, admin.Token, "AssetStatusChanged", asset));

        var unknownStatus = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset}/status",
            new { status = 999 },
            technician.Token);
        Assert.Equal(HttpStatusCode.BadRequest, unknownStatus.StatusCode);

        await SetAssetStatusAsync(client, asset, AssetStatus.UnderRepair, technician.Token);
        Assert.Equal(AssetStatus.UnderRepair, (await GetAssetAsync(client, asset, admin.Token)).Status);
        Assert.Equal(1, await CountAssetAuditAsync(client, admin.Token, "AssetStatusChanged", asset));

        await SetAssetStatusAsync(client, asset, AssetStatus.UnderRepair, technician.Token);
        Assert.Equal(1, await CountAssetAuditAsync(client, admin.Token, "AssetStatusChanged", asset));

        await SetAssetStatusAsync(client, asset, AssetStatus.Available, admin.Token);
        var availableAgain = await GetAssetAsync(client, asset, admin.Token);
        Assert.Equal(AssetStatus.Available, availableAgain.Status);
        Assert.Equal(2, await CountAssetAuditAsync(client, admin.Token, "AssetStatusChanged", asset));

        await SetAssetStatusAsync(client, asset, AssetStatus.Available, admin.Token);
        Assert.Equal(2, await CountAssetAuditAsync(client, admin.Token, "AssetStatusChanged", asset));

        await AssignAssetAsync(client, asset, endUser.User.Id, admin.Token);
        await SetAssetStatusAsync(client, asset, AssetStatus.Available, admin.Token);
        var clearedByAvailable = await GetAssetAsync(client, asset, admin.Token);
        Assert.Equal(AssetStatus.Available, clearedByAvailable.Status);
        Assert.Null(clearedByAvailable.AssignedToUserId);
        Assert.Null(clearedByAvailable.AssignedAtUtc);
        Assert.Equal(3, await CountAssetAuditAsync(client, admin.Token, "AssetStatusChanged", asset));

        await AssignAssetAsync(client, asset, endUser.User.Id, admin.Token);
        await SetAssetStatusAsync(client, asset, AssetStatus.Retired, admin.Token);
        var retired = await GetAssetAsync(client, asset, admin.Token);
        Assert.Equal(AssetStatus.Retired, retired.Status);
        Assert.Null(retired.AssignedToUserId);
        Assert.Null(retired.AssignedAtUtc);
        Assert.Equal(4, await CountAssetAuditAsync(client, admin.Token, "AssetStatusChanged", asset));

        var assignRetired = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset}/assign",
            new { userId = endUser.User.Id },
            admin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, assignRetired.StatusCode);
        Assert.Contains("dismesso", await assignRetired.Content.ReadAsStringAsync());

        var repairRetired = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset}/status",
            new { status = (int)AssetStatus.UnderRepair },
            admin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, repairRetired.StatusCode);
        Assert.Contains("dismesso", await repairRetired.Content.ReadAsStringAsync());

        var availableRetired = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{asset}/status",
            new { status = (int)AssetStatus.Available },
            admin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, availableRetired.StatusCode);
        Assert.Contains("dismesso", await availableRetired.Content.ReadAsStringAsync());

        await UnassignAssetAsync(client, asset, admin.Token);
        await SetAssetStatusAsync(client, asset, AssetStatus.Retired, admin.Token);
        var stillRetired = await GetAssetAsync(client, asset, admin.Token);
        Assert.Equal(AssetStatus.Retired, stillRetired.Status);
        Assert.Equal(4, await CountAssetAuditAsync(client, admin.Token, "AssetStatusChanged", asset));

        var underRepairAsset = await CreateAssetAsync(
            client,
            admin.Token,
            $"STATUS-B-{Guid.NewGuid():N}",
            "Asset riparazione e assegnazione",
            AssetCategory.Phone);
        await SetAssetStatusAsync(client, underRepairAsset, AssetStatus.UnderRepair, technician.Token);
        await AssignAssetAsync(client, underRepairAsset, endUser.User.Id, technician.Token);
        var assignedFromRepair = await GetAssetAsync(client, underRepairAsset, admin.Token);
        Assert.Equal(AssetStatus.Assigned, assignedFromRepair.Status);
        Assert.Equal(endUser.User.Id, assignedFromRepair.AssignedToUserId);

        var retiredFromRepairAsset = await CreateAssetAsync(
            client,
            admin.Token,
            $"STATUS-C-{Guid.NewGuid():N}",
            "Asset riparazione e dismissione",
            AssetCategory.Phone);
        await SetAssetStatusAsync(client, retiredFromRepairAsset, AssetStatus.UnderRepair, technician.Token);
        await SetAssetStatusAsync(client, retiredFromRepairAsset, AssetStatus.Retired, technician.Token);
        Assert.Equal(
            AssetStatus.Retired,
            (await GetAssetAsync(client, retiredFromRepairAsset, admin.Token)).Status);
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

    private static async Task<Guid> CreateAssetAsync(
        HttpClient client,
        string token,
        string assetTag,
        string name,
        AssetCategory category,
        string? serialNumber = null,
        DateOnly? purchaseDate = null)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag,
                name,
                category = (int)category,
                serialNumber,
                purchaseDate
            },
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsync<CreatedResponse>();
        return created.Id;
    }

    private static async Task<AssetDto> GetAssetAsync(HttpClient client, Guid assetId, string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/assets/{assetId}",
            null,
            token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<AssetDto>();
    }

    private static async Task<List<AssetDto>> GetAssetsAsync(HttpClient client, string token, string query)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/assets{query}",
            null,
            token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<List<AssetDto>>();
    }

    private static async Task AssignAssetAsync(HttpClient client, Guid assetId, Guid userId, string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{assetId}/assign",
            new { userId },
            token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task UnassignAssetAsync(HttpClient client, Guid assetId, string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{assetId}/unassign",
            null,
            token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task SetAssetStatusAsync(
        HttpClient client,
        Guid assetId,
        AssetStatus status,
        string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{assetId}/status",
            new { status = (int)status },
            token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<int> CountAssetAuditAsync(
        HttpClient client,
        string token,
        string action,
        Guid assetId)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/audit?action={action}&resourceType=Asset&resourceId={assetId}&pageSize=100",
            null,
            token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadAsync<AuditEventPageDto>();
        return page.TotalCount;
    }

    private static async Task<string> ReadProblemDetailAsync(HttpResponseMessage response)
    {
        var raw = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);
        return document.RootElement.TryGetProperty("detail", out var detail)
            ? detail.GetString() ?? raw
            : raw;
    }

    private static void AssertAssetIds(IEnumerable<AssetDto> assets, params Guid[] expectedIds)
    {
        Assert.Equal(
            expectedIds.OrderBy(id => id).ToList(),
            assets.Select(asset => asset.Id).OrderBy(id => id).ToList());
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";

    private sealed record CreatedResponse(Guid Id);
}
