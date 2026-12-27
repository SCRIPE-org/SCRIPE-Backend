using System.ComponentModel.DataAnnotations.Schema;

// FENCE: Future Analytics
namespace Entitlements.Domain.Entities;

/// <summary>
/// Pre-computed monthly analytics per tenant. One row per tenant per month.
/// When TenantId = Guid.Empty, the row is the platform-wide aggregate.
///
/// Computed nightly by AnalyticsSnapshotJob (3:00 AM UTC).
/// Read path merges historical snapshots with real-time delta for today.
///
/// MRR Movement categories:
///   - New: first-time subscriptions activated this month
///   - Expansion: upgrades to a higher-priced edition
///   - Contraction: downgrades to a lower-priced edition
///   - Churn: cancellations / expirations
///   - Reactivation: previously cancelled tenants who re-subscribed
/// </summary>
public class AnalyticsSnapshot : AuditableEntity<Guid>
{
    /// <summary>The tenant this snapshot belongs to. Guid.Empty = platform aggregate.</summary>
    public Guid TenantId { get; set; }

    /// <summary>First day of the month (UTC). Combined with TenantId forms the unique key.</summary>
    public DateTime Month { get; set; }

    // ── MRR Movement ──────────────────────────────────────

    /// <summary>MRR at the start of this month (carried from previous month's MrrEnd).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MrrStart { get; set; }

    /// <summary>MRR at the end of this month.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MrrEnd { get; set; }

    /// <summary>MRR added from brand-new subscriptions this month.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MrrNew { get; set; }

    /// <summary>MRR added from upgrades (higher-priced edition).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MrrExpansion { get; set; }

    /// <summary>MRR lost from downgrades (lower-priced edition).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MrrContraction { get; set; }

    /// <summary>MRR lost from cancellations and expirations.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MrrChurn { get; set; }

    /// <summary>MRR recovered from previously cancelled tenants who re-subscribed.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MrrReactivation { get; set; }

    // ── Subscription Counts ───────────────────────────────

    /// <summary>Active subscriptions at end of month.</summary>
    public int ActiveSubscriptions { get; set; }

    /// <summary>New subscriptions created this month.</summary>
    public int NewSubscriptions { get; set; }

    /// <summary>Subscriptions that churned (cancelled/expired) this month.</summary>
    public int ChurnedSubscriptions { get; set; }

    /// <summary>Trial subscriptions at end of month.</summary>
    public int TrialSubscriptions { get; set; }

    /// <summary>Trials that converted to paid this month.</summary>
    public int TrialConversions { get; set; }

    // ── Revenue ───────────────────────────────────────────

    /// <summary>Total revenue from paid invoices this month.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalRevenue { get; set; }

    /// <summary>Average Revenue Per User (TotalRevenue / ActiveSubscriptions).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Arpu { get; set; }

    /// <summary>Currency for this snapshot's monetary values.</summary>
    public string Currency { get; set; } = "USD";

    // ── Activity Signals (for Tenant Health Scoring) ──────

    /// <summary>Operational user login count during this month.</summary>
    public int UserLoginCount { get; set; }

    /// <summary>Customer account login count during this month.</summary>
    public int CustomerAccountLoginCount { get; set; }

    /// <summary>Distinct login IDs across both account families during this month.</summary>
    public int ActiveUserCount { get; set; }

    /// <summary>Customer accounts present at snapshot time, excluding deleted accounts.</summary>
    public int TotalUserCount { get; set; }

    /// <summary>API call / audit log entry count this month.</summary>
    public int ApiCallCount { get; set; }

    // ── Health Score ──────────────────────────────────────

    /// <summary>Composite health score (0-100). Computed by TenantHealthScoreJob.</summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal HealthScore { get; set; }

    /// <summary>Previous month's health score (for change detection / at-risk alerts).</summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal PreviousHealthScore { get; set; }

    /// <summary>Whether an at-risk notification was already sent for the current score drop.</summary>
    public bool AtRiskNotified { get; set; }
}
