namespace Identity.Domain.Entities;

/// <summary>
/// UserGroupRole junction entity - PURE DATA CLASS.
/// Links a UserGroup to a Role. All group members inherit this role.
/// </summary>
public class UserGroupRole : AuditableEntity<Guid>
{
    public Guid UserGroupId { get; set; }
    public Guid RoleId { get; set; }

    // Navigation
    public virtual UserGroup UserGroup { get; set; } = null!;
    public virtual Role Role { get; set; } = null!;
}
