using Core.Domain.Primitives;
using Identity.Domain.Enums;

namespace Identity.Domain.Entities;

/// <summary>
/// Auditable, revocable, time-bound scoped grant for an administrator.
/// Operational resource and tenant-context targets are scalar references so Identity does not
/// own or navigate to feature-module aggregates.
/// </summary>
public class OperationalScopeGrant : AuditableEntity<Guid>
{
    /// <summary>Identifier of the administrator receiving the operational scope grant.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Tenant security boundary for this grant.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Kind of operational resource targeted by this grant.</summary>
    public OperationalScopeTargetKind TargetKind { get; set; }

    /// <summary>Identifier of the target operational resource.</summary>
    public Guid TargetId { get; set; }

    /// <summary>UTC timestamp when the grant became active.</summary>
    public DateTime GrantedAt { get; set; }

    /// <summary>Optional UTC timestamp when the grant expires.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Auditable business reason supplied by the authorized grant manager.</summary>
    public string? Reason { get; set; }

    /// <summary>Identifier of the administrator who issued this grant.</summary>
    public Guid GrantedByAdminId { get; set; }

    /// <summary>Whether the grant has been revoked prior to expiration.</summary>
    public bool IsRevoked { get; set; }

    /// <summary>UTC timestamp when the grant was revoked, if applicable.</summary>
    public DateTime? RevokedAt { get; set; }

    /// <summary>Identifier of the administrator who revoked this grant, if revoked.</summary>
    public Guid? RevokedByAdminId { get; set; }

    /// <summary>Navigation property to the grantee administrator.</summary>
    public virtual global::Identity.Domain.Entities.User Admin { get; set; } = null!;

    /// <summary>Navigation property to the scoped tenant.</summary>
    public virtual Tenant Tenant { get; set; } = null!;
}
