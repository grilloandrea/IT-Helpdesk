using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Tickets.Commands.AddTicketComment;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class AddTicketCommentCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ClosedTicket_ThrowsWithoutAddingCommentAuditOrSaving()
    {
        var ownerId = Guid.NewGuid();
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, ownerId, Now);
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));
        var dbContext = CreateDbContext(ticket);

        var handler = CreateHandler(dbContext, ownerId);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new AddTicketCommentCommand(ticket.Id, "Commento su ticket chiuso."),
            CancellationToken.None));

        Assert.Empty(ticket.Comments);
        dbContext.Verify(context => context.TicketComments.Add(It.IsAny<TicketComment>()), Times.Never);
        dbContext.Verify(context => context.AuditEvents.Add(It.IsAny<AuditEvent>()), Times.Never);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_OpenTicket_AddsCommentAndAuditEvent()
    {
        var ownerId = Guid.NewGuid();
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, ownerId, Now);
        var capturedComment = (TicketComment?)null;
        var capturedAudit = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, comment => capturedComment = comment, audit => capturedAudit = audit);
        var handler = CreateHandler(dbContext, ownerId);

        var commentId = await handler.Handle(
            new AddTicketCommentCommand(ticket.Id, "Ho riprovato, stesso errore."),
            CancellationToken.None);

        Assert.Equal(commentId, capturedComment?.Id);
        Assert.Equal(ticket.Id, capturedComment?.TicketId);
        Assert.Equal(ownerId, capturedComment?.AuthorUserId);
        Assert.NotNull(capturedAudit);
        Assert.Equal(AuditAction.TicketCommentAdded, capturedAudit.Action);
        Assert.Equal(AuditResourceType.Ticket, capturedAudit.ResourceType);
        Assert.Equal(ticket.Id, capturedAudit.ResourceId);
        dbContext.Verify(context => context.TicketComments.Add(It.IsAny<TicketComment>()), Times.Once);
        dbContext.Verify(context => context.AuditEvents.Add(It.IsAny<AuditEvent>()), Times.Once);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static AddTicketCommentCommandHandler CreateHandler(Mock<IApplicationDbContext> dbContext, Guid userId)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(userId);
        currentUser.SetupGet(user => user.Email).Returns("utente@example.com");
        currentUser.Setup(user => user.IsInRole(Roles.EndUser)).Returns(true);

        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now.AddHours(3));

        return new AddTicketCommentCommandHandler(dbContext.Object, currentUser.Object, clock.Object);
    }

    private static Mock<IApplicationDbContext> CreateDbContext(
        Ticket ticket,
        Action<TicketComment>? captureComment = null,
        Action<AuditEvent>? captureAudit = null)
    {
        var queryable = new TestAsyncEnumerable<Ticket>(new[] { ticket });
        var query = (IQueryable<Ticket>)queryable;

        var ticketDbSet = new Mock<DbSet<Ticket>>();
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.Provider).Returns(query.Provider);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.Expression).Returns(query.Expression);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.ElementType).Returns(query.ElementType);
        ticketDbSet.As<IQueryable<Ticket>>().Setup(set => set.GetEnumerator()).Returns(() => query.GetEnumerator());

        var commentDbSet = new Mock<DbSet<TicketComment>>();
        if (captureComment is not null)
        {
            commentDbSet.Setup(set => set.Add(It.IsAny<TicketComment>())).Callback(captureComment);
        }

        var auditDbSet = new Mock<DbSet<AuditEvent>>();
        if (captureAudit is not null)
        {
            auditDbSet.Setup(set => set.Add(It.IsAny<AuditEvent>())).Callback(captureAudit);
        }

        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.SetupGet(context => context.Tickets).Returns(ticketDbSet.Object);
        dbContext.SetupGet(context => context.TicketComments).Returns(commentDbSet.Object);
        dbContext.SetupGet(context => context.AuditEvents).Returns(auditDbSet.Object);
        dbContext.Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return dbContext;
    }
}
