using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Helpdesk.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the API in memory and points it at the isolated PostgreSQL test database.
/// </summary>
public sealed class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _attachmentStoragePath = Path.Combine(
        Path.GetTempPath(),
        "helpdesk-integration-attachments",
        Guid.NewGuid().ToString("N"));
    private readonly string? _previousAttachmentStoragePath;

    public string AttachmentStoragePath => _attachmentStoragePath;

    public ApiWebApplicationFactory()
    {
        // AddInfrastructure reads this value while Program registers the services,
        // before the in-memory configuration of the test host is applied.
        _previousAttachmentStoragePath = Environment.GetEnvironmentVariable("Attachments__StoragePath");
        Environment.SetEnvironmentVariable("Attachments__StoragePath", _attachmentStoragePath);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Logging:LogLevel:Default"] = "Warning",
                ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning"
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
        {
            return;
        }

        if (Directory.Exists(_attachmentStoragePath))
        {
            try
            {
                Directory.Delete(_attachmentStoragePath, recursive: true);
            }
            catch (IOException)
            {
                // The temporary directory is outside the repository; cleanup is best effort.
            }
            catch (UnauthorizedAccessException)
            {
                // The temporary directory is outside the repository; cleanup is best effort.
            }
        }

        Environment.SetEnvironmentVariable("Attachments__StoragePath", _previousAttachmentStoragePath);
    }
}
