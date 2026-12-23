using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Tickets.Commands.AssignTicket;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class AssignTicketCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_UnknownTechnician_ThrowsWithoutAuditOrSaving()
    {
        var ticket = NewTicket();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, auditEvent => captured = auditEvent);
        var userDirectory = new Mock<IUserDirectory>();
        userDirectory
            .Setup(directory => directory.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserInfo?)null);
        var handler = CreateHandler(dbContext, userDirectory.Object);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new AssignTicketCommand(ticket.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Null(captured);
        Assert.Null(ticket.AssignedToUserId);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_NonTechnicianUser_ThrowsWithoutAuditOrSaving()
    {
        var ticket = NewTicket();
        var userId = Guid.NewGuid();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, auditEvent => captured = auditEvent);
        var userDirectory = new Mock<IUserDirectory>();
        userDirectory
            .Setup(directory => directory.FindByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserInfo(userId, "utente@example.com", "Mario", "Rossi", "QA", [Roles.EndUser]));
        var handler = CreateHandler(dbContext, userDirectory.Object);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new AssignTicketCommand(ticket.Id, userId),
            CancellationToken.None));

        Assert.Null(captured);
        Assert.Null(ticket.AssignedToUserId);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ClosedTicket_ThrowsWithoutAuditOrSaving()
    {
        var ticket = NewTicket();
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));
        var technicianId = Guid.NewGuid();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, auditEvent => captured = auditEvent);
        var userDirectory = new Mock<IUserDirectory>();
        userDirectory
            .Setup(directory => directory.FindByIdAsync(technicianId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserInfo(technicianId, "tecnico@example.com", "Tizio", "Tecnico", "IT", [Roles.Technician]));
        var handler = CreateHandler(dbContext, userDirectory.Object);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new AssignTicketCommand(ticket.Id, technicianId),
            CancellationToken.None));

        Assert.Null(captured);
        Assert.Null(ticket.AssignedToUserId);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Ticket NewTicket()
        => Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, Guid.NewGuid(), Now);

    private static AssignTicketCommandHandler CreateHandler(
        Mock<IApplicationDbContext> dbContext,
        IUserDirectory userDirectory)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(Guid.NewGuid());
        currentUser.SetupGet(user => user.Email).Returns("admin@example.com");

        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now.AddHours(1));

        return new AssignTicketCommandHandler(dbContext.Object, currentUser.Object, userDirectory, clock.Object);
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
        auditDbSet.Setup(set => set.Add(It.IsAny<AuditEvent>())).Callback(captureAuditEvent);

        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.SetupGet(context => context.Tickets).Returns(ticketDbSet.Object);
        dbContext.SetupGet(context => context.AuditEvents).Returns(auditDbSet.Object);
        dbContext.Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return dbContext;
    }
}
