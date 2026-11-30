using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Tickets.Dtos;
using Helpdesk.Domain.Entities;

namespace Helpdesk.Application.Tickets;

public static class TicketAttachmentMapping
{
    public static TicketAttachmentDto ToDto(
        TicketAttachment attachment,
        IReadOnlyDictionary<Guid, UserInfo> users)
        => new(
            attachment.Id,
            attachment.TicketId,
            attachment.AuthorUserId,
            TicketMapping.UserName(attachment.AuthorUserId, users),
            attachment.OriginalFileName,
            attachment.ContentType,
            attachment.SizeBytes,
            attachment.CreatedAtUtc);
}
