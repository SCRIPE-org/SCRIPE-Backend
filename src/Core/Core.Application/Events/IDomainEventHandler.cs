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
