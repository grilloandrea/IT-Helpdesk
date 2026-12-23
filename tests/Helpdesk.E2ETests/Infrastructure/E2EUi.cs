using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Helpdesk.E2ETests.Infrastructure;

internal static class E2EUi
{
    public static async Task LoginAsync(IPage page, E2EEnvironmentFixture fixture, E2EUser user)
    {
        await page.GotoAsync("/login");
        await SubmitLoginAsync(page, fixture, user, "/account");
    }

    public static async Task SubmitLoginAsync(
        IPage page,
        E2EEnvironmentFixture fixture,
        E2EUser user,
        string expectedPath)
    {
        await page.GetByLabel("Email", new() { Exact = true }).FillAsync(user.Email);
        await page.GetByLabel("Password", new() { Exact = true }).FillAsync(user.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Accedi", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(PathRegex(fixture, expectedPath));
    }

    public static async Task LogoutAsync(IPage page, E2EEnvironmentFixture fixture)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Esci", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(PathRegex(fixture, "/"));
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Accedi", Exact = true }).First).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Esci", Exact = true })).ToHaveCountAsync(0);
    }

    public static Regex PathRegex(E2EEnvironmentFixture fixture, string path)
    {
        var escaped = Regex.Escape(fixture.WebUrl(path));
        return new Regex($"{escaped}$");
    }

    public static Regex PathWithQueryRegex(E2EEnvironmentFixture fixture, string path)
    {
        var escaped = Regex.Escape(fixture.WebUrl(path));
        return new Regex($"{escaped}(\\?.*)?$");
    }
}
