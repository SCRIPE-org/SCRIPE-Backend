using System.Diagnostics.CodeAnalysis;
using Core.Domain.Events;

namespace Core.Domain.Primitives;

/// <summary>
/// Interface for entities that raise domain events
/// </summary>
public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }
    void ClearDomainEvents();
}

/// <summary>
/// Aggregate root - Pure data class with domain events.
/// Use for root entities that publish events.
/// </summary>
public abstract class AggregateRoot<TId> : AuditableEntity<TId>, IHasDomainEvents
    where TId : struct
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void AddDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
