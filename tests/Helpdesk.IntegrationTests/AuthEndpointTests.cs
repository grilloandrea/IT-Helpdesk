using System.Net;
using Helpdesk.Application.Auth.Commands.RegisterUser;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Domain.Constants;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));
        Assert.True(auth.RefreshTokenExpiresAtUtc > DateTimeOffset.UtcNow);
        Assert.Contains(Roles.Admin, auth.User.Roles);
        Assert.Equal("admin@helpdesk.local", auth.User.Email);
    }

    [Fact]
    public async Task Refresh_WithValidToken_RotatesAndRejectsReuse()
    {
        using var client = host.Factory.CreateClient();
        var auth = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        var refreshResponse = await client.RefreshTokenAsync(auth.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var refreshed = await refreshResponse.ReadAsync<AuthResponseDto>();
        Assert.NotEqual(auth.RefreshToken, refreshed.RefreshToken);

        var profileResponse = await client.SendJsonAsync(HttpMethod.Get, "/api/auth/me", null, refreshed.Token);
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);

        var reuseResponse = await client.RefreshTokenAsync(auth.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);

        var newTokenResponse = await client.RefreshTokenAsync(refreshed.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, newTokenResponse.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesOnlyCurrentDevice()
    {
        using var client = host.Factory.CreateClient();
        var firstDevice = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var secondDevice = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        var logoutResponse = await client.LogoutAsync(firstDevice.RefreshToken);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        var firstRefresh = await client.RefreshTokenAsync(firstDevice.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, firstRefresh.StatusCode);

        var secondRefresh = await client.RefreshTokenAsync(secondDevice.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, secondRefresh.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithUnknownToken_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.RefreshTokenAsync(Guid.NewGuid().ToString("N"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithEmptyToken_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.RefreshTokenAsync(string.Empty);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_StoresOnlyHashAndRejectsExpiredToken()
    {
        using var client = host.Factory.CreateClient();
        var auth = await client.RegisterAsync(NewEmail(), NewUserPassword);

        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var storedToken = Assert.Single(await dbContext.RefreshTokens
                .Where(token => token.UserId == auth.User.Id)
                .ToListAsync());

            Assert.NotEqual(auth.RefreshToken, storedToken.TokenHash);
            Assert.Equal(64, storedToken.TokenHash.Length);

            await dbContext.RefreshTokens
                .Where(token => token.UserId == auth.User.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(token => token.ExpiresAtUtc, DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        var response = await client.RefreshTokenAsync(auth.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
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
