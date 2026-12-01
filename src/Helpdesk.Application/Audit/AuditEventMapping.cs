using Helpdesk.Application.Audit.Dtos;
using Helpdesk.Domain.Entities;

namespace Helpdesk.Application.Audit;

public static class AuditEventMapping
{
    public static AuditEventDto ToDto(AuditEvent auditEvent)
        => new(
            auditEvent.Id,
            auditEvent.OccurredAtUtc,
            auditEvent.ActorUserId,
            auditEvent.ActorEmail,
            auditEvent.Action,
            auditEvent.ResourceType,
            auditEvent.ResourceId,
            auditEvent.Metadata);
}
