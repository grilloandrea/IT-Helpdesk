using Helpdesk.Application.Common.Models;
using Helpdesk.Infrastructure.Email;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Helpdesk.UnitTests.Infrastructure;

public class SmtpEmailServiceTests
{
    [Fact]
    public async Task SendAsync_WithoutHost_ThrowsInvalidOperationException()
    {
        var service = CreateService(new SmtpOptions
        {
            Host = string.Empty,
            FromAddress = "helpdesk@example.invalid"
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SendAsync(NewMessage()));
    }

    [Fact]
    public async Task SendAsync_WithInvalidTlsMode_ThrowsInvalidOperationException()
    {
        var service = CreateService(new SmtpOptions
        {
            Host = "smtp.example.invalid",
            TlsMode = "InvalidMode",
            FromAddress = "helpdesk@example.invalid"
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SendAsync(NewMessage()));
    }

    [Fact]
    public async Task SendAsync_WithInvalidRecipient_ThrowsBeforeConnecting()
    {
        var service = CreateService(new SmtpOptions
        {
            Host = "smtp.example.invalid",
            Port = 2525,
            TlsMode = "None",
            FromAddress = "helpdesk@example.invalid",
            TimeoutSeconds = 1
        });

        await Assert.ThrowsAsync<ParseException>(() => service.SendAsync(
            new EmailMessage("user@", "Oggetto", "Corpo")));
    }

    [Fact]
    public async Task SendAsync_WithInvalidTimeout_ThrowsInvalidOperationException()
    {
        var service = CreateService(new SmtpOptions
        {
            Host = "smtp.example.invalid",
            FromAddress = "helpdesk@example.invalid",
            TimeoutSeconds = 0
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SendAsync(NewMessage()));
    }

    [Fact]
    public async Task SendAsync_WithInvalidSettings_DoesNotLeakCredentialsInException()
    {
        var service = CreateService(new SmtpOptions
        {
            Host = string.Empty,
            UserName = "secret-user",
            Password = "secret-password",
            FromAddress = "helpdesk@example.invalid"
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SendAsync(NewMessage()));

        Assert.DoesNotContain("secret-user", exception.Message);
        Assert.DoesNotContain("secret-password", exception.Message);
    }

    private static SmtpEmailService CreateService(SmtpOptions smtp)
    {
        var options = Options.Create(new EmailOptions
        {
            Provider = EmailProviders.Smtp,
            Smtp = smtp
        });

        return new SmtpEmailService(options, NullLogger<SmtpEmailService>.Instance);
    }

    private static EmailMessage NewMessage()
        => new("user@example.invalid", "Oggetto", "<p>Corpo</p>");
}
