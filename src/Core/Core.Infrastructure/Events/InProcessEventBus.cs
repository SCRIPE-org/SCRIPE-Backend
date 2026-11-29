using AstraFlow.Mediator;
using Core.Application.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Events;

/// <summary>
/// In-process event bus implementation using the AstraFlow.
/// Default for monolith mode — zero external dependencies.
/// <para>
/// Integration events are wrapped in <see cref="IntegrationEventNotification{TEvent}"/>
/// and published as SCRIPE notifications, so any <c>INotificationHandler&lt;IntegrationEventNotification&lt;TEvent&gt;&gt;</c>
/// in any module will receive them.
/// </para>
/// </summary>
public partial class InProcessEventBus : IEventBus
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<InProcessEventBus> _logger;

    public InProcessEventBus(IServiceScopeFactory scopeFactory, ILogger<InProcessEventBus> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(
        TEvent integrationEvent,
        CancellationToken cancellationToken = default
    )
        where TEvent : IIntegrationEvent
    {
        LogPublishingEvent(_logger, integrationEvent.EventType, integrationEvent.EventId);

        var notification = new IntegrationEventNotification<TEvent>(integrationEvent);
        using var scope = _scopeFactory.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
        await publisher.Publish(notification, cancellationToken);

        LogPublishedEvent(_logger, integrationEvent.EventType, integrationEvent.EventId);
    }

    public async Task PublishAsync(
        IIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default
    )
    {
        LogPublishingEventUntyped(_logger, integrationEvent.EventType, integrationEvent.EventId);

        // Create IntegrationEventNotification<TActualType> dynamically
        var eventType = integrationEvent.GetType();
        var notificationType = typeof(IntegrationEventNotification<>).MakeGenericType(eventType);
        var notification = Activator.CreateInstance(notificationType, integrationEvent);

        if (notification != null)
        {
            using var scope = _scopeFactory.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
            await publisher.Publish(notification, cancellationToken);
        }

        LogPublishedEvent(_logger, integrationEvent.EventType, integrationEvent.EventId);
    }

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Publishing integration event {EventType} ({EventId}) via InProcess bus"
    )]
    private static partial void LogPublishingEvent(ILogger logger, string eventType, Guid eventId);

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Publishing integration event {EventType} ({EventId}) via InProcess bus (untyped)"
    )]
    private static partial void LogPublishingEventUntyped(
        ILogger logger,
        string eventType,
        Guid eventId
    );

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Published integration event {EventType} ({EventId}) successfully"
    )]
    private static partial void LogPublishedEvent(ILogger logger, string eventType, Guid eventId);

    #endregion
}
