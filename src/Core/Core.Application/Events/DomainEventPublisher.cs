using Core.Domain.Events;
using MediatR;

namespace Core.Application.Events;

/// <summary>
/// Generic domain event handler that wraps MediatR
/// </summary>
public interface IDomainEventHandler<in TEvent> : INotificationHandler<DomainEventNotification<TEvent>> 
    where TEvent : IDomainEvent
{
}

/// <summary>
/// Wrapper to publish domain events via MediatR
/// </summary>
public class DomainEventNotification<TEvent> : INotification where TEvent : IDomainEvent
{
    public TEvent Event { get; }

    public DomainEventNotification(TEvent domainEvent)
    {
        Event = domainEvent;
    }
}

/// <summary>
/// Service to publish domain events
/// </summary>
public interface IDomainEventPublisher
{
    Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default) where TEvent : IDomainEvent;
    Task PublishAllAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken ct = default);
}

/// <summary>
/// MediatR-based domain event publisher
/// </summary>
public class MediatRDomainEventPublisher : IDomainEventPublisher
{
    private readonly IPublisher _publisher;

    public MediatRDomainEventPublisher(IPublisher publisher)
    {
        _publisher = publisher;
    }

    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default) 
        where TEvent : IDomainEvent
    {
        var notification = new DomainEventNotification<TEvent>(domainEvent);
        await _publisher.Publish(notification, ct);
    }

    public async Task PublishAllAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken ct = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());
            var notification = Activator.CreateInstance(notificationType, domainEvent);
            if (notification != null)
            {
                await _publisher.Publish(notification, ct);
            }
        }
    }
}
