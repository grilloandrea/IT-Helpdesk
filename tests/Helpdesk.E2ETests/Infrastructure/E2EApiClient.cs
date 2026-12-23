using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Helpdesk.E2ETests.Infrastructure;

internal sealed class E2EApiClient
{
    private readonly HttpClient _httpClient;

    public E2EApiClient(string baseUrl)
    {
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/")
        };
    }

    public async Task<E2EUser> LoginAsync(string email, string password)
    {
        var response = await PostJsonAsync("api/auth/login", new { email, password }, token: null);
        var payload = await ReadAsync<AuthResponse>(response, "login");
        return ToUser(payload, password);
    }

    public async Task<E2EUser> RegisterAsync(
        string adminToken,
        string email,
        string password,
        string firstName,
        string lastName,
        string department,
        string? role)
    {
        var response = await PostJsonAsync(
            "api/auth/register",
            new { email, password, firstName, lastName, department, role },
            adminToken);
        var payload = await ReadAsync<AuthResponse>(response, "registrazione");
        return ToUser(payload, password);
    }

    public async Task<Guid> CreateTicketAsync(
        E2EUser owner,
        string title,
        string description,
        int priority = 1)
    {
        var response = await PostJsonAsync(
            "api/tickets",
            new { title, description, priority },
            owner.AccessToken);
        var created = await ReadAsync<CreatedResponse>(response, "creazione ticket");
        return created.Id;
    }

    public async Task<Guid> CreateAssetAsync(
        E2EUser admin,
        string assetTag,
        string name,
        int category = 0,
        string? manufacturer = null,
        string? model = null,
        string? serialNumber = null)
    {
        var response = await PostJsonAsync(
            "api/assets",
            new
            {
                assetTag,
                name,
                category,
                manufacturer,
                model,
                serialNumber,
                purchaseDate = (string?)null
            },
            admin.AccessToken);
        var created = await ReadAsync<CreatedResponse>(response, "creazione asset");
        return created.Id;
    }

    private async Task<HttpResponseMessage> PostJsonAsync(string path, object body, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await _httpClient.SendAsync(request);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, string operation)
    {
        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                throw new InvalidOperationException(
                    $"API '{operation}' fallita con {(int)response.StatusCode} {response.ReasonPhrase}: " +
                    Truncate(body));
            }

            var payload = await response.Content.ReadFromJsonAsync<T>();
            return payload ?? throw new InvalidOperationException(
                $"La risposta API per '{operation}' non contiene il JSON atteso.");
        }
    }

    private static E2EUser ToUser(AuthResponse payload, string password)
    {
        var user = payload.User
            ?? throw new InvalidOperationException("La risposta di autenticazione non contiene l'utente.");

        if (string.IsNullOrWhiteSpace(payload.Token))
        {
            throw new InvalidOperationException("La risposta di autenticazione non contiene il token.");
        }

        return new E2EUser(
            user.Id,
            user.Email,
            password,
            user.FirstName,
            user.LastName,
            user.Department,
            payload.Token);
    }

    private static string Truncate(string value)
        => value.Length <= 500 ? value : value[..500] + "...";

    private sealed record AuthResponse(string Token, string RefreshToken, UserPayload User);

    private sealed record UserPayload(
        Guid Id,
        string Email,
        string FirstName,
        string LastName,
        string Department,
        IReadOnlyList<string> Roles);

    private sealed record CreatedResponse(Guid Id);
}
