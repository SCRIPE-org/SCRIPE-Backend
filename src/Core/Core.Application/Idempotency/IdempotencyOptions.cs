namespace Core.Application.Idempotency;

/// <summary>
/// Configuration options for CQRS idempotency, L1 fast cache TTL, and L2 durable storage retention.
/// </summary>
public sealed class IdempotencyOptions
{
    public const string SectionName = "Idempotency";

    /// <summary>
    /// Retention window in hours for fast L1 cache (Redis/Memory). Defaults to 24 hours.
    /// </summary>
    public int CacheTtlHours { get; set; } = 24;

    /// <summary>
    /// Retention window in days for durable L2 relational database storage. Defaults to 30 days.
    /// </summary>
    public int DurableRetentionDays { get; set; } = 30;

    /// <summary>
    /// Lease duration in seconds for in-flight distributed locking. Defaults to 30 seconds.
    /// </summary>
    public int InFlightLockSeconds { get; set; } = 30;
}
