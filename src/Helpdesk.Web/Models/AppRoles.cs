namespace Helpdesk.Web.Models;

/// <summary>
/// Role names used by the API. Client checks only drive the UI; the server
/// re-validates every role and permission on each request.
/// </summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Technician = "Tecnico";
    public const string EndUser = "UtenteBase";
    public const string Managers = $"{Admin},{Technician}";

    public static readonly string[] All = [Admin, Technician, EndUser];
}
