using AstraFlow.Mediator;
using System.Text.Json.Serialization;

namespace Core.Domain.Events;

/// <summary>
/// Marker interface for domain events. Enables event-driven architecture within the domain.
///
/// <para>
/// As of AstraFlow v1.6.0, <c>IDomainEvent</c> directly extends <see cref="INotification"/>.
/// This means domain events can be published directly via <c>IPublisher</c> without wrapping
/// them in a <c>DomainEventNotification&lt;T&gt;</c> adapter. Handlers implement
/// <c>INotificationHandler&lt;TDomainEvent&gt;</c> directly.
/// </para>
///
/// <para>
/// Example:
/// <code>
/// // Domain event
/// public sealed record AdminCreatedEvent(Guid AdminId, string Email) : DomainEvent;
///
/// // Handler — no adapter needed
/// public sealed class AdminCreatedEventHandler : INotificationHandler&lt;AdminCreatedEvent&gt;
/// {
///     public async Task Handle(AdminCreatedEvent notification, CancellationToken ct)
///         => await _emailService.SendWelcomeEmailAsync(notification.Email, ct);
/// }
///
/// // Publishing — direct, no wrapper
/// await _publisher.Publish(new AdminCreatedEvent(admin.Id, admin.Email), ct);
/// </code>
/// </para>
/// </summary>
public interface IDomainEvent : INotification
{
    /// <summary>When the event occurred.</summary>
    DateTime OccurredOn { get; }

    /// <summary>Unique identifier for the event instance.</summary>
    Guid EventId { get; }
}

/// <summary>
/// Base implementation for domain events.
/// Provides auto-populated <see cref="OccurredOn"/> and <see cref="EventId"/>.
/// </summary>
public abstract record DomainEvent : IDomainEvent
{
    [JsonInclude]
    public DateTime OccurredOn { get; private set; } = DateTime.UtcNow;

    [JsonInclude]
    public Guid EventId { get; private set; } = Guid.NewGuid();
}

/// <summary>
/// Interface for entities that can raise domain events.
/// </summary>
public interface IHasDomainEvents
{
    /// <summary>Domain events raised by this entity (read-only snapshot).</summary>
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    /// <summary>Clear all domain events after they have been published.</summary>
    void ClearDomainEvents();
}
