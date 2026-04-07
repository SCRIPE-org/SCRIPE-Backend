using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Tracks processed webhook events for idempotency.
/// Prevents double-processing of the same event from Stripe or other providers.
///
/// Each event from Stripe has a unique event ID (evt_...).
/// Before processing, we check this table. If found, skip. If not, process and record.
/// </summary>
public class ProcessedWebhookEvent : Entity<Guid>
{
    /// <summary>Payment provider name (e.g., "stripe").</summary>
    [MaxLength(50)]
    public string Provider { get; set; } = "stripe";

    /// <summary>Provider's event ID (e.g., "evt_1NW...").</summary>
    [MaxLength(200)]
    public string EventId { get; set; } = string.Empty;

    /// <summary>Event type (e.g., "invoice.paid", "checkout.session.completed").</summary>
    [MaxLength(100)]
    public string EventType { get; set; } = string.Empty;

    /// <summary>When this event was processed.</summary>
    public DateTime ProcessedAt { get; set; }

    /// <summary>Whether processing completed successfully.</summary>
    public bool Succeeded { get; set; }

    /// <summary>Error message if processing failed.</summary>
    [MaxLength(2000)]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Raw event payload (stored for debugging/replay).
    /// Should be encrypted at rest in production via TDE.
    /// </summary>
    public string? RawPayload { get; set; }
}
