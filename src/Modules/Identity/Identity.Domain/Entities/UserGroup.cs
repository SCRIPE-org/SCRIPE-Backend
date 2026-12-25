using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// UserGroup entity - PURE DATA CLASS.
/// A named container within a Tenant that holds Roles, Members, and optional Restriction Overrides.
/// Enables bulk permission management: assign roles to a group, add admins to that group,
/// and all members inherit the group's roles automatically.
/// </summary>
public class UserGroup : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>English display name of the user group.</summary>
    [Required]
    [MaxLength(100)]
    public string NameEn { get; set; } = null!;

    /// <summary>Arabic display name of the user group.</summary>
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

    /// <summary>Optional English description of the user group.</summary>
    [MaxLength(500)]
    public string? DescriptionEn { get; set; }

    /// <summary>Optional Arabic description of the user group.</summary>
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
    /// <summary>Navigation property to the owning tenant.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>Administrators assigned to this user group.</summary>
    public virtual ICollection<UserGroupMembership> UserGroupMemberships { get; set; } = [];

    /// <summary>Roles granted to members of this user group.</summary>
    public virtual ICollection<UserGroupRole> UserGroupRoles { get; set; } = [];

    /// <summary>Field-level restriction overrides attached to this user group.</summary>
    public virtual ICollection<UserGroupRestriction> UserGroupRestrictions { get; set; } = [];

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
