using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests;

[Collection(E2EEnvironmentCollection.Name)]
public sealed class TechnicianWorkflowTests(E2EEnvironmentFixture fixture)
{
    [Fact]
    public async Task Technician_AssignsAndResolvesTicket_UsesDashboard_AndAssignsAssetToEndUser()
    {
        var ticketTitle = fixture.NewToken("Ticket tecnico");
        var ticketDescription = fixture.NewToken("Descrizione tecnico");
        var resolutionNotes = fixture.NewToken("Risoluzione tecnico");
        var ticketId = await fixture.CreateTicketAsync(fixture.EndUser, ticketTitle, ticketDescription);

        var assetTag = fixture.NewToken("E2E-T").ToUpperInvariant();
        var assetName = fixture.NewToken("Asset tecnico");
        var serialNumber = fixture.NewToken("SN-T").ToUpperInvariant();
        var assetId = await fixture.CreateAssetAsync(
            assetTag,
            assetName,
            category: 0,
            manufacturer: "E2E",
            model: "Model T",
            serialNumber: serialNumber);

        await fixture.RunScenarioAsync(async page =>
        {
            await E2EUi.LoginAsync(page, fixture, fixture.Technician);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = fixture.Technician.FullName, Level = 1 }))
                .ToBeVisibleAsync();

            await page.GotoAsync("/tickets");
            await page.GetByLabel("Ricerca", new() { Exact = true }).FillAsync(ticketTitle);
            await page.GetByRole(AriaRole.Button, new() { Name = "Cerca", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = ticketTitle, Exact = true }).ClickAsync();
            await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, $"/tickets/{ticketId}"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = ticketTitle, Level = 1 }))
                .ToBeVisibleAsync();

            await page.GetByLabel("Tecnico", new() { Exact = true })
                .SelectOptionAsync(new SelectOptionValue { Label = fixture.Technician.FullName });
            await page.GetByRole(AriaRole.Button, new() { Name = "Assegna", Exact = true }).ClickAsync();
            await Expect(page.GetByText($"Ticket assegnato a {fixture.Technician.FullName}.", new() { Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.Locator(".detail-badges .badge").Filter(new() { HasTextString = "In lavorazione" }))
                .ToBeVisibleAsync();

            await page.GetByLabel("Nuovo stato", new() { Exact = true })
                .SelectOptionAsync(new SelectOptionValue { Label = "Risolto" });
            await page.GetByLabel("Note di risoluzione").FillAsync(resolutionNotes);
            await page.GetByRole(AriaRole.Button, new() { Name = "Aggiorna stato", Exact = true }).ClickAsync();
            await Expect(page.GetByText("Stato aggiornato: Risolto.", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.Locator(".detail-badges .badge").Filter(new() { HasTextString = "Risolto" }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Note di risoluzione", Level = 2 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByText(resolutionNotes, new() { Exact = true })).ToBeVisibleAsync();

            await page.GetByRole(AriaRole.Link, new() { Name = "Dashboard", Exact = true }).ClickAsync();
            await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, "/dashboard"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Dashboard", Level = 1 }))
                .ToBeVisibleAsync();
            foreach (var label in new[]
                     {
                         "Ticket aperti",
                         "Non assegnati",
                         "Risolti nelle 24 ore",
                         "Inattivi",
                         "Assegnati",
                         "Disponibili",
                         "In riparazione"
                     })
            {
                await Expect(page.GetByText(label, new() { Exact = true })).ToBeVisibleAsync();
            }

            await page.RunAndWaitForResponseAsync(
                async () => await page.GetByRole(AriaRole.Button, new() { Name = "Aggiorna", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/dashboard/summary", StringComparison.Ordinal)
                            && response.Status == 200);
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Aggiorna", Exact = true }))
                .ToBeEnabledAsync();

            await page.GotoAsync("/assets");
            await page.GetByLabel("Ricerca", new() { Exact = true }).FillAsync(assetTag);
            await page.GetByRole(AriaRole.Button, new() { Name = "Cerca", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = assetName, Exact = true }).ClickAsync();
            await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, $"/assets/{assetId}"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = assetName, Level = 1 }))
                .ToBeVisibleAsync();

            await page.GetByLabel("Dipendente", new() { Exact = true }).SelectOptionAsync(
                new SelectOptionValue { Label = $"{fixture.EndUser.FullName} — {fixture.EndUser.Email}" });
            await page.GetByRole(AriaRole.Button, new() { Name = "Assegna", Exact = true }).ClickAsync();
            await Expect(page.GetByText($"Asset assegnato a {fixture.EndUser.FullName}.", new() { Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.Locator(".current-assignee")).ToContainTextAsync(fixture.EndUser.FullName);
            await Expect(page.Locator(".detail-badges .badge").Filter(new() { HasTextString = "Assegnato" }))
                .ToBeVisibleAsync();

            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Audit", Exact = true }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Utenti", Exact = true }))
                .ToHaveCountAsync(0);
            await page.GotoAsync("/audit");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accesso negato", Level = 1 }))
                .ToBeVisibleAsync();
            await page.GotoAsync("/users");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accesso negato", Level = 1 }))
                .ToBeVisibleAsync();
            await page.GotoAsync("/assets/new");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accesso negato", Level = 1 }))
                .ToBeVisibleAsync();
        });
    }
}
