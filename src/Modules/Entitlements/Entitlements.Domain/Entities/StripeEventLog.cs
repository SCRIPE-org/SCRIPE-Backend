namespace Entitlements.Domain.Entities;

/// <summary>
/// Idempotency guard for Stripe webhook events.
/// Stores every processed event so duplicate webhook deliveries are detected and skipped.
/// </summary>
public class StripeEventLog : AuditableEntity<Guid>
{
    /// <summary>The Stripe event ID (e.g. "evt_1abc...").</summary>
    public string StripeEventId { get; set; } = string.Empty;

    /// <summary>The Stripe event type (e.g. "checkout.session.completed").</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Processing outcome: "Processed" | "Failed" | "Skipped".</summary>
    public string Status { get; set; } = "Processed";

    /// <summary>Error details when Status is "Failed".</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>UTC timestamp when this event was processed.</summary>
    public DateTime ProcessedAt { get; set; }
}
