using Helpdesk.Web.Models;

namespace Helpdesk.Web.Services;

/// <summary>
/// Serializes refresh attempts and applies refresh-token rotation. A failed
/// refresh clears the local session; a transient network error keeps it so the
/// user can retry later.
/// </summary>
public sealed class TokenRefresher(
    AuthApiClient authApiClient,
    TokenStore tokenStore,
    TokenAuthenticationStateProvider authenticationStateProvider)
{
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    public async Task<bool> TryRefreshAsync(
        CancellationToken cancellationToken = default,
        string? failedAccessToken = null)
    {
        await _refreshGate.WaitAsync(cancellationToken);

        try
        {
            var session = await tokenStore.GetSessionAsync();
            if (session is null)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(failedAccessToken)
                && !string.Equals(session.AccessToken, failedAccessToken, StringComparison.Ordinal))
            {
                // Another request already refreshed the session while this one waited.
                return true;
            }

            if (session.RefreshTokenExpiresAtUtc <= DateTimeOffset.UtcNow)
            {
                await ClearAndNotifyAsync();
                return false;
            }

            AuthResponse? response;
            try
            {
                response = await authApiClient.RefreshAsync(session.RefreshToken, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (HttpRequestException)
            {
                return false;
            }

            if (response is null)
            {
                await ClearAndNotifyAsync();
                return false;
            }

            await tokenStore.SaveAsync(StoredSession.From(response));
            authenticationStateProvider.NotifyStateChanged();
            return true;
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    public async Task InvalidateSessionAsync()
    {
        await ClearAndNotifyAsync();
    }

    private async Task ClearAndNotifyAsync()
    {
        authenticationStateProvider.MarkSessionExpired();
        await tokenStore.ClearAsync();
        authenticationStateProvider.NotifyStateChanged();
    }
}
