using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Tickets.Commands.CloseInactiveTickets;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Worker.Services;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class CloseInactiveTicketsCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Cutoff = Now.AddDays(-30);
    private const string AutomaticNote = "Chiuso automaticamente dal sistema per inattività prolungata.";

    [Fact]
    public async Task Handle_TicketExactlyOnCutoff_IsNotClosed_AndTicketBeyondCutoffIsClosed()
    {
        var justBeyond = NewTicket("Oltre il cutoff", Cutoff.AddSeconds(-1));
        var exactlyOnCutoff = NewTicket("Esattamente sul cutoff", Cutoff);
        var recent = NewTicket("Recente", Now.AddDays(-10));
        var closed = NewTicket("Già chiuso", Now.AddDays(-40));
        closed.ChangeStatus(TicketStatus.Resolved, Now.AddDays(-39), "Risolto manualmente.");
        closed.ChangeStatus(TicketStatus.Closed, Now.AddDays(-38));

        var auditEvents = new List<AuditEvent>();
        var dbContext = CreateDbContext([justBeyond, exactlyOnCutoff, recent, closed], auditEvents);
        var handler = CreateHandler(dbContext);

        var closedCount = await handler.Handle(
            new CloseInactiveTicketsCommand(30),
            CancellationToken.None);

        Assert.Equal(1, closedCount);
        Assert.Equal(TicketStatus.Closed, justBeyond.Status);
        Assert.Equal(AutomaticNote, justBeyond.ResolutionNotes);
        Assert.Equal(Now, justBeyond.UpdatedAtUtc);
        Assert.Equal(Now, justBeyond.LastActivityAtUtc);

        Assert.Equal(TicketStatus.New, exactlyOnCutoff.Status);
        Assert.Null(exactlyOnCutoff.ResolutionNotes);
        Assert.Equal(exactlyOnCutoff.CreatedAtUtc, exactlyOnCutoff.UpdatedAtUtc);

        Assert.Equal(TicketStatus.New, recent.Status);
        Assert.Null(recent.ResolutionNotes);

        Assert.Equal(TicketStatus.Closed, closed.Status);
        Assert.Equal("Risolto manualmente.", closed.ResolutionNotes);
        Assert.Equal(Now.AddDays(-38), closed.UpdatedAtUtc);

        var auditEvent = Assert.Single(auditEvents);
        Assert.Equal(justBeyond.Id, auditEvent.ResourceId);
        Assert.Equal(AuditAction.TicketStatusChanged, auditEvent.Action);
        Assert.Equal(AuditResourceType.Ticket, auditEvent.ResourceType);
        Assert.Null(auditEvent.ActorUserId);
        Assert.Equal("system@helpdesk.local", auditEvent.ActorEmail);
        Assert.Equal(Now, auditEvent.OccurredAtUtc);
        Assert.Contains("\"fromStatus\":\"New\"", auditEvent.Metadata);
        Assert.Contains("\"toStatus\":\"Closed\"", auditEvent.Metadata);
        Assert.Contains("\"reason\":\"inactive\"", auditEvent.Metadata);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ResolvedTicketWithExistingNotes_PreservesResolutionNotes()
    {
        var ticket = NewTicket("Ticket risolto", Now.AddDays(-40));
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddDays(-39), "Nota di risoluzione manuale.");
        var auditEvents = new List<AuditEvent>();
        var dbContext = CreateDbContext([ticket], auditEvents);
        var handler = CreateHandler(dbContext);

        var closedCount = await handler.Handle(
            new CloseInactiveTicketsCommand(30),
            CancellationToken.None);

        Assert.Equal(1, closedCount);
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal("Nota di risoluzione manuale.", ticket.ResolutionNotes);
        var auditEvent = Assert.Single(auditEvents);
        Assert.Contains("\"fromStatus\":\"Resolved\"", auditEvent.Metadata);
        Assert.Contains("\"toStatus\":\"Closed\"", auditEvent.Metadata);
    }

    [Fact]
    public async Task Handle_ReopenedTicketWithExistingNotes_PreservesResolutionNotes()
    {
        var ticket = NewTicket("Ticket riaperto", Now.AddDays(-40));
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddDays(-39), "Nota esistente.");
        ticket.ChangeStatus(TicketStatus.InProgress, Now.AddDays(-38));
        var auditEvents = new List<AuditEvent>();
        var dbContext = CreateDbContext([ticket], auditEvents);
        var handler = CreateHandler(dbContext);

        var closedCount = await handler.Handle(
            new CloseInactiveTicketsCommand(30),
            CancellationToken.None);

        Assert.Equal(1, closedCount);
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal("Nota esistente.", ticket.ResolutionNotes);
    }

    [Fact]
    public async Task Handle_NonResolvedTicketsWithoutNotes_AddsAutomaticNote()
    {
        var newTicket = NewTicket("Nuovo", Now.AddDays(-40));
        var inProgressTicket = NewTicket("In lavorazione", Now.AddDays(-40));
        inProgressTicket.AssignTo(Guid.NewGuid(), Now.AddDays(-39));
        var waitingTicket = NewTicket("In attesa", Now.AddDays(-40));
        waitingTicket.ChangeStatus(TicketStatus.WaitingForUser, Now.AddDays(-39));
        var auditEvents = new List<AuditEvent>();
        var dbContext = CreateDbContext([newTicket, inProgressTicket, waitingTicket], auditEvents);
        var handler = CreateHandler(dbContext);

        var closedCount = await handler.Handle(
            new CloseInactiveTicketsCommand(30),
            CancellationToken.None);

        Assert.Equal(3, closedCount);
        Assert.Equal(TicketStatus.Closed, newTicket.Status);
        Assert.Equal(TicketStatus.Closed, inProgressTicket.Status);
        Assert.Equal(TicketStatus.Closed, waitingTicket.Status);
        Assert.Equal(AutomaticNote, newTicket.ResolutionNotes);
        Assert.Equal(AutomaticNote, inProgressTicket.ResolutionNotes);
        Assert.Equal(AutomaticNote, waitingTicket.ResolutionNotes);
        Assert.Equal(3, auditEvents.Count);
    }

    [Fact]
    public async Task Handle_SecondExecution_DoesNotCloseOrAuditAgain()
    {
        var ticket = NewTicket("Ticket inattivo", Now.AddDays(-40));
        var auditEvents = new List<AuditEvent>();
        var dbContext = CreateDbContext([ticket], auditEvents);
        var handler = CreateHandler(dbContext);

        var firstRun = await handler.Handle(new CloseInactiveTicketsCommand(30), CancellationToken.None);
        var secondRun = await handler.Handle(new CloseInactiveTicketsCommand(30), CancellationToken.None);

        Assert.Equal(1, firstRun);
        Assert.Equal(0, secondRun);
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Single(auditEvents);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Ticket NewTicket(string title, DateTimeOffset createdAt)
        => Ticket.Create(title, "Descrizione del ticket.", TicketPriority.Medium, Guid.NewGuid(), createdAt);

    private static CloseInactiveTicketsCommandHandler CreateHandler(Mock<IApplicationDbContext> dbContext)
    {
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now);

        return new CloseInactiveTicketsCommandHandler(
            dbContext.Object,
            new SystemCurrentUserService(),
            clock.Object);
    }

    private static Mock<IApplicationDbContext> CreateDbContext(
        IEnumerable<Ticket> tickets,
        List<AuditEvent> auditEvents)
    {
        var queryable = new TestAsyncEnumerable<Ticket>(tickets);
        var query = (IQueryable<Ticket>)queryable;

        var ticketDbSet = new Mock<DbSet<Ticket>>();
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.Provider).Returns(query.Provider);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.Expression).Returns(query.Expression);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.ElementType).Returns(query.ElementType);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.GetEnumerator()).Returns(() => query.GetEnumerator());

        var auditDbSet = new Mock<DbSet<AuditEvent>>();
        auditDbSet
            .Setup(set => set.Add(It.IsAny<AuditEvent>()))
            .Callback<AuditEvent>(auditEvents.Add);

        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.SetupGet(context => context.Tickets).Returns(ticketDbSet.Object);
        dbContext.SetupGet(context => context.AuditEvents).Returns(auditDbSet.Object);
        dbContext
            .Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        return dbContext;
    }
}
