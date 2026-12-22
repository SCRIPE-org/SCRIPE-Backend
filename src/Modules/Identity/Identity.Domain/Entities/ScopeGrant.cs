using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;
using Identity.Domain.Events;

namespace Identity.Domain.Entities;

/// <summary>
/// Ad-hoc, auditable, time-bound access-scope grant for a specific admin and permission —
/// distinct from RolePermission.ScopeOverride (a static default applied to every holder of a
/// role). ScopeGrant lets an admin be granted (or have revoked) a wider or narrower effective
/// scope than their role default for a single permission, with a reason and expiry.
/// Consulted by IDataScopeService.GetEffectiveScopeAsync as the highest-priority override,
/// ahead of RolePermission.ScopeOverride and Permission.DefaultScope.
/// </summary>
public class ScopeGrant : AggregateRoot<Guid>
{
    /// <summary>Identifier of the administrator granted the permission scope override.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Denormalized tenant identifier (mirrors grantee <see cref="Admin.TenantId"/>; null for platform-level admins) for direct Row-Level Security enforcement.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Identifier of the permission whose effective scope is overridden.</summary>
    public Guid PermissionId { get; set; }

    /// <summary>Effective inter-tenant scope granted: "own", "own_tenant", "hierarchy", "all_tenants".</summary>
    [Required]
    [MaxLength(50)]
    public string Scope { get; set; } = null!;

    /// <summary>
    /// Optional intra-tenant record scope granted (Option D Axis 2: e.g. <c>own</c>, <c>team</c>, <c>managed_teams</c>, <c>tenant_all</c>).
    /// </summary>
    [MaxLength(32)]
    public string? RecordScope { get; set; }

    /// <summary>
    /// Optional provenance link to the <see cref="AdminDelegation"/> that produced this grant,
    /// enabling cascading revocation and delegation ceiling enforcement.
    /// </summary>
    public Guid? DelegationId { get; set; }

    /// <summary>Optional business justification for granting the scope override.</summary>
    [MaxLength(500)]
    public string? Reason { get; set; }

    /// <summary>UTC timestamp when the grant became active.</summary>
    public DateTime GrantedAt { get; set; }

    /// <summary>Optional UTC expiration timestamp of the grant.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Identifier of the administrator who created this grant.</summary>
    public Guid GrantedByAdminId { get; set; }

    /// <summary>Whether the grant has been revoked.</summary>
    public bool IsRevoked { get; set; }

    /// <summary>UTC timestamp when the grant was revoked, if revoked.</summary>
    public DateTime? RevokedAt { get; set; }

    /// <summary>Identifier of the administrator who revoked this grant, if revoked.</summary>
    public Guid? RevokedByAdminId { get; set; }

    // Navigation
    /// <summary>Navigation property to the grantee administrator.</summary>
    public virtual global::Identity.Domain.Entities.User Admin { get; set; } = null!;

    /// <summary>Navigation property to the overridden permission.</summary>
    public virtual Permission Permission { get; set; } = null!;

    /// <summary>
    /// Enqueues the durable outbox domain event representing grant creation before persistence.
    /// </summary>
    public void MarkGranted()
    {
        AddDomainEvent(
            new ScopedAccessGrantedEvent(
                AdminId: AdminId,
                PermissionId: PermissionId,
                Scope: Scope,
                GrantedByAdminId: GrantedByAdminId,
                ExpiresAt: ExpiresAt,
                TenantId: TenantId
            )
        );
    }

    /// <summary>
    /// Marks the grant as revoked and enqueues the durable outbox revocation event in the same transaction.
    /// </summary>
    public void Revoke(Guid revokedByAdminId, DateTime revokedAtUtc)
    {
        if (IsRevoked)
            return;

        IsRevoked = true;
        RevokedAt = revokedAtUtc;
        RevokedByAdminId = revokedByAdminId;
        AddDomainEvent(
            new ScopedAccessRevokedEvent(
                AdminId: AdminId,
                PermissionId: PermissionId,
                RevokedByAdminId: revokedByAdminId,
                TenantId: TenantId
            )
        );
    }
}
