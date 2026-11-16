namespace Helpdesk.Application.Common.Interfaces;

/// <summary>
/// Testable abstraction over DateTimeOffset.UtcNow.
/// </summary>
public interface IDateTimeProvider
{
    DateTimeOffset UtcNow { get; }
}
