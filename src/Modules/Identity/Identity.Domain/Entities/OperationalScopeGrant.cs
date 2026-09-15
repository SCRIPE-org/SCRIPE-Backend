using Core.Domain.Primitives;
using Identity.Domain.Enums;

namespace Identity.Domain.Entities;

/// <summary>
/// Auditable, revocable, time-bound operational data-scope grant for an administrator.
/// The target is deliberately a generic scalar reference so Identity does not own, navigate to,
/// or depend on a Facility or Scheduling aggregate.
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
