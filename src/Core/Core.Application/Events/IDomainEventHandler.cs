using Core.Domain.Events;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Core.Application.Events;

/// <summary>
/// Generic domain event handler for the NEXORA mediator notification wrapper.
/// </summary>
public interface IDomainEventHandler<TEvent> : INotificationHandler<DomainEventNotification<TEvent>>
    where TEvent : IDomainEvent
{ }
