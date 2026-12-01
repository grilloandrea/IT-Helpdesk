using Helpdesk.Domain.Common;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.Domain.Entities;

/// <summary>
/// Immutable audit record. Events are append-only: handlers add them in the same
/// unit of work as the business change they describe.
/// </summary>
public class AuditEvent : Entity
{
    public const int MaxActorEmailLength = 256;
    public const int MaxMetadataLength = 2000;

    public DateTimeOffset OccurredAtUtc { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public string? ActorEmail { get; private set; }
    public AuditAction Action { get; private set; }
    public AuditResourceType ResourceType { get; private set; }
    public Guid? ResourceId { get; private set; }

    /// <summary>
    /// Small JSON object with non-sensitive operational details. Never contains
    /// passwords, tokens, file contents or free-text user content.
    /// </summary>
    public string? Metadata { get; private set; }

    private AuditEvent()
    {
        // Required by EF Core.
    }

    private AuditEvent(
        DateTimeOffset occurredAtUtc,
        Guid? actorUserId,
        string? actorEmail,
        AuditAction action,
        AuditResourceType resourceType,
        Guid? resourceId,
        string? metadata)
    {
        if (occurredAtUtc == default)
        {
            throw new DomainException("La data dell'evento di audit è obbligatoria.");
        }

        if (!Enum.IsDefined(action))
        {
            throw new DomainException("L'azione di audit non è valida.");
        }

        if (!Enum.IsDefined(resourceType))
        {
            throw new DomainException("Il tipo di risorsa dell'audit non è valido.");
        }

        if (RequiresResourceId(resourceType) && resourceId is null)
        {
            throw new DomainException("L'identificativo della risorsa è obbligatorio per questo evento di audit.");
        }

        var normalizedEmail = string.IsNullOrWhiteSpace(actorEmail) ? null : actorEmail.Trim();
        if (normalizedEmail?.Length > MaxActorEmailLength)
        {
            throw new DomainException($"L'email dell'attore non può superare {MaxActorEmailLength} caratteri.");
        }

        var normalizedMetadata = string.IsNullOrWhiteSpace(metadata) ? null : metadata.Trim();
        if (normalizedMetadata?.Length > MaxMetadataLength)
        {
            throw new DomainException($"I metadati dell'audit non possono superare {MaxMetadataLength} caratteri.");
        }

        OccurredAtUtc = occurredAtUtc;
        ActorUserId = actorUserId;
        ActorEmail = normalizedEmail;
        Action = action;
        ResourceType = resourceType;
        ResourceId = resourceId;
        Metadata = normalizedMetadata;
    }

    public static AuditEvent Create(
        DateTimeOffset occurredAtUtc,
        Guid? actorUserId,
        string? actorEmail,
        AuditAction action,
        AuditResourceType resourceType,
        Guid? resourceId,
        string? metadata = null)
        => new(occurredAtUtc, actorUserId, actorEmail, action, resourceType, resourceId, metadata);

    private static bool RequiresResourceId(AuditResourceType resourceType)
        => resourceType is AuditResourceType.Ticket
            or AuditResourceType.Asset
            or AuditResourceType.User
            or AuditResourceType.RefreshToken;
}
