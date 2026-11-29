using AstraFlow.Mediator;
using Core.Domain.Events;

namespace Core.Application.Events;

/// <summary>
/// Generic domain event handler for the AstraFlow notification wrapper.
/// </summary>
public interface IDomainEventHandler<TEvent> : INotificationHandler<DomainEventNotification<TEvent>>
    where TEvent : IDomainEvent { }
