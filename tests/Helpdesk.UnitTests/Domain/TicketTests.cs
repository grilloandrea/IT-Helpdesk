using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.UnitTests.Domain;

public class TicketTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Create_ShouldStartAsNew_AndSetTimestamps()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);

        Assert.Equal(TicketStatus.New, ticket.Status);
        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.Equal(UserId, ticket.CreatedByUserId);
        Assert.Null(ticket.AssignedToUserId);
        Assert.Equal(Now, ticket.CreatedAtUtc);
        Assert.Equal(Now, ticket.LastActivityAtUtc);
    }

    [Fact]
    public void AssignTo_ShouldMoveTicketToInProgress()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);
        var technicianId = Guid.NewGuid();

        ticket.AssignTo(technicianId, Now.AddHours(1));

        Assert.Equal(technicianId, ticket.AssignedToUserId);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(Now.AddHours(1), ticket.LastActivityAtUtc);
    }

    [Fact]
    public void ChangeStatus_ToResolvedWithoutNotes_ShouldThrow()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);

        Assert.Throws<DomainException>(() =>
            ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1)));
    }

    [Fact]
    public void AddComment_ShouldUpdateLastActivity()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);

        var comment = ticket.AddComment(UserId, "Ho riprovato, stesso errore.", Now.AddMinutes(30));

        Assert.Single(ticket.Comments);
        Assert.Equal("Ho riprovato, stesso errore.", comment.Body);
        Assert.Equal(Now.AddMinutes(30), ticket.LastActivityAtUtc);
    }

    [Fact]
    public void ClosedTicket_CannotReceiveComments()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);
        ticket.AddComment(UserId, "Ho riprovato, stesso errore.", Now.AddMinutes(30));
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));
        var updatedAt = ticket.UpdatedAtUtc;
        var lastActivityAt = ticket.LastActivityAtUtc;

        var exception = Assert.Throws<DomainException>(() =>
            ticket.AddComment(UserId, "Commento tardivo.", Now.AddHours(3)));

        Assert.Equal("Non è possibile commentare un ticket chiuso.", exception.Message);
        Assert.Single(ticket.Comments);
        Assert.Equal(updatedAt, ticket.UpdatedAtUtc);
        Assert.Equal(lastActivityAt, ticket.LastActivityAtUtc);
    }

    [Fact]
    public void ClosedTicket_CannotBeAssigned()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));
        var updatedAt = ticket.UpdatedAtUtc;

        Assert.Throws<DomainException>(() => ticket.AssignTo(Guid.NewGuid(), Now.AddHours(3)));

        Assert.Null(ticket.AssignedToUserId);
        Assert.Equal(updatedAt, ticket.UpdatedAtUtc);
    }

    [Fact]
    public void ClosedTicket_CannotBeChanged()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));

        Assert.Throws<DomainException>(() =>
            ticket.ChangeStatus(TicketStatus.InProgress, Now.AddHours(3)));
    }

    [Fact]
    public void AddAttachment_ShouldRegisterAttachmentAndUpdateLastActivity()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);

        var attachment = ticket.AddAttachment(
            UserId,
            "errore.log",
            "text/plain",
            128,
            "storage-key.log",
            Now.AddMinutes(15));

        Assert.Single(ticket.Attachments);
        Assert.Equal(attachment.Id, ticket.Attachments.Single().Id);
        Assert.Equal(Now.AddMinutes(15), ticket.LastActivityAtUtc);
    }

    [Fact]
    public void ClosedTicket_CannotReceiveAttachments()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));

        Assert.Throws<DomainException>(() => ticket.AddAttachment(
            UserId,
            "errore.log",
            "text/plain",
            128,
            "storage-key.log",
            Now.AddHours(3)));
    }

    [Fact]
    public void ChangeStatus_ToClosedWithoutNotes_ShouldThrow()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);

        Assert.Throws<DomainException>(() =>
            ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(1)));
    }

    [Fact]
    public void ChangeStatus_ToSameStatus_IsIdempotentAndKeepsNotesAndTimestamps()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        var updatedAt = ticket.UpdatedAtUtc;
        var lastActivityAt = ticket.LastActivityAtUtc;

        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(2), "Note diverse.");

        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.Equal("Risolto.", ticket.ResolutionNotes);
        Assert.Equal(updatedAt, ticket.UpdatedAtUtc);
        Assert.Equal(lastActivityAt, ticket.LastActivityAtUtc);
    }

    [Fact]
    public void ResolvedTicket_CanBeReopened()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");

        ticket.ChangeStatus(TicketStatus.InProgress, Now.AddHours(2));

        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(Now.AddHours(2), ticket.LastActivityAtUtc);
        Assert.Equal("Risolto.", ticket.ResolutionNotes);
    }

    [Fact]
    public void ClosedTicket_ChangeStatusToClosed_IsNoOp()
    {
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, UserId, Now);
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));
        var updatedAt = ticket.UpdatedAtUtc;
        var lastActivityAt = ticket.LastActivityAtUtc;

        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(3), "Nota ignorata.");

        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal("Risolto.", ticket.ResolutionNotes);
        Assert.Equal(updatedAt, ticket.UpdatedAtUtc);
        Assert.Equal(lastActivityAt, ticket.LastActivityAtUtc);
    }
}
