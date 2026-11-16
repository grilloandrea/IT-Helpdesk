namespace Helpdesk.Domain.Constants;

/// <summary>
/// Role names used across the application. Keeping them in one place avoids
/// typos when applying [Authorize(Roles = ...)] attributes.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Technician = "Tecnico";
    public const string EndUser = "UtenteBase";

    public static readonly string[] All = [Admin, Technician, EndUser];
}
