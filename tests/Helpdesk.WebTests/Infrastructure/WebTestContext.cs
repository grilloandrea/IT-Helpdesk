using Bunit;
using Bunit.TestDoubles;
using Helpdesk.Web.Models;
using Helpdesk.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Helpdesk.WebTests.Infrastructure;

public class WebTestContext : BunitContext
{
    public WebTestContext()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var placeholderAuthorization = Services.FirstOrDefault(
            descriptor => descriptor.ServiceType == typeof(IAuthorizationService));
        if (placeholderAuthorization is not null)
        {
            Services.Remove(placeholderAuthorization);
        }

        Services.AddAuthorizationCore();
        Services.AddSingleton<IJSRuntime>(Js);
        Services.AddSingleton(new HttpClient(Http) { BaseAddress = new Uri("http://localhost/") });
        Services.AddScoped<TokenStore>();
        Services.AddScoped<TokenAuthenticationStateProvider>();
        Services.AddScoped<AuthenticationStateProvider>(
            serviceProvider => serviceProvider.GetRequiredService<TokenAuthenticationStateProvider>());
        Services.AddScoped<TokenRefresher>();
        Services.AddScoped<AuthApiClient>();
        Services.AddScoped<HelpdeskApiClient>();
        Services.AddScoped<AuthService>();
    }

    public FakeJsRuntime Js { get; } = new();

    public FakeHttpMessageHandler Http { get; } = new();

    public BunitNavigationManager Navigation =>
        (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();

    public BunitAuthorizationContext UseTestAuthorization(string? userName = null, params string[] roles)
    {
        var authorization = AddAuthorization();
        if (userName is null)
        {
            authorization.SetNotAuthorized();
        }
        else
        {
            authorization.SetAuthorized(userName);
            if (roles.Length > 0)
            {
                authorization.SetRoles(roles);
            }
        }

        return authorization;
    }

    public void SetStoredSession(StoredSession session)
    {
        Js["helpdesk.session"] = System.Text.Json.JsonSerializer.Serialize(
            session,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
    }
}
