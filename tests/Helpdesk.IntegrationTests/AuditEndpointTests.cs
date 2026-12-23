using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Helpdesk.Application.Audit.Dtos;
using Helpdesk.Domain.Enums;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class AuditEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task AuditEvents_TicketWorkflow_RecordsEventsAndHidesSensitiveContent()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        const string descriptionSecret = "DESCRIZIONE_RISERVATA_AUDIT";
        const string commentSecret = "COMMENTO_RISERVATO_AUDIT";
        const string notesSecret = "NOTE_RISERVATE_AUDIT";
        const string attachmentFileName = "allegato-riservato-audit.txt";

        var ticketId = await CreateTicketAsync(client, endUser.Token, descriptionSecret);

        var commentResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = commentSecret },
            endUser.Token);
        Assert.Equal(HttpStatusCode.Created, commentResponse.StatusCode);

        var assignResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/assign",
            new { technicianUserId = technician.User.Id },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, assignResponse.StatusCode);

        var statusResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Resolved, resolutionNotes = notesSecret },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, statusResponse.StatusCode);

        var attachmentBytes = Encoding.UTF8.GetBytes("Contenuto allegato audit.");
        var uploadResponse = await UploadAttachmentAsync(
            client,
            ticketId,
            endUser.Token,
            attachmentFileName,
            "text/plain",
            attachmentBytes);
        Assert.Equal(HttpStatusCode.Created, uploadResponse.StatusCode);

        var (auditPage, raw) = await GetAuditRawAsync(
            client,
            admin.Token,
            $"resourceType=Ticket&resourceId={ticketId}&pageSize=100");

        var actions = auditPage.Items.Select(item => item.Action).ToList();
        Assert.Contains(AuditAction.TicketCreated, actions);
        Assert.Contains(AuditAction.TicketCommentAdded, actions);
        Assert.Contains(AuditAction.TicketAssigned, actions);
        Assert.Contains(AuditAction.TicketStatusChanged, actions);
        Assert.Contains(AuditAction.TicketAttachmentUploaded, actions);
        Assert.True(auditPage.TotalCount >= 5);
        Assert.All(auditPage.Items, item => Assert.Equal(ticketId, item.ResourceId));

        var created = Assert.Single(auditPage.Items, item => item.Action == AuditAction.TicketCreated);
        Assert.Equal(endUser.User.Id, created.ActorUserId);
        Assert.Contains("High", created.Metadata);

        var statusChanged = Assert.Single(
            auditPage.Items,
            item => item.Action == AuditAction.TicketStatusChanged);
        Assert.Contains("InProgress", statusChanged.Metadata);
        Assert.Contains("Resolved", statusChanged.Metadata);

        var uploaded = Assert.Single(
            auditPage.Items,
            item => item.Action == AuditAction.TicketAttachmentUploaded);
        Assert.Contains("attachmentId", uploaded.Metadata);
        Assert.Contains("text/plain", uploaded.Metadata);
        Assert.DoesNotContain("fileName", uploaded.Metadata);
        using (var uploadedMetadata = JsonDocument.Parse(uploaded.Metadata!))
        {
            var metadata = uploadedMetadata.RootElement;
            Assert.Equal(3, metadata.EnumerateObject().Count());
            Assert.Equal("text/plain", metadata.GetProperty("contentType").GetString());
            Assert.Equal(
                attachmentBytes.Length.ToString(),
                metadata.GetProperty("sizeBytes").GetString());
            Assert.False(metadata.TryGetProperty("fileName", out _));
        }
        Assert.DoesNotContain(attachmentFileName, raw);
        Assert.DoesNotContain(descriptionSecret, raw);
        Assert.DoesNotContain(commentSecret, raw);
        Assert.DoesNotContain(notesSecret, raw);
        Assert.DoesNotContain(NewUserPassword, raw);
        Assert.DoesNotContain(endUser.Token, raw);

        var paged = await GetAuditAsync(
            client,
            admin.Token,
            $"resourceType=Ticket&resourceId={ticketId}&page=1&pageSize=2");

        Assert.Equal(2, paged.Items.Count);
        Assert.True(paged.TotalCount >= 5);
        Assert.Equal(1, paged.Page);
        Assert.Equal(2, paged.PageSize);
    }

    [Fact]
    public async Task AuditEvents_AssetWorkflow_RecordsEvents()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        const string assetNameSecret = "NOME_ASSET_RISERVATO_AUDIT";
        const string manufacturerSecret = "COSTRUTTORE_RISERVATO_AUDIT";
        const string modelSecret = "MODELLO_RISERVATO_AUDIT";
        const string serialSecret = "SERIALE_RISERVATO_AUDIT";

        var assetTag = $"AUD-{Guid.NewGuid():N}";
        var createResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/assets",
            new
            {
                assetTag,
                name = assetNameSecret,
                category = (int)AssetCategory.Laptop,
                manufacturer = manufacturerSecret,
                model = modelSecret,
                serialNumber = $"{serialSecret}-{Guid.NewGuid():N}"
            },
            admin.Token);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var assetId = (await createResponse.ReadAsync<CreatedResponse>()).Id;

        var assignResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{assetId}/assign",
            new { userId = admin.User.Id },
            admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, assignResponse.StatusCode);

        var unassignResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{assetId}/unassign",
            null,
            admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, unassignResponse.StatusCode);

        var statusResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/assets/{assetId}/status",
            new { status = (int)AssetStatus.UnderRepair },
            admin.Token);
        Assert.Equal(HttpStatusCode.NoContent, statusResponse.StatusCode);

        var (auditPage, raw) = await GetAuditRawAsync(
            client,
            admin.Token,
            $"resourceType=Asset&resourceId={assetId}&pageSize=100");

        var actions = auditPage.Items.Select(item => item.Action).ToList();
        Assert.Contains(AuditAction.AssetCreated, actions);
        Assert.Contains(AuditAction.AssetAssigned, actions);
        Assert.Contains(AuditAction.AssetUnassigned, actions);
        Assert.Contains(AuditAction.AssetStatusChanged, actions);
        Assert.All(auditPage.Items, item => Assert.Equal(assetId, item.ResourceId));

        var created = Assert.Single(auditPage.Items, item => item.Action == AuditAction.AssetCreated);
        Assert.Contains(assetTag.ToUpperInvariant(), created.Metadata);
        using (var createdMetadata = JsonDocument.Parse(created.Metadata!))
        {
            Assert.Equal(
                ["assetTag", "category", "status"],
                createdMetadata.RootElement
                    .EnumerateObject()
                    .Select(property => property.Name)
                    .OrderBy(name => name)
                    .ToArray());
        }

        var assigned = Assert.Single(auditPage.Items, item => item.Action == AuditAction.AssetAssigned);
        Assert.Contains(admin.User.Id.ToString(), assigned.Metadata);

        var statusChanged = Assert.Single(
            auditPage.Items,
            item => item.Action == AuditAction.AssetStatusChanged);
        Assert.Contains("Available", statusChanged.Metadata);
        Assert.Contains("UnderRepair", statusChanged.Metadata);

        Assert.DoesNotContain(assetNameSecret, raw);
        Assert.DoesNotContain(manufacturerSecret, raw);
        Assert.DoesNotContain(modelSecret, raw);
        Assert.DoesNotContain(serialSecret, raw);
        Assert.DoesNotContain(admin.Token, raw);
    }

    [Fact]
    public async Task AuditEvents_PageBeyondLastAndExtremePage_ReturnEmptyPage()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        await CreateTicketAsync(client, endUser.Token, "Ticket per paginazione audit");

        var pastEnd = await GetAuditAsync(client, admin.Token, "page=9999&pageSize=10");
        Assert.Empty(pastEnd.Items);
        Assert.Equal(9999, pastEnd.Page);
        Assert.Equal(10, pastEnd.PageSize);
        Assert.True(pastEnd.TotalCount >= 1);

        var extreme = await GetAuditAsync(client, admin.Token, $"page={int.MaxValue}&pageSize=100");
        Assert.Empty(extreme.Items);
        Assert.Equal(int.MaxValue, extreme.Page);
        Assert.Equal(100, extreme.PageSize);
        Assert.True(extreme.TotalCount >= 1);
    }

    [Fact]
    public async Task AuditEvents_NonAdmin_ReturnsForbidden()
    {
        using var client = host.Factory.CreateClient();
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var technicianResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            "/api/audit",
            null,
            technician.Token);
        Assert.Equal(HttpStatusCode.Forbidden, technicianResponse.StatusCode);

        var endUserResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            "/api/audit",
            null,
            endUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, endUserResponse.StatusCode);

        var anonymousResponse = await client.GetAsync("/api/audit");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
    }

    [Fact]
    public async Task AuditEvents_CombinedFiltersAndDateRange_ReturnOnlyMatchingEvent()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, endUser.Token, "Descrizione filtro combinato");

        var createdPage = await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCreated&resourceType=Ticket&actorUserId={endUser.User.Id}&resourceId={ticketId}&pageSize=100");
        var created = Assert.Single(createdPage.Items);
        var occurred = created.OccurredAtUtc.ToUniversalTime();
        var occurredValue = Uri.EscapeDataString(occurred.ToString("O"));
        var beforeValue = Uri.EscapeDataString(occurred.AddSeconds(-1).ToString("O"));
        var afterValue = Uri.EscapeDataString(occurred.AddSeconds(1).ToString("O"));

        var exactPage = await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCreated&resourceType=Ticket&actorUserId={endUser.User.Id}&resourceId={ticketId}" +
            $"&fromUtc={occurredValue}&toUtc={occurredValue}&pageSize=100");
        var exact = Assert.Single(exactPage.Items);
        Assert.Equal(created.Id, exact.Id);

        var windowPage = await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCreated&resourceType=Ticket&actorUserId={endUser.User.Id}&resourceId={ticketId}" +
            $"&fromUtc={beforeValue}&toUtc={afterValue}&pageSize=100");
        Assert.Equal(created.Id, Assert.Single(windowPage.Items).Id);

        Assert.Empty((await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCommentAdded&resourceType=Ticket&actorUserId={endUser.User.Id}&resourceId={ticketId}")).Items);
        Assert.Empty((await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCreated&resourceType=Asset&actorUserId={endUser.User.Id}&resourceId={ticketId}")).Items);
        Assert.Empty((await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCreated&resourceType=Ticket&actorUserId={Guid.NewGuid()}&resourceId={ticketId}")).Items);
        Assert.Empty((await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCreated&resourceType=Ticket&actorUserId={endUser.User.Id}&resourceId={Guid.NewGuid()}")).Items);
        Assert.Empty((await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCreated&resourceType=Ticket&actorUserId={endUser.User.Id}&resourceId={ticketId}" +
            $"&toUtc={Uri.EscapeDataString(occurred.AddSeconds(-1).ToString("O"))}")).Items);
        Assert.Empty((await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketCreated&resourceType=Ticket&actorUserId={endUser.User.Id}&resourceId={ticketId}" +
            $"&fromUtc={Uri.EscapeDataString(occurred.AddSeconds(1).ToString("O"))}")).Items);
    }

    [Fact]
    public async Task AuditEvents_InvalidPaginationOrDateRange_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        foreach (var query in new[]
        {
            "page=0",
            "page=-1",
            "pageSize=0",
            "pageSize=101",
            "fromUtc=2026-01-02T00:00:00Z&toUtc=2026-01-01T00:00:00Z"
        })
        {
            var response = await client.SendJsonAsync(
                HttpMethod.Get,
                $"/api/audit?{query}",
                null,
                admin.Token);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("errors", await response.Content.ReadAsStringAsync());
        }

        foreach (var query in new[]
        {
            "page=1&pageSize=1",
            "page=1&pageSize=100",
            "page=1&pageSize=50&fromUtc=2026-01-01T00:00:00Z&toUtc=2026-12-31T23:59:59Z"
        })
        {
            var response = await client.SendJsonAsync(
                HttpMethod.Get,
                $"/api/audit?{query}",
                null,
                admin.Token);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task AuditEvents_FailedLogin_RecordsNoSecrets()
    {
        using var client = host.Factory.CreateClient();
        var user = await client.RegisterAsync(NewEmail(), NewUserPassword);
        const string wrongPassword = "WrongPassword-Audit-123!";

        var failedLogin = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/login",
            new { email = user.User.Email, password = wrongPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, failedLogin.StatusCode);

        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var (auditPage, raw) = await GetAuditRawAsync(
            client,
            admin.Token,
            $"action=LoginFailed&actorUserId={user.User.Id}&pageSize=100");

        var failedEvent = Assert.Single(auditPage.Items);
        Assert.Equal(AuditAction.LoginFailed, failedEvent.Action);
        Assert.Equal(user.User.Id, failedEvent.ActorUserId);
        Assert.Equal(user.User.Email, failedEvent.ActorEmail);
        Assert.Equal(AuditResourceType.User, failedEvent.ResourceType);
        Assert.Equal(user.User.Id, failedEvent.ResourceId);
        Assert.Contains("invalid_credentials", failedEvent.Metadata);

        Assert.DoesNotContain(wrongPassword, raw);
        Assert.DoesNotContain(NewUserPassword, raw);
        Assert.DoesNotContain(user.Token, raw);
    }

    [Fact]
    public async Task AuditEvents_Logout_RecordsRefreshTokenRevocationWithoutToken()
    {
        using var client = host.Factory.CreateClient();
        var user = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var logoutResponse = await client.LogoutAsync(user.RefreshToken);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var (auditPage, raw) = await GetAuditRawAsync(
            client,
            admin.Token,
            $"action=RefreshTokenRevoked&actorUserId={user.User.Id}&pageSize=100");

        var revoked = Assert.Single(auditPage.Items);
        Assert.Equal(AuditAction.RefreshTokenRevoked, revoked.Action);
        Assert.Equal(user.User.Id, revoked.ActorUserId);
        Assert.Equal(AuditResourceType.RefreshToken, revoked.ResourceType);
        Assert.True(revoked.ResourceId.HasValue);
        Assert.Contains("logout", revoked.Metadata);

        Assert.DoesNotContain(user.RefreshToken, raw);
        Assert.DoesNotContain(user.Token, raw);
    }

    [Fact]
    public async Task AuditEvents_FailedOrNoOpStatusChange_DoesNotRecordCompletedChange()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        var ticketId = await CreateTicketAsync(client, endUser.Token, "Descrizione ticket audit");

        var forbidden = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Resolved, resolutionNotes = "Tentativo non autorizzato." },
            endUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var noOp = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.New },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, noOp.StatusCode);

        var auditPage = await GetAuditAsync(
            client,
            admin.Token,
            $"action=TicketStatusChanged&resourceId={ticketId}&pageSize=100");

        Assert.Empty(auditPage.Items);
    }

    [Fact]
    public async Task AuditEvents_AreAppendOnly()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token, "Audit append-only");

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var auditEvent = await dbContext.AuditEvents
            .OrderByDescending(item => item.OccurredAtUtc)
            .FirstAsync(item => item.ResourceId == ticketId && item.Action == AuditAction.TicketCreated);

        dbContext.AuditEvents.Remove(auditEvent);

        await Assert.ThrowsAsync<InvalidOperationException>(() => dbContext.SaveChangesAsync());
    }

    private static async Task<Guid> CreateTicketAsync(HttpClient client, string token, string description)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/tickets",
            new
            {
                title = "Ticket audit di integrazione",
                description,
                priority = (int)TicketPriority.High
            },
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.ReadAsync<CreatedResponse>();
        return created.Id;
    }

    private static async Task<HttpResponseMessage> UploadAttachmentAsync(
        HttpClient client,
        Guid ticketId,
        string token,
        string fileName,
        string contentType,
        byte[] content)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/tickets/{ticketId}/attachments")
        {
            Content = form
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.SendAsync(request);
    }

    private static async Task<AuditEventPageDto> GetAuditAsync(
        HttpClient client,
        string token,
        string query)
    {
        var (auditPage, _) = await GetAuditRawAsync(client, token, query);
        return auditPage;
    }

    private static async Task<(AuditEventPageDto Page, string Raw)> GetAuditRawAsync(
        HttpClient client,
        string token,
        string query)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/audit?{query}",
            null,
            token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();
        var page = JsonSerializer.Deserialize<AuditEventPageDto>(
            raw,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        return (page ?? throw new InvalidOperationException("Risposta audit non valida."), raw);
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";

    private sealed record CreatedResponse(Guid Id);
}
