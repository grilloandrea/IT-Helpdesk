using Helpdesk.Web.Layout;
using Helpdesk.Web.Models;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Layout;

public sealed class NavMenuTests : WebTestContext
{
    [Fact]
    public void NavMenu_Anonymous_ShowsOnlyHomeAndLogin()
    {
        UseTestAuthorization();

        var cut = Render<NavMenu>();

        var links = cut.FindAll("a").Select(link => link.GetAttribute("href")).ToArray();
        Assert.Contains("/", links);
        Assert.Contains("/login", links);
        Assert.DoesNotContain("/account", links);
        Assert.DoesNotContain("/tickets", links);
        Assert.DoesNotContain("/assets", links);
        Assert.DoesNotContain("/dashboard", links);
        Assert.DoesNotContain("/audit", links);
        Assert.DoesNotContain("/users", links);
    }

    [Fact]
    public void NavMenu_EndUser_ShowsOperationalAreaWithoutDashboardAndAudit()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);

        var cut = Render<NavMenu>();

        var links = cut.FindAll("a").Select(link => link.GetAttribute("href")).ToArray();
        Assert.Contains("/account", links);
        Assert.Contains("/tickets", links);
        Assert.Contains("/assets", links);
        Assert.DoesNotContain("/dashboard", links);
        Assert.DoesNotContain("/audit", links);
        Assert.DoesNotContain("/users", links);
    }

    [Fact]
    public void NavMenu_Technician_ShowsDashboardButNotAudit()
    {
        UseTestAuthorization("Tina Tecnico", AppRoles.Technician);

        var cut = Render<NavMenu>();

        var links = cut.FindAll("a").Select(link => link.GetAttribute("href")).ToArray();
        Assert.Contains("/dashboard", links);
        Assert.DoesNotContain("/audit", links);
        Assert.DoesNotContain("/users", links);
    }

    [Fact]
    public void NavMenu_Admin_ShowsDashboardAndAudit()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);

        var cut = Render<NavMenu>();

        var links = cut.FindAll("a").Select(link => link.GetAttribute("href")).ToArray();
        Assert.Contains("/dashboard", links);
        Assert.Contains("/audit", links);
        Assert.Contains("/users", links);
    }
}
