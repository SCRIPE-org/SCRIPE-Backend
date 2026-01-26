using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// RolePermission junction entity - PURE DATA CLASS.
/// </summary>
public class RolePermission : Entity<Guid>
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }

    [MaxLength(50)]
    public string? ScopeOverride { get; set; }

    [MaxLength(2000)]
    public string? RestrictedFieldsJson { get; set; }

    // Navigation
    public virtual Role Role { get; set; } = null!;
    public virtual Permission Permission { get; set; } = null!;
}
