using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// UserGroup entity - PURE DATA CLASS.
/// A named container within a Tenant that holds Roles, Members, and optional Restriction Overrides.
/// Enables bulk permission management: assign roles to a group, add admins to that group,
/// and all members inherit the group's roles automatically.
/// </summary>
public class UserGroup : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(100)]
    public string NameEn { get; set; } = null!;

    [Required]
    [MaxLength(100)]
    public string NameAr { get; set; } = null!;

    /// <summary>
    /// Machine-friendly identifier (e.g., HR_STAFF, FINANCE_TEAM).
    /// Only A-Z, 0-9, _ allowed. Unique per tenant.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = null!;

    [MaxLength(500)]
    public string? DescriptionEn { get; set; }

    [MaxLength(500)]
    public string? DescriptionAr { get; set; }

    /// <summary>
    /// The tenant this group belongs to. Null for system-level groups (like system roles).
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// When false, the group stops granting roles to members but keeps them enrolled.
    /// Reactivating restores all role grants instantly.
    /// </summary>
    public new bool IsActive { get; set; } = true;

    // Navigation
    public virtual Tenant? Tenant { get; set; }
    public virtual ICollection<AdminUserGroup> AdminUserGroups { get; set; } = [];
    public virtual ICollection<UserGroupRole> UserGroupRoles { get; set; } = [];
    public virtual ICollection<UserGroupRestriction> UserGroupRestrictions { get; set; } = [];
}
