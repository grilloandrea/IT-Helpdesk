using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests;

[Collection(E2EEnvironmentCollection.Name)]
public sealed class MobileViewportTests(E2EEnvironmentFixture fixture)
{
    [Fact]
    public async Task MobileViewport_OpensMenuAndNavigatesToTickets()
    {
        await fixture.RunScenarioAsync(
            async page =>
            {
                await E2EUi.LoginAsync(page, fixture, fixture.EndUser);

                var menuToggle = page.GetByRole(AriaRole.Button, new() { Name = "Apri o chiudi il menu" });
                await Expect(menuToggle).ToBeVisibleAsync();

                var ticketsLink = page.GetByRole(AriaRole.Link, new() { Name = "Ticket", Exact = true });
                await Expect(ticketsLink).ToBeHiddenAsync();

                await menuToggle.ClickAsync();
                await Expect(ticketsLink).ToBeVisibleAsync();
                await ticketsLink.ClickAsync();

                await Expect(page).ToHaveURLAsync(E2EUi.PathRegex(fixture, "/tickets"));
                await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Ticket", Level = 1 }))
                    .ToBeVisibleAsync();
                await Expect(ticketsLink).ToBeHiddenAsync();

                var hasHorizontalOverflow = await page.EvaluateAsync<bool>(
                    "() => document.documentElement.scrollWidth > window.innerWidth + 1");
                Assert.False(hasHorizontalOverflow, "La pagina mobile non deve avere overflow orizzontale.");
            },
            options =>
            {
                options.ViewportSize = new ViewportSize { Width = 390, Height = 844 };
                options.IsMobile = true;
            });
    }
}
