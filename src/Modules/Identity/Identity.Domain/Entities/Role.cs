using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Role entity - PURE DATA CLASS.
/// </summary>
public class Role : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = null!;

    [MaxLength(100)]
    public string? NameEn { get; set; }

    [MaxLength(100)]
    public string? NameAr { get; set; }

    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = null!;

    [MaxLength(500)]
    public string? Description { get; set; }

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
    /// Role priority. Lower number = higher priority. 0 = highest.
    /// </summary>
    public int Priority { get; set; }

    // Navigation
    public virtual Tenant? Tenant { get; set; }
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = [];
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];
}
