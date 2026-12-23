using System.Text.RegularExpressions;
using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests;

[Collection(E2EEnvironmentCollection.Name)]
public sealed class EndUserWorkflowTests(E2EEnvironmentFixture fixture)
{
    [Fact]
    public async Task EndUser_CreatesTicketCommentsAndManagesAttachment_WithoutManagerialActions()
    {
        var title = fixture.NewToken("Ticket utente");
        var description = fixture.NewToken("Descrizione ticket");
        var comment = fixture.NewToken("Commento utente");
        var fileName = fixture.NewToken("allegato").ToLowerInvariant() + ".txt";
        var fileContent = fixture.NewToken("Contenuto allegato");
        var filePath = await fixture.CreateAttachmentFileAsync(fileName, fileContent);
        var downloadPath = fixture.GetDownloadPath("download-" + fileName);

        await fixture.RunScenarioAsync(async page =>
        {
            await E2EUi.LoginAsync(page, fixture, fixture.EndUser);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = fixture.EndUser.FullName, Level = 1 }))
                .ToBeVisibleAsync();

            await page.GotoAsync("/tickets/new");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Nuovo ticket", Level = 1 }))
                .ToBeVisibleAsync();
            await page.GetByLabel("Titolo", new() { Exact = true }).FillAsync(title);
            await page.GetByLabel("Descrizione", new() { Exact = true }).FillAsync(description);
            await page.GetByLabel("Priorità", new() { Exact = true })
                .SelectOptionAsync(new SelectOptionValue { Label = "Alta" });
            await page.GetByRole(AriaRole.Button, new() { Name = "Crea ticket", Exact = true }).ClickAsync();

            await Expect(page).ToHaveURLAsync(new Regex(
                $"{Regex.Escape(fixture.WebUrl("/tickets/"))}[0-9a-f-]{{36}}$"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
                .ToBeVisibleAsync();

            var detailBadges = page.Locator(".detail-badges .badge");
            await Expect(detailBadges.Filter(new() { HasTextString = "Nuovo" })).ToBeVisibleAsync();
            await Expect(detailBadges.Filter(new() { HasTextString = "Alta" })).ToBeVisibleAsync();

            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Assegnazione", Level = 2 }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Cambia stato", Level = 2 }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Assegna", Exact = true }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Aggiorna stato", Exact = true }))
                .ToHaveCountAsync(0);

            await page.GetByLabel("Nuovo commento", new() { Exact = true }).FillAsync(comment);
            await page.GetByRole(AriaRole.Button, new() { Name = "Aggiungi commento", Exact = true }).ClickAsync();
            await Expect(page.GetByText("Commento aggiunto.", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByText(comment, new() { Exact = true })).ToBeVisibleAsync();

            await page.GetByLabel("Carica un allegato", new() { Exact = true }).SetInputFilesAsync(filePath);
            await Expect(page.GetByText($"Allegato \"{fileName}\" caricato.", new() { Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.GetByText(fileName, new() { Exact = true })).ToBeVisibleAsync();

            var download = await page.RunAndWaitForDownloadAsync(async () =>
                await page.GetByRole(AriaRole.Button, new() { Name = "Scarica", Exact = true }).ClickAsync());
            Assert.Equal(fileName, download.SuggestedFilename);
            await download.SaveAsAsync(downloadPath);
            Assert.Equal(fileContent, await File.ReadAllTextAsync(downloadPath));
        });
    }

    [Fact]
    public async Task EndUser_CannotSeeOtherUsersTicketOrManagerialRoutes()
    {
        var otherTitle = fixture.NewToken("Ticket altrui");
        var otherTicketId = await fixture.CreateTicketAsync(
            fixture.OtherEndUser,
            otherTitle,
            fixture.NewToken("Descrizione altrui"));

        await fixture.RunScenarioAsync(async page =>
        {
            await E2EUi.LoginAsync(page, fixture, fixture.EndUser);

            await page.GotoAsync("/tickets");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Ticket", Level = 1 }))
                .ToBeVisibleAsync();
            await page.GetByLabel("Ricerca", new() { Exact = true }).FillAsync(otherTitle);
            await page.GetByRole(AriaRole.Button, new() { Name = "Cerca", Exact = true }).ClickAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Nessun ticket", Level = 2 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = otherTitle, Exact = true }))
                .ToHaveCountAsync(0);

            await page.GotoAsync($"/tickets/{otherTicketId}");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Ticket non disponibile", Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = otherTitle, Level = 1 }))
                .ToHaveCountAsync(0);

            await page.GotoAsync("/dashboard");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accesso negato", Level = 1 }))
                .ToBeVisibleAsync();
            await page.GotoAsync("/audit");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accesso negato", Level = 1 }))
                .ToBeVisibleAsync();
            await page.GotoAsync("/assets/new");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accesso negato", Level = 1 }))
                .ToBeVisibleAsync();

            await page.GotoAsync("/assets");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Asset", Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Nuovo asset", Exact = true }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Dashboard", Exact = true }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Audit", Exact = true }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Utenti", Exact = true }))
                .ToHaveCountAsync(0);
            await page.GotoAsync("/users");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accesso negato", Level = 1 }))
                .ToBeVisibleAsync();
        });
    }
}
