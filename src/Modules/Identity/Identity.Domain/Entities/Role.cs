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

    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = null!;

    [MaxLength(500)]
    public string? Description { get; set; }

    public Guid? TenantId { get; set; }

    public bool IsSystem { get; set; }

    public int Priority { get; set; }

    // Navigation
    public virtual Tenant? Tenant { get; set; }
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = [];
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];
}
