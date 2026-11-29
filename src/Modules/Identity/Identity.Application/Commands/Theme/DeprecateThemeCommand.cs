using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Deprecate a theme with a notice and optional replacement slug.
/// Deprecated themes remain visible but cannot be newly applied.
/// Requires: system admin.
/// </summary>
public sealed record DeprecateThemeCommand(
    string Slug,
    string? DeprecationNotice,
    string? ReplacedBySlug
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a theme is deprecated.</summary>
    public string[] CachePrefixesToInvalidate => ["Themes:"];
}
