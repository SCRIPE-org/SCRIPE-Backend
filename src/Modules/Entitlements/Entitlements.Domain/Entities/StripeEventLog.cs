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

    /// <summary>Processing outcome: "Processing" | "Completed" | "Ignored" | "Failed" | "RecoveryPending" | "RequiresReview".</summary>
    public string Status { get; set; } = "Processing";

    /// <summary>Sanitized failure or recovery note. Never store raw Stripe payloads, signatures, or secrets.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string? ErrorMessage { get; set; }

    /// <summary>Number of accepted processing attempts for this Stripe event.</summary>
    public int AttemptCount { get; set; } = 1;

    /// <summary>Whitelisted webhook metadata snapshot for crash recovery. Never store raw Stripe payloads or PII.</summary>
    public string SafeMetadataJson { get; set; } = "{}";

    /// <summary>UTC timestamp for the latest processing/status transition.</summary>
    public DateTime ProcessedAt { get; set; }
}
