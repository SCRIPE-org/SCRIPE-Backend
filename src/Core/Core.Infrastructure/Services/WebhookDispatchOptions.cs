namespace Core.Infrastructure.Services;

/// <summary>
/// Options controlling how <see cref="WebhookService"/> schedules outbound deliveries initiated
/// from application command pipelines.
/// </summary>
public sealed class WebhookDispatchOptions
{
    public const string SectionName = "Webhooks:Dispatch";

    /// <summary>
    /// When <see langword="true"/>, <see cref="WebhookService.DispatchAsync"/> persists a durable
    /// <c>Retrying</c> log row (<c>AttemptNumber = 0</c>) for background <c>WebhookRetryJob</c>
    /// delivery instead of awaiting outbound HTTP I/O on the initiating request thread.
    /// Explicit <see cref="WebhookService.TestAsync"/> calls always execute live.
    /// </summary>
    public bool DeferCommandDeliveryToBackground { get; set; }
}
