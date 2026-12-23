using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Helpdesk.Application.Audit.Dtos;
using Helpdesk.Application.Auth.Commands.RegisterUser;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Security;
using Helpdesk.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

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

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.Technician)]
    public async Task Register_WithElevatedRoleWithoutAdmin_ReturnsForbidden(string role)
    {
        using var client = host.Factory.CreateClient();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                NewEmail(),
                NewUserPassword,
                "Test",
                "Elevato",
                "QA",
                role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_ReturnsBadRequestWithoutCreatingSession()
    {
        using var client = host.Factory.CreateClient();
        var email = NewEmail();
        var firstRegistration = await client.RegisterAsync(email, NewUserPassword);

        var duplicateResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                email.ToUpperInvariant(),
                NewUserPassword,
                "Duplicato",
                "Utente",
                "QA"));

        Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);
        Assert.Contains(
            "Esiste già un utente con questa email.",
            await duplicateResponse.Content.ReadAsStringAsync());

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await dbContext.Users.CountAsync(user => user.NormalizedEmail == email.ToUpperInvariant()));
        Assert.Equal(1, await dbContext.RefreshTokens.CountAsync(token => token.UserId == firstRegistration.User.Id));
    }

    [Fact]
    public async Task Register_ByAdmin_AllowsTechnicianAndAdminRoles()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technicianEmail = NewEmail();

        var technicianResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                technicianEmail,
                NewUserPassword,
                "Nuovo",
                "Tecnico",
                "IT",
                Roles.Technician),
            admin.Token);
        Assert.Equal(HttpStatusCode.OK, technicianResponse.StatusCode);
        var createdTechnician = await technicianResponse.ReadAsync<AuthResponseDto>();
        Assert.Contains(Roles.Technician, createdTechnician.User.Roles);

        var technicianLogin = await client.LoginAsync(technicianEmail, NewUserPassword);
        Assert.Contains(Roles.Technician, technicianLogin.User.Roles);

        var adminEmail = NewEmail();
        var adminResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                adminEmail,
                NewUserPassword,
                "Nuovo",
                "Admin",
                "IT",
                Roles.Admin),
            admin.Token);
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        var createdAdmin = await adminResponse.ReadAsync<AuthResponseDto>();
        Assert.Contains(Roles.Admin, createdAdmin.User.Roles);

        var auditResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            "/api/audit?pageSize=1",
            null,
            createdAdmin.Token);
        Assert.Equal(HttpStatusCode.OK, auditResponse.StatusCode);

        var forbiddenTechnicianEmail = NewEmail();
        var forbiddenTechnician = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                forbiddenTechnicianEmail,
                NewUserPassword,
                "Non",
                "Autorizzato",
                "QA",
                Roles.Technician),
            technicianLogin.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenTechnician.StatusCode);

        var forbiddenAdminEmail = NewEmail();
        var forbiddenAdmin = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                forbiddenAdminEmail,
                NewUserPassword,
                "Non",
                "Autorizzato",
                "QA",
                Roles.Admin),
            technicianLogin.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAdmin.StatusCode);

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await dbContext.Users.AnyAsync(user => user.NormalizedEmail == forbiddenTechnicianEmail.ToUpperInvariant()));
        Assert.False(await dbContext.Users.AnyAsync(user => user.NormalizedEmail == forbiddenAdminEmail.ToUpperInvariant()));
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("admin")]
    public async Task Register_WithUnknownRole_ReturnsBadRequest(string role)
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                NewEmail(),
                NewUserPassword,
                "Ruolo",
                "Sconosciuto",
                "QA",
                role),
            admin.Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Il ruolo deve essere uno tra", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Register_WithMaximumAllowedFieldLengths_ReturnsOk()
    {
        using var client = host.Factory.CreateClient();
        var email = NewEmail();
        const string password = "Abcdef1!";
        var firstAndLastName = new string('A', 100);
        var department = new string('D', 100);

        var auth = await client.RegisterAsync(email, password, firstAndLastName, firstAndLastName, department);

        Assert.Equal(firstAndLastName, auth.User.FirstName);
        Assert.Equal(firstAndLastName, auth.User.LastName);
        Assert.Equal(department, auth.User.Department);
    }

    [Fact]
    public async Task Register_WithFieldsOverMaximumLength_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();
        var overLimit = new string('A', 101);
        var commands = new[]
        {
            new RegisterUserCommand(NewEmail(), NewUserPassword, overLimit, "Utente", "QA"),
            new RegisterUserCommand(NewEmail(), NewUserPassword, "Nome", overLimit, "QA"),
            new RegisterUserCommand(NewEmail(), NewUserPassword, "Nome", "Utente", overLimit)
        };

        foreach (var command in commands)
        {
            var response = await client.SendJsonAsync(HttpMethod.Post, "/api/auth/register", command);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("Abc123!")]
    [InlineData("abcdefgh")]
    [InlineData("ABCDEFGH")]
    [InlineData("Abcdefgh")]
    public async Task Register_WithInvalidPassword_ReturnsBadRequest(string password)
    {
        using var client = host.Factory.CreateClient();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(
                NewEmail(),
                password,
                "Test",
                "Password",
                "QA"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithOversizedEmail_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();
        var email = new string('a', 250) + "@example.com";

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(email, NewUserPassword, "Test", "Email", "QA"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("errors", raw);
        Assert.Contains("256", raw);
    }

    [Fact]
    public async Task Login_WithOversizedEmail_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();
        var email = new string('a', 250) + "@example.com";

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/login",
            new { email, password = "Password123!" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("errors", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AuthenticatedEndpoint_WithExpiredOrInvalidToken_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();
        var settings = host.Factory.Services.GetRequiredService<IOptions<JwtSettings>>().Value;
        var expiredToken = CreateToken(
            settings.Key,
            DateTime.UtcNow.AddMinutes(-5),
            settings.Issuer,
            settings.Audience);
        var wrongKeyToken = CreateToken(
            new string('x', 64),
            DateTime.UtcNow.AddMinutes(30),
            settings.Issuer,
            settings.Audience);
        var wrongAudienceToken = CreateToken(
            settings.Key,
            DateTime.UtcNow.AddMinutes(30),
            settings.Issuer,
            "Helpdesk.OtherClient");
        var invalidTokens = new[]
        {
            expiredToken,
            wrongKeyToken,
            wrongAudienceToken,
            "not-a-valid-jwt"
        };

        foreach (var token in invalidTokens)
        {
            var response = await client.SendJsonAsync(HttpMethod.Get, "/api/auth/me", null, token);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Refresh_ConcurrentRequestsWithSameToken_AllowsOnlyOneRotation()
    {
        using var registrationClient = host.Factory.CreateClient();
        var registration = await registrationClient.RegisterAsync(NewEmail(), NewUserPassword);
        using var firstClient = host.Factory.CreateClient();
        using var secondClient = host.Factory.CreateClient();

        var responses = await Task.WhenAll(
            firstClient.RefreshTokenAsync(registration.RefreshToken),
            secondClient.RefreshTokenAsync(registration.RefreshToken));

        var success = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Unauthorized);
        var rotated = await success.ReadAsync<AuthResponseDto>();

        var profileResponse = await registrationClient.SendJsonAsync(
            HttpMethod.Get,
            "/api/auth/me",
            null,
            rotated.Token);
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var storedTokens = await dbContext.RefreshTokens
            .AsNoTracking()
            .Where(token => token.UserId == registration.User.Id)
            .ToListAsync();

        Assert.Equal(2, storedTokens.Count);
        Assert.Single(storedTokens, token => token.RevokedAtUtc is null);
        Assert.Single(
            storedTokens,
            token => token.RevokedAtUtc is not null && token.ReplacedByTokenHash is not null);

        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Logout_RepeatedAndUnknownToken_IsIdempotentAndAuditsOnlyFirstRevocation()
    {
        using var client = host.Factory.CreateClient();
        var user = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var firstLogout = await client.LogoutAsync(user.RefreshToken);
        var repeatedLogout = await client.LogoutAsync(user.RefreshToken);
        var unknownLogout = await client.LogoutAsync(Guid.NewGuid().ToString("N"));

        Assert.Equal(HttpStatusCode.NoContent, firstLogout.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, repeatedLogout.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unknownLogout.StatusCode);

        var refreshAfterLogout = await client.RefreshTokenAsync(user.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refreshAfterLogout.StatusCode);

        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var auditResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/audit?action=RefreshTokenRevoked&actorUserId={user.User.Id}&pageSize=100",
            null,
            admin.Token);
        Assert.Equal(HttpStatusCode.OK, auditResponse.StatusCode);

        var rawAudit = await auditResponse.Content.ReadAsStringAsync();
        var page = JsonSerializer.Deserialize<AuditEventPageDto>(
            rawAudit,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(page);

        var auditEvent = Assert.Single(page.Items);
        Assert.Equal(AuditAction.RefreshTokenRevoked, auditEvent.Action);
        Assert.Equal(user.User.Id, auditEvent.ActorUserId);
        Assert.Contains("logout", auditEvent.Metadata);
        Assert.DoesNotContain(user.RefreshToken, rawAudit);
    }

    [Fact]
    public async Task Register_PublicPayloadWithoutRole_CreatesEndUserAndAllowsLogin()
    {
        using var client = host.Factory.CreateClient();
        var email = NewEmail();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new
            {
                email,
                password = NewUserPassword,
                firstName = "Pubblico",
                lastName = "Utente",
                department = "Amministrazione"
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.ReadAsync<AuthResponseDto>();
        Assert.Equal(email, auth.User.Email);
        Assert.Equal("Pubblico", auth.User.FirstName);
        Assert.Equal("Utente", auth.User.LastName);
        Assert.Equal("Amministrazione", auth.User.Department);
        Assert.Equal(new[] { Roles.EndUser }, auth.User.Roles);
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));

        var login = await client.LoginAsync(email, NewUserPassword);
        Assert.Equal(new[] { Roles.EndUser }, login.User.Roles);
        var meResponse = await client.SendJsonAsync(HttpMethod.Get, "/api/auth/me", null, login.Token);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var profile = await meResponse.ReadAsync<UserDto>();
        Assert.Equal(email, profile.Email);
        Assert.Equal(new[] { Roles.EndUser }, profile.Roles);
    }

    [Fact]
    public async Task Register_PublicPayloadWithAdminRole_ReturnsForbiddenWithoutCreatingUser()
    {
        using var client = host.Factory.CreateClient();
        var email = NewEmail();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new
            {
                email,
                password = NewUserPassword,
                firstName = "Tentativo",
                lastName = "Admin",
                department = "QA",
                role = Roles.Admin
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var loginResponse = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/login",
            new { email, password = NewUserPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, loginResponse.StatusCode);

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await dbContext.Users.AnyAsync(user => user.NormalizedEmail == email.ToUpperInvariant()));
    }

    [Fact]
    public async Task Register_WithEmptyFields_ReturnsValidationErrorsForEachField()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/register",
            new RegisterUserCommand(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Email", out _));
        Assert.True(errors.TryGetProperty("Password", out _));
        Assert.True(errors.TryGetProperty("FirstName", out _));
        Assert.True(errors.TryGetProperty("LastName", out _));
        Assert.True(errors.TryGetProperty("Department", out _));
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

    private static string CreateToken(
        string key,
        DateTime expiresAtUtc,
        string issuer,
        string audience)
    {
        var userId = Guid.NewGuid().ToString();
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Email, "admin@helpdesk.local"),
            new Claim(ClaimTypes.Role, Roles.Admin)
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: expiresAtUtc.AddMinutes(-10),
            expires: expiresAtUtc,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";
}
