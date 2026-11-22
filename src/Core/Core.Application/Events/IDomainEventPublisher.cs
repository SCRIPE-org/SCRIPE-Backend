using Core.Domain.Events;

namespace Core.Application.Events;

/// <summary>
/// Service to publish domain events
/// </summary>
public interface IDomainEventPublisher
{
    Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
        where TEvent : IDomainEvent;
    Task PublishAllAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken ct = default);
}
