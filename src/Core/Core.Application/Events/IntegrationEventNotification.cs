using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Core.Application.Events;

/// <summary>
/// Wraps an integration event as a NEXORA mediator notification for in-process consumption.
/// Used by <see cref="Core.Infrastructure.Events.InProcessEventBus"/>.
/// </summary>
public class IntegrationEventNotification<TEvent> : INotification
    where TEvent : IIntegrationEvent
{
    public TEvent Event { get; }

    public IntegrationEventNotification(TEvent @event)
    {
        Event = @event;
    }
}
