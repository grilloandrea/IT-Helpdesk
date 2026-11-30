namespace Helpdesk.IntegrationTests.Infrastructure;

/// <summary>
/// Shared host for the integration test collection. The database is recreated
/// once per test run, then the application applies migrations and seeds demo data.
/// </summary>
public sealed class IntegrationTestHost : IAsyncLifetime
{
    private ApiWebApplicationFactory? _factory;
    private string? _previousConnectionString;

    public ApiWebApplicationFactory Factory =>
        _factory ?? throw new InvalidOperationException("L'host di integrazione non è stato inizializzato.");

    public async Task InitializeAsync()
    {
        var connectionString = IntegrationDatabase.GetConnectionString();

        await IntegrationDatabase.ResetAsync(connectionString);

        // Environment variables are loaded after user secrets by the API host,
        // so this override always wins over the developer connection string.
        _previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", connectionString);

        _factory = new ApiWebApplicationFactory();

        // Creating a client starts the host and runs DbInitializer before the first test.
        using var client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _previousConnectionString);
    }
}
