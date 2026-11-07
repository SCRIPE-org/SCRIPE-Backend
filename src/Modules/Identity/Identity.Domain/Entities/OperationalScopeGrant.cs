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
    public Guid AdminId { get; set; }

    /// <summary>Tenant security boundary for this grant.</summary>
    public Guid TenantId { get; set; }

    public OperationalScopeTargetKind TargetKind { get; set; }

    public Guid TargetId { get; set; }

    public DateTime GrantedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    /// <summary>Auditable business reason supplied by the authorized grant manager.</summary>
    public string? Reason { get; set; }

    public Guid GrantedByAdminId { get; set; }

    public bool IsRevoked { get; set; }

    public DateTime? RevokedAt { get; set; }

    public Guid? RevokedByAdminId { get; set; }

    public virtual Admin Admin { get; set; } = null!;
    public virtual Tenant Tenant { get; set; } = null!;
}
