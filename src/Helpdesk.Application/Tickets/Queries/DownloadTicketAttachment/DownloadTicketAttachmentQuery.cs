using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Tickets.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Queries.DownloadTicketAttachment;

/// <summary>
/// Loads an attachment stream after applying the same visibility rules used
/// by the other ticket endpoints.
/// </summary>
public sealed record DownloadTicketAttachmentQuery(Guid TicketId, Guid AttachmentId)
    : IRequest<TicketAttachmentDownloadDto>;

public sealed class DownloadTicketAttachmentQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IAttachmentStorage attachmentStorage)
    : IRequestHandler<DownloadTicketAttachmentQuery, TicketAttachmentDownloadDto>
{
    public async Task<TicketAttachmentDownloadDto> Handle(
        DownloadTicketAttachmentQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per scaricare gli allegati.");

        var attachment = await dbContext.TicketAttachments
            .AsNoTracking()
            .Include(item => item.Ticket)
            .FirstOrDefaultAsync(
                item => item.Id == request.AttachmentId && item.TicketId == request.TicketId,
                cancellationToken)
            ?? throw new NotFoundException("Allegato non trovato.");

        var ticket = attachment.Ticket
            ?? throw new NotFoundException("Ticket non trovato.");

        TicketAccess.EnsureCanAccess(ticket, userId, currentUser);

        var content = await attachmentStorage.OpenReadAsync(attachment.StorageKey, cancellationToken);

        return new TicketAttachmentDownloadDto(
            attachment.OriginalFileName,
            attachment.ContentType,
            attachment.SizeBytes,
            content);
    }
}
