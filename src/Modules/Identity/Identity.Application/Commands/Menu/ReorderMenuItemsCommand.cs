using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command to reorder menu items (drag-drop).
/// </summary>
public sealed record ReorderMenuItemsCommand(IReadOnlyList<ReorderItem> Items)
    : ICommand,
        IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "Menu";
}

/// <summary>
/// Represents a single menu item's new position.
/// </summary>
public sealed record ReorderItem(Guid Id, int Order, Guid? ParentMenuItemId);
