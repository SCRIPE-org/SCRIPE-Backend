using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// Explicit manager access grant under D4/B visibility policy.
/// Authorizes a manager user to view records within a team scope, owner scope, or individual record scope.
/// </summary>
public class CrmRecordManagerGrant : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid ManagerUserId { get; set; }
    public ManagerGrantScopeKind ScopeKind { get; set; }

    public Guid? TargetTeamId { get; set; }
    public Guid? TargetOwnerUserId { get; set; }
    public CrmGrantEntityType? TargetEntityType { get; set; }
    public Guid? TargetEntityId { get; set; }

    public Guid GrantedByUserId { get; set; }
    public DateTime GrantedAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>
    /// Checks whether this manager grant is currently effective and active.
    /// </summary>
    public bool IsActiveAt(DateTime utcNow) =>
        RevokedAtUtc == null && (ExpiresAtUtc == null || ExpiresAtUtc > utcNow);
}
