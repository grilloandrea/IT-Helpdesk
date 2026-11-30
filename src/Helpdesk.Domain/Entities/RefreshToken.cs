using Helpdesk.Domain.Common;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.Domain.Entities;

/// <summary>
/// Opaque refresh token persisted as a hash. The raw value is returned to the
/// client once and is never stored by the application.
/// </summary>
public class RefreshToken : Entity
{
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }

    private RefreshToken()
    {
        // Required by EF Core.
    }

    private RefreshToken(Guid userId, string tokenHash, DateTimeOffset expiresAtUtc, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("L'utente del refresh token è obbligatorio.");
        }

        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new DomainException("L'hash del refresh token è obbligatorio.");
        }

        if (expiresAtUtc <= now)
        {
            throw new DomainException("La scadenza del refresh token deve essere futura.");
        }

        UserId = userId;
        TokenHash = tokenHash;
        CreatedAtUtc = now;
        ExpiresAtUtc = expiresAtUtc;
    }

    public static RefreshToken Create(
        Guid userId,
        string tokenHash,
        DateTimeOffset expiresAtUtc,
        DateTimeOffset now)
        => new(userId, tokenHash, expiresAtUtc, now);

    public bool IsActive(DateTimeOffset now) => RevokedAtUtc is null && ExpiresAtUtc > now;

    public void Revoke(DateTimeOffset now, string? replacedByTokenHash = null)
    {
        if (RevokedAtUtc is not null)
        {
            return;
        }

        RevokedAtUtc = now;
        ReplacedByTokenHash = string.IsNullOrWhiteSpace(replacedByTokenHash)
            ? null
            : replacedByTokenHash;
    }
}
