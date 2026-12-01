namespace Helpdesk.Domain.Enums;

/// <summary>
/// Business or security operations recorded by the audit trail.
/// </summary>
public enum AuditAction
{
    TicketCreated,
    TicketAssigned,
    TicketStatusChanged,
    TicketCommentAdded,
    TicketAttachmentUploaded,
    AssetCreated,
    AssetAssigned,
    AssetUnassigned,
    AssetStatusChanged,
    LoginFailed,
    RefreshTokenRevoked
}
