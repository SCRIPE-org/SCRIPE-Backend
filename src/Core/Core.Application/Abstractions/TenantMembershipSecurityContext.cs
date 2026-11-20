namespace Core.Application.Abstractions;

/// <summary>
/// Resolved role and target-tenant-intersected permission boundaries for a membership-based tenant context switch.
/// </summary>
/// <param name="Roles">Effective role codes applicable in the target tenant without platform escalation.</param>
/// <param name="Permissions">Permissions granted by the effective role intersected with the target tenant's active entitlements.</param>
/// <param name="PermissionScopes">Target-tenant permission scope overrides resolved from active membership roles.</param>
public sealed record TenantMembershipSecurityContext(
    IReadOnlyList<string> Roles,
    HashSet<string> Permissions,
    IReadOnlyDictionary<string, string>? PermissionScopes = null
);
