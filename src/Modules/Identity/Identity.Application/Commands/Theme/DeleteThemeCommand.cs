using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Soft-delete a theme (set IsActive = false).
/// System themes cannot be deleted.
/// Requires: system admin.
/// </summary>
public sealed record DeleteThemeCommand(string Slug)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a theme is deleted.</summary>
    public string[] CachePrefixesToInvalidate => ["Themes:"];
}
