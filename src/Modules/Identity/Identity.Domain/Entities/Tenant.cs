using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Tenant entity - PURE DATA CLASS.
/// Represents a hierarchical organization unit (company, branch, department).
/// </summary>
public class Tenant : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = null!;

    public Guid? ParentTenantId { get; set; }

    public int HierarchyLevel { get; set; }

    [MaxLength(1000)]
    public string HierarchyPath { get; set; } = "/";

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    // ===== SUBSCRIPTION STATUS (CACHED FROM ENTITLEMENTS) =====
    [MaxLength(100)]
    public string? EditionName { get; set; }

    public DateTime? EditionEndDate { get; set; }

    // Navigation
    public virtual Tenant? ParentTenant { get; set; }
    public virtual ICollection<Tenant> ChildTenants { get; set; } = [];
    public virtual ICollection<Role> Roles { get; set; } = [];
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];
    public virtual ICollection<TenantPermission> TenantPermissions { get; set; } = [];
    public virtual ICollection<UserGroup> UserGroups { get; set; } = [];
    public virtual TenantSettings? Settings { get; set; }
}
