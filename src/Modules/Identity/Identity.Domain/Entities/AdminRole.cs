namespace Identity.Domain.Entities;

/// <summary>
/// AdminRole junction entity - PURE DATA CLASS.
/// </summary>
public class AdminRole : AuditableEntity<Guid>
{
    public Guid AdminId { get; set; }
    public Guid RoleId { get; set; }
    public Guid? TenantId { get; set; }
    public bool InheritToChildren { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public Guid? AssignedBy { get; set; }

    // Navigation
    public virtual Admin Admin { get; set; } = null!;
    public virtual Role Role { get; set; } = null!;
    public virtual Tenant? Tenant { get; set; }
}
