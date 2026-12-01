using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;

namespace Helpdesk.Application.Common.Audit;

/// <summary>
/// Adds audit events to the current unit of work. Callers must save the same
/// DbContext afterwards so the event commits with the business change.
/// </summary>
public static class AuditTrail
{
    public static AuditEvent Record(
        IApplicationDbContext dbContext,
        DateTimeOffset occurredAtUtc,
        ICurrentUserService currentUser,
        AuditAction action,
        AuditResourceType resourceType,
        Guid? resourceId,
        string? metadata = null)
        => Record(
            dbContext,
            occurredAtUtc,
            currentUser.UserId,
            currentUser.Email,
            action,
            resourceType,
            resourceId,
            metadata);

    /// <summary>
    /// Records an event with metadata already serialized by <see cref="AuditMetadata"/>.
    /// </summary>
    public static AuditEvent Record(
        IApplicationDbContext dbContext,
        DateTimeOffset occurredAtUtc,
        Guid? actorUserId,
        string? actorEmail,
        AuditAction action,
        AuditResourceType resourceType,
        Guid? resourceId,
        string? metadata = null)
    {
        var auditEvent = AuditEvent.Create(
            occurredAtUtc,
            actorUserId,
            actorEmail,
            action,
            resourceType,
            resourceId,
            metadata);

        dbContext.AuditEvents.Add(auditEvent);
        return auditEvent;
    }
}
