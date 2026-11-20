namespace Identity.Application.Commands.Menu;

/// <summary>
/// Represents a single menu item's new position and optional parent menu item.
/// </summary>
public sealed record ReorderItem(Guid Id, int Order, Guid? ParentMenuItemId);
