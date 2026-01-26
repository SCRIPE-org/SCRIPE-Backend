namespace Core.Domain.Events;

/// <summary>
/// Marker interface for domain events. Enables event-driven architecture.
/// </summary>
public interface IDomainEvent
{
    /// <summary>
    /// When the event occurred
    /// </summary>
    DateTime OccurredOn { get; }

    /// <summary>
    /// Unique identifier for the event
    /// </summary>
    Guid EventId { get; }
}

/// <summary>
/// Base implementation for domain events
/// </summary>
public abstract record DomainEvent : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
    public Guid EventId { get; } = Guid.NewGuid();
}

/// <summary>
/// Interface for entities that can raise domain events
/// </summary>
public interface IHasDomainEvents
{
    /// <summary>
    /// Domain events raised by this entity
    /// </summary>
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    /// <summary>
    /// Clear all domain events (after they've been published)
    /// </summary>
    void ClearDomainEvents();
}
