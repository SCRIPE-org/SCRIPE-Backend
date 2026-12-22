namespace Identity.Domain.Entities;

/// <summary>
/// AdminRole junction entity - PURE DATA CLASS.
/// </summary>
public class UserRole : AuditableEntity<Guid>
{
    /// <summary>Identifier of the administrator.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Identifier of the assigned role.</summary>
    public Guid RoleId { get; set; }

    /// <summary>Optional tenant scope for this role assignment.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Whether this role inherits downward to child tenants.</summary>
    public bool InheritToChildren { get; set; }

    /// <summary>Optional UTC expiration timestamp for time-bound assignments.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Optional identifier of the administrator who granted this role.</summary>
    public Guid? AssignedBy { get; set; }

    // Navigation
    /// <summary>Navigation property to the assigned administrator.</summary>
    public virtual global::Identity.Domain.Entities.User Admin { get; set; } = null!;

    /// <summary>Navigation property to the assigned role.</summary>
    public virtual Role Role { get; set; } = null!;

    /// <summary>Navigation property to the scoped tenant, if any.</summary>
    public virtual Tenant? Tenant { get; set; }
}
