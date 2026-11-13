using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for reorder menu items command.
/// Contains fields such as Id.
/// </summary>
public sealed record ReorderMenuItemsCommand(IReadOnlyList<ReorderItem> Items)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "AuthorizedNavigation:"];
}

/// <summary>
/// Represents a single menu item's new position.
/// </summary>
public sealed record ReorderItem(Guid Id, int Order, Guid? ParentMenuItemId);
