using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Grants an Admin standing access to a tenant beyond their primary (JWT-claim) TenantId.
/// Used for platform support staff, multi-academy consultants, and other actors who need to
/// operate across more than one tenant without drill-down (X-Tenant-Context) each time.
/// Distinct from RolePermission.ScopeOverride (a role-level default) and from the
/// X-Tenant-Context drill-down header (system-admin, session-scoped, requires tenants.drill_down) —
/// this is a standing, auditable, per-admin grant to a specific tenant.
/// </summary>
public class TenantMembership : AuditableEntity<Guid>
{
    /// <summary>Identifier of the administrator granted cross-tenant membership.</summary>
    public Guid AdminId { get; set; }

    /// <summary>
    /// The tenant this membership grants access to. Deliberately NOT named "TenantId" —
    /// BaseDbContext.ApplyTenantFilters() auto-discovers any Guid/Guid? property literally
    /// named TenantId on every entity and applies the current-tenant global filter to it.
    /// That would silently restrict every membership query to rows matching the caller's own
    /// tenant, defeating the purpose of a cross-tenant membership record.
    /// </summary>
    public Guid MemberTenantId { get; set; }

    /// <summary>
    /// Role code effective for this admin while operating in this tenant.
    /// Null means the admin's home-tenant roles apply as-is.
    /// </summary>
    [MaxLength(50)]
    public string? EffectiveRoleCode { get; set; }

    /// <summary>UTC timestamp when membership was granted.</summary>
    public DateTime GrantedAt { get; set; }

    /// <summary>Optional UTC expiration timestamp of the membership grant.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Identifier of the administrator who granted this membership.</summary>
    public Guid GrantedByAdminId { get; set; }

    // Navigation
    /// <summary>Navigation property to the member administrator.</summary>
    public virtual global::Identity.Domain.Entities.User Admin { get; set; } = null!;

    /// <summary>Navigation property to the granted member tenant.</summary>
    public virtual Tenant MemberTenant { get; set; } = null!;
}
