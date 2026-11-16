namespace Helpdesk.Application.Common.Interfaces;

/// <summary>
/// Gives the Application layer access to the authenticated user without
/// depending on ASP.NET Core (HttpContext stays in the Api project).
/// </summary>
public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
}
