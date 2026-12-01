using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Tickets.Commands.CreateTicket;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class CreateTicketCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ValidTicket_AddsAuditEventWithoutSensitiveContent()
    {
        var userId = Guid.NewGuid();
        var captured = (AuditEvent?)null;

        var ticketDbSet = new Mock<DbSet<Ticket>>();
        var auditDbSet = new Mock<DbSet<AuditEvent>>();
        auditDbSet
            .Setup(set => set.Add(It.IsAny<AuditEvent>()))
            .Callback<AuditEvent>(auditEvent => captured = auditEvent);

        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.SetupGet(context => context.Tickets).Returns(ticketDbSet.Object);
        dbContext.SetupGet(context => context.AuditEvents).Returns(auditDbSet.Object);
        dbContext.Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(userId);
        currentUser.SetupGet(user => user.Email).Returns("utente@example.com");

        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now);

        var handler = new CreateTicketCommandHandler(dbContext.Object, currentUser.Object, clock.Object);

        var ticketId = await handler.Handle(
            new CreateTicketCommand("VPN non funziona", "Descrizione con dati riservati", TicketPriority.High),
            CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal(AuditAction.TicketCreated, captured.Action);
        Assert.Equal(AuditResourceType.Ticket, captured.ResourceType);
        Assert.Equal(ticketId, captured.ResourceId);
        Assert.Equal(userId, captured.ActorUserId);
        Assert.Equal("utente@example.com", captured.ActorEmail);
        Assert.Equal(Now, captured.OccurredAtUtc);
        Assert.Contains("\"priority\":\"High\"", captured.Metadata);
        Assert.DoesNotContain("Descrizione con dati riservati", captured.Metadata);
    }
}
