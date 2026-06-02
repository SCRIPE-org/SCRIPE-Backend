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
public partial class RabbitMqEventBus : IEventBus
{
    private readonly ILogger<RabbitMqEventBus> _logger;
    private readonly InProcessEventBus _fallback;

    public RabbitMqEventBus(ILogger<RabbitMqEventBus> logger, InProcessEventBus fallback)
    {
        _logger = logger;
        _fallback = fallback;
    }

    public async Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        // TODO: Replace with MassTransit IBus.Publish<TEvent>() when MassTransit is configured
        // For now, fall back to in-process publishing
        LogFallbackTyped(_logger, integrationEvent.EventType, integrationEvent.EventId);

        await _fallback.PublishAsync(integrationEvent, cancellationToken);
    }

    public async Task PublishAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        LogFallbackUntyped(_logger, integrationEvent.EventType, integrationEvent.EventId);

        await _fallback.PublishAsync(integrationEvent, cancellationToken);
    }

    #region LoggerMessages
    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "RabbitMQ bus not fully configured — falling back to InProcess for {EventType} ({EventId}). Install MassTransit.RabbitMQ and configure IBus to enable distributed messaging.")]
    private static partial void LogFallbackTyped(ILogger logger, string eventType, Guid eventId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "RabbitMQ bus not fully configured — falling back to InProcess for {EventType} ({EventId})")]
    private static partial void LogFallbackUntyped(ILogger logger, string eventType, Guid eventId);
    #endregion
}
