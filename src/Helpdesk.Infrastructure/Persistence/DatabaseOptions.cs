namespace Helpdesk.Infrastructure.Persistence;

/// <summary>
/// Controls database startup behavior. Development keeps migrations and demo
/// data enabled; production deployments disable the demo seed.
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public bool ApplyMigrationsOnStartup { get; set; } = true;

    public bool SeedDemoData { get; set; } = true;

    /// <summary>
    /// Optional admin created when demo seeding is disabled. The password is
    /// supplied by the host environment and is never written to the repository.
    /// </summary>
    public BootstrapAdminOptions? BootstrapAdmin { get; set; }
}

public sealed class BootstrapAdminOptions
{
    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FirstName { get; set; } = "Admin";

    public string LastName { get; set; } = "Helpdesk";

    public string Department { get; set; } = "IT";
}
