using AstraFlow.Mediator;
using Core.Application.Events;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Events;

/// <summary>
/// Generic MassTransit consumer that receives integration events from RabbitMQ
/// and dispatches them locally as AstraFlow notifications.
/// This bridges the distributed RabbitMQ event bus with the local modular monolith event system.
/// </summary>
/// <typeparam name="TEvent">The integration event type</typeparam>
/// <summary>
/// Represents the IntegrationEventConsumer type.
/// </summary>
public class IntegrationEventConsumer<TEvent> : IConsumer<TEvent>
    where TEvent : class, IIntegrationEvent
{
    private readonly IPublisher _publisher;
    private readonly ILogger<IntegrationEventConsumer<TEvent>> _logger;

    public IntegrationEventConsumer(
        IPublisher publisher,
        ILogger<IntegrationEventConsumer<TEvent>> logger
    )
    {
        _publisher = publisher;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<TEvent> context)
    {
        var message = context.Message;
        _logger.LogInformation(
            "[MassTransit] Consumed integration event {EventType} ({EventId}) from queue. Dispatching locally.",
            message.EventType,
            message.EventId
        );

        var notification = new IntegrationEventNotification<TEvent>(message);
        await _publisher.Publish(notification, context.CancellationToken);
    }
}
