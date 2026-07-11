using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Ad-hoc, auditable, time-bound access-scope grant for a specific admin and permission —
/// distinct from RolePermission.ScopeOverride (a static default applied to every holder of a
/// role). ScopeGrant lets an admin be granted (or have revoked) a wider or narrower effective
/// scope than their role default for a single permission, with a reason and expiry.
/// Consulted by IDataScopeService.GetEffectiveScopeAsync as the highest-priority override,
/// ahead of RolePermission.ScopeOverride and Permission.DefaultScope.
/// </summary>
public class ScopeGrant : AuditableEntity<Guid>
{
    public Guid AdminId { get; set; }

    public Guid PermissionId { get; set; }

    /// <summary>Effective scope granted: "own", "own_tenant", "hierarchy", "all_tenants".</summary>
    [Required]
    [MaxLength(50)]
    public string Scope { get; set; } = null!;

    [MaxLength(500)]
    public string? Reason { get; set; }

    public DateTime GrantedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public Guid GrantedByAdminId { get; set; }

    public bool IsRevoked { get; set; }

    public DateTime? RevokedAt { get; set; }

    public Guid? RevokedByAdminId { get; set; }

    // Navigation
    public virtual Admin Admin { get; set; } = null!;
    public virtual Permission Permission { get; set; } = null!;
}
