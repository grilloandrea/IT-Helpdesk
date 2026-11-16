namespace Helpdesk.Domain.Common;

/// <summary>
/// Base class for all domain entities. Uses a Guid primary key to avoid
/// database round-trips when creating new objects.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
}
