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
    /// <summary>
    /// Tenant identifier for multi-tenant data isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// User identifier of the manager receiving the delegated visibility grant.
    /// </summary>
    public Guid ManagerUserId { get; set; }

    /// <summary>
    /// Scope classification of the grant (Team, OwnerUser, or individual Record).
    /// </summary>
    public ManagerGrantScopeKind ScopeKind { get; set; }

    /// <summary>
    /// Target team ID whose records are made visible, when ScopeKind is Team.
    /// </summary>
    public Guid? TargetTeamId { get; set; }

    /// <summary>
    /// Target owner user ID whose records are made visible, when ScopeKind is OwnerUser.
    /// </summary>
    public Guid? TargetOwnerUserId { get; set; }

    /// <summary>
    /// Target entity type (e.g. Lead, Account, Contact, Opportunity), when ScopeKind is Record.
    /// </summary>
    public CrmGrantEntityType? TargetEntityType { get; set; }

    /// <summary>
    /// Target entity primary key, when ScopeKind is Record.
    /// </summary>
    public Guid? TargetEntityId { get; set; }

    /// <summary>
    /// User identifier of the administrator who created this grant.
    /// </summary>
    public Guid GrantedByUserId { get; set; }

    /// <summary>
    /// UTC timestamp when this grant was authorized.
    /// </summary>
    public DateTime GrantedAtUtc { get; set; }

    /// <summary>
    /// Optional UTC timestamp when this grant expires. If null, the grant remains active until revoked.
    /// </summary>
    public DateTime? ExpiresAtUtc { get; set; }

    /// <summary>
    /// Optional UTC timestamp when this grant was explicitly revoked before expiration.
    /// </summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>
    /// Checks whether this manager grant is currently effective and active.
    /// </summary>
    /// <param name="utcNow">Current UTC timestamp for evaluation.</param>
    /// <returns>True if the grant is non-revoked and non-expired.</returns>
    public bool IsActiveAt(DateTime utcNow) =>
        RevokedAtUtc == null && (ExpiresAtUtc == null || ExpiresAtUtc > utcNow);
}
