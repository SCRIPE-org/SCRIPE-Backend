namespace Identity.Application.DTOs.Account;

/// <summary>
/// Persisted per-workspace startup preference response for a single workspace in the active server context.
/// </summary>
/// <param name="WorkspaceKey">Canonical workspace key (e.g. <c>crm</c>).</param>
/// <param name="ContextKey">Server-derived context scope (<c>platform</c> or tenant GUID).</param>
/// <param name="Target">Normalized <c>menu:&lt;slug&gt;</c> token.</param>
/// <param name="MenuItemSlug">Authorized leaf menu item slug.</param>
/// <param name="MenuItemNameEn">English leaf display name.</param>
/// <param name="MenuItemNameAr">Arabic leaf display name.</param>
/// <param name="Route">Normalized internal route for the selected leaf.</param>
/// <param name="UpdatedAt">UTC timestamp when the override was saved.</param>
public sealed record AdminWorkspaceEntryPreferenceDto(
    string WorkspaceKey,
    string ContextKey,
    string Target,
    string MenuItemSlug,
    string MenuItemNameEn,
    string MenuItemNameAr,
    string Route,
    DateTime UpdatedAt
);
