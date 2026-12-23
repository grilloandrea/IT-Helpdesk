using System.Text.RegularExpressions;
using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests;

[Collection(E2EEnvironmentCollection.Name)]
public sealed class SessionAndErrorStateTests(E2EEnvironmentFixture fixture)
{
    [Fact]
    public async Task Logout_ClearsSessionAndBlocksProtectedRoutes()
    {
        await fixture.RunScenarioAsync(async page =>
        {
            await E2EUi.LoginAsync(page, fixture, fixture.EndUser);
            await page.GotoAsync("/tickets");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Ticket", Level = 1 }))
                .ToBeVisibleAsync();

            await E2EUi.LogoutAsync(page, fixture);

            var storedSession = await page.EvaluateAsync<string?>("() => sessionStorage.getItem('helpdesk.session')");
            Assert.True(storedSession is null, "La sessione locale non è stata cancellata dopo il logout.");

            await page.GotoAsync("/tickets");
            await Expect(page).ToHaveURLAsync(new Regex(
                $"{Regex.Escape(fixture.WebUrl("/login"))}\\?returnUrl=%2Ftickets$",
                RegexOptions.IgnoreCase));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Bentornato", Level = 1 }))
                .ToBeVisibleAsync();

            await page.GotoAsync("/account");
            await Expect(page).ToHaveURLAsync(new Regex(
                $"{Regex.Escape(fixture.WebUrl("/login"))}\\?returnUrl=%2Faccount$",
                RegexOptions.IgnoreCase));

            await page.GotoAsync("/audit");
            await Expect(page).ToHaveURLAsync(new Regex(
                $"{Regex.Escape(fixture.WebUrl("/login"))}\\?returnUrl=%2Faudit$",
                RegexOptions.IgnoreCase));
        });
    }

    [Fact]
    public async Task TicketsApiProblem_ShowsErrorAndRecoversOnRetry()
    {
        await fixture.RunScenarioAsync(async page =>
        {
            await E2EUi.LoginAsync(page, fixture, fixture.EndUser);

            var fail = true;
            await page.RouteAsync("**/api/tickets*", async route =>
            {
                if (route.Request.Method == "OPTIONS")
                {
                    await route.ContinueAsync();
                    return;
                }

                if (fail)
                {
                    await route.FulfillAsync(new RouteFulfillOptions
                    {
                        Status = 500,
                        ContentType = "application/json",
                        Headers = new Dictionary<string, string>
                        {
                            ["Access-Control-Allow-Origin"] = fixture.WebBaseUrl
                        },
                        Body = """{"title":"Errore temporaneo","detail":"Servizio temporaneamente non disponibile.","status":500}"""
                    });
                    return;
                }

                await route.ContinueAsync();
            });

            await page.GotoAsync("/tickets");
            await Expect(page.GetByText("Servizio temporaneamente non disponibile.", new() { Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Riprova", Exact = true }))
                .ToBeVisibleAsync();

            fail = false;
            await page.RunAndWaitForResponseAsync(
                async () => await page.GetByRole(AriaRole.Button, new() { Name = "Riprova", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/tickets", StringComparison.Ordinal) && response.Status == 200);
            await Expect(page.GetByText("Servizio temporaneamente non disponibile.", new() { Exact = true }))
                .ToHaveCountAsync(0);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Ticket", Level = 1 }))
                .ToBeVisibleAsync();
        });
    }

    [Fact]
    public async Task DashboardNetworkError_ShowsErrorAndRecoversOnRetry()
    {
        await fixture.RunScenarioAsync(async page =>
        {
            await E2EUi.LoginAsync(page, fixture, fixture.Technician);

            var fail = true;
            await page.RouteAsync("**/api/dashboard/summary*", async route =>
            {
                if (fail)
                {
                    await route.AbortAsync();
                    return;
                }

                await route.ContinueAsync();
            });

            await page.GotoAsync("/dashboard");
            await Expect(page.GetByText(
                    "Impossibile contattare l'API. Verifica che sia avviata e riprova.",
                    new() { Exact = true }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Riprova", Exact = true }))
                .ToBeVisibleAsync();

            fail = false;
            await page.RunAndWaitForResponseAsync(
                async () => await page.GetByRole(AriaRole.Button, new() { Name = "Riprova", Exact = true }).ClickAsync(),
                response => response.Url.Contains("/api/dashboard/summary", StringComparison.Ordinal)
                            && response.Status == 200);
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Dashboard", Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByText("Ticket aperti", new() { Exact = true })).ToBeVisibleAsync();
        });
    }
}
