using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Role entity - PURE DATA CLASS.
/// </summary>
public class Role : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>English display name of the role.</summary>
    [Required]
    [MaxLength(150)]
    public string NameEn { get; set; } = null!;

    /// <summary>Arabic display name of the role.</summary>
    [Required]
    [MaxLength(150)]
    public string NameAr { get; set; } = null!;

    /// <summary>Unique programmatic code for the role.</summary>
    [Required]
    [MaxLength(150)]
    public string Code { get; set; } = null!;

    /// <summary>Optional English description of the role's purpose.</summary>
    [MaxLength(500)]
    public string? DescriptionEn { get; set; }

    /// <summary>Optional Arabic description of the role's purpose.</summary>
    [MaxLength(500)]
    public string? DescriptionAr { get; set; }

    /// <summary>Optional owning tenant ID, or null for platform-wide roles.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Indicates whether this role is a seeded built-in system role.</summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// Whether this role can be deleted. System roles cannot be deleted.
    /// </summary>
    public bool IsDeletable { get; set; } = true;

    /// <summary>
    /// Whether this role's permissions can be modified.
    /// Super admin roles have locked permissions.
    /// </summary>
    public bool IsPermissionLocked { get; set; }

    /// <summary>
    /// Whether this is the tenant's super admin role (has all tenant permissions).
    /// Each tenant has exactly one super admin role.
    /// </summary>
    public bool IsTenantSuperAdmin { get; set; }

    /// <summary>
    /// Whether this is the tenant's default role (assigned to new users).
    /// Each tenant has exactly one default role.
    /// </summary>
    public bool IsDefaultRole { get; set; }

    /// <summary>
    /// Role priority. Lower number = higher priority. 0 = highest.
    /// </summary>
    public int Priority { get; set; }

    /// <summary>Structured startup landing token (e.g. "default", "overview", "hub", "workspace:crm", "menu:crm-leads").</summary>
    [MaxLength(128)]
    public string? DefaultLandingTarget { get; set; }

    /// <summary>When true on non-Super-Admin roles, overrides personal startup preference while still allowing authorized explicit deep links.</summary>
    public bool IsLandingEnforced { get; set; }

    // Navigation
    /// <summary>Navigation property to the owning tenant, if tenant-scoped.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>Permissions assigned to this role.</summary>
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = [];

    /// <summary>Administrators holding this role.</summary>
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];

    /// <summary>Menu items accessible via this role.</summary>
    public virtual ICollection<RoleMenuItem> RoleMenuItems { get; set; } = [];

    /// <summary>User groups that grant this role.</summary>
    public virtual ICollection<UserGroupRole> UserGroupRoles { get; set; } = [];

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
