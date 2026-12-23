using System.Text;
using Helpdesk.Application.Tickets.Commands.UploadTicketAttachment;
using Helpdesk.Domain.Entities;

namespace Helpdesk.UnitTests.Application;

public class UploadTicketAttachmentCommandValidatorTests
{
    private readonly UploadTicketAttachmentCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_ShouldPass()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        var result = _validator.Validate(NewCommand(content, "nota.txt", "text/plain", content.Length));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void UnsupportedExtension_ShouldFail()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        var result = _validator.Validate(NewCommand(content, "payload.exe", "application/octet-stream", content.Length));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void MismatchedContentType_ShouldFail()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        var result = _validator.Validate(NewCommand(content, "nota.txt", "application/pdf", content.Length));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void EmptyFile_ShouldFail()
    {
        using var content = new MemoryStream();

        var result = _validator.Validate(NewCommand(content, "nota.txt", "text/plain", 0));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void OversizedFile_ShouldFail()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        var result = _validator.Validate(NewCommand(
            content,
            "nota.txt",
            "text/plain",
            TicketAttachment.MaxFileSizeBytes + 1));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void UnsafeFileName_ShouldFail()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        var result = _validator.Validate(NewCommand(content, "..\\segreto.txt", "text/plain", content.Length));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void ExactMaximumSize_ShouldPass()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        var result = _validator.Validate(NewCommand(
            content,
            "nota.txt",
            "text/plain",
            TicketAttachment.MaxFileSizeBytes));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyContentType_ShouldFail(string contentType)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("contenuto"));

        var result = _validator.Validate(NewCommand(content, "nota.txt", contentType, content.Length));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(UploadTicketAttachmentCommand.ContentType));
    }

    private static UploadTicketAttachmentCommand NewCommand(
        Stream content,
        string fileName,
        string contentType,
        long sizeBytes)
        => new(Guid.NewGuid(), fileName, contentType, sizeBytes, content);
}
