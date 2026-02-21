namespace Identity.Domain.Entities;

/// <summary>
/// AdminUserGroup junction entity - PURE DATA CLASS.
/// Links an Admin to a UserGroup (membership).
/// An admin inherits all roles assigned to the group.
/// </summary>
public class AdminUserGroup : AuditableEntity<Guid>
{
    public Guid AdminId { get; set; }
    public Guid UserGroupId { get; set; }

    // Navigation
    public virtual Admin Admin { get; set; } = null!;
    public virtual UserGroup UserGroup { get; set; } = null!;
}
