using Core.Application.Events;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Events;

/// <summary>
/// In-process event bus implementation using MediatR.
/// Default for monolith mode — zero external dependencies.
/// <para>
/// Integration events are wrapped in <see cref="IntegrationEventNotification{TEvent}"/>
/// and published as MediatR notifications, so any <c>INotificationHandler&lt;IntegrationEventNotification&lt;TEvent&gt;&gt;</c>
/// in any module will receive them.
/// </para>
/// </summary>
public class InProcessEventBus : IEventBus
{
    private readonly IPublisher _publisher;
    private readonly ILogger<InProcessEventBus> _logger;

    public InProcessEventBus(IPublisher publisher, ILogger<InProcessEventBus> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct = default)
        where TEvent : IIntegrationEvent
    {
        _logger.LogDebug(
            "Publishing integration event {EventType} ({EventId}) via InProcess bus",
            @event.EventType,
            @event.EventId
        );

        var notification = new IntegrationEventNotification<TEvent>(@event);
        await _publisher.Publish(notification, ct);

        _logger.LogInformation(
            "Published integration event {EventType} ({EventId}) successfully",
            @event.EventType,
            @event.EventId
        );
    }

    public async Task PublishAsync(IIntegrationEvent @event, CancellationToken ct = default)
    {
        _logger.LogDebug(
            "Publishing integration event {EventType} ({EventId}) via InProcess bus (untyped)",
            @event.EventType,
            @event.EventId
        );

        // Create IntegrationEventNotification<TActualType> dynamically
        var eventType = @event.GetType();
        var notificationType = typeof(IntegrationEventNotification<>).MakeGenericType(eventType);
        var notification = Activator.CreateInstance(notificationType, @event);

        if (notification != null)
        {
            await _publisher.Publish(notification, ct);
        }

        _logger.LogInformation(
            "Published integration event {EventType} ({EventId}) successfully",
            @event.EventType,
            @event.EventId
        );
    }
}
