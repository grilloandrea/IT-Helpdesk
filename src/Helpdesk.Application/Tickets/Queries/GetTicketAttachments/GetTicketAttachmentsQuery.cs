using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Tickets.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Queries.GetTicketAttachments;

/// <summary>
/// Returns the attachment metadata visible to the current user. The binary
/// content is not included; use the download endpoint for that.
/// </summary>
public sealed record GetTicketAttachmentsQuery(Guid TicketId) : IRequest<IReadOnlyList<TicketAttachmentDto>>;

public sealed class GetTicketAttachmentsQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IUserDirectory userDirectory)
    : IRequestHandler<GetTicketAttachmentsQuery, IReadOnlyList<TicketAttachmentDto>>
{
    public async Task<IReadOnlyList<TicketAttachmentDto>> Handle(
        GetTicketAttachmentsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per consultare gli allegati.");

        var ticket = await dbContext.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw new NotFoundException("Ticket non trovato.");

        TicketAccess.EnsureCanAccess(ticket, userId, currentUser);

        var attachments = await dbContext.TicketAttachments
            .AsNoTracking()
            .Where(attachment => attachment.TicketId == request.TicketId)
            .OrderByDescending(attachment => attachment.CreatedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        IReadOnlyList<UserInfo> authors = await userDirectory.GetByIdsAsync(
            attachments.Select(attachment => attachment.AuthorUserId).Distinct(),
            cancellationToken);

        var users = authors.ToDictionary(user => user.Id);

        return attachments
            .Select(attachment => TicketAttachmentMapping.ToDto(attachment, users))
            .ToList();
    }
}
