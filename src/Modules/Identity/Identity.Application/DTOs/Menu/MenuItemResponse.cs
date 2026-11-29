namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Response DTO for menu items.
/// </summary>
/// <param name="Id">Encrypted identifier of the item.</param>
/// <param name="Slug">Unique URL-friendly slug identifier.</param>
/// <param name="NameEn">English display name.</param>
/// <param name="NameAr">Arabic display name.</param>
/// <param name="Href">Navigation route path, or null for non-navigable group headers.</param>
/// <param name="Icon">Lucide icon identifier.</param>
/// <param name="Order">Sort order index among sibling menu items.</param>
/// <param name="Resource">Permission resource expression controlling item visibility.</param>
/// <param name="Actions">Resolved CRUD action permissions for this menu item.</param>
/// <param name="Children">Nested child menu items.</param>
/// <param name="IsActive">True if the menu item is active.</param>
/// <param name="RequiresTenantContext">True if the item requires an active tenant context.</param>
/// <param name="UserOverride">Administrator-specific override metadata, if present.</param>
/// <param name="TenantOverride">Tenant-level override metadata, if present.</param>
/// <param name="WorkspaceId">Encrypted Workspace DB Id. Null = item appears in all workspaces (legacy/global).</param>
/// <param name="IsSystem">True when seeded by a module provider — protects against accidental destructive edits.</param>
public sealed record MenuItemResponse(
    string Id,
    string Slug,
    string NameEn,
    string NameAr,
    string? Href,
    string? Icon,
    int Order,
    string? Resource,
    ActionsDto? Actions,
    IReadOnlyList<MenuItemResponse> Children,
    bool IsActive = true,
    bool RequiresTenantContext = false,
    MenuItemOverrideInfo? UserOverride = null,
    MenuItemOverrideInfo? TenantOverride = null,
    string? WorkspaceId = null,
    bool IsSystem = true
);
