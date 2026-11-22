namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Menu item response inside a workspace-grouped menu (lighter — no nested workspace context).
/// </summary>
public sealed record WorkspaceMenuItemResponse(
    string Id,
    string Slug,
    string NameEn,
    string NameAr,
    string? Href,
    string? Icon,
    int Order,
    string? Resource,
    WorkspaceActionsDto? Actions,
    IReadOnlyList<WorkspaceMenuItemResponse> Children
);
