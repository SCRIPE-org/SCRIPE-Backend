using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// RolePermission junction entity — tracks permission assignments to roles.
/// Extends AuditableEntity so the AuditableEntityInterceptor captures
/// who assigned/unassigned each permission and when, with property-level diffs.
/// </summary>
public class RolePermission : AuditableEntity<Guid>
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
