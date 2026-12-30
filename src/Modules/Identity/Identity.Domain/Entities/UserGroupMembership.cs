namespace Identity.Domain.Entities;

/// <summary>
/// UserGroup junction entity - PURE DATA CLASS.
/// Links an User to a UserGroup (membership).
/// A user inherits all roles assigned to the group.
/// </summary>
public class UserGroupMembership : AuditableEntity<Guid>
{
    /// <summary>Identifier of the operator belonging to the group.</summary>
    public Guid UserId { get; set; }

    /// <summary>Identifier of the user group.</summary>
    public Guid UserGroupId { get; set; }

    // Navigation
    /// <summary>Navigation property to the member operator.</summary>
    public virtual global::Identity.Domain.Entities.User User { get; set; } = null!;

    /// <summary>Navigation property to the owning user group.</summary>
    public virtual UserGroup UserGroup { get; set; } = null!;
}
