using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Duplicate a theme with a new slug (for creating variants).
/// Requires: system admin.
/// </summary>
public sealed record DuplicateThemeCommand(string SourceSlug, string NewSlug, string NewName)
    : ICommand<ThemeDetailDto>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a theme is duplicated.</summary>
    public string[] CachePrefixesToInvalidate => ["Themes:"];
}
