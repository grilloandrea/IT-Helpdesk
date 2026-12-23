using System.Net;
using System.Text.Json;
using Helpdesk.Application.Audit.Dtos;
using Helpdesk.Application.Tickets.Dtos;
using Helpdesk.Domain.Enums;
using Helpdesk.IntegrationTests.Infrastructure;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class TicketEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task Tickets_EndUserSeesOnlyOwnTickets()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token, "Ticket privato dell'utente");

        var ownTickets = await GetTicketsAsync(client, endUser.Token);
        var singleTicket = Assert.Single(ownTickets);
        Assert.Equal(ticketId, singleTicket.Id);

        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var technicianTickets = await GetTicketsAsync(client, technician.Token);
        Assert.Contains(technicianTickets, ticket => ticket.Id == ticketId);

        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var adminTickets = await GetTicketsAsync(client, admin.Token);
        Assert.Contains(adminTickets, ticket => ticket.Id == ticketId);

        var otherEndUser = await client.LoginAsync("utente@helpdesk.local", "Utente123!");
        var forbidden = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}",
            null,
            otherEndUser.Token);

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Tickets_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.GetAsync("/api/tickets");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Tickets_NotFound_ReturnsNotFound()
    {
        using var client = host.Factory.CreateClient();
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");

        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{Guid.NewGuid()}",
            null,
            technician.Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Tickets_CreateWithInvalidInput_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/tickets",
            new { title = string.Empty, description = string.Empty, priority = (int)TicketPriority.Low },
            endUser.Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TicketWorkflow_CreateReadAssignAndResolve()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");

        var ticketId = await CreateTicketAsync(client, endUser.Token, "Flusso completo di integrazione");

        var created = await GetTicketAsync(client, ticketId, endUser.Token);
        Assert.Equal(TicketStatus.New, created.Status);
        Assert.Equal(endUser.User.Id, created.CreatedByUserId);

        var assignResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/assign",
            new { technicianUserId = technician.User.Id },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, assignResponse.StatusCode);

        var assigned = await GetTicketAsync(client, ticketId, endUser.Token);
        Assert.Equal(TicketStatus.InProgress, assigned.Status);
        Assert.Equal(technician.User.Id, assigned.AssignedToUserId);

        var resolveResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new
            {
                status = (int)TicketStatus.Resolved,
                resolutionNotes = "Risolto nel test di integrazione."
            },
            technician.Token);
        Assert.Equal(HttpStatusCode.NoContent, resolveResponse.StatusCode);

        var resolved = await GetTicketAsync(client, ticketId, endUser.Token);
        Assert.Equal(TicketStatus.Resolved, resolved.Status);
        Assert.Equal("Risolto nel test di integrazione.", resolved.ResolutionNotes);

        var forbidden = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Closed, resolutionNotes = "Tentativo non autorizzato." },
            endUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task ClosedTicketComment_ByOwner_ReturnsBadRequestWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateClosedTicketAsync(
            client,
            owner.Token,
            technician.Token,
            technician.User.Id);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = "Commento su ticket chiuso." },
            owner.Token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "Richiesta non valida",
            "Non è possibile commentare un ticket chiuso.");
        await AssertNoSideEffectsAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Fact]
    public async Task ClosedTicketComment_ByTechnician_ReturnsBadRequestWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateClosedTicketAsync(
            client,
            owner.Token,
            technician.Token,
            technician.User.Id);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = "Commento del tecnico su ticket chiuso." },
            technician.Token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "Richiesta non valida",
            "Non è possibile commentare un ticket chiuso.");
        await AssertNoSideEffectsAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Fact]
    public async Task ClosedTicketComment_ByAdmin_ReturnsBadRequestWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateClosedTicketAsync(
            client,
            owner.Token,
            technician.Token,
            technician.User.Id);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = "Commento dell'admin su ticket chiuso." },
            admin.Token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "Richiesta non valida",
            "Non è possibile commentare un ticket chiuso.");
        await AssertNoSideEffectsAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Fact]
    public async Task ClosedTicketComment_ByOtherEndUser_ReturnsForbiddenWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var otherEndUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateClosedTicketAsync(
            client,
            owner.Token,
            technician.Token,
            technician.User.Id);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = "Tentativo di commento su ticket altrui chiuso." },
            otherEndUser.Token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Forbidden,
            "Accesso negato",
            "Non puoi accedere a questo ticket.");
        await AssertNoSideEffectsAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task OpenTicketComment_WhenEmpty_ReturnsBadRequestWithoutSideEffects(string body)
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, owner.Token, "Ticket per commento vuoto");

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body },
            owner.Token);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Richiesta non valida");
        await AssertNoSideEffectsAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Fact]
    public async Task OpenTicketComment_AcceptsMaximumLengthAndRejectsLongerWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, owner.Token, "Ticket per lunghezza massima");

        var acceptedResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = new string('a', 4000) },
            owner.Token);
        Assert.Equal(HttpStatusCode.Created, acceptedResponse.StatusCode);

        var acceptedTicket = await GetTicketAsync(client, ticketId, owner.Token);
        var acceptedComment = Assert.Single(acceptedTicket.Comments);
        Assert.Equal(4000, acceptedComment.Body.Length);

        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        var rejectedResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = new string('a', 4001) },
            owner.Token);

        await AssertProblemAsync(rejectedResponse, HttpStatusCode.BadRequest, "Richiesta non valida");
        await AssertNoSideEffectsAsync(client, ticketId, owner.Token, admin.Token, before);
    }

    [Fact]
    public async Task TicketComment_OnMissingTicket_ReturnsNotFoundWithoutAuditEvent()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var missingTicketId = Guid.NewGuid();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{missingTicketId}/comments",
            new { body = "Commento su ticket inesistente." },
            owner.Token);

        await AssertProblemAsync(
            response,
            HttpStatusCode.NotFound,
            "Risorsa non trovata",
            "Ticket non trovato.");

        var auditEvents = await GetCommentAuditEventsAsync(client, missingTicketId, admin.Token);
        Assert.Empty(auditEvents);
    }

    [Fact]
    public async Task OpenTicketComment_AllowedForOwnerTechnicianAndAdmin_ForbiddenForOtherEndUser()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var otherEndUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, owner.Token, "Ticket aperto per commenti");

        foreach (var token in new[] { owner.Token, technician.Token, admin.Token })
        {
            var response = await client.SendJsonAsync(
                HttpMethod.Post,
                $"/api/tickets/{ticketId}/comments",
                new { body = "Commento consentito su ticket aperto." },
                token);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var forbidden = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = "Commento non autorizzato." },
            otherEndUser.Token);
        await AssertProblemAsync(
            forbidden,
            HttpStatusCode.Forbidden,
            "Accesso negato",
            "Non puoi accedere a questo ticket.");

        var ticket = await GetTicketAsync(client, ticketId, owner.Token);
        Assert.Equal(3, ticket.Comments.Count);
    }

    private static async Task<Guid> CreateClosedTicketAsync(
        HttpClient client,
        string ownerToken,
        string technicianToken,
        Guid technicianUserId)
    {
        var ticketId = await CreateTicketAsync(client, ownerToken, "Ticket chiuso di integrazione");

        var commentResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            new { body = "Commento precedente alla chiusura." },
            ownerToken);
        Assert.Equal(HttpStatusCode.Created, commentResponse.StatusCode);

        var assignResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/assign",
            new { technicianUserId },
            technicianToken);
        Assert.Equal(HttpStatusCode.NoContent, assignResponse.StatusCode);

        var resolveResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new
            {
                status = (int)TicketStatus.Resolved,
                resolutionNotes = "Risolto per il test di integrazione."
            },
            technicianToken);
        Assert.Equal(HttpStatusCode.NoContent, resolveResponse.StatusCode);

        var closeResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new
            {
                status = (int)TicketStatus.Closed,
                resolutionNotes = "Chiuso per il test di integrazione."
            },
            technicianToken);
        Assert.Equal(HttpStatusCode.NoContent, closeResponse.StatusCode);

        return ticketId;
    }

    private static async Task<CommentSnapshot> SnapshotAsync(
        HttpClient client,
        Guid ticketId,
        string ownerToken,
        string adminToken)
    {
        var ticket = await GetTicketAsync(client, ticketId, ownerToken);
        var commentAuditEvents = await GetCommentAuditEventsAsync(client, ticketId, adminToken);

        return new CommentSnapshot(
            ticket.Comments.Count,
            ticket.UpdatedAtUtc,
            ticket.LastActivityAtUtc,
            commentAuditEvents.Count);
    }

    private static async Task AssertNoSideEffectsAsync(
        HttpClient client,
        Guid ticketId,
        string ownerToken,
        string adminToken,
        CommentSnapshot before)
    {
        var ticket = await GetTicketAsync(client, ticketId, ownerToken);
        var commentAuditEvents = await GetCommentAuditEventsAsync(client, ticketId, adminToken);

        Assert.Equal(before.CommentCount, ticket.Comments.Count);
        Assert.Equal(before.UpdatedAtUtc, ticket.UpdatedAtUtc);
        Assert.Equal(before.LastActivityAtUtc, ticket.LastActivityAtUtc);
        Assert.Equal(before.CommentAuditEventCount, commentAuditEvents.Count);
    }

    private static async Task<IReadOnlyList<AuditEventDto>> GetCommentAuditEventsAsync(
        HttpClient client,
        Guid ticketId,
        string adminToken)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/audit?action=TicketCommentAdded&resourceType=Ticket&resourceId={ticketId}&pageSize=100",
            null,
            adminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.ReadAsync<AuditEventPageDto>();
        return page.Items;
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedTitle,
        string? expectedDetail = null)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var raw = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);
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

    private static async Task<Guid> CreateTicketAsync(HttpClient client, string token, string title)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/tickets",
            new
            {
                title,
                description = "Creato dal test di integrazione.",
                priority = (int)TicketPriority.High
            },
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.ReadAsync<CreatedResponse>();
        return created.Id;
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

    private static async Task<List<TicketSummaryDto>> GetTicketsAsync(HttpClient client, string token)
    {
        var response = await client.SendJsonAsync(HttpMethod.Get, "/api/tickets", null, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<List<TicketSummaryDto>>();
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";

    private sealed record CreatedResponse(Guid Id);

    private sealed record CommentSnapshot(
        int CommentCount,
        DateTimeOffset UpdatedAtUtc,
        DateTimeOffset LastActivityAtUtc,
        int CommentAuditEventCount);
}
