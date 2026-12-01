using Helpdesk.Domain.Enums;

namespace Helpdesk.Application.Audit.Dtos;

public sealed record AuditEventDto(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    Guid? ActorUserId,
    string? ActorEmail,
    AuditAction Action,
    AuditResourceType ResourceType,
    Guid? ResourceId,
    string? Metadata);

public sealed record AuditEventPageDto(
    IReadOnlyList<AuditEventDto> Items,
    int Page,
    int PageSize,
    int TotalCount);
