namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Granular action permissions for a resource inside a workspace-grouped menu.
/// </summary>
public sealed record WorkspaceActionsDto(
    bool CanView,
    bool CanCreate,
    bool CanUpdate,
    bool CanDelete
);
