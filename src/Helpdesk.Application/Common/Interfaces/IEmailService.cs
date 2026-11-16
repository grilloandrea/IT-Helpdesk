using Helpdesk.Application.Common.Models;

namespace Helpdesk.Application.Common.Interfaces;

public interface IEmailService
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
