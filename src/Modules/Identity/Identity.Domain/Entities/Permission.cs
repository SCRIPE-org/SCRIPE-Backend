using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Permission entity - PURE DATA CLASS.
/// </summary>
public class Permission : AuditableEntity<Guid>
{
    /// <summary>Resource segment of the permission code (e.g. "admins", "venues").</summary>
    [Required]
    [MaxLength(100)]
    public string Resource { get; set; } = null!;

    /// <summary>Action segment of the permission code (e.g. "view", "manage").</summary>
    [Required]
    [MaxLength(50)]
    public string Action { get; set; } = null!;

    /// <summary>Default access scope applied when no role override is specified.</summary>
    [MaxLength(50)]
    public string DefaultScope { get; set; } = "own_tenant";

    /// <summary>Optional English description of what this permission grants.</summary>
    [MaxLength(500)]
    public string? DescriptionEn { get; set; }

    /// <summary>Optional Arabic description of what this permission grants.</summary>
    [MaxLength(500)]
    public string? DescriptionAr { get; set; }

    /// <summary>
    /// English name for display
    /// </summary>
    [MaxLength(200)]
    public string? NameEn { get; set; }

    /// <summary>
    /// Arabic name for display
    /// </summary>
    [MaxLength(200)]
    public string? NameAr { get; set; }

    /// <summary>Logical permission grouping category for administration UI.</summary>
    [MaxLength(100)]
    public string? Category { get; set; }

    /// <summary>
    /// Module this permission belongs to (e.g. "Identity", "ERP", "Chat").
    /// Set by each module's seeder at startup. Read by Entitlements for feature gating.
    /// Identity's business logic NEVER queries or filters by this field.
    /// </summary>
    [MaxLength(100)]
    public string? RequiredModule { get; set; }

    /// <summary>
    /// Specific edition feature key that controls this permission (e.g. "Identity.Impersonation.Enabled").
    /// When set, SyncPermissionsForModulesAsync only grants this permission if the feature value is "true".
    /// When null, the permission is granted whenever RequiredModule is enabled (backward compat).
    /// </summary>
    [MaxLength(200)]
    public string? RequiredFeature { get; set; }

    /// <summary>Relative sort order within its category.</summary>
    public int DisplayOrder { get; set; }

    /// <summary>Whether this permission is system-seeded and protected from deletion.</summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// When true, this permission must never be auto-granted to a tenant's own role — not by
    /// RequiredFeature/RequiredModule matching, not by bundle expansion. Reachable only through
    /// an explicit platform-admin role assignment. Use for permissions that manage data across
    /// ALL tenants (e.g. the platform billing dashboard, cross-tenant subscription management,
    /// the platform's own CRM) as opposed to a tenant's self-service permissions over their own
    /// data, even when both happen to share a RequiredFeature tag that looks tenant-facing.
    /// </summary>
    public bool PlatformOnly { get; set; }

    // Computed
    /// <summary>Canonical dot-delimited permission code (<c>{Resource}.{Action}</c>).</summary>
    public string PermissionCode => $"{Resource}.{Action}";

    // Navigation
    /// <summary>Role permission assignments referencing this permission.</summary>
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = [];

    /// <summary>Tenant permission grants referencing this permission.</summary>
    public virtual ICollection<TenantPermission> TenantPermissions { get; set; } = [];
}
