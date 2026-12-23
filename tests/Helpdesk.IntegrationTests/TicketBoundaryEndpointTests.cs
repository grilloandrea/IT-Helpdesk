using System.Net;
using System.Text.Json;
using Helpdesk.Application.Audit.Dtos;
using Helpdesk.Application.Auth.Commands.RegisterUser;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Application.Tickets.Dtos;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using Helpdesk.IntegrationTests.Infrastructure;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class TicketBoundaryEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task Tickets_SingleAndCombinedFilters_ReturnExpectedResults()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");

        var vpnTicketId = await CreateTicketAsync(
            client,
            owner.Token,
            "VPN Non RISPONDE",
            "Errore di AUTENTICAZIONE serale",
            TicketPriority.High);
        var printerTicketId = await CreateTicketAsync(
            client,
            owner.Token,
            "Stampante bloccata",
            "La coda di stampa non avanza",
            TicketPriority.Low);
        var monitorTicketId = await CreateTicketAsync(
            client,
            owner.Token,
            "Monitor sfarfalla",
            "Schermo nero con VIDEO instabile",
            TicketPriority.High);
        var resolvedTicketId = await CreateTicketAsync(
            client,
            owner.Token,
            "Richiesta software",
            "Installare tool grafico",
            TicketPriority.Medium);

        await AssignAsync(client, vpnTicketId, technician.User.Id, technician.Token);
        await AssignAsync(client, monitorTicketId, technician.User.Id, technician.Token);
        await UpdateStatusAsync(client, monitorTicketId, TicketStatus.WaitingForUser, null, technician.Token);
        await UpdateStatusAsync(
            client,
            resolvedTicketId,
            TicketStatus.Resolved,
            "Software installato.",
            technician.Token);

        var allTickets = await GetTicketsAsync(client, owner.Token, string.Empty);
        Assert.Equal(
            new HashSet<Guid> { vpnTicketId, printerTicketId, monitorTicketId, resolvedTicketId },
            allTickets.Select(ticket => ticket.Id).ToHashSet());

        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?status=New"),
            printerTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?status=InProgress"),
            vpnTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?status=WaitingForUser"),
            monitorTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?status=Resolved"),
            resolvedTicketId);

        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?priority=High"),
            vpnTicketId,
            monitorTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?priority=Low"),
            printerTicketId);

        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?status=InProgress&priority=High"),
            vpnTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?status=WaitingForUser&priority=High"),
            monitorTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?status=InProgress&priority=Low"));
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?priority=Low&search=stampante"),
            printerTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?status=InProgress&search=autenticazione"),
            vpnTicketId);
        AssertTicketIds(
            await GetTicketsAsync(
                client,
                owner.Token,
                "?status=Resolved&priority=Medium&search=software"),
            resolvedTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, $"?search={Uri.EscapeDataString("  MONITOR  ")}"),
            monitorTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?search=video"),
            monitorTicketId);
        AssertTicketIds(
            await GetTicketsAsync(client, owner.Token, "?search=termine-che-non-esiste"));
    }

    [Fact]
    public async Task Tickets_AssignedToMe_RespectsCurrentUserForEachRole()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technicianEmail = NewEmail();
        var registerTechnicianResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                technicianEmail,
                NewUserPassword,
                "Nuovo",
                "Tecnico",
                "IT",
                Roles.Technician),
            admin.Token);
        Assert.Equal(HttpStatusCode.OK, registerTechnicianResponse.StatusCode);
        var technician = await registerTechnicianResponse.ReadAsync<AuthResponseDto>();
        var technicianAuth = await client.LoginAsync(technicianEmail, NewUserPassword);
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var assignedTicketId = await CreateTicketAsync(
            client,
            owner.Token,
            "Ticket da assegnare al nuovo tecnico",
            "Descrizione.",
            TicketPriority.High);
        var unassignedTicketId = await CreateTicketAsync(
            client,
            owner.Token,
            "Ticket non assegnato",
            "Descrizione.",
            TicketPriority.Low);

        await AssignAsync(client, assignedTicketId, technicianAuth.User.Id, admin.Token);

        var ownerAssigned = await GetTicketsAsync(client, owner.Token, "?assignedToMe=true");
        Assert.Empty(ownerAssigned);

        var ownerAll = await GetTicketsAsync(client, owner.Token, "?assignedToMe=false");
        AssertTicketIds(ownerAll, assignedTicketId, unassignedTicketId);

        var technicianAssigned = await GetTicketsAsync(client, technicianAuth.Token, "?assignedToMe=true");
        AssertTicketIds(technicianAssigned, assignedTicketId);

        var technicianCombined = await GetTicketsAsync(
            client,
            technicianAuth.Token,
            "?assignedToMe=true&status=InProgress&priority=High");
        AssertTicketIds(technicianCombined, assignedTicketId);

        var technicianUnassignedOnly = await GetTicketsAsync(
            client,
            technicianAuth.Token,
            "?assignedToMe=true&status=New");
        Assert.Empty(technicianUnassignedOnly);

        var adminAssigned = await GetTicketsAsync(client, admin.Token, "?assignedToMe=true");
        Assert.All(adminAssigned, ticket => Assert.Equal(admin.User.Id, ticket.AssignedToUserId));
        Assert.DoesNotContain(adminAssigned, ticket => ticket.Id == assignedTicketId || ticket.Id == unassignedTicketId);
    }

    [Fact]
    public async Task AssignTicket_InvalidUsersAndNonTechnicians_ReturnBadRequestWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, owner.Token);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var unknownUserResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/assign",
            new { technicianUserId = Guid.NewGuid() },
            technician.Token);
        await AssertProblemAsync(
            unknownUserResponse,
            HttpStatusCode.BadRequest,
            "Richiesta non valida",
            "Il tecnico selezionato non esiste.");
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);

        foreach (var nonTechnicianUserId in new[] { owner.User.Id, admin.User.Id })
        {
            var response = await client.SendJsonAsync(
                HttpMethod.Put,
                $"/api/tickets/{ticketId}/assign",
                new { technicianUserId = nonTechnicianUserId },
                technician.Token);
            await AssertProblemAsync(
                response,
                HttpStatusCode.BadRequest,
                "Richiesta non valida",
                "L'utente selezionato non ha il ruolo di Tecnico.");
            await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);
        }

        var forbidden = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/assign",
            new { technicianUserId = technician.User.Id },
            owner.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Fact]
    public async Task AssignTicket_OnClosedTicket_ReturnsBadRequestWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateClosedTicketAsync(client, owner.Token, technician);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var response = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/assign",
            new { technicianUserId = technician.User.Id },
            admin.Token);
        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "Richiesta non valida",
            "Non è possibile assegnare un ticket chiuso.");
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Fact]
    public async Task UpdateTicketStatus_RequiresResolutionNotesAndValidatesMaximumLength()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, owner.Token);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        foreach (var status in new[] { TicketStatus.Resolved, TicketStatus.Closed })
        {
            foreach (var notes in new string?[] { null, "   " })
            {
                var response = await client.SendJsonAsync(
                    HttpMethod.Put,
                    $"/api/tickets/{ticketId}/status",
                    new { status = (int)status, resolutionNotes = notes },
                    technician.Token);
                await AssertProblemAsync(
                    response,
                    HttpStatusCode.BadRequest,
                    "Richiesta non valida",
                    "Per risolvere o chiudere un ticket è necessario indicare le note di risoluzione.");
                await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);
            }
        }

        var tooLongNotes = new string('N', 2001);
        var tooLongResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Resolved, resolutionNotes = tooLongNotes },
            technician.Token);
        await AssertProblemAsync(tooLongResponse, HttpStatusCode.BadRequest, "Richiesta non valida");
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);

        var invalidStatusResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = 999, resolutionNotes = "Note." },
            technician.Token);
        await AssertProblemAsync(invalidStatusResponse, HttpStatusCode.BadRequest, "Richiesta non valida");
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);

        var maximumNotes = new string('N', 2000);
        var resolveResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Resolved, resolutionNotes = maximumNotes },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, resolveResponse.StatusCode);

        var resolved = await GetTicketAsync(client, ticketId, owner.Token);
        Assert.Equal(TicketStatus.Resolved, resolved.Status);
        Assert.Equal(maximumNotes, resolved.ResolutionNotes);
        var statusAudit = await GetTicketAuditAsync(client, ticketId, admin.Token);
        Assert.Equal(2, statusAudit.Count);
        Assert.Contains(statusAudit, item => item.Action == AuditAction.TicketStatusChanged);
    }

    [Fact]
    public async Task UpdateTicketStatus_NoOp_LeavesStateWithoutAuditOrTimestampChanges()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, owner.Token);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var noOpResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.New, resolutionNotes = "Nota ignorata." },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, noOpResponse.StatusCode);
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);

        await AssignAsync(client, ticketId, technician.User.Id, technician.Token);
        await UpdateStatusAsync(client, ticketId, TicketStatus.Resolved, "Risolto.", technician.Token);

        var resolvedBefore = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);
        var resolvedNoOp = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Resolved, resolutionNotes = "Note diverse." },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, resolvedNoOp.StatusCode);
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, resolvedBefore);
    }

    [Fact]
    public async Task UpdateTicketStatus_ReopenResolvedTicket_IsAllowedAndAudited()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, owner.Token);

        await AssignAsync(client, ticketId, technician.User.Id, technician.Token);
        await UpdateStatusAsync(client, ticketId, TicketStatus.Resolved, "Risolto.", technician.Token);

        var reopenResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.InProgress, resolutionNotes = (string?)null },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, reopenResponse.StatusCode);

        var reopened = await GetTicketAsync(client, ticketId, owner.Token);
        Assert.Equal(TicketStatus.InProgress, reopened.Status);
        Assert.Equal("Risolto.", reopened.ResolutionNotes);

        var auditEvents = await GetTicketAuditAsync(client, ticketId, admin.Token);
        var reopenAudit = auditEvents
            .Where(item => item.Action == AuditAction.TicketStatusChanged)
            .OrderByDescending(item => item.OccurredAtUtc)
            .First();
        Assert.Contains("\"fromStatus\":\"Resolved\"", reopenAudit.Metadata);
        Assert.Contains("\"toStatus\":\"InProgress\"", reopenAudit.Metadata);
    }

    [Fact]
    public async Task ClosedTicket_StatusChanges_AreImmutableAndAllowOnlySameStatusNoOp()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateClosedTicketAsync(client, owner.Token, technician);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        foreach (var status in new[]
        {
            TicketStatus.New,
            TicketStatus.InProgress,
            TicketStatus.WaitingForUser,
            TicketStatus.Resolved
        })
        {
            var response = await client.SendJsonAsync(
                HttpMethod.Put,
                $"/api/tickets/{ticketId}/status",
                new { status = (int)status, resolutionNotes = "Tentativo di modifica." },
                technician.Token);
            await AssertProblemAsync(
                response,
                HttpStatusCode.BadRequest,
                "Richiesta non valida",
                "Un ticket chiuso non può essere modificato.");
            await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);
        }

        var sameClosedResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Closed, resolutionNotes = "Nota diversa." },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, sameClosedResponse.StatusCode);
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Fact]
    public async Task UpdateTicketStatus_ByEndUser_ReturnsForbiddenWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, owner.Token);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var response = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Resolved, resolutionNotes = "Tentativo non autorizzato." },
            owner.Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    private static async Task<Guid> CreateTicketAsync(
        HttpClient client,
        string token,
        string title = "Ticket di integrazione",
        string description = "Descrizione del ticket di integrazione.",
        TicketPriority priority = TicketPriority.High)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/tickets",
            new { title, description, priority = (int)priority },
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.ReadAsync<CreatedResponse>();
        return created.Id;
    }

    private static async Task<Guid> CreateClosedTicketAsync(
        HttpClient client,
        string ownerToken,
        AuthResponseDto technician)
    {
        var ticketId = await CreateTicketAsync(client, ownerToken);
        await AssignAsync(client, ticketId, technician.User.Id, technician.Token);
        await UpdateStatusAsync(client, ticketId, TicketStatus.Resolved, "Risolto.", technician.Token);

        var closeResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Closed, resolutionNotes = (string?)null },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, closeResponse.StatusCode);

        return ticketId;
    }

    private static async Task AssignAsync(
        HttpClient client,
        Guid ticketId,
        Guid technicianUserId,
        string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/assign",
            new { technicianUserId },
            token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task UpdateStatusAsync(
        HttpClient client,
        Guid ticketId,
        TicketStatus status,
        string? resolutionNotes,
        string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)status, resolutionNotes },
            token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<TicketDto> GetTicketAsync(HttpClient client, Guid ticketId, string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}",
            null,
            token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.ReadAsync<TicketDto>();
    }

    private static async Task<List<TicketSummaryDto>> GetTicketsAsync(
        HttpClient client,
        string token,
        string query)
    {
        var response = await client.SendJsonAsync(HttpMethod.Get, $"/api/tickets{query}", null, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.ReadAsync<List<TicketSummaryDto>>();
    }

    private static async Task<List<TicketAttachmentDto>> GetAttachmentsAsync(
        HttpClient client,
        Guid ticketId,
        string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments",
            null,
            token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.ReadAsync<List<TicketAttachmentDto>>();
    }

    private static async Task<List<AuditEventDto>> GetTicketAuditAsync(
        HttpClient client,
        Guid ticketId,
        string adminToken)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/audit?resourceType=Ticket&resourceId={ticketId}&pageSize=100",
            null,
            adminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.ReadAsync<AuditEventPageDto>();
        return page.Items.ToList();
    }

    private static async Task<TicketSnapshot> SnapshotAsync(
        HttpClient client,
        Guid ticketId,
        string ownerToken,
        string adminToken)
    {
        var ticket = await GetTicketAsync(client, ticketId, ownerToken);
        var attachments = await GetAttachmentsAsync(client, ticketId, ownerToken);
        var auditEvents = await GetTicketAuditAsync(client, ticketId, adminToken);

        return new TicketSnapshot(
            ticket.Status,
            ticket.AssignedToUserId,
            ticket.ResolutionNotes,
            ticket.UpdatedAtUtc,
            ticket.LastActivityAtUtc,
            ticket.Comments.Count,
            attachments.Count,
            auditEvents.Count);
    }

    private static async Task AssertSnapshotUnchangedAsync(
        HttpClient client,
        Guid ticketId,
        string ownerToken,
        string adminToken,
        TicketSnapshot expected)
    {
        var actual = await SnapshotAsync(client, ticketId, ownerToken, adminToken);

        Assert.Equal(expected, actual);
    }

    private static void AssertTicketIds(
        IEnumerable<TicketSummaryDto> tickets,
        params Guid[] expectedIds)
    {
        Assert.Equal(expectedIds.OrderBy(id => id), tickets.Select(ticket => ticket.Id).OrderBy(id => id));
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedTitle,
        string? expectedDetail = null)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal((int)expectedStatus, root.GetProperty("status").GetInt32());
        Assert.Equal(expectedTitle, root.GetProperty("title").GetString());
        if (expectedDetail is not null)
        {
            Assert.Equal(expectedDetail, root.GetProperty("detail").GetString());
        }
        else
        {
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("detail").GetString()));
        }
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";

    private sealed record CreatedResponse(Guid Id);

    private sealed record TicketSnapshot(
        TicketStatus Status,
        Guid? AssignedToUserId,
        string? ResolutionNotes,
        DateTimeOffset UpdatedAtUtc,
        DateTimeOffset LastActivityAtUtc,
        int CommentCount,
        int AttachmentCount,
        int AuditEventCount);
}
