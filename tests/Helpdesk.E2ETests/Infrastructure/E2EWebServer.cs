using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Helpdesk.E2ETests.Infrastructure;

/// <summary>
/// Serves the published Blazor WebAssembly files on a dedicated test port.
/// The API base URL is written into the temporary published appsettings.json.
/// </summary>
internal sealed class E2EWebServer(string baseUrl) : IAsyncDisposable
{
    private WebApplication? _application;

    public string BaseUrl { get; } = baseUrl.TrimEnd('/');

    public async Task StartAsync(string webRoot)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = webRoot,
            WebRootPath = webRoot,
            EnvironmentName = "Development"
        });

        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(BaseUrl);

        _application = builder.Build();
        _application.UseDefaultFiles();

        var contentTypeProvider = new FileExtensionContentTypeProvider();
        contentTypeProvider.Mappings[".dat"] = "application/octet-stream";

        _application.UseStaticFiles(new StaticFileOptions
        {
            ContentTypeProvider = contentTypeProvider
        });

        _application.MapFallbackToFile("index.html");

        await _application.StartAsync();
    }

    public async Task StopAsync()
    {
        if (_application is null)
        {
            return;
        }

        try
        {
            await _application.StopAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            await _application.DisposeAsync();
            _application = null;
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}
