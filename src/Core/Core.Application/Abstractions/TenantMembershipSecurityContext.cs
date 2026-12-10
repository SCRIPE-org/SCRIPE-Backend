using Core.Application.Authorization;

namespace Core.Application.Abstractions;

/// <summary>
/// Resolved role and target-tenant-intersected permission boundaries for a membership-based tenant context switch.
/// </summary>
/// <param name="Roles">Effective role codes applicable in the target tenant without platform escalation.</param>
/// <param name="Permissions">Permissions granted by the effective role intersected with the target tenant's active entitlements.</param>
/// <param name="PermissionScopes">Target-tenant permission scope overrides resolved from active membership roles.</param>
/// <param name="RestrictedFields">Effective restricted fields (role intersection + group union) resolved for the membership context.</param>
/// <param name="PermissionRecordScopes">Target-tenant intra-tenant per-action record scopes resolved from active membership roles.</param>
/// <param name="BoundGrants">Indivisible BoundGrant tuples bound strictly to the target member tenant (MembershipExactTenant).</param>
public sealed record TenantMembershipSecurityContext(
    IReadOnlyList<string> Roles,
    HashSet<string> Permissions,
    IReadOnlyDictionary<string, string>? PermissionScopes = null,
    IReadOnlyDictionary<string, List<string>>? RestrictedFields = null,
    IReadOnlyDictionary<string, string>? PermissionRecordScopes = null,
    IReadOnlyList<BoundGrant>? BoundGrants = null
);
