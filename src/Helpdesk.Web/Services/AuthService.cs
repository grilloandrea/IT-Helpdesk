using Helpdesk.Web.Models;

namespace Helpdesk.Web.Services;

public sealed class AuthService(
    AuthApiClient authApiClient,
    HelpdeskApiClient helpdeskApiClient,
    TokenStore tokenStore,
    TokenRefresher tokenRefresher,
    TokenAuthenticationStateProvider authenticationStateProvider)
{
    public async Task<AuthResult> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await authApiClient.LoginAsync(email, password, cancellationToken);
            if (response is null)
            {
                return AuthResult.Failure("Email o password non corretti.");
            }

            await tokenStore.SaveAsync(StoredSession.From(response));
            authenticationStateProvider.NotifyStateChanged();

            UserProfile profile;
            try
            {
                profile = await helpdeskApiClient.GetCurrentUserAsync(cancellationToken);
                var currentSession = await tokenStore.GetSessionAsync();
                if (currentSession is not null)
                {
                    await tokenStore.SaveAsync(currentSession.WithUser(profile));
                }
            }
            catch (ApiException exception) when (exception.IsUnauthorized)
            {
                await ClearSessionAsync();
                return AuthResult.Failure("La sessione non è valida. Riprova.");
            }
            catch (ApiException)
            {
                await ClearSessionAsync();
                return AuthResult.Failure(
                    "Login riuscito, ma il profilo non è raggiungibile. Riprova.");
            }
            catch (HttpRequestException)
            {
                await ClearSessionAsync();
                return AuthResult.Failure(
                    "Login riuscito, ma il profilo non è raggiungibile. Verifica che l'API sia avviata.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                await ClearSessionAsync();
                return AuthResult.Failure("La richiesta è scaduta. Riprova.");
            }

            authenticationStateProvider.ClearSessionExpired();
            authenticationStateProvider.NotifyStateChanged();
            return AuthResult.Success(profile);
        }
        catch (HttpRequestException)
        {
            return AuthResult.Failure("Impossibile contattare l'API. Verifica che sia avviata.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AuthResult.Failure("La richiesta è scaduta. Riprova.");
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var session = await tokenStore.GetSessionAsync();
        if (session is null)
        {
            authenticationStateProvider.NotifyStateChanged();
            return;
        }

        if (session.RefreshTokenExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            authenticationStateProvider.MarkSessionExpired();
            await ClearSessionAsync();
            return;
        }

        if (session.AccessTokenExpiresAtUtc <= DateTimeOffset.UtcNow.AddSeconds(30))
        {
            var refreshed = await tokenRefresher.TryRefreshAsync(cancellationToken);
            if (!refreshed)
            {
                authenticationStateProvider.NotifyStateChanged();
                return;
            }

            session = await tokenStore.GetSessionAsync();
            if (session is null)
            {
                authenticationStateProvider.NotifyStateChanged();
                return;
            }
        }

        try
        {
            var profile = await helpdeskApiClient.GetCurrentUserAsync(cancellationToken);
            var currentSession = await tokenStore.GetSessionAsync();
            if (currentSession is not null)
            {
                await tokenStore.SaveAsync(currentSession.WithUser(profile));
            }
        }
        catch (ApiException exception) when (exception.IsUnauthorized)
        {
            await ClearSessionAsync();
            return;
        }
        catch (ApiException)
        {
            // Transient API failure: keep the stored session for a later retry.
        }
        catch (HttpRequestException)
        {
            // API temporarily unreachable: keep the stored session for a later retry.
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            // Timeout: keep the stored session for a later retry.
        }

        authenticationStateProvider.NotifyStateChanged();
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        var session = await tokenStore.GetSessionAsync();
        authenticationStateProvider.ClearSessionExpired();
        await ClearSessionAsync();

        if (session is null)
        {
            return;
        }

        try
        {
            await authApiClient.LogoutAsync(session.RefreshToken, cancellationToken);
        }
        catch (HttpRequestException)
        {
            // Local logout is complete even if the API is unreachable.
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Local logout is complete even if the API call times out.
        }
    }

    public async Task<SessionInfo?> GetSessionInfoAsync()
    {
        var session = await tokenStore.GetSessionAsync();
        return session is null
            ? null
            : new SessionInfo(session.AccessTokenExpiresAtUtc, session.RefreshTokenExpiresAtUtc);
    }

    public async Task ClearSessionAsync()
    {
        await tokenStore.ClearAsync();
        authenticationStateProvider.NotifyStateChanged();
    }
}
