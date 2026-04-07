using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Per-user feature override that takes precedence over plan features.
/// Allows tenant admins to grant extra quotas or special access to individual users.
///
/// Resolution chain: UserPlanOverride → UserPlan → TenantDefault.
///
/// Examples:
/// - "VIP customer gets 200 invoices instead of plan's 100"
/// - "Trial extension: this user gets AI features for 30 more days"
/// </summary>
public class UserPlanOverride : AuditableEntity<Guid>
{
    /// <summary>User this override applies to.</summary>
    public Guid UserId { get; set; }

    /// <summary>Tenant context (for data isolation).</summary>
    public Guid TenantId { get; set; }

    /// <summary>Feature key (e.g., "erp.max_invoices_per_month").</summary>
    [MaxLength(200)]
    public string FeatureKey { get; set; } = string.Empty;

    /// <summary>Override value (e.g., "200", "true").</summary>
    [MaxLength(500)]
    public string Value { get; set; } = string.Empty;

    /// <summary>Reason for the override (audit trail).</summary>
    [MaxLength(500)]
    public string? Reason { get; set; }

    /// <summary>When this override expires (null = permanent).</summary>
    public DateTime? ExpiresAt { get; set; }
}
