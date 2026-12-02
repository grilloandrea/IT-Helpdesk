using Helpdesk.Web;
using Helpdesk.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var configuredApiBaseUrl = builder.Configuration["ApiBaseUrl"];
var hostBaseAddress = new Uri(builder.HostEnvironment.BaseAddress);

Uri apiBaseUri;
if (string.IsNullOrWhiteSpace(configuredApiBaseUrl) || configuredApiBaseUrl.Trim() == "/")
{
    // Same-origin deployments use ApiBaseUrl = "/" and resolve it against the
    // address that served the Blazor application.
    apiBaseUri = hostBaseAddress;
}
else if (Uri.TryCreate(configuredApiBaseUrl, UriKind.Absolute, out var absoluteApiBaseUri))
{
    apiBaseUri = absoluteApiBaseUri;
}
else if (Uri.TryCreate(hostBaseAddress, configuredApiBaseUrl, out var relativeApiBaseUri))
{
    apiBaseUri = relativeApiBaseUri;
}
else
{
    throw new InvalidOperationException(
        "ApiBaseUrl non configurata o non valida. Impostala in wwwroot/appsettings.json.");
}

apiBaseUri = new Uri(apiBaseUri.AbsoluteUri.TrimEnd('/') + "/");

builder.Services.AddAuthorizationCore();
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = apiBaseUri });
builder.Services.AddScoped<TokenStore>();
builder.Services.AddScoped<TokenAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(
    serviceProvider => serviceProvider.GetRequiredService<TokenAuthenticationStateProvider>());
builder.Services.AddScoped<TokenRefresher>();
builder.Services.AddScoped<AuthApiClient>();
builder.Services.AddScoped<HelpdeskApiClient>();
builder.Services.AddScoped<AuthService>();

await builder.Build().RunAsync();
