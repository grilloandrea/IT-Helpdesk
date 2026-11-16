using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Tickets.Dtos;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Queries.GetTickets;

/// <summary>
/// Read model: returns the ticket queue. End users only see their own tickets,
/// technicians and admins see the whole queue.
/// </summary>
public sealed record GetTicketsQuery(
    TicketStatus? Status = null,
    TicketPriority? Priority = null,
    bool? AssignedToMe = null,
    string? Search = null) : IRequest<IReadOnlyList<TicketSummaryDto>>;

public sealed class GetTicketsQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IUserDirectory userDirectory)
    : IRequestHandler<GetTicketsQuery, IReadOnlyList<TicketSummaryDto>>
{
    public async Task<IReadOnlyList<TicketSummaryDto>> Handle(GetTicketsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per consultare i ticket.");

        var query = dbContext.Tickets.AsNoTracking();

        if (currentUser.IsInRole(Roles.EndUser))
        {
            query = query.Where(t => t.CreatedByUserId == userId);
        }

        if (request.AssignedToMe is true)
        {
            query = query.Where(t => t.AssignedToUserId == userId);
        }

        if (request.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (request.Priority is { } priority)
        {
            query = query.Where(t => t.Priority == priority);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(t =>
                t.Title.ToLower().Contains(term) ||
                t.Description.ToLower().Contains(term));
        }

        var tickets = await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(200)
            .ToListAsync(cancellationToken);

        var users = await LoadUsersAsync(tickets.Select(t => t.CreatedByUserId), tickets.Select(t => t.AssignedToUserId), cancellationToken);

        return tickets.Select(t => TicketMapping.ToSummary(t, users)).ToList();
    }

    private async Task<IReadOnlyDictionary<Guid, UserInfo>> LoadUsersAsync(
        IEnumerable<Guid> creators,
        IEnumerable<Guid?> assignees,
        CancellationToken cancellationToken)
    {
        var ids = creators
            .Concat(assignees.Where(id => id.HasValue).Select(id => id!.Value))
            .Distinct()
            .ToList();

        var users = await userDirectory.GetByIdsAsync(ids, cancellationToken);
        return users.ToDictionary(u => u.Id);
    }
}
