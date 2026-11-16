using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Tickets.Dtos;
using Helpdesk.Domain.Entities;

namespace Helpdesk.Application.Tickets;

public static class TicketMapping
{
    public static string UserName(Guid userId, IReadOnlyDictionary<Guid, UserInfo> users)
        => users.TryGetValue(userId, out var user) ? user.FullName : "Utente sconosciuto";

    public static TicketSummaryDto ToSummary(Ticket ticket, IReadOnlyDictionary<Guid, UserInfo> users)
        => new(
            ticket.Id,
            ticket.Title,
            ticket.Status,
            ticket.Priority,
            ticket.CreatedByUserId,
            UserName(ticket.CreatedByUserId, users),
            ticket.AssignedToUserId,
            ticket.AssignedToUserId is { } assignee ? UserName(assignee, users) : null,
            ticket.CreatedAtUtc,
            ticket.LastActivityAtUtc);

    public static TicketDto ToDto(Ticket ticket, IReadOnlyDictionary<Guid, UserInfo> users)
        => new(
            ticket.Id,
            ticket.Title,
            ticket.Description,
            ticket.Status,
            ticket.Priority,
            ticket.CreatedByUserId,
            UserName(ticket.CreatedByUserId, users),
            ticket.AssignedToUserId,
            ticket.AssignedToUserId is { } assignee ? UserName(assignee, users) : null,
            ticket.CreatedAtUtc,
            ticket.UpdatedAtUtc,
            ticket.LastActivityAtUtc,
            ticket.ResolutionNotes,
            ticket.Comments
                .OrderBy(c => c.CreatedAtUtc)
                .Select(c => new TicketCommentDto(
                    c.Id,
                    c.AuthorUserId,
                    UserName(c.AuthorUserId, users),
                    c.Body,
                    c.CreatedAtUtc))
                .ToList());
}
