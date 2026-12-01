namespace Helpdesk.Application.Common.Models;

public sealed record LogoutResult(
    bool Revoked,
    Guid? UserId,
    Guid? RefreshTokenId)
{
    public static LogoutResult NotRevoked { get; } = new(false, null, null);
}
