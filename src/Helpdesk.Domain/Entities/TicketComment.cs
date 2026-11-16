using Helpdesk.Domain.Common;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.Domain.Entities;

public class TicketComment : Entity
{
    public Guid TicketId { get; private set; }
    public Guid AuthorUserId { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public Ticket? Ticket { get; private set; }

    private TicketComment()
    {
        // Required by EF Core.
    }

    private TicketComment(Guid ticketId, Guid authorUserId, string body, DateTimeOffset now)
    {
        if (ticketId == Guid.Empty)
        {
            throw new DomainException("Il ticket del commento è obbligatorio.");
        }

        if (authorUserId == Guid.Empty)
        {
            throw new DomainException("L'autore del commento è obbligatorio.");
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new DomainException("Il commento non può essere vuoto.");
        }

        TicketId = ticketId;
        AuthorUserId = authorUserId;
        Body = body.Trim();
        CreatedAtUtc = now;
    }

    public static TicketComment Create(Guid ticketId, Guid authorUserId, string body, DateTimeOffset now)
        => new(ticketId, authorUserId, body, now);
}
