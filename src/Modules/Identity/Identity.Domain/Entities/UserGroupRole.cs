namespace Identity.Domain.Entities;

/// <summary>
/// UserGroupRole junction entity - PURE DATA CLASS.
/// Links a UserGroup to a Role. All group members inherit this role.
/// </summary>
public class UserGroupRole : AuditableEntity<Guid>
{
    /// <summary>Identifier of the owning user group.</summary>
    public Guid UserGroupId { get; set; }

    /// <summary>Identifier of the role assigned to the group.</summary>
    public Guid RoleId { get; set; }

    // Navigation
    /// <summary>Navigation property to the owning user group.</summary>
    public virtual UserGroup UserGroup { get; set; } = null!;

    /// <summary>Navigation property to the assigned role.</summary>
    public virtual Role Role { get; set; } = null!;
}
