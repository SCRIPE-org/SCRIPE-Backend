using AstraFlow.Mediator;
using Core.Application.Events;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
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
    private readonly IRlsElevationScope? _rlsElevation;

    public IntegrationEventConsumer(
        IPublisher publisher,
        ILogger<IntegrationEventConsumer<TEvent>> logger,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _publisher = publisher;
        _logger = logger;
        _rlsElevation = rlsElevation;
    }

    public async Task Consume(ConsumeContext<TEvent> context)
    {
        var message = context.Message;
        _logger.LogInformation(
            "[MassTransit] Consumed integration event {EventType} ({EventId}) from queue. Dispatching locally.",
            message.EventType,
            message.EventId
        );

        using var rlsScope =
            _rlsElevation?.Begin(
                RlsElevationReason.BackgroundJob,
                $"IntegrationEventConsumer.{message.EventType}"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                $"IntegrationEventConsumer.{message.EventType}"
            );

        var notification = new IntegrationEventNotification<TEvent>(message);
        await _publisher.Publish(notification, context.CancellationToken);
    }
}
