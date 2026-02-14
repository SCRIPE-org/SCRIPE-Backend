using Core.Application.Events;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Events;

/// <summary>
/// RabbitMQ event bus implementation placeholder.
/// <para>
/// When activated (via <c>"EventBus": { "Provider": "RabbitMQ" }</c>), this publishes
/// integration events to RabbitMQ using MassTransit. Each event type gets its own
/// exchange + queue pair with automatic dead-letter routing.
/// </para>
/// <para>
/// To fully activate: install <c>MassTransit.RabbitMQ</c> NuGet package and configure
/// MassTransit in <c>DependencyInjection.cs</c>. The current implementation falls back
/// to in-process publishing until MassTransit is configured.
/// </para>
/// </summary>
public class RabbitMqEventBus : IEventBus
{
    private readonly ILogger<RabbitMqEventBus> _logger;
    private readonly InProcessEventBus _fallback;

    public RabbitMqEventBus(ILogger<RabbitMqEventBus> logger, InProcessEventBus fallback)
    {
        _logger = logger;
        _fallback = fallback;
    }

    public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct = default)
        where TEvent : IIntegrationEvent
    {
        // TODO: Replace with MassTransit IBus.Publish<TEvent>() when MassTransit is configured
        // For now, fall back to in-process publishing
        _logger.LogWarning(
            "RabbitMQ bus not fully configured — falling back to InProcess for {EventType} ({EventId}). "
                + "Install MassTransit.RabbitMQ and configure IBus to enable distributed messaging.",
            @event.EventType,
            @event.EventId
        );

        await _fallback.PublishAsync(@event, ct);
    }

    public async Task PublishAsync(IIntegrationEvent @event, CancellationToken ct = default)
    {
        _logger.LogWarning(
            "RabbitMQ bus not fully configured — falling back to InProcess for {EventType} ({EventId})",
            @event.EventType,
            @event.EventId
        );

        await _fallback.PublishAsync(@event, ct);
    }
}
