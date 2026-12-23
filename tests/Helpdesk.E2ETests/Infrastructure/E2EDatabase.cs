using Npgsql;

namespace Helpdesk.E2ETests.Infrastructure;

/// <summary>
/// Validates and resets the dedicated PostgreSQL database used by browser tests.
/// It only accepts a local database whose name contains "integration".
/// </summary>
internal static class E2EDatabase
{
    public const string ConnectionStringEnvironmentVariable = "HELPDESK_INTEGRATION_CONNECTION";

    private static readonly HashSet<string> LocalHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost",
        "127.0.0.1",
        "::1"
    };

    public static string GetConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Imposta la variabile {ConnectionStringEnvironmentVariable} con la connection string " +
                "del database PostgreSQL di integrazione (ad esempio Database=helpdesk_integration).");
        }

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(
                $"La variabile {ConnectionStringEnvironmentVariable} non contiene una connection string valida.",
                exception);
        }

        var databaseName = builder.Database;
        if (string.IsNullOrWhiteSpace(databaseName)
            || databaseName.Equals("helpdesk", StringComparison.OrdinalIgnoreCase)
            || !databaseName.Contains("integration", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "La suite E2E deve usare un database dedicato il cui nome contiene 'integration' " +
                "(ad esempio helpdesk_integration), mai il database 'helpdesk'.");
        }

        if (string.IsNullOrWhiteSpace(builder.Host) || !LocalHosts.Contains(builder.Host))
        {
            throw new InvalidOperationException(
                "La suite E2E può essere eseguita solo contro un PostgreSQL locale " +
                "(Host=localhost, 127.0.0.1 o ::1). Non eseguirla contro Neon o Render.");
        }

        return connectionString;
    }

    public static async Task ResetAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "DROP SCHEMA IF EXISTS public CASCADE; CREATE SCHEMA public;";
        await command.ExecuteNonQueryAsync();
    }
}
