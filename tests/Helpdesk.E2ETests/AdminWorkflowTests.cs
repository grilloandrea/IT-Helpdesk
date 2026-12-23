using System.Text.RegularExpressions;
using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests;

[Collection(E2EEnvironmentCollection.Name)]
public sealed class AdminWorkflowTests(E2EEnvironmentFixture fixture)
{
    [Fact]
    public async Task Admin_CreatesAsset_FiltersAndPaginatesAudit_AndSeesReservedControls()
    {
        var assetTag = fixture.NewToken("E2E-A").ToUpperInvariant();
        var assetName = fixture.NewToken("Asset admin");
        var serialNumber = fixture.NewToken("SN-A").ToUpperInvariant();

        var ticketIds = new List<Guid>();
        for (var index = 0; index < 12; index++)
        {
            ticketIds.Add(await fixture.CreateTicketAsync(
                fixture.EndUser,
                fixture.NewToken($"Audit ticket {index}"),
                fixture.NewToken("Descrizione audit")));
        }

        var filterTicketId = ticketIds[0];

        await fixture.RunScenarioAsync(async page =>
        {
            await E2EUi.LoginAsync(page, fixture, fixture.Admin);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = fixture.Admin.FullName, Level = 1 }))
                .ToBeVisibleAsync();

            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Dashboard", Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Audit", Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Utenti", Exact = true }))
                .ToBeVisibleAsync();

            await page.GotoAsync("/assets");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Asset", Level = 1 }))
                .ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Nuovo asset", Exact = true }).ClickAsync();
            await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, "/assets/new"));
            await page.GetByLabel("Asset tag", new() { Exact = true }).FillAsync(assetTag);
            await page.GetByLabel("Nome", new() { Exact = true }).FillAsync(assetName);
            await page.GetByLabel("Categoria", new() { Exact = true })
                .SelectOptionAsync(new SelectOptionValue { Label = "Monitor" });
            await page.GetByLabel("Produttore", new() { Exact = true }).FillAsync("E2E");
            await page.GetByLabel("Modello", new() { Exact = true }).FillAsync("Admin Model");
            await page.GetByLabel("Numero di serie", new() { Exact = true }).FillAsync(serialNumber);
            await page.GetByRole(AriaRole.Button, new() { Name = "Crea asset", Exact = true }).ClickAsync();

            await Expect(page).ToHaveURLAsync(new Regex(
                $"{Regex.Escape(fixture.WebUrl("/assets/"))}[0-9a-f-]{{36}}$"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = assetName, Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByText(assetTag, new() { Exact = true }).First).ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Assegnazione", Level = 2 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Cambia stato", Level = 2 }))
                .ToBeVisibleAsync();

            await page.GetByRole(AriaRole.Link, new() { Name = "Audit", Exact = true }).ClickAsync();
            await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, "/audit"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Audit trail", Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByLabel("Eventi per pagina", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByLabel("Attore", new() { Exact = true })
                    .Locator($"option:has-text('{fixture.EndUser.Email}')"))
                .ToHaveCountAsync(1);

            await page.GetByLabel("Eventi per pagina", new() { Exact = true }).SelectOptionAsync("10");
            var paginationStatus = page.Locator(".pagination [role='status']");
            await Expect(paginationStatus).ToContainTextAsync("Pagina 1 di");
            await Expect(page.Locator(".audit-table tbody tr")).ToHaveCountAsync(10);
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Successiva", Exact = true }))
                .ToBeEnabledAsync();

            await page.RunAndWaitForResponseAsync(
                async () => await page.GetByRole(AriaRole.Button, new() { Name = "Successiva", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/audit", StringComparison.Ordinal) && response.Status == 200);
            await Expect(paginationStatus).ToContainTextAsync("Pagina 2 di");

            await page.RunAndWaitForResponseAsync(
                async () => await page.GetByRole(AriaRole.Button, new() { Name = "Precedente", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/audit", StringComparison.Ordinal) && response.Status == 200);
            await Expect(paginationStatus).ToContainTextAsync("Pagina 1 di");

            await page.GetByLabel("Azione", new() { Exact = true })
                .SelectOptionAsync(new SelectOptionValue { Label = "Ticket creato" });
            await page.RunAndWaitForResponseAsync(
                async () => await page.GetByRole(AriaRole.Button, new() { Name = "Cerca", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/audit", StringComparison.Ordinal) && response.Status == 200);
            await Expect(page.Locator(".audit-table tbody tr")).ToHaveCountAsync(10);
            var actionCells = await page.Locator(".audit-table tbody tr td:nth-child(2)").AllTextContentsAsync();
            Assert.NotEmpty(actionCells);
            Assert.All(actionCells, cell => Assert.Equal("Ticket creato", cell.Trim()));

            await page.GetByLabel("ID risorsa", new() { Exact = true }).FillAsync(filterTicketId.ToString());
            await page.RunAndWaitForResponseAsync(
                async () => await page.GetByRole(AriaRole.Button, new() { Name = "Cerca", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/audit", StringComparison.Ordinal) && response.Status == 200);
            await Expect(page.Locator(".audit-table tbody tr")).ToHaveCountAsync(1);
            await Expect(page.Locator(".audit-table tbody tr").First)
                .ToContainTextAsync(filterTicketId.ToString("N")[..8]);
            await Expect(paginationStatus).ToContainTextAsync("1 evento");

            await page.RunAndWaitForResponseAsync(
                async () => await page.GetByRole(AriaRole.Button, new() { Name = "Azzera filtri", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/audit", StringComparison.Ordinal) && response.Status == 200);
            await Expect(page.GetByLabel("ID risorsa", new() { Exact = true })).ToHaveValueAsync(string.Empty);
            await Expect(page.GetByLabel("Azione", new() { Exact = true })).ToHaveValueAsync(string.Empty);
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Elimina", Exact = true }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Modifica", Exact = true }))
                .ToHaveCountAsync(0);
        });
    }
}
