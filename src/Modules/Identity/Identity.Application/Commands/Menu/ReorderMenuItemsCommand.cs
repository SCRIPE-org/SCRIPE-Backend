using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Command payload record used to execute state changes for reordering navigation menu items.
/// </summary>
public sealed record ReorderMenuItemsCommand(IReadOnlyList<ReorderItem> Items)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optional optimistic concurrency token.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when menu items are reordered.</summary>
    public string[] CachePrefixesToInvalidate => ["MenuItems:", "AuthorizedNavigation:"];
}
