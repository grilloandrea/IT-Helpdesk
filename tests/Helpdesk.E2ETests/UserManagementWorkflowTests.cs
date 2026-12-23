using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests;

[Collection(E2EEnvironmentCollection.Name)]
public sealed class UserManagementWorkflowTests(E2EEnvironmentFixture fixture)
{
    [Fact]
    public async Task Admin_CreatesTechnician_AndNewAccountCanLogin()
    {
        var email = $"e2e-created-tech-{fixture.RunId}@example.com";
        const string password = "Creato123!";
        var firstName = "Chiara";
        var lastName = $"Creata {fixture.RunId}";
        var department = "IT Support";
        var fullName = $"{firstName} {lastName}";

        await fixture.RunScenarioAsync(async page =>
        {
            await E2EUi.LoginAsync(page, fixture, fixture.Admin);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = fixture.Admin.FullName, Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Utenti", Exact = true }))
                .ToBeVisibleAsync();

            await page.GetByRole(AriaRole.Link, new() { Name = "Utenti", Exact = true }).ClickAsync();
            await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, "/users"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Utenti", Level = 1 }))
                .ToBeVisibleAsync();

            await page.GetByLabel("Email", new() { Exact = true }).FillAsync(email);
            await page.GetByLabel("Password", new() { Exact = true }).FillAsync(password);
            await page.GetByLabel("Nome", new() { Exact = true }).FillAsync(firstName);
            await page.GetByLabel("Cognome", new() { Exact = true }).FillAsync(lastName);
            await page.GetByLabel("Reparto", new() { Exact = true }).FillAsync(department);
            await page.GetByLabel("Ruolo", new() { Exact = true })
                .SelectOptionAsync(new SelectOptionValue { Label = "Tecnico" });
            await page.GetByRole(AriaRole.Button, new() { Name = "Crea utente", Exact = true }).ClickAsync();

            await Expect(page.GetByText($"Utente {email} creato con ruolo Tecnico.", new() { Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.Locator(".users-table tbody tr").Filter(new() { HasTextString = email }))
                .ToContainTextAsync("Tecnico");
            await Expect(page.GetByLabel("Password", new() { Exact = true }))
                .ToHaveValueAsync(string.Empty);

            await E2EUi.LogoutAsync(page, fixture);

            var createdTechnician = new E2EUser(
                Guid.Empty,
                email,
                password,
                firstName,
                lastName,
                department,
                string.Empty);
            await E2EUi.LoginAsync(page, fixture, createdTechnician);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = fullName, Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByText("Tecnico", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Dashboard", Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Utenti", Exact = true }))
                .ToHaveCountAsync(0);

            await page.GotoAsync("/users");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accesso negato", Level = 1 }))
                .ToBeVisibleAsync();

            await page.GotoAsync("/dashboard");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Dashboard", Level = 1 }))
                .ToBeVisibleAsync();
        });
    }
}
