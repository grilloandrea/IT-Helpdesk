using System.Text.RegularExpressions;
using Helpdesk.E2ETests.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests;

[Collection(E2EEnvironmentCollection.Name)]
public sealed class AnonymousWorkflowTests(E2EEnvironmentFixture fixture)
{
    [Fact]
    public async Task Anonymous_DeepLink_RedirectsToLoginAndReturnsToRequestedPage()
    {
        await fixture.RunScenarioAsync(async page =>
        {
            await page.GotoAsync("/tickets");

            await Expect(page).ToHaveURLAsync(new Regex(
                $"{Regex.Escape(fixture.WebUrl("/login"))}\\?returnUrl=%2Ftickets$",
                RegexOptions.IgnoreCase));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Bentornato", Level = 1 }))
                .ToBeVisibleAsync();

            await E2EUi.SubmitLoginAsync(page, fixture, fixture.Admin, "/tickets");

            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Ticket", Level = 1 }))
                .ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Nuovo ticket", Exact = true }))
                .ToBeVisibleAsync();
        });
    }
}
