using Core.Application.Abstractions;
using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Input payload for unified menu, workspace, and route authorization evaluation.
/// </summary>
public sealed record MenuAccessEvaluationContext(
    Guid? UserId,
    Guid? EffectiveTenantId,
    Guid? ClaimTenantId,
    bool IsSuperUser,
    bool IsSystemProtectedUser,
    IReadOnlyList<WorkspaceEntity> EnabledWorkspaces,
    IReadOnlyList<MenuItem> ActiveMenuItems,
    IReadOnlySet<string> UserPermissions,
    IReadOnlySet<string> PlatformOnlyPermissions,
    IReadOnlySet<Guid> ExplicitlyHiddenByRole,
    IFeatureChecker FeatureChecker
);
