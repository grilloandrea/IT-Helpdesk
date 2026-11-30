using System.Net;
using Helpdesk.Application.Auth.Commands.RegisterUser;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Domain.Constants;
using Helpdesk.IntegrationTests.Infrastructure;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class AuthEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsTokenAndRoles()
    {
        using var client = host.Factory.CreateClient();

        var auth = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.Contains(Roles.Admin, auth.User.Roles);
        Assert.Equal("admin@helpdesk.local", auth.User.Email);
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithToken_ReturnsCurrentProfile()
    {
        using var client = host.Factory.CreateClient();
        var auth = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");

        var response = await client.SendJsonAsync(HttpMethod.Get, "/api/auth/me", null, auth.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await response.ReadAsync<UserDto>();
        Assert.Equal(auth.User.Id, profile.Id);
        Assert.Equal("tecnico@helpdesk.local", profile.Email);
        Assert.Contains(Roles.Technician, profile.Roles);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/login",
            new { email = "admin@helpdesk.local", password = "PasswordSbagliata123!" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_Anonymous_CreatesEndUser()
    {
        using var client = host.Factory.CreateClient();
        var email = NewEmail();

        var auth = await client.RegisterAsync(email, NewUserPassword);

        Assert.Equal(email, auth.User.Email);
        Assert.Single(auth.User.Roles);
        Assert.Contains(Roles.EndUser, auth.User.Roles);
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
    }

    [Fact]
    public async Task Register_WithElevatedRoleWithoutAdmin_ReturnsForbidden()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                NewEmail(),
                NewUserPassword,
                "Test",
                "Admin",
                "QA",
                Roles.Admin));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithInvalidEmail_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                "non-una-email",
                NewUserPassword,
                "Test",
                "Utente",
                "QA"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";
}
