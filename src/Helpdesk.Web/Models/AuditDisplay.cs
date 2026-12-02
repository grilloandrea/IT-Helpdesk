namespace Helpdesk.Web.Models;

/// <summary>
/// Presentation labels for audit values. The audit trail itself is read-only
/// and remains owned by the API.
/// </summary>
public static class AuditDisplay
{
    public static IReadOnlyList<AuditAction> Actions { get; } = Enum.GetValues<AuditAction>();

    public static IReadOnlyList<AuditResourceType> ResourceTypes { get; } =
        Enum.GetValues<AuditResourceType>();

    public static string ActionLabel(AuditAction action) => action switch
    {
        AuditAction.TicketCreated => "Ticket creato",
        AuditAction.TicketAssigned => "Ticket assegnato",
        AuditAction.TicketStatusChanged => "Stato ticket cambiato",
        AuditAction.TicketCommentAdded => "Commento aggiunto",
        AuditAction.TicketAttachmentUploaded => "Allegato caricato",
        AuditAction.AssetCreated => "Asset creato",
        AuditAction.AssetAssigned => "Asset assegnato",
        AuditAction.AssetUnassigned => "Assegnazione rimossa",
        AuditAction.AssetStatusChanged => "Stato asset cambiato",
        AuditAction.LoginFailed => "Login fallito",
        AuditAction.RefreshTokenRevoked => "Refresh token revocato",
        _ => action.ToString()
    };

    public static string ResourceLabel(AuditResourceType resourceType) => resourceType switch
    {
        AuditResourceType.Ticket => "Ticket",
        AuditResourceType.Asset => "Asset",
        AuditResourceType.User => "Utente",
        AuditResourceType.Authentication => "Autenticazione",
        AuditResourceType.RefreshToken => "Refresh token",
        _ => resourceType.ToString()
    };
}
