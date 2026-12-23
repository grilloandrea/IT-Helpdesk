using System.Net;
using Helpdesk.Application.Dashboard.Dtos;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class DashboardEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task Dashboard_Roles_RespectAuthorization()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var adminResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            "/api/dashboard/summary",
            null,
            admin.Token);
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);

        var technicianResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            "/api/dashboard/summary",
            null,
            technician.Token);
        Assert.Equal(HttpStatusCode.OK, technicianResponse.StatusCode);

        var endUserResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            "/api/dashboard/summary",
            null,
            endUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, endUserResponse.StatusCode);

        var anonymousResponse = await client.GetAsync("/api/dashboard/summary");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
    }

    [Fact]
    public async Task Dashboard_InvalidInactiveDays_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        foreach (var inactiveDays in new[] { "0", "-1", "3651", "2147483647" })
        {
            var response = await client.SendJsonAsync(
                HttpMethod.Get,
                $"/api/dashboard/summary?inactiveDays={inactiveDays}",
                null,
                admin.Token);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var raw = await response.Content.ReadAsStringAsync();
            Assert.Contains("errors", raw);
            Assert.Contains("3650", raw);
        }

        foreach (var inactiveDays in new[] { "1", "3650" })
        {
            var response = await client.SendJsonAsync(
                HttpMethod.Get,
                $"/api/dashboard/summary?inactiveDays={inactiveDays}",
                null,
                admin.Token);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Dashboard_KpisRespectExclusionsTimeWindowsAndAssetStatuses()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var endUser = await client.LoginAsync("utente@helpdesk.local", "Utente123!");

        var before30 = await GetSummaryAsync(client, admin.Token, string.Empty);
        var before60 = await GetSummaryAsync(client, admin.Token, "?inactiveDays=60");
        var now = DateTimeOffset.UtcNow;

        var openUnassigned = Ticket.Create(
            "DASH Open unassigned",
            "Descrizione dashboard",
            TicketPriority.Medium,
            endUser.User.Id,
            now.AddHours(-2));
        var openAssigned = Ticket.Create(
            "DASH Open assigned",
            "Descrizione dashboard",
            TicketPriority.High,
            endUser.User.Id,
            now.AddHours(-3));
        openAssigned.AssignTo(technician.User.Id, now.AddHours(-2));
        var resolvedRecent = Ticket.Create(
            "DASH Resolved recent",
            "Descrizione dashboard",
            TicketPriority.Medium,
            endUser.User.Id,
            now.AddHours(-12));
        resolvedRecent.AssignTo(technician.User.Id, now.AddHours(-11));
        resolvedRecent.ChangeStatus(TicketStatus.Resolved, now.AddHours(-10), "Risolto di recente.");
        var resolvedOutsideWindow = Ticket.Create(
            "DASH Resolved old",
            "Descrizione dashboard",
            TicketPriority.Medium,
            endUser.User.Id,
            now.AddDays(-2));
        resolvedOutsideWindow.AssignTo(technician.User.Id, now.AddDays(-2));
        resolvedOutsideWindow.ChangeStatus(
            TicketStatus.Resolved,
            now.AddHours(-25),
            "Risolto oltre 24 ore fa.");
        var closedRecent = Ticket.Create(
            "DASH Closed recent",
            "Descrizione dashboard",
            TicketPriority.Medium,
            endUser.User.Id,
            now.AddDays(-1));
        closedRecent.ChangeStatus(TicketStatus.Resolved, now.AddHours(-4), "Risolto.");
        closedRecent.ChangeStatus(TicketStatus.Closed, now.AddHours(-3));
        var inactiveOpen = Ticket.Create(
            "DASH Open inactive",
            "Descrizione dashboard",
            TicketPriority.Low,
            endUser.User.Id,
            now.AddDays(-40));
        var inactiveResolved = Ticket.Create(
            "DASH Resolved inactive",
            "Descrizione dashboard",
            TicketPriority.Low,
            endUser.User.Id,
            now.AddDays(-50));
        inactiveResolved.ChangeStatus(
            TicketStatus.Resolved,
            now.AddDays(-45),
            "Risolto da tempo.");

        var assignedAsset = Asset.Create(
            $"DASH-AS-{Guid.NewGuid():N}",
            "Asset dashboard assegnato",
            AssetCategory.Laptop,
            null,
            null,
            null,
            null,
            now);
        assignedAsset.AssignTo(endUser.User.Id, now);
        var availableAsset = Asset.Create(
            $"DASH-AV-{Guid.NewGuid():N}",
            "Asset dashboard disponibile",
            AssetCategory.Desktop,
            null,
            null,
            null,
            null,
            now);
        var repairAsset = Asset.Create(
            $"DASH-RP-{Guid.NewGuid():N}",
            "Asset dashboard riparazione",
            AssetCategory.Monitor,
            null,
            null,
            null,
            null,
            now);
        repairAsset.MarkUnderRepair();
        var retiredAsset = Asset.Create(
            $"DASH-RT-{Guid.NewGuid():N}",
            "Asset dashboard dismesso",
            AssetCategory.Phone,
            null,
            null,
            null,
            null,
            now);
        retiredAsset.Retire();

        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            dbContext.Tickets.AddRange(
                openUnassigned,
                openAssigned,
                resolvedRecent,
                resolvedOutsideWindow,
                closedRecent,
                inactiveOpen,
                inactiveResolved);
            dbContext.Assets.AddRange(assignedAsset, availableAsset, repairAsset, retiredAsset);
            await dbContext.SaveChangesAsync();
        }

        var after30 = await GetSummaryAsync(client, admin.Token, string.Empty);
        var after60 = await GetSummaryAsync(client, admin.Token, "?inactiveDays=60");

        // Open and unassigned exclude Resolved and Closed.
        Assert.Equal(3, after30.OpenTickets - before30.OpenTickets);
        Assert.Equal(2, after30.UnassignedTickets - before30.UnassignedTickets);
        // Only Resolved tickets updated in the last 24 hours are counted.
        Assert.Equal(1, after30.ResolvedLast24Hours - before30.ResolvedLast24Hours);
        // Inactive includes non-Closed tickets (including Resolved) beyond the threshold.
        Assert.Equal(2, after30.InactiveTickets - before30.InactiveTickets);
        // The same tickets are not inactive with a 60-day threshold.
        Assert.Equal(0, after60.InactiveTickets - before60.InactiveTickets);
        // Retired assets are not included in any asset KPI.
        Assert.Equal(1, after30.AssignedAssets - before30.AssignedAssets);
        Assert.Equal(1, after30.AvailableAssets - before30.AvailableAssets);
        Assert.Equal(1, after30.UnderRepairAssets - before30.UnderRepairAssets);
    }

    [Fact]
    public async Task Dashboard_OldestOpenTickets_AreOrderedAndExcludeResolvedAndClosed()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var endUser = await client.LoginAsync("utente@helpdesk.local", "Utente123!");
        var now = DateTimeOffset.UtcNow;

        var openTickets = Enumerable.Range(0, 6)
            .Select(index => Ticket.Create(
                $"DASH Oldest Open {index}",
                "Descrizione oldest",
                TicketPriority.Low,
                endUser.User.Id,
                now.AddDays(-1000 + index)))
            .ToList();

        var resolvedOldest = Ticket.Create(
            "DASH Resolved Oldest Excluded",
            "Descrizione oldest",
            TicketPriority.Low,
            endUser.User.Id,
            now.AddDays(-2000));
        resolvedOldest.ChangeStatus(TicketStatus.Resolved, now.AddDays(-1999), "Risolto.");

        var closedOldest = Ticket.Create(
            "DASH Closed Oldest Excluded",
            "Descrizione oldest",
            TicketPriority.Low,
            endUser.User.Id,
            now.AddDays(-1900));
        closedOldest.ChangeStatus(TicketStatus.Resolved, now.AddDays(-1899), "Risolto.");
        closedOldest.ChangeStatus(TicketStatus.Closed, now.AddDays(-1898));

        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            dbContext.Tickets.AddRange(openTickets);
            dbContext.Tickets.AddRange(resolvedOldest, closedOldest);
            await dbContext.SaveChangesAsync();
        }

        var summary = await GetSummaryAsync(client, admin.Token, string.Empty);

        Assert.Equal(5, summary.OldestOpenTickets.Count);
        Assert.Equal(
            Enumerable.Range(0, 5).Select(index => $"DASH Oldest Open {index}").ToList(),
            summary.OldestOpenTickets.Select(ticket => ticket.Title).ToList());
        Assert.DoesNotContain(
            summary.OldestOpenTickets,
            ticket => ticket.Title == "DASH Oldest Open 5");
        Assert.DoesNotContain(
            summary.OldestOpenTickets,
            ticket => ticket.Title == "DASH Resolved Oldest Excluded");
        Assert.DoesNotContain(
            summary.OldestOpenTickets,
            ticket => ticket.Title == "DASH Closed Oldest Excluded");
    }

    private static async Task<DailySummaryDto> GetSummaryAsync(
        HttpClient client,
        string token,
        string query)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/dashboard/summary{query}",
            null,
            token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<DailySummaryDto>();
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";
}
