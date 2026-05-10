using Core.Domain.Events;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Core.Application.Events;

/// <summary>
/// Wrapper to publish domain events via the NEXORA mediator.
/// </summary>
public class DomainEventNotification<TEvent> : INotification where TEvent : IDomainEvent
{
    public TEvent Event { get; }

    public DomainEventNotification(TEvent domainEvent)
    {
        Event = domainEvent;
    }
}
