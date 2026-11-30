using System.Net.Http.Headers;
using System.Net.Http.Json;
using Helpdesk.Application.Auth.Commands.Login;
using Helpdesk.Application.Auth.Commands.RegisterUser;
using Helpdesk.Application.Auth.Dtos;

namespace Helpdesk.IntegrationTests.Infrastructure;

internal static class ApiClientExtensions
{
    public static async Task<AuthResponseDto> LoginAsync(
        this HttpClient client,
        string email,
        string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, password));
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        return await ReadAsync<AuthResponseDto>(response);
    }

    public static async Task<AuthResponseDto> RegisterAsync(
        this HttpClient client,
        string email,
        string password,
        string firstName = "Test",
        string lastName = "Utente",
        string department = "QA",
        string? role = null)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterUserCommand(email, password, firstName, lastName, department, role));

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        return await ReadAsync<AuthResponseDto>(response);
    }

    public static Task<HttpResponseMessage> RefreshTokenAsync(
        this HttpClient client,
        string refreshToken)
        => client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/refresh",
            new { refreshToken });

    public static Task<HttpResponseMessage> LogoutAsync(
        this HttpClient client,
        string refreshToken)
        => client.SendJsonAsync(
            HttpMethod.Post,
            "/api/auth/logout",
            new { refreshToken });

    public static async Task<HttpResponseMessage> SendJsonAsync(
        this HttpClient client,
        HttpMethod method,
        string path,
        object? body,
        string? token = null)
    {
        using var request = new HttpRequestMessage(method, path);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        var value = await response.Content.ReadFromJsonAsync<T>();

        return value ?? throw new InvalidOperationException("La risposta API non contiene il JSON atteso.");
    }
}
