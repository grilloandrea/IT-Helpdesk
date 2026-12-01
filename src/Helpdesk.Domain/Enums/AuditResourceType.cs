namespace Helpdesk.Domain.Enums;

/// <summary>
/// Kind of resource referenced by an audit event.
/// </summary>
public enum AuditResourceType
{
    Ticket,
    Asset,
    User,
    Authentication,
    RefreshToken
}
