using Helpdesk.Domain.Common;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.Domain.Entities;

public class Ticket : Entity
{
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public TicketStatus Status { get; private set; }
    public TicketPriority Priority { get; private set; }

    public Guid CreatedByUserId { get; private set; }
    public Guid? AssignedToUserId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    /// <summary>
    /// Updated every time somebody interacts with the ticket. The worker uses
    /// this value to close tickets that have been inactive for too long.
    /// </summary>
    public DateTimeOffset LastActivityAtUtc { get; private set; }

    public string? ResolutionNotes { get; private set; }

    public ICollection<TicketComment> Comments { get; private set; } = new List<TicketComment>();
    public ICollection<TicketAttachment> Attachments { get; private set; } = new List<TicketAttachment>();

    private Ticket()
    {
        // Required by EF Core.
    }

    private Ticket(string title, string description, TicketPriority priority, Guid createdByUserId, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Il titolo del ticket è obbligatorio.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new DomainException("La descrizione del ticket è obbligatoria.");
        }

        Title = title.Trim();
        Description = description.Trim();
        Priority = priority;
        Status = TicketStatus.New;
        CreatedByUserId = createdByUserId;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
        LastActivityAtUtc = now;
    }

    public static Ticket Create(string title, string description, TicketPriority priority, Guid createdByUserId, DateTimeOffset now)
        => new(title, description, priority, createdByUserId, now);

    /// <summary>
    /// Assigns the ticket to a technician. Assigning a ticket moves it to
    /// "InProgress" (the classic helpdesk queue workflow).
    /// </summary>
    public void AssignTo(Guid technicianUserId, DateTimeOffset now)
    {
        if (technicianUserId == Guid.Empty)
        {
            throw new DomainException("Il tecnico da assegnare è obbligatorio.");
        }

        if (Status is TicketStatus.Closed)
        {
            throw new DomainException("Non è possibile assegnare un ticket chiuso.");
        }

        AssignedToUserId = technicianUserId;
        if (Status is TicketStatus.New)
        {
            Status = TicketStatus.InProgress;
        }

        Touch(now);
    }

    public void ChangeStatus(TicketStatus status, DateTimeOffset now, string? resolutionNotes = null)
    {
        if (Status == status)
        {
            return;
        }

        if (Status is TicketStatus.Closed)
        {
            throw new DomainException("Un ticket chiuso non può essere modificato.");
        }

        if (status is TicketStatus.Resolved or TicketStatus.Closed && string.IsNullOrWhiteSpace(resolutionNotes) && string.IsNullOrWhiteSpace(ResolutionNotes))
        {
            throw new DomainException("Per risolvere o chiudere un ticket è necessario indicare le note di risoluzione.");
        }

        Status = status;

        if (!string.IsNullOrWhiteSpace(resolutionNotes))
        {
            ResolutionNotes = resolutionNotes.Trim();
        }

        Touch(now);
    }

    public TicketComment AddComment(Guid authorUserId, string body, DateTimeOffset now)
    {
        if (Status is TicketStatus.Closed)
        {
            throw new DomainException("Non è possibile commentare un ticket chiuso.");
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new DomainException("Il commento non può essere vuoto.");
        }

        var comment = TicketComment.Create(Id, authorUserId, body, now);
        Comments.Add(comment);
        Touch(now);
        return comment;
    }

    /// <summary>
    /// Registers a file attachment on the ticket. Closed tickets cannot receive
    /// new files; the attachment metadata is validated by the entity itself.
    /// </summary>
    public TicketAttachment AddAttachment(
        Guid authorUserId,
        string originalFileName,
        string contentType,
        long sizeBytes,
        string storageKey,
        DateTimeOffset now)
    {
        if (Status is TicketStatus.Closed)
        {
            throw new DomainException("Non è possibile allegare file a un ticket chiuso.");
        }

        var attachment = TicketAttachment.Create(
            Id,
            authorUserId,
            originalFileName,
            contentType,
            sizeBytes,
            storageKey,
            now);

        Attachments.Add(attachment);
        Touch(now);
        return attachment;
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAtUtc = now;
        LastActivityAtUtc = now;
    }
}
