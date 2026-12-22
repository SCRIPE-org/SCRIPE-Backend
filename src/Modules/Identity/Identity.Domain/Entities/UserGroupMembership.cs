namespace Identity.Domain.Entities;

/// <summary>
/// AdminUserGroup junction entity - PURE DATA CLASS.
/// Links an Admin to a UserGroup (membership).
/// An admin inherits all roles assigned to the group.
/// </summary>
public class UserGroupMembership : AuditableEntity<Guid>
{
    /// <summary>Identifier of the administrator belonging to the group.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Identifier of the user group.</summary>
    public Guid UserGroupId { get; set; }

    // Navigation
    /// <summary>Navigation property to the member administrator.</summary>
    public virtual global::Identity.Domain.Entities.User Admin { get; set; } = null!;

    /// <summary>Navigation property to the owning user group.</summary>
    public virtual UserGroup UserGroup { get; set; } = null!;
}
