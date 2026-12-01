using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Helpdesk.Web.Models;

namespace Helpdesk.Web.Services;

/// <summary>
/// Typed client for authenticated API calls. It attaches the bearer token and
/// retries once after a successful refresh when the API returns 401.
/// </summary>
public sealed class HelpdeskApiClient(
    HttpClient httpClient,
    TokenStore tokenStore,
    TokenRefresher tokenRefresher)
{
    public async Task<UserProfile> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var response = await SendAsync("api/auth/me", cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized
            && await tokenRefresher.TryRefreshAsync(cancellationToken))
        {
            response.Dispose();
            response = await SendAsync("api/auth/me", cancellationToken);
        }

        using (response)
        {
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<UserProfile>(cancellationToken)
                ?? throw new InvalidOperationException("La risposta del profilo non è valida.");
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        var accessToken = await tokenStore.GetAccessTokenAsync();

        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await httpClient.SendAsync(request, cancellationToken);
    }
}
