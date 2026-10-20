namespace Entitlements.Domain.Entities;

/// <summary>
/// Durable idempotency and recovery state for verified Paymob transaction callbacks.
/// </summary>
public class PaymobEventLog : AuditableEntity<Guid>
{
    /// <summary>Paymob transaction ID used as the unique event key.</summary>
    public string PaymobEventId { get; set; } = string.Empty;

    /// <summary>Normalized Paymob callback type.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Processing | Completed | Ignored | Failed | RecoveryPending | RequiresReview.</summary>
    public string Status { get; set; } = "Processing";

    /// <summary>Sanitized failure/recovery note. Never contains payloads, HMACs, tokens, or PII.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string? ErrorMessage { get; set; }

    /// <summary>Number of accepted processing attempts.</summary>
    public int AttemptCount { get; set; } = 1;

    /// <summary>Whitelisted callback metadata for operational recovery.</summary>
    public string SafeMetadataJson { get; set; } = "{}";

    /// <summary>UTC timestamp for latest processing/status transition.</summary>
    public DateTime ProcessedAt { get; set; }
}
