using Core.Application.Events;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Events;

/// <summary>
/// In-process event bus implementation using the NEXORA mediator.
/// Default for monolith mode — zero external dependencies.
/// <para>
/// Integration events are wrapped in <see cref="IntegrationEventNotification{TEvent}"/>
/// and published as NEXORA notifications, so any <c>INotificationHandler&lt;IntegrationEventNotification&lt;TEvent&gt;&gt;</c>
/// in any module will receive them.
/// </para>
/// </summary>
public class InProcessEventBus : IEventBus
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<InProcessEventBus> _logger;

    public InProcessEventBus(IServiceScopeFactory scopeFactory, ILogger<InProcessEventBus> logger)
    {
        _scopeFactory = scopeFactory;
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
        using var scope = _scopeFactory.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
        await publisher.Publish(notification, ct);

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
            using var scope = _scopeFactory.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
            await publisher.Publish(notification, ct);
        }

        _logger.LogInformation(
            "Published integration event {EventType} ({EventId}) successfully",
            @event.EventType,
            @event.EventId
        );
    }
}
