namespace Helpdesk.Web.Models;

/// <summary>
/// Client-side mirror of the audit action contract. Numeric values match the
/// server enum because the API serializes enums as numbers.
/// </summary>
public enum AuditAction
{
    TicketCreated = 0,
    TicketAssigned = 1,
    TicketStatusChanged = 2,
    TicketCommentAdded = 3,
    TicketAttachmentUploaded = 4,
    AssetCreated = 5,
    AssetAssigned = 6,
    AssetUnassigned = 7,
    AssetStatusChanged = 8,
    LoginFailed = 9,
    RefreshTokenRevoked = 10
}

/// <summary>
/// Client-side mirror of the audit resource type contract.
/// </summary>
public enum AuditResourceType
{
    Ticket = 0,
    Asset = 1,
    User = 2,
    Authentication = 3,
    RefreshToken = 4
}

public sealed record AuditEventRecord(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    Guid? ActorUserId,
    string? ActorEmail,
    AuditAction Action,
    AuditResourceType ResourceType,
    Guid? ResourceId,
    string? Metadata);

public sealed record AuditEventPage(
    IReadOnlyList<AuditEventRecord> Items,
    int Page,
    int PageSize,
    int TotalCount);
