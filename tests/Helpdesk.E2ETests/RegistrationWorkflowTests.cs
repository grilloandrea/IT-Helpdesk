using System.Text.RegularExpressions;
using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests;

[Collection(E2EEnvironmentCollection.Name)]
public sealed class RegistrationWorkflowTests(E2EEnvironmentFixture fixture)
{
    [Fact]
    public async Task Visitor_RegistersCreatesTicketLogsOutAndLogsBackIn()
    {
        var email = $"e2e-register-{fixture.RunId}@example.com";
        const string password = "Registrato123!";
        var firstName = "Nuovo";
        var lastName = $"Utente {fixture.RunId}";
        var department = "Amministrazione";
        var title = fixture.NewToken("Ticket da registrazione");
        var description = fixture.NewToken("Descrizione da registrazione");
        var fullName = $"{firstName} {lastName}";

        await fixture.RunScenarioAsync(async page =>
        {
            await page.GotoAsync("/login");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Bentornato", Level = 1 }))
                .ToBeVisibleAsync();

            await page.GetByRole(AriaRole.Link, new() { Name = "Registrati", Exact = true }).ClickAsync();
            await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, "/register"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Registrati", Level = 1 }))
                .ToBeVisibleAsync();

            await page.GetByLabel("Email", new() { Exact = true }).FillAsync(email);
            await page.GetByLabel("Password", new() { Exact = true }).FillAsync(password);
            await page.GetByLabel("Nome", new() { Exact = true }).FillAsync(firstName);
            await page.GetByLabel("Cognome", new() { Exact = true }).FillAsync(lastName);
            await page.GetByLabel("Reparto", new() { Exact = true }).FillAsync(department);
            await page.GetByRole(AriaRole.Button, new() { Name = "Registrati", Exact = true }).ClickAsync();

            await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, "/account"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = fullName, Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByText(email, new() { Exact = false }).First).ToBeVisibleAsync();
            await Expect(page.GetByText("UtenteBase", new() { Exact = true })).ToBeVisibleAsync();
            var storedSession = await page.EvaluateAsync<string?>(
                "() => sessionStorage.getItem('helpdesk.session')");
            Assert.False(string.IsNullOrWhiteSpace(storedSession));

            await page.GotoAsync("/tickets/new");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Nuovo ticket", Level = 1 }))
                .ToBeVisibleAsync();
            await page.GetByLabel("Titolo", new() { Exact = true }).FillAsync(title);
            await page.GetByLabel("Descrizione", new() { Exact = true }).FillAsync(description);
            await page.GetByRole(AriaRole.Button, new() { Name = "Crea ticket", Exact = true }).ClickAsync();

            await Expect(page).ToHaveURLAsync(new Regex(
                $"{Regex.Escape(fixture.WebUrl("/tickets/"))}[0-9a-f-]{{36}}$"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
                .ToBeVisibleAsync();

            await E2EUi.LogoutAsync(page, fixture);

            var registeredUser = new E2EUser(
                Guid.Empty,
                email,
                password,
                firstName,
                lastName,
                department,
                string.Empty);
            await E2EUi.LoginAsync(page, fixture, registeredUser);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = fullName, Level = 1 }))
                .ToBeVisibleAsync();

            await page.GotoAsync("/tickets");
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = title, Exact = true }))
                .ToBeVisibleAsync();
        });
    }
}
