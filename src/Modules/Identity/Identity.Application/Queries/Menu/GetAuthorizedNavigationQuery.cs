using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get menu items, authorized routes, descriptors, workspace groups, and resolved landing
/// for the current authenticated admin.
/// When WorkspaceKey is null → returns full single-pass bootstrap response.
/// When WorkspaceKey is set → returns only that workspace's menu tree (JIT workspace fetch).
/// </summary>
public sealed record GetAuthorizedNavigationQuery(
    string? WorkspaceKey = null,
    string? Redirect = null
) : IQuery<Result<AuthorizedNavigationResponse>>, ICacheable
{
    /// <inheritdoc />
    public string CacheKey =>
        $"AuthorizedNavigation:{(string.IsNullOrWhiteSpace(WorkspaceKey) ? "__bootstrap__" : WorkspaceKey.Trim().ToLowerInvariant())}:{(string.IsNullOrWhiteSpace(Redirect) ? string.Empty : Redirect.Trim())}";

    /// <inheritdoc />
    public TimeSpan? Expiration => TimeSpan.FromMinutes(2);
}
