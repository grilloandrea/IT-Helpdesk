using System.Net;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Domain.Constants;
using Helpdesk.IntegrationTests.Infrastructure;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class UsersEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task Users_TechnicianSeesOnlyTechnicians_EvenWithExplicitRoleFilter()
    {
        using var client = host.Factory.CreateClient();
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");

        var visibleUsers = await GetUsersAsync(client, "/api/users", technician.Token);
        Assert.NotEmpty(visibleUsers);
        Assert.All(visibleUsers, user => Assert.Contains(Roles.Technician, user.Roles));

        var admins = await GetUsersAsync(client, "/api/users?role=Admin", technician.Token);
        Assert.Empty(admins);

        var endUsers = await GetUsersAsync(client, "/api/users?role=UtenteBase", technician.Token);
        Assert.Empty(endUsers);
    }

    [Fact]
    public async Task Users_AdminCanFilterByRole()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        var admins = await GetUsersAsync(client, "/api/users?role=Admin", admin.Token);

        Assert.NotEmpty(admins);
        Assert.All(admins, user => Assert.Contains(Roles.Admin, user.Roles));

        var endUsers = await GetUsersAsync(client, "/api/users?role=UtenteBase", admin.Token);

        Assert.NotEmpty(endUsers);
        Assert.All(endUsers, user => Assert.Contains(Roles.EndUser, user.Roles));
    }

    [Fact]
    public async Task Users_EndUser_ReturnsForbidden()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var response = await client.SendJsonAsync(HttpMethod.Get, "/api/users", null, endUser.Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Users_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<IReadOnlyList<UserDto>> GetUsersAsync(
        HttpClient client,
        string path,
        string token)
    {
        var response = await client.SendJsonAsync(HttpMethod.Get, path, null, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.ReadAsync<List<UserDto>>();
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";
}
