using Helpdesk.Application.Common.Interfaces;

namespace Helpdesk.Worker.Services;

/// <summary>
/// The worker is a system process: it has no HTTP user. Commands used by the
/// worker (auto-close, dashboard summary) do not require a caller identity.
/// </summary>
public sealed class SystemCurrentUserService : ICurrentUserService
{
    public Guid? UserId => null;
    public string? Email => "system@helpdesk.local";
    public bool IsAuthenticated => false;
    public bool IsInRole(string role) => false;
}
