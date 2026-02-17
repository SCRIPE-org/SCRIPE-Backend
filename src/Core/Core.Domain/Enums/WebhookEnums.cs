namespace Core.Domain.Enums;

/// <summary>
/// Overall delivery status for a webhook delivery attempt.
/// </summary>
public enum WebhookDeliveryStatus
{
    /// <summary>Delivery is queued / in-flight.</summary>
    Pending = 0,

    /// <summary>Delivered successfully (HTTP 2xx received).</summary>
    Success = 1,

    /// <summary>Delivery failed after all retry attempts.</summary>
    Failed = 2,

    /// <summary>Subscription was auto-disabled — delivery skipped.</summary>
    Disabled = 3,
}
