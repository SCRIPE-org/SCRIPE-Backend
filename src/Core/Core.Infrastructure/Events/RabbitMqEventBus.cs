using Core.Application.Events;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Events;

/// <summary>
/// RabbitMQ event bus implementation using MassTransit.
/// Publishes integration events to the RabbitMQ broker.
/// </summary>
public partial class RabbitMqEventBus : IEventBus
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<RabbitMqEventBus> _logger;

    public RabbitMqEventBus(IPublishEndpoint publishEndpoint, ILogger<RabbitMqEventBus> logger)
    {
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(
        TEvent integrationEvent,
        CancellationToken cancellationToken = default
    )
        where TEvent : IIntegrationEvent
    {
        _logger.LogInformation(
            "[RabbitMQ] Publishing integration event {EventType} ({EventId}) via MassTransit",
            integrationEvent.EventType,
            integrationEvent.EventId
        );

        // MassTransit polymorphic publish using the actual runtime type
        await _publishEndpoint.Publish(
            integrationEvent,
            integrationEvent.GetType(),
            cancellationToken
        );
    }

    public async Task PublishAsync(
        IIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogInformation(
            "[RabbitMQ] Publishing integration event {EventType} ({EventId}) via MassTransit (untyped)",
            integrationEvent.EventType,
            integrationEvent.EventId
        );

        await _publishEndpoint.Publish(
            integrationEvent,
            integrationEvent.GetType(),
            cancellationToken
        );
    }
}
