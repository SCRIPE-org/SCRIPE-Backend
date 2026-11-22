using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query returning a lazy flat catalog of authorized landing target workspaces and visible leaf menu items
/// across all unlocked workspaces for the current user and optional scope mode.
/// </summary>
/// <param name="ScopeMode">
/// Optional scope filter: <c>current_context</c> (default), <c>platform_role</c>, or <c>tenant_role</c>.
/// </param>
public sealed record GetLandingTargetsQuery(string? ScopeMode = null)
    : IQuery<Result<LandingTargetsCatalogResponse>>,
        ICacheable
{
    /// <summary>
    /// Normalizes the requested scope mode parameter, defaulting blank values to <c>current_context</c>.
    /// </summary>
    /// <param name="scopeMode">Raw optional query parameter value.</param>
    /// <returns>Trimmed lowercase scope mode token.</returns>
    internal static string NormalizeScopeMode(string? scopeMode) =>
        string.IsNullOrWhiteSpace(scopeMode)
            ? "current_context"
            : scopeMode.Trim().ToLowerInvariant();

    /// <inheritdoc />
    public string CacheKey =>
        $"AuthorizedNavigation:landing-targets:{NormalizeScopeMode(ScopeMode)}";

    /// <inheritdoc />
    public TimeSpan? Expiration => TimeSpan.FromMinutes(2);
}
