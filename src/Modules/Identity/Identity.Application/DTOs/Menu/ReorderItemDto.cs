namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Single menu item's new position in drag-drop reorder.
/// </summary>
public sealed record ReorderItemDto(string Id, int Order, string? ParentMenuItemId);
