using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Toggle favorite on a theme for the current admin.
/// Atomically updates LikeCount on the theme.
/// Requires: any authenticated admin.
/// </summary>
public sealed record ToggleThemeFavoriteCommand(string Slug)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for favorite toggles.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when favorite state toggles.</summary>
    public string[] CachePrefixesToInvalidate => ["Themes:"];
}
