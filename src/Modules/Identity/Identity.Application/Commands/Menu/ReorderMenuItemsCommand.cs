using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for reorder menu items command.
/// Contains fields such as Id.
/// </summary>
public sealed record ReorderMenuItemsCommand(IReadOnlyList<ReorderItem> Items)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "MyMenu:"];
}

/// <summary>
/// Represents a single menu item's new position.
/// </summary>
public sealed record ReorderItem(Guid Id, int Order, Guid? ParentMenuItemId);
