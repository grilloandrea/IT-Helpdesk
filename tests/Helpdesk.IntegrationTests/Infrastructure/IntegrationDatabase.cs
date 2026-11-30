using Npgsql;

namespace Helpdesk.IntegrationTests.Infrastructure;

/// <summary>
/// Owns the lifecycle of the dedicated PostgreSQL database used by integration tests.
/// It never targets the development database.
/// </summary>
internal static class IntegrationDatabase
{
    public const string ConnectionStringEnvironmentVariable = "HELPDESK_INTEGRATION_CONNECTION";

    public static string GetConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Imposta la variabile {ConnectionStringEnvironmentVariable} con la connection string " +
                "del database PostgreSQL di integrazione (ad esempio Database=helpdesk_integration).");
        }

        var databaseName = new NpgsqlConnectionStringBuilder(connectionString).Database;

        if (string.IsNullOrWhiteSpace(databaseName)
            || databaseName.Equals("helpdesk", StringComparison.OrdinalIgnoreCase)
            || !databaseName.Contains("integration", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "La connessione di integrazione deve puntare a un database dedicato il cui nome " +
                "contiene 'integration' (ad esempio helpdesk_integration), mai al database 'helpdesk'.");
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
