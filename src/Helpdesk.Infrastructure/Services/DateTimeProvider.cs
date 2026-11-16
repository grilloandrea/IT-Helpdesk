using Helpdesk.Application.Common.Interfaces;

namespace Helpdesk.Infrastructure.Services;

public sealed class DateTimeProvider : IDateTimeProvider
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
