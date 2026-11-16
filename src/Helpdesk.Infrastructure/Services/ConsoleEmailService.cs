using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Microsoft.Extensions.Logging;

namespace Helpdesk.Infrastructure.Services;

/// <summary>
/// Development-friendly email sender: writes the email to the application log
/// instead of requiring an SMTP account. Swap this implementation with an SMTP
/// one (e.g. MailKit + Ethereal/Gmail) without touching the Application layer.
/// </summary>
public sealed class ConsoleEmailService(ILogger<ConsoleEmailService> logger) : IEmailService
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "========== EMAIL ==========\nTo: {To}\nSubject: {Subject}\n\n{Body}\n===========================",
            message.To,
            message.Subject,
            message.Body);

        return Task.CompletedTask;
    }
}
