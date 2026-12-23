using System.Net;
using System.Text.Json;
using Helpdesk.Application.Assets.Dtos;
using Helpdesk.Application.Auth.Commands.CreateUser;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Domain.Constants;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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

    [Theory]
    [InlineData(Roles.EndUser)]
    [InlineData(Roles.Technician)]
    [InlineData(Roles.Admin)]
    public async Task CreateUser_AdminCreatesEachRole_WithoutTokensAndNewUserCanLogin(string role)
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var email = NewEmail();

        var response = await PostCreateUserAsync(client, admin.Token, NewCommand(email, role));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);
        var root = document.RootElement;
        Assert.False(root.TryGetProperty("token", out _));
        Assert.False(root.TryGetProperty("refreshToken", out _));
        Assert.False(root.TryGetProperty("expiresAtUtc", out _));
        Assert.False(root.TryGetProperty("refreshTokenExpiresAtUtc", out _));
        Assert.DoesNotContain("refreshToken", raw, StringComparison.OrdinalIgnoreCase);

        var created = JsonSerializer.Deserialize<UserDto>(
            raw,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(email, created.Email);
        Assert.Equal("Nuovo", created.FirstName);
        Assert.Equal("Utente", created.LastName);
        Assert.Equal("QA", created.Department);
        Assert.Equal([role], created.Roles);

        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(await dbContext.Users.AnyAsync(user => user.Id == created.Id));
            Assert.Equal(0, await dbContext.RefreshTokens.CountAsync(token => token.UserId == created.Id));
        }

        var login = await client.LoginAsync(email, NewUserPassword);
        Assert.Equal(email, login.User.Email);
        Assert.Equal([role], login.User.Roles);

        var accessPath = role switch
        {
            Roles.Admin => "/api/audit?pageSize=1",
            Roles.Technician => "/api/dashboard/summary",
            _ => "/api/tickets"
        };
        var accessResponse = await client.SendJsonAsync(HttpMethod.Get, accessPath, null, login.Token);
        Assert.Equal(HttpStatusCode.OK, accessResponse.StatusCode);

        if (role == Roles.EndUser)
        {
            var usersResponse = await client.SendJsonAsync(HttpMethod.Get, "/api/users", null, login.Token);
            Assert.Equal(HttpStatusCode.Forbidden, usersResponse.StatusCode);
        }
    }

    [Theory]
    [InlineData(Roles.Technician, Roles.EndUser)]
    [InlineData(Roles.Technician, Roles.Technician)]
    [InlineData(Roles.Technician, Roles.Admin)]
    [InlineData(Roles.EndUser, Roles.EndUser)]
    [InlineData(Roles.EndUser, Roles.Technician)]
    [InlineData(Roles.EndUser, Roles.Admin)]
    public async Task CreateUser_NonAdminCreator_CannotCreateAnyRole(
        string creatorRole,
        string createdRole)
    {
        using var client = host.Factory.CreateClient();
        var creator = creatorRole == Roles.Technician
            ? await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!")
            : await client.LoginAsync("utente@helpdesk.local", "Utente123!");
        var email = NewEmail();

        var response = await PostCreateUserAsync(client, creator.Token, NewCommand(email, createdRole));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await dbContext.Users.AnyAsync(
            user => user.NormalizedEmail == email.ToUpperInvariant()));
    }

    [Fact]
    public async Task CreateUser_Anonymous_ReturnsUnauthorizedWithoutCreatingUsers()
    {
        using var client = host.Factory.CreateClient();
        var emails = new List<string>();

        foreach (var role in Roles.All)
        {
            var email = NewEmail();
            emails.Add(email);

            var response = await PostCreateUserAsync(client, null, NewCommand(email, role));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var email in emails)
        {
            Assert.False(await dbContext.Users.AnyAsync(
                user => user.NormalizedEmail == email.ToUpperInvariant()));
        }
    }

    [Fact]
    public async Task CreateUser_DuplicateEmail_ReturnsBadRequestWithoutSecondUserOrTokens()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var email = NewEmail();
        var firstResponse = await PostCreateUserAsync(
            client,
            admin.Token,
            NewCommand(email, Roles.EndUser));
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var created = await firstResponse.ReadAsync<UserDto>();

        var duplicateResponse = await PostCreateUserAsync(
            client,
            admin.Token,
            NewCommand(email.ToUpperInvariant(), Roles.Technician));

        Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);
        var duplicateBody = await duplicateResponse.Content.ReadAsStringAsync();
        Assert.Contains("Esiste già un utente con questa email.", duplicateBody);
        Assert.DoesNotContain(NewUserPassword, duplicateBody);

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await dbContext.Users.CountAsync(
            user => user.NormalizedEmail == email.ToUpperInvariant()));
        Assert.Equal(0, await dbContext.RefreshTokens.CountAsync(token => token.UserId == created.Id));
    }

    [Fact]
    public async Task CreateUser_WithEmptyFields_ReturnsValidationErrorsForEachField()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");

        var response = await PostCreateUserAsync(
            client,
            admin.Token,
            new CreateUserCommand(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Email", out _));
        Assert.True(errors.TryGetProperty("Password", out _));
        Assert.True(errors.TryGetProperty("FirstName", out _));
        Assert.True(errors.TryGetProperty("LastName", out _));
        Assert.True(errors.TryGetProperty("Department", out _));
        Assert.True(errors.TryGetProperty("Role", out _));
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("admin")]
    public async Task CreateUser_WithUnknownRole_ReturnsBadRequestWithoutCreatingUser(string role)
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var email = NewEmail();

        var response = await PostCreateUserAsync(client, admin.Token, NewCommand(email, role));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Il ruolo deve essere uno tra", await response.Content.ReadAsStringAsync());

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await dbContext.Users.AnyAsync(
            user => user.NormalizedEmail == email.ToUpperInvariant()));
    }

    [Fact]
    public async Task CreateUser_WithInvalidInputBoundaries_ReturnsBadRequestWithoutCreatingUsers()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var overLimit = new string('A', 101);
        var longEmail = new string('a', 250) + "@example.com";
        var commands = new[]
        {
            new CreateUserCommand(longEmail, NewUserPassword, "Nome", "Cognome", "QA", Roles.EndUser),
            new CreateUserCommand(NewEmail(), "Abc123!", "Nome", "Cognome", "QA", Roles.EndUser),
            new CreateUserCommand(NewEmail(), NewUserPassword, overLimit, "Cognome", "QA", Roles.EndUser),
            new CreateUserCommand(NewEmail(), NewUserPassword, "Nome", overLimit, "QA", Roles.EndUser),
            new CreateUserCommand(NewEmail(), NewUserPassword, "Nome", "Cognome", overLimit, Roles.EndUser),
            new CreateUserCommand("non-una-email", NewUserPassword, "Nome", "Cognome", "QA", Roles.EndUser)
        };

        foreach (var command in commands)
        {
            var response = await PostCreateUserAsync(client, admin.Token, command);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var command in commands)
        {
            Assert.False(await dbContext.Users.AnyAsync(
                user => user.NormalizedEmail == command.Email.ToUpperInvariant()));
        }
    }

    [Fact]
    public async Task Directories_AdminCreatedUsersRespectTicketAndAssetVisibility()
    {
        using var client = host.Factory.CreateClient();
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var createdTechnicianEmail = NewEmail();
        var createdEndUserEmail = NewEmail();

        var technicianResponse = await PostCreateUserAsync(
            client,
            admin.Token,
            NewCommand(createdTechnicianEmail, Roles.Technician));
        Assert.Equal(HttpStatusCode.Created, technicianResponse.StatusCode);

        var endUserResponse = await PostCreateUserAsync(
            client,
            admin.Token,
            NewCommand(createdEndUserEmail, Roles.EndUser));
        Assert.Equal(HttpStatusCode.Created, endUserResponse.StatusCode);

        var adminUsers = await GetUsersAsync(client, "/api/users", admin.Token);
        Assert.Contains(adminUsers, user => user.Email == createdTechnicianEmail);
        Assert.Contains(adminUsers, user => user.Email == createdEndUserEmail);

        var visibleTechnicians = await GetUsersAsync(client, "/api/users", technician.Token);
        Assert.Contains(visibleTechnicians, user => user.Email == createdTechnicianEmail);
        Assert.DoesNotContain(visibleTechnicians, user => user.Email == createdEndUserEmail);
        Assert.All(visibleTechnicians, user => Assert.Contains(Roles.Technician, user.Roles));

        var filteredTechnicians = await GetUsersAsync(client, "/api/users?role=Tecnico", technician.Token);
        Assert.Contains(filteredTechnicians, user => user.Email == createdTechnicianEmail);

        var adminFilteredTechnicians = await GetUsersAsync(client, "/api/users?role=Tecnico", admin.Token);
        Assert.Contains(adminFilteredTechnicians, user => user.Email == createdTechnicianEmail);

        var assigneesResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            "/api/assets/assignees",
            null,
            technician.Token);
        Assert.Equal(HttpStatusCode.OK, assigneesResponse.StatusCode);
        var assignees = await assigneesResponse.ReadAsync<List<AssetAssigneeDto>>();
        Assert.Contains(assignees, user => user.Email == createdTechnicianEmail);
        Assert.Contains(assignees, user => user.Email == createdEndUserEmail);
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

    private static Task<HttpResponseMessage> PostCreateUserAsync(
        HttpClient client,
        string? token,
        CreateUserCommand command)
        => client.SendJsonAsync(HttpMethod.Post, "/api/users", command, token);

    private static CreateUserCommand NewCommand(string email, string role)
        => new(email, NewUserPassword, "Nuovo", "Utente", "QA", role);

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";
}
