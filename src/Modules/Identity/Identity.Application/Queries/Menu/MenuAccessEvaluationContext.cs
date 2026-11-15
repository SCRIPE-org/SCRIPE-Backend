using Core.Application.Abstractions;
using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Input payload for unified menu, workspace, and route authorization evaluation.
/// </summary>
public sealed record MenuAccessEvaluationContext(
    Guid? AdminId,
    Guid? EffectiveTenantId,
    Guid? ClaimTenantId,
    bool IsSuperAdmin,
    bool IsSystemProtectedAdmin,
    IReadOnlyList<WorkspaceEntity> EnabledWorkspaces,
    IReadOnlyList<MenuItem> ActiveMenuItems,
    IReadOnlySet<string> AdminPermissions,
    IReadOnlySet<string> PlatformOnlyPermissions,
    IReadOnlySet<Guid> ExplicitlyHiddenByRole,
    IReadOnlyDictionary<Guid, TenantMenuOverride> OverridesByMenuItemId,
    IFeatureChecker FeatureChecker
);
