using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Application.Services;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Post-cache processor for <see cref="GetAuthorizedNavigationQuery"/> that strips Tier 1
/// <c>?redirect=</c> parameters from the shared cache key and evaluates deep-link
/// authorization post-cache against the cached route descriptor surface.
/// </summary>
public sealed class NavigationRedirectPostProcessor
    : ICachePostProcessor<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
{
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="NavigationRedirectPostProcessor"/>.
    /// </summary>
    /// <param name="currentUser">Accessor for current tenant context telemetry.</param>
    public NavigationRedirectPostProcessor(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    /// <inheritdoc />
    public bool TryNormalizeForCache(
        GetAuthorizedNavigationQuery request,
        out GetAuthorizedNavigationQuery baseRequest
    )
    {
        if (
            !string.IsNullOrWhiteSpace(request.WorkspaceKey)
            || string.IsNullOrWhiteSpace(request.Redirect)
        )
        {
            baseRequest = request;
            return false;
        }

        baseRequest = request with { Redirect = null };
        return true;
    }

    /// <inheritdoc />
    public Result<AuthorizedNavigationResponse> ApplyPostCache(
        GetAuthorizedNavigationQuery request,
        Result<AuthorizedNavigationResponse> baseResponse
    )
    {
        if (
            !baseResponse.IsSuccess
            || !string.IsNullOrWhiteSpace(request.WorkspaceKey)
            || string.IsNullOrWhiteSpace(request.Redirect)
        )
        {
            return baseResponse;
        }

        var response = baseResponse.Value;
        var resolvedLanding = AdminLandingResolutionService.ApplyPostCacheDeepLink(
            request.Redirect,
            response.RouteDescriptors,
            response.AuthorizedRoutes,
            response.WorkspaceRouteMap,
            response.Landing,
            _currentUser.TenantId.HasValue
        );

        if (Equals(resolvedLanding, response.Landing))
            return baseResponse;

        return Result.Success(response with { Landing = resolvedLanding });
    }
}
