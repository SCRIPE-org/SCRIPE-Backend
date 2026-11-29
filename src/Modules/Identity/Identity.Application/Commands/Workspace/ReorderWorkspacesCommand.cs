using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Workspace;

/// <summary>Bulk reorder workspaces (drag-drop in primary rail management).</summary>
public sealed record ReorderWorkspacesCommand(IReadOnlyList<(Guid Id, int SortOrder)> Items)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for the workspace reorder operation.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when workspaces are reordered.</summary>
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "AuthorizedNavigation:"];
}
