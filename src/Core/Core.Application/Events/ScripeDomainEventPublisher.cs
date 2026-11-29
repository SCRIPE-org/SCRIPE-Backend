using AstraFlow.Mediator;
using Core.Domain.Events;

namespace Core.Application.Events;

/// <summary>
/// AstraFlow-based domain event publisher.
/// </summary>
public class ScripeDomainEventPublisher : IDomainEventPublisher
{
    private readonly IPublisher _publisher;

    public ScripeDomainEventPublisher(IPublisher publisher)
    {
        _publisher = publisher;
    }

    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
        where TEvent : IDomainEvent
    {
        var notification = new DomainEventNotification<TEvent>(domainEvent);
        await _publisher.Publish(notification, ct);
    }

    public async Task PublishAllAsync(
        IEnumerable<IDomainEvent> domainEvents,
        CancellationToken ct = default
    )
    {
        foreach (var domainEvent in domainEvents)
        {
            var notificationType = typeof(DomainEventNotification<>).MakeGenericType(
                domainEvent.GetType()
            );
            var notification = Activator.CreateInstance(notificationType, domainEvent);
            if (notification != null)
            {
                await _publisher.Publish(notification, ct);
            }
        }
    }
}
