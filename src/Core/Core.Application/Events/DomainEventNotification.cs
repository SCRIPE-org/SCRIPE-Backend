using Core.Domain.Events;
using MediatR;

namespace Core.Application.Events;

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
