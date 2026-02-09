using Core.Application.Messaging;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to reorder menu items (drag-drop).
/// </summary>
public sealed record ReorderMenuItemsCommand(IReadOnlyList<ReorderItem> Items) : ICommand;

/// <summary>
/// Represents a single menu item's new position.
/// </summary>
public sealed record ReorderItem(Guid Id, int Order, Guid? ParentMenuItemId);
