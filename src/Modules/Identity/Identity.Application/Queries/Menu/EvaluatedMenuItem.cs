using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Unified authorization evaluation result for a single active <see cref="MenuItem"/>.
/// </summary>
public sealed record EvaluatedMenuItem(
    MenuItem Item,
    WorkspaceEntity? OwningWorkspace,
    string? OwningWorkspaceKey,
    string? NormalizedRoute,
    string AccessState,
    string? RequiredFeature,
    bool EffectiveRequiresTenantContext,
    bool EffectiveRequiresPlatformContext,
    bool IsHiddenInSidebar,
    IReadOnlyList<string> Actions
);
