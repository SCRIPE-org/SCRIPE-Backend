using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Bulk reorder themes in the marketplace gallery.
/// Requires: system admin.
/// </summary>
public sealed record ReorderThemesCommand(Dictionary<string, int> SlugToDisplayOrder)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for reordering themes.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when themes are reordered.</summary>
    public string[] CachePrefixesToInvalidate => ["Themes:"];
}
