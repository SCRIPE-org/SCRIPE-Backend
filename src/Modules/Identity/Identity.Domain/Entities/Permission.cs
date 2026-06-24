using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Permission entity - PURE DATA CLASS.
/// </summary>
public class Permission : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(100)]
    public string Resource { get; set; } = null!;

    [Required]
    [MaxLength(50)]
    public string Action { get; set; } = null!;

    [MaxLength(50)]
    public string DefaultScope { get; set; } = "own_tenant";

    [MaxLength(500)]
    public string? DescriptionEn { get; set; }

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

    public int DisplayOrder { get; set; }

    public bool IsSystem { get; set; }

    // Computed
    public string PermissionCode => $"{Resource}.{Action}";

    // Navigation
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = [];
    public virtual ICollection<TenantPermission> TenantPermissions { get; set; } = [];
}
