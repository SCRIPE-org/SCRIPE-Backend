using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Unified evaluation result for an enabled <see cref="WorkspaceEntity"/>.
/// </summary>
public sealed record EvaluatedWorkspace(
    WorkspaceEntity Workspace,
    bool IsIncludedInRail,
    bool IsLocked,
    string? LockReason,
    string? EffectivePlatformHomeRoute,
    int AccessibleVisibleItemCount,
    IReadOnlyList<EvaluatedMenuItem> SidebarVisibleItems,
    IReadOnlyList<EvaluatedMenuItem> AllEvaluatedItems
);
