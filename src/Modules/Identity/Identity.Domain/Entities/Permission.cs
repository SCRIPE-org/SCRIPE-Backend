using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Permission entity - PURE DATA CLASS.
/// </summary>
public class Permission : Entity<Guid>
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
    public string? Description { get; set; }

    [MaxLength(100)]
    public string? Category { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsSystem { get; set; }

    // Computed
    public string PermissionCode => $"{Resource}.{Action}";

    // Navigation
    public virtual ICollection<RolePermission> RolePermissions { get; set; } = [];
}
