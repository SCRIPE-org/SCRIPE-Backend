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
    /// <summary>Identifier of the role receiving the permission.</summary>
    public Guid RoleId { get; set; }

    /// <summary>Identifier of the granted permission.</summary>
    public Guid PermissionId { get; set; }

    /// <summary>Optional scope override limiting or expanding access scope for this permission.</summary>
    [MaxLength(50)]
    public string? ScopeOverride { get; set; }

    /// <summary>Optional JSON payload specifying restricted fields for this permission.</summary>
    [MaxLength(2000)]
    public string? RestrictedFieldsJson { get; set; }

    // Navigation
    /// <summary>Navigation property to the associated role.</summary>
    public virtual Role Role { get; set; } = null!;

    /// <summary>Navigation property to the associated permission.</summary>
    public virtual Permission Permission { get; set; } = null!;
}
