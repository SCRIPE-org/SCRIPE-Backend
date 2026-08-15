using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Analytics.Domain.Entities;

/// <summary>
/// Initial operational projection over the <see cref="AnalyticsEvent"/> stream:
/// a per-tenant, per-event-name, per-UTC-day rollup. Each recorded event folds
/// into the matching daily row (occurrence count, plus a running sum/min/max of
/// the event's numeric value), giving dashboards a cheap pre-aggregated read
/// model without scanning the raw event table.
///
/// This is deliberately the minimum viable projection for Release 1; richer
/// domain-specific projections (utilization, occupancy, retention) are layered
/// on the same event stream in 2B-12 / 2C-13 / 2D-11.
/// </summary>
public class AnalyticsDailyMetric : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Stable metric-event name being rolled up, e.g. "booking.created".</summary>
    public string EventName { get; set; } = null!;

    /// <summary>UTC calendar day (date component only, time = 00:00:00) this row aggregates.</summary>
    public DateTime BucketDateUtc { get; set; }

    /// <summary>Number of events folded into this bucket.</summary>
    public long Count { get; set; }

    /// <summary>Sum of the events' numeric <c>Value</c> (0 when none carried a value).</summary>
    public decimal ValueSum { get; set; }

    /// <summary>Smallest non-null <c>Value</c> seen in this bucket (null when no valued events).</summary>
    public decimal? ValueMin { get; set; }

    /// <summary>Largest non-null <c>Value</c> seen in this bucket (null when no valued events).</summary>
    public decimal? ValueMax { get; set; }

    /// <summary>Timestamp (UTC) of the most recent event folded into this bucket.</summary>
    public DateTime LastEventAt { get; set; }
}
