using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Captures resource counts at the moment a trial subscription begins.
/// Used during trial expiry to detect if the tenant created resources
/// beyond the base edition's limits during the trial period.
/// </summary>
public class TrialSnapshot : AuditableEntity<Guid>
{
    /// <summary>The subscription this snapshot belongs to.</summary>
    public Guid SubscriptionId { get; set; }

    /// <summary>The tenant this snapshot is for.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Number of admins at trial start.</summary>
    public int AdminCount { get; set; }

    /// <summary>Number of roles at trial start.</summary>
    public int RoleCount { get; set; }

    /// <summary>Number of sub-tenants at trial start.</summary>
    public int SubTenantCount { get; set; }

    /// <summary>Number of user groups at trial start.</summary>
    public int UserGroupCount { get; set; }

    /// <summary>When the snapshot was captured.</summary>
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;

    // ── Navigation ──
    public virtual TenantSubscription Subscription { get; set; } = null!;
}
