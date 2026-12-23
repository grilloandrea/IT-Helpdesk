using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Tickets.Commands.UpdateTicketStatus;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class UpdateTicketStatusCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ChangedStatus_AddsAuditEvent()
    {
        var ticket = NewTicket();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext);

        await handler.Handle(
            new UpdateTicketStatusCommand(ticket.Id, TicketStatus.Resolved, "Risolto."),
            CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal(AuditAction.TicketStatusChanged, captured.Action);
        Assert.Equal(ticket.Id, captured.ResourceId);
        Assert.Contains("\"fromStatus\":\"New\"", captured.Metadata);
        Assert.Contains("\"toStatus\":\"Resolved\"", captured.Metadata);
    }

    [Fact]
    public async Task Handle_SameStatus_DoesNotAddAuditEvent()
    {
        var ticket = NewTicket();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext);

        await handler.Handle(
            new UpdateTicketStatusCommand(ticket.Id, TicketStatus.New),
            CancellationToken.None);

        Assert.Null(captured);
    }

    [Fact]
    public async Task Handle_ClosedTicketChangeStatus_ThrowsWithoutAuditOrSaving()
    {
        var ticket = NewTicket();
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new UpdateTicketStatusCommand(ticket.Id, TicketStatus.InProgress),
            CancellationToken.None));

        Assert.Null(captured);
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_SameStatus_LeavesNotesAndTimestampsUnchanged()
    {
        var ticket = NewTicket();
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        var updatedAt = ticket.UpdatedAtUtc;
        var lastActivityAt = ticket.LastActivityAtUtc;
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext, Now.AddHours(5));

        await handler.Handle(
            new UpdateTicketStatusCommand(ticket.Id, TicketStatus.Resolved, "Note diverse."),
            CancellationToken.None);

        Assert.Null(captured);
        Assert.Equal("Risolto.", ticket.ResolutionNotes);
        Assert.Equal(updatedAt, ticket.UpdatedAtUtc);
        Assert.Equal(lastActivityAt, ticket.LastActivityAtUtc);
    }

    private static Ticket NewTicket()
        => Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, Guid.NewGuid(), Now);

    private static UpdateTicketStatusCommandHandler CreateHandler(
        Mock<IApplicationDbContext> dbContext,
        DateTimeOffset? now = null)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(Guid.NewGuid());
        currentUser.SetupGet(user => user.Email).Returns("tecnico@example.com");

        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(now ?? Now.AddHours(1));

        return new UpdateTicketStatusCommandHandler(dbContext.Object, currentUser.Object, clock.Object);
    }

    private static Mock<IApplicationDbContext> CreateDbContext(
        Ticket ticket,
        Action<AuditEvent> captureAuditEvent)
    {
        var queryable = new TestAsyncEnumerable<Ticket>(new[] { ticket });
        var query = (IQueryable<Ticket>)queryable;

        var ticketDbSet = new Mock<DbSet<Ticket>>();
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.Provider).Returns(query.Provider);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.Expression).Returns(query.Expression);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.ElementType).Returns(query.ElementType);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.GetEnumerator()).Returns(() => query.GetEnumerator());

        var auditDbSet = new Mock<DbSet<AuditEvent>>();
        auditDbSet
            .Setup(set => set.Add(It.IsAny<AuditEvent>()))
            .Callback(captureAuditEvent);

        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.SetupGet(context => context.Tickets).Returns(ticketDbSet.Object);
        dbContext.SetupGet(context => context.AuditEvents).Returns(auditDbSet.Object);
        dbContext.Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return dbContext;
    }
}
