using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.UnitTests.Domain;

public class AuditEventTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid ActorId = Guid.NewGuid();
    private static readonly Guid ResourceId = Guid.NewGuid();

    [Fact]
    public void Create_WithValidData_SetsFields()
    {
        var auditEvent = AuditEvent.Create(
            Now,
            ActorId,
            "  admin@helpdesk.local  ",
            AuditAction.TicketCreated,
            AuditResourceType.Ticket,
            ResourceId,
            "{\"priority\":\"High\"}");

        Assert.Equal(Now, auditEvent.OccurredAtUtc);
        Assert.Equal(ActorId, auditEvent.ActorUserId);
        Assert.Equal("admin@helpdesk.local", auditEvent.ActorEmail);
        Assert.Equal(AuditAction.TicketCreated, auditEvent.Action);
        Assert.Equal(AuditResourceType.Ticket, auditEvent.ResourceType);
        Assert.Equal(ResourceId, auditEvent.ResourceId);
        Assert.Equal("{\"priority\":\"High\"}", auditEvent.Metadata);
    }

    [Fact]
    public void Create_WithoutTimestamp_ShouldThrow()
    {
        Assert.Throws<DomainException>(() => AuditEvent.Create(
            default,
            ActorId,
            "admin@helpdesk.local",
            AuditAction.TicketCreated,
            AuditResourceType.Ticket,
            ResourceId));
    }

    [Fact]
    public void Create_WithoutResourceIdForTicket_ShouldThrow()
    {
        Assert.Throws<DomainException>(() => AuditEvent.Create(
            Now,
            ActorId,
            "admin@helpdesk.local",
            AuditAction.TicketCreated,
            AuditResourceType.Ticket,
            null));
    }

    [Fact]
    public void Create_WithoutResourceIdForAuthentication_IsAllowed()
    {
        var auditEvent = AuditEvent.Create(
            Now,
            null,
            "unknown@example.com",
            AuditAction.LoginFailed,
            AuditResourceType.Authentication,
            null);

        Assert.Null(auditEvent.ResourceId);
        Assert.Equal(AuditAction.LoginFailed, auditEvent.Action);
    }

    [Fact]
    public void Create_WithOversizedMetadata_ShouldThrow()
    {
        Assert.Throws<DomainException>(() => AuditEvent.Create(
            Now,
            ActorId,
            "admin@helpdesk.local",
            AuditAction.TicketCreated,
            AuditResourceType.Ticket,
            ResourceId,
            new string('x', AuditEvent.MaxMetadataLength + 1)));
    }
}
