using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Tickets.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Queries.GetTicketById;

public sealed record GetTicketByIdQuery(Guid Id) : IRequest<TicketDto>;

public sealed class GetTicketByIdQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IUserDirectory userDirectory)
    : IRequestHandler<GetTicketByIdQuery, TicketDto>
{
    public async Task<TicketDto> Handle(GetTicketByIdQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per consultare il ticket.");

        var ticket = await dbContext.Tickets
            .AsNoTracking()
            .Include(t => t.Comments)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Ticket non trovato.");

        TicketAccess.EnsureCanAccess(ticket, userId, currentUser);

        var ids = new List<Guid> { ticket.CreatedByUserId };
        if (ticket.AssignedToUserId is { } assignee)
        {
            ids.Add(assignee);
        }

        ids.AddRange(ticket.Comments.Select(c => c.AuthorUserId));

        IReadOnlyList<UserInfo> users = await userDirectory.GetByIdsAsync(ids.Distinct(), cancellationToken);

        return TicketMapping.ToDto(ticket, users.ToDictionary(u => u.Id));
    }
}
