namespace Core.Application.Events;

/// <summary>
/// Abstraction for publishing integration events across module boundaries.
/// <para>
/// In monolith mode: wraps the AstraFlow (in-process).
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
    Task PublishAsync<TEvent>(
        TEvent integrationEvent,
        CancellationToken cancellationToken = default
    )
        where TEvent : IIntegrationEvent;

    /// <summary>
    /// Publish an integration event by base interface (used by outbox processor)
    /// </summary>
    Task PublishAsync(
        IIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default
    );
}
