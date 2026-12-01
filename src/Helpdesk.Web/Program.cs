using Helpdesk.Web;
using Helpdesk.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var configuredApiBaseUrl = builder.Configuration["ApiBaseUrl"];
if (string.IsNullOrWhiteSpace(configuredApiBaseUrl)
    || !Uri.TryCreate(configuredApiBaseUrl, UriKind.Absolute, out _))
{
    throw new InvalidOperationException(
        "ApiBaseUrl non configurata o non valida. Impostala in wwwroot/appsettings.json.");
}

var apiBaseUri = new Uri(configuredApiBaseUrl.TrimEnd('/') + "/");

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
