namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Full workspace response including the menu tree for that workspace.
/// Used by GET /api/workspaces/my — returns workspaces with their menus grouped.
/// </summary>
public sealed record WorkspaceWithMenuResponse(
    string Key,
    string NameEn,
    string NameAr,
    string? Icon,
    int? ColorHue,
    double? ColorChroma,
    IReadOnlyList<WorkspaceMenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes
);
