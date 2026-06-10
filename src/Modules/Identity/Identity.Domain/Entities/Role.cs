using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Role entity - PURE DATA CLASS.
/// </summary>
public class Role : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(150)]
    public string NameEn { get; set; } = null!;

    [Required]
    [MaxLength(150)]
    public string NameAr { get; set; } = null!;

    [Required]
    [MaxLength(150)]
    public string Code { get; set; } = null!;

    [MaxLength(500)]
    public string? DescriptionEn { get; set; }

    [MaxLength(500)]
    public string? DescriptionAr { get; set; }

    public Guid? TenantId { get; set; }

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

    // Navigation
    public virtual Tenant? Tenant { get; set; }
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = [];
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];
    public virtual ICollection<RoleMenuItem> RoleMenuItems { get; set; } = [];
    public virtual ICollection<UserGroupRole> UserGroupRoles { get; set; } = [];
}
