namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Response DTO for menu items.
/// </summary>
public sealed record MenuItemResponse(
    Guid Id,
    string Slug,
    string NameEn,
    string NameAr,
    string? Href,
    string? Icon,
    int Order,
    string? Resource,
    ActionsDto? Actions,
    IReadOnlyList<MenuItemResponse> Children,
    bool IsActive = true
);

/// <summary>
/// Granular action permissions for a resource.
/// </summary>
public sealed record ActionsDto(bool CanView, bool CanCreate, bool CanUpdate, bool CanDelete);

/// <summary>
/// Full menu response with routes.
/// </summary>
public sealed record MyMenuResponse(
    IReadOnlyList<MenuItemResponse> MenuItems,
    IReadOnlyList<string> Routes
);
