using System.Text;
using System.Text.Json;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Tickets.Commands.UploadTicketAttachment;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class UploadTicketAttachmentCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ValidAttachment_StoresFileAndPersistsMetadata()
    {
        var userId = Guid.NewGuid();
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, userId, Now);
        var capturedAudit = (AuditEvent?)null;
        var dbContext = CreateDbContext(ticket, auditEvent => capturedAudit = auditEvent);
        var storage = new FakeAttachmentStorage();
        var handler = CreateHandler(dbContext, storage, userId);
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        var attachmentId = await handler.Handle(
            new UploadTicketAttachmentCommand(ticket.Id, "nota.txt", "text/plain", content.Length, content),
            CancellationToken.None);

        var attachment = Assert.Single(ticket.Attachments);
        Assert.Equal(attachmentId, attachment.Id);
        Assert.Equal("nota.txt", attachment.OriginalFileName);
        Assert.Equal("text/plain", attachment.ContentType);
        Assert.Equal(content.Length, attachment.SizeBytes);
        Assert.Equal(storage.SavedKey, attachment.StorageKey);
        Assert.Equal(Now, attachment.CreatedAtUtc);
        Assert.False(storage.DeleteCalled);
        Assert.NotNull(capturedAudit);
        Assert.Equal(AuditAction.TicketAttachmentUploaded, capturedAudit.Action);
        Assert.Contains(attachmentId.ToString(), capturedAudit.Metadata);
        Assert.Contains("text/plain", capturedAudit.Metadata);
        Assert.DoesNotContain("nota.txt", capturedAudit.Metadata);
        Assert.DoesNotContain("fileName", capturedAudit.Metadata);
        using var metadataDocument = JsonDocument.Parse(capturedAudit.Metadata!);
        var metadata = metadataDocument.RootElement;
        Assert.Equal(3, metadata.EnumerateObject().Count());
        Assert.Equal(attachmentId.ToString(), metadata.GetProperty("attachmentId").GetString());
        Assert.Equal("text/plain", metadata.GetProperty("contentType").GetString());
        Assert.Equal(content.Length.ToString(), metadata.GetProperty("sizeBytes").GetString());
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenPersistenceFails_DeletesStoredFile()
    {
        var userId = Guid.NewGuid();
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, userId, Now);
        var dbContext = CreateDbContext(ticket, failOnSave: true);
        var storage = new FakeAttachmentStorage();
        var handler = CreateHandler(dbContext, storage, userId);
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
            new UploadTicketAttachmentCommand(ticket.Id, "nota.txt", "text/plain", content.Length, content),
            CancellationToken.None));

        Assert.True(storage.DeleteCalled);
        Assert.Equal(storage.SavedKey, storage.DeletedKey);
    }

    [Fact]
    public async Task Handle_WhenTicketIsClosed_DeletesStoredFileWithoutPersistingOrAuditing()
    {
        var userId = Guid.NewGuid();
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, userId, Now);
        ticket.ChangeStatus(TicketStatus.Resolved, Now.AddHours(1), "Risolto.");
        ticket.ChangeStatus(TicketStatus.Closed, Now.AddHours(2));
        var dbContext = CreateDbContext(ticket);
        var storage = new FakeAttachmentStorage();
        var handler = CreateHandler(dbContext, storage, userId);
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new UploadTicketAttachmentCommand(ticket.Id, "nota.txt", "text/plain", content.Length, content),
            CancellationToken.None));

        Assert.True(storage.DeleteCalled);
        Assert.Equal(storage.SavedKey, storage.DeletedKey);
        dbContext.Verify(context => context.TicketAttachments.Add(It.IsAny<TicketAttachment>()), Times.Never);
        dbContext.Verify(context => context.AuditEvents.Add(It.IsAny<AuditEvent>()), Times.Never);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_OtherEndUser_ThrowsForbiddenWithoutStoringFile()
    {
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var ticket = Ticket.Create("VPN non funziona", "Errore di autenticazione.", TicketPriority.High, ownerId, Now);
        var dbContext = CreateDbContext(ticket);
        var storage = new FakeAttachmentStorage();
        var handler = CreateHandler(dbContext, storage, otherUserId);
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new UploadTicketAttachmentCommand(ticket.Id, "nota.txt", "text/plain", content.Length, content),
            CancellationToken.None));

        Assert.False(storage.SaveCalled);
        Assert.False(storage.DeleteCalled);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static UploadTicketAttachmentCommandHandler CreateHandler(
        Mock<IApplicationDbContext> dbContext,
        IAttachmentStorage storage,
        Guid userId)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(userId);
        currentUser.Setup(user => user.IsInRole(Roles.EndUser)).Returns(true);

        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now);

        return new UploadTicketAttachmentCommandHandler(dbContext.Object, currentUser.Object, clock.Object, storage);
    }

    private static Mock<IApplicationDbContext> CreateDbContext(
        Ticket ticket,
        Action<AuditEvent>? captureAuditEvent = null,
        bool failOnSave = false)
    {
        var queryable = new TestAsyncEnumerable<Ticket>(new[] { ticket });
        var query = (IQueryable<Ticket>)queryable;

        var dbSet = new Mock<DbSet<Ticket>>();
        dbSet.As<IQueryable<Ticket>>().Setup(set => set.Provider).Returns(query.Provider);
        dbSet.As<IQueryable<Ticket>>().Setup(set => set.Expression).Returns(query.Expression);
        dbSet.As<IQueryable<Ticket>>().Setup(set => set.ElementType).Returns(query.ElementType);
        dbSet.As<IQueryable<Ticket>>().Setup(set => set.GetEnumerator()).Returns(() => query.GetEnumerator());

        var attachmentDbSet = new Mock<DbSet<TicketAttachment>>();
        var auditDbSet = new Mock<DbSet<AuditEvent>>();
        if (captureAuditEvent is not null)
        {
            auditDbSet
                .Setup(set => set.Add(It.IsAny<AuditEvent>()))
                .Callback(captureAuditEvent);
        }

        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.SetupGet(context => context.Tickets).Returns(dbSet.Object);
        dbContext.SetupGet(context => context.TicketAttachments).Returns(attachmentDbSet.Object);
        dbContext.SetupGet(context => context.AuditEvents).Returns(auditDbSet.Object);

        if (failOnSave)
        {
            dbContext
                .Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Errore simulato."));
        }
        else
        {
            dbContext
                .Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);
        }

        return dbContext;
    }

    private sealed class FakeAttachmentStorage : IAttachmentStorage
    {
        public string SavedKey { get; private set; } = string.Empty;
        public string? DeletedKey { get; private set; }
        public bool SaveCalled { get; private set; }
        public bool DeleteCalled => DeletedKey is not null;

        public Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken)
        {
            SaveCalled = true;
            SavedKey = $"stored-{Guid.NewGuid():N}{fileExtension}";
            return Task.FromResult(SavedKey);
        }

        public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
            => Task.FromResult<Stream>(new MemoryStream());

        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
        {
            DeletedKey = storageKey;
            return Task.CompletedTask;
        }
    }
}
