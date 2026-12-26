using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial loader helpers fetching context-scoped <see cref="RoleWorkspaceEntryPolicy"/>
/// and <see cref="AdminWorkspaceEntryPreference"/> rules for 6-tier per-workspace entry resolution.
/// </summary>
internal static partial class MenuAccessEvaluationLoader
{
    private static async Task<(
        IReadOnlyList<RoleWorkspaceEntryPolicy> RolePolicies,
        IReadOnlyList<UserWorkspaceEntryPreference> AdminPreferences
    )> LoadWorkspaceEntryRulesAsync(
        Guid? adminId,
        Guid? effectiveTenantId,
        IReadOnlyList<RoleEntity> scopedRoles,
        IRoleWorkspaceEntryPolicyRepository? rolePolicyRepository,
        IUserWorkspaceEntryPreferenceRepository? adminPreferenceRepository,
        CancellationToken ct
    )
    {
        IReadOnlyList<RoleWorkspaceEntryPolicy> rolePolicies = [];
        if (rolePolicyRepository is not null && scopedRoles.Count > 0)
        {
            rolePolicies =
                await rolePolicyRepository.GetByRoleIdsAsync(scopedRoles.Select(r => r.Id), ct)
                ?? [];
        }

        IReadOnlyList<UserWorkspaceEntryPreference> adminPreferences = [];
        if (adminId.HasValue && adminPreferenceRepository is not null)
        {
            var contextKey = UserWorkspaceEntryPreference.NormalizeContextKey(effectiveTenantId);
            adminPreferences =
                await adminPreferenceRepository.GetByAdminAndContextAsync(
                    adminId.Value,
                    contextKey,
                    ct
                ) ?? [];
        }

        return (rolePolicies, adminPreferences);
    }
}
