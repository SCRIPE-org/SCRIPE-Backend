using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Records real usage data for feature consumption tracking.
/// Aggregate data flushed from Redis every 5 minutes.
///
/// Supports both tenant-level (Tier 1) and user-level (Tier 2) metering.
/// </summary>
public class UsageRecord : Entity<Guid>
{
    /// <summary>Tenant context.</summary>
    public Guid TenantId { get; set; }

    /// <summary>User context (null = tenant-level metering).</summary>
    public Guid? UserId { get; set; }

    /// <summary>Feature being consumed (e.g., "erp.max_invoices_per_month").</summary>
    [MaxLength(200)]
    public string FeatureKey { get; set; } = string.Empty;

    /// <summary>Total quantity consumed in this record.</summary>
    public long Quantity { get; set; }

    /// <summary>Start of the metering period (aligned to billing cycle).</summary>
    public DateTime PeriodStart { get; set; }

    /// <summary>End of the metering period.</summary>
    public DateTime PeriodEnd { get; set; }

    /// <summary>When this record was flushed from Redis to database.</summary>
    public DateTime RecordedAt { get; set; }
}
