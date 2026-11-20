namespace Identity.Application.DTOs.Workspace;

/// <summary>
/// Lightweight workspace response for the primary rail and workspace list.
/// </summary>
public sealed record WorkspaceResponse(
    string Id,
    string Key,
    string NameEn,
    string NameAr,
    string? Icon,
    int SortOrder,
    bool IsSystem,
    bool IsEnabled,
    int? ColorHue,
    double? ColorChroma,
    int MenuItemCount
);
