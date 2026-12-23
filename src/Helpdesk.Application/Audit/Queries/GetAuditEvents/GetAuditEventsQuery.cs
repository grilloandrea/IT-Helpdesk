using FluentValidation;
using Helpdesk.Application.Audit.Dtos;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Audit.Queries.GetAuditEvents;

/// <summary>
/// Admin-only read model for the append-only audit trail. Results are always
/// paginated and capped to avoid unbounded responses.
/// </summary>
public sealed record GetAuditEventsQuery(
    AuditAction? Action = null,
    AuditResourceType? ResourceType = null,
    Guid? ActorUserId = null,
    Guid? ResourceId = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    int Page = 1,
    int PageSize = 50) : IRequest<AuditEventPageDto>;

public sealed class GetAuditEventsQueryValidator : AbstractValidator<GetAuditEventsQuery>
{
    public GetAuditEventsQueryValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1).WithMessage("La pagina deve essere almeno 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100).WithMessage("La dimensione pagina deve essere compresa tra 1 e 100.");

        RuleFor(x => x)
            .Must(x => !x.FromUtc.HasValue || !x.ToUtc.HasValue || x.FromUtc <= x.ToUtc)
            .WithMessage("La data iniziale non può essere successiva alla data finale.");
    }
}

public sealed class GetAuditEventsQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser)
    : IRequestHandler<GetAuditEventsQuery, AuditEventPageDto>
{
    public async Task<AuditEventPageDto> Handle(GetAuditEventsQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
        {
            throw new ForbiddenAccessException("Devi essere autenticato per consultare l'audit.");
        }

        if (!currentUser.IsInRole(Roles.Admin))
        {
            throw new ForbiddenAccessException("Solo un Admin può consultare l'audit.");
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = dbContext.AuditEvents.AsNoTracking();

        if (request.Action is { } action)
        {
            query = query.Where(auditEvent => auditEvent.Action == action);
        }

        if (request.ResourceType is { } resourceType)
        {
            query = query.Where(auditEvent => auditEvent.ResourceType == resourceType);
        }

        if (request.ActorUserId is { } actorUserId)
        {
            query = query.Where(auditEvent => auditEvent.ActorUserId == actorUserId);
        }

        if (request.ResourceId is { } resourceId)
        {
            query = query.Where(auditEvent => auditEvent.ResourceId == resourceId);
        }

        if (request.FromUtc is { } fromUtc)
        {
            query = query.Where(auditEvent => auditEvent.OccurredAtUtc >= fromUtc);
        }

        if (request.ToUtc is { } toUtc)
        {
            query = query.Where(auditEvent => auditEvent.OccurredAtUtc <= toUtc);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var skip = ((long)page - 1) * pageSize;

        IReadOnlyList<AuditEventDto> items;
        if (skip >= totalCount)
        {
            items = [];
        }
        else
        {
            var events = await query
                .OrderByDescending(auditEvent => auditEvent.OccurredAtUtc)
                .ThenByDescending(auditEvent => auditEvent.Id)
                .Skip((int)skip)
                .Take(pageSize)
                .ToListAsync(cancellationToken);
            items = events.Select(AuditEventMapping.ToDto).ToList();
        }

        return new AuditEventPageDto(
            items,
            page,
            pageSize,
            totalCount);
    }
}
