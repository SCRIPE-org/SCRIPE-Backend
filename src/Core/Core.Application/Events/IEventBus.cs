namespace Core.Application.Events;

/// <summary>
/// Abstraction for publishing integration events across module boundaries.
/// <para>
/// In monolith mode: wraps the NEXORA mediator (in-process).
/// In microservice mode: publishes to RabbitMQ/Kafka via MassTransit.
/// </para>
/// <para>
/// Configuration: <c>"EventBus": { "Provider": "InProcess" }</c> or <c>"RabbitMQ"</c>
/// </para>
/// </summary>
public interface IEventBus
{
    /// <summary>
    /// Publish a strongly-typed integration event
    /// </summary>
    Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct = default)
        where TEvent : IIntegrationEvent;

    /// <summary>
    /// Publish an integration event by base interface (used by outbox processor)
    /// </summary>
    Task PublishAsync(IIntegrationEvent @event, CancellationToken ct = default);
}
