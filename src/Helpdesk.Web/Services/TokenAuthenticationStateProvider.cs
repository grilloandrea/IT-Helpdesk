using System.Security.Claims;
using Helpdesk.Web.Models;
using Microsoft.AspNetCore.Components.Authorization;

namespace Helpdesk.Web.Services;

/// <summary>
/// Builds the client-side authentication state from the stored session. It is
/// for UI only: the API still validates the JWT and remains the final authority.
/// </summary>
public sealed class TokenAuthenticationStateProvider(TokenStore tokenStore) : AuthenticationStateProvider
{
    private static readonly AuthenticationState Anonymous =
        new(new ClaimsPrincipal(new ClaimsIdentity()));

    public bool SessionExpired { get; private set; }

    public void MarkSessionExpired() => SessionExpired = true;

    public void ClearSessionExpired() => SessionExpired = false;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var session = await tokenStore.GetSessionAsync();
        return session is null
            ? Anonymous
            : new AuthenticationState(BuildPrincipal(session.User));
    }

    public void NotifyStateChanged()
        => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

    private static ClaimsPrincipal BuildPrincipal(UserProfile user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new("department", user.Department)
        };

        claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var identity = new ClaimsIdentity(claims, authenticationType: "jwt");
        return new ClaimsPrincipal(identity);
    }
}
