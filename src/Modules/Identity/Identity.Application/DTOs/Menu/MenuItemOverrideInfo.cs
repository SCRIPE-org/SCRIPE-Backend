namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Light override info attached to each menu item (admin view only).
/// Contains just enough data for the customize dialog and remove-override button.
/// </summary>
public sealed record MenuItemOverrideInfo(
    string Id,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    string? ParentMenuItemIdOverride,
    bool IsHidden
);
