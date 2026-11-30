using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.UnitTests.Domain;

public class TicketAttachmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid TicketId = Guid.NewGuid();
    private static readonly Guid AuthorId = Guid.NewGuid();

    [Fact]
    public void Create_WithAllowedFile_ShouldSetMetadata()
    {
        var attachment = TicketAttachment.Create(
            TicketId,
            AuthorId,
            "screenshot.png",
            "image/png",
            2048,
            "2f8a4c1d9e7b4a6f8c3d5e1a9b7c4d2e.png",
            Now);

        Assert.Equal(TicketId, attachment.TicketId);
        Assert.Equal(AuthorId, attachment.AuthorUserId);
        Assert.Equal("screenshot.png", attachment.OriginalFileName);
        Assert.Equal("image/png", attachment.ContentType);
        Assert.Equal(2048, attachment.SizeBytes);
        Assert.Equal("2f8a4c1d9e7b4a6f8c3d5e1a9b7c4d2e.png", attachment.StorageKey);
        Assert.Equal(Now, attachment.CreatedAtUtc);
    }

    [Fact]
    public void Create_WithExecutableExtension_ShouldThrow()
    {
        Assert.Throws<DomainException>(() => TicketAttachment.Create(
            TicketId,
            AuthorId,
            "payload.exe",
            "application/octet-stream",
            1024,
            "storage-key.exe",
            Now));
    }

    [Fact]
    public void Create_WithMismatchedContentType_ShouldThrow()
    {
        Assert.Throws<DomainException>(() => TicketAttachment.Create(
            TicketId,
            AuthorId,
            "notes.txt",
            "application/pdf",
            1024,
            "storage-key.txt",
            Now));
    }

    [Fact]
    public void Create_WithOversizedFile_ShouldThrow()
    {
        Assert.Throws<DomainException>(() => TicketAttachment.Create(
            TicketId,
            AuthorId,
            "report.pdf",
            "application/pdf",
            TicketAttachment.MaxFileSizeBytes + 1,
            "storage-key.pdf",
            Now));
    }

    [Fact]
    public void Create_WithPathTraversalFileName_ShouldThrow()
    {
        Assert.Throws<DomainException>(() => TicketAttachment.Create(
            TicketId,
            AuthorId,
            "..\\secret.txt",
            "text/plain",
            10,
            "storage-key.txt",
            Now));
    }

    [Fact]
    public void Create_WithPathTraversalStorageKey_ShouldThrow()
    {
        Assert.Throws<DomainException>(() => TicketAttachment.Create(
            TicketId,
            AuthorId,
            "notes.txt",
            "text/plain",
            10,
            "..\\storage-key.txt",
            Now));
    }

    [Fact]
    public void AllowedExtensions_ShouldNotContainExecutables()
    {
        Assert.DoesNotContain(".exe", TicketAttachment.AllowedExtensions);
        Assert.DoesNotContain(".bat", TicketAttachment.AllowedExtensions);
        Assert.Contains(".pdf", TicketAttachment.AllowedExtensions);
    }
}
