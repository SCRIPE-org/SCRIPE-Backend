namespace API.Controllers;

/// <summary>
/// Request payload for saving or updating a menu override in a specific scope.
/// </summary>
/// <param name="MenuItemId">The encrypted target menu item identifier.</param>
/// <param name="Scope">The override scope (User or Tenant).</param>
/// <param name="NameEnOverride">Optional English display name override.</param>
/// <param name="NameArOverride">Optional Arabic display name override.</param>
/// <param name="OrderOverride">Optional sort order override.</param>
/// <param name="ParentMenuItemIdOverride">Optional encrypted parent menu item override (empty string moves to root).</param>
/// <param name="IsHidden">Whether the menu item is hidden in the specified scope.</param>
public sealed record SaveMenuOverrideRequest(
    string MenuItemId,
    global::Identity.Domain.Entities.MenuOverrideScope Scope,
    string? NameEnOverride,
    string? NameArOverride,
    int? OrderOverride,
    string? ParentMenuItemIdOverride,
    bool IsHidden
);
