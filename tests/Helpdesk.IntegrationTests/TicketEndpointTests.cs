using System.Net;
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
}
