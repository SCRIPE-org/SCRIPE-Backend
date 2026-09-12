using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Tracks resource usage per tenant with optional pooled quota support.
/// One row per tenant per resource type (e.g. "admin", "role", "subtenant", "usergroup").
///
/// Supports two enforcement modes:
///   1. Per-tenant: (Used + Reserved) must stay below Max
///   2. Pooled: SUM(Used + Reserved) across all rows sharing the same PoolRootTenantId must stay below pool limit
///
/// The reservation pattern prevents race conditions:
///   Reserve → Create → Confirm (or Release on failure)
/// </summary>
public class QuotaCounter : AuditableEntity<Guid>
{
    /// <summary>The tenant this counter belongs to.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Resource being tracked: "admin", "role", "subtenant", "usergroup".</summary>
    [Required]
    [MaxLength(50)]
    public string ResourceType { get; set; } = null!;

    /// <summary>Number of confirmed resources (actual count).</summary>
    public int Used { get; set; }

    /// <summary>Number of in-flight reservations (being created but not yet committed).</summary>
    public int Reserved { get; set; }

    /// <summary>Maximum allowed for this tenant. -1 = unlimited.</summary>
    public int Max { get; set; } = -1;

    /// <summary>
    /// Links to the root tenant of the pool for aggregation.
    /// Null = no pooling (per-tenant limit only).
    /// When set, the SUM of (Used + Reserved) across all counters sharing this root
    /// must not exceed the pool maximum (stored on the root's counter row).
    /// </summary>
    public Guid? PoolRootTenantId { get; set; }

    /// <summary>
    /// Maximum for the entire pool (only meaningful on the root counter row).
    /// -1 = unlimited.
    /// </summary>
    public int PoolMax { get; set; } = -1;

    /// <summary>
    /// VEN-11B.1. Start of the usage period <see cref="Used"/> currently counts, as a UTC calendar
    /// month boundary — the half-open window is <c>[UsagePeriodStartUtc, next month start)</c>.
    ///
    /// This is what makes the monthly reset a property of the data rather than of a job firing on
    /// time. Without it, <see cref="Used"/> carries no indication of which month it belongs to, so a
    /// missed reset run leaves last month's total in place and — if that total sat at
    /// <see cref="Max"/> — silently locks the tenant out of booking for the whole of the next month.
    /// With it, a reader or a reconciliation sweep can see the anchor is stale and treat the count
    /// as belonging to a period that has ended.
    ///
    /// Nullable because every row predating this column has one: null means "never reconciled",
    /// which the first sweep repairs by adopting the current period. It is not a defect state.
    ///
    /// Only meaningful for counters whose quota is periodic. The Identity resource types
    /// (admin/role/subtenant/usergroup) are standing counts of things that exist, not per-period
    /// tallies, so their anchor stays null and nothing resets them.
    /// </summary>
    public DateTime? UsagePeriodStartUtc { get; set; }
}
