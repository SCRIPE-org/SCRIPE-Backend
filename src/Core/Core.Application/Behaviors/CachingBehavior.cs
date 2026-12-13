using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior for automatic caching via ICacheService (Redis or InMemory).
/// - For ICacheable requests: Returns cached response or executes and caches under full security scope.
/// - For mutating commands: Coordinates with <see cref="IdempotencyBehavior{TRequest,TResponse}"/>
///   for universal command deduplication and replay signaling.
/// - For IInvalidatesCache requests: Executes and invalidates all affected tenant/user variants on
///   fresh mutations (skipping redundant invalidation on idempotent replay).
/// </summary>
public sealed partial class CachingBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const string AuthorizedNavigationPrefix = "AuthorizedNavigation:";

    private readonly ICacheService _cache;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CachingBehavior<TRequest, TResponse>> _logger;
    private readonly IServiceProvider? _serviceProvider;
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Initializes a new instance of <see cref="CachingBehavior{TRequest,TResponse}"/>.
    /// </summary>
    public CachingBehavior(
        ICacheService cache,
        ICurrentUser currentUser,
        ILogger<CachingBehavior<TRequest, TResponse>> logger,
        IServiceProvider? serviceProvider = null
    )
    {
        _cache = cache;
        _currentUser = currentUser;
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    /// <inheritdoc />
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        if (request is ICacheable cacheable)
        {
            return await HandleCacheable(request, cacheable, next, cancellationToken);
        }

        TResponse result;
        var idempotencyBehavior = _serviceProvider?.GetService<
            IdempotencyBehavior<TRequest, TResponse>
        >();
        if (idempotencyBehavior is not null)
        {
            result = await idempotencyBehavior.Handle(request, next, cancellationToken);
        }
        else
        {
            result = await next();
        }

        if (
            request is IInvalidatesCache invalidator
            && (result is not Result res || (res.IsSuccess && !res.IsReplay()))
        )
        {
            await HandleInvalidation(invalidator, cancellationToken);
        }

        return result;
    }

    private async Task<TResponse> HandleCacheable(
        TRequest request,
        ICacheable cacheable,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        var cacheKey = await BuildScopedCacheKeyAsync(cacheable.CacheKey, cancellationToken);
        var postProcessor = _serviceProvider?.GetService<
            ICachePostProcessor<TRequest, TResponse>
        >();

        try
        {
            var cached = await _cache.GetAsync<CacheWrapper<TResponse>>(
                cacheKey,
                cancellationToken
            );
            if (cached is not null)
            {
                _logger.LogDebug("Cache HIT for key: {CacheKey}", cacheKey);
                return postProcessor is not null
                    ? postProcessor.ApplyPostCache(request, cached.Value)
                    : cached.Value;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Cache deserialization failed for key: {CacheKey}. Treating as cache miss.",
                cacheKey
            );

            try
            {
                await _cache.RemoveAsync(cacheKey, cancellationToken);
            }
            catch
            { /* best-effort removal */
            }
        }

        _logger.LogDebug("Cache MISS for key: {CacheKey}", cacheKey);

        TResponse baseResponse;
        if (
            postProcessor is not null
            && postProcessor.TryNormalizeForCache(request, out var baseRequest)
            && TryResolveDirectHandler(out var handlerType, out var directHandler)
        )
        {
            baseResponse = await InvokeDirectHandlerAsync(
                handlerType,
                directHandler,
                baseRequest,
                cancellationToken
            );
        }
        else
        {
            baseResponse = await next();
        }

        if (baseResponse is not Result resultResponse || resultResponse.IsSuccess)
        {
            var expiration = cacheable.Expiration ?? DefaultExpiration;
            var wrapper = new CacheWrapper<TResponse> { Value = baseResponse };
            await _cache.SetAsync(cacheKey, wrapper, expiration, cancellationToken);

            _logger.LogDebug(
                "Cached response for key: {CacheKey} with expiration: {Expiration}",
                cacheKey,
                expiration
            );
        }

        return postProcessor is not null
            ? postProcessor.ApplyPostCache(request, baseResponse)
            : baseResponse;
    }

    private async Task HandleInvalidation(
        IInvalidatesCache invalidator,
        CancellationToken cancellationToken
    )
    {
        // Invalidate exact keys across ALL user/role/impersonation/PAT variants in the affected tenant
        // (never only the mutating actor's userScope).
        if (invalidator.CacheKeysToInvalidate.Length > 0)
        {
            var tenantScope = _currentUser.EffectiveTenantId?.ToString("N") ?? "platform";
            foreach (var key in invalidator.CacheKeysToInvalidate)
            {
                var scopedKeyPrefix =
                    _currentUser.EffectiveTenantId.HasValue && !_currentUser.IncludeChildTenants
                        ? TenantCacheScope.BuildScopedPrefix(_currentUser.EffectiveTenantId, key)
                        : key;
                var scopedPrefix =
                    _currentUser.EffectiveTenantId.HasValue && !_currentUser.IncludeChildTenants
                        ? $"{scopedKeyPrefix}::scope:t={tenantScope};"
                        : $"{scopedKeyPrefix}::scope:";
                await _cache.RemoveByPrefixAsync(scopedPrefix, cancellationToken);
                var scopedKey = await BuildScopedCacheKeyAsync(key, cancellationToken);
                await _cache.RemoveAsync(scopedKey, cancellationToken);
                _logger.LogDebug(
                    "Invalidated cache key prefix '{CachePrefix}*' and key '{CacheKey}'",
                    scopedPrefix,
                    scopedKey
                );
            }
        }

        if (invalidator.CachePrefixesToInvalidate.Length > 0)
        {
            var navBumped = false;
            var staticCatalogInvalidator =
                _serviceProvider?.GetService<IStaticNavigationCatalogInvalidator>();

            foreach (var prefix in invalidator.CachePrefixesToInvalidate)
            {
                if (
                    string.Equals(
                        prefix,
                        AuthorizedNavigationPrefix,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    if (!navBumped)
                    {
                        await BumpNavigationStampForInvalidatorAsync(
                            invalidator,
                            cancellationToken
                        );
                        navBumped = true;
                    }

                    continue;
                }

                if (
                    _currentUser.IncludeChildTenants
                    && !TenantCacheScope.IsGlobalCatalogPrefix(prefix)
                )
                {
                    await _cache.RemoveByPrefixAsync(prefix, cancellationToken);
                    if (
                        _currentUser.EffectiveTenantId is Guid effectiveTenantId
                        && effectiveTenantId != Guid.Empty
                    )
                    {
                        await _cache.RemoveByPrefixAsync(
                            TenantCacheScope.BuildScopedPrefix(effectiveTenantId, prefix),
                            cancellationToken
                        );
                        if (
                            _serviceProvider?.GetService<ITenantHierarchyService>() is
                            { } hierarchyService
                        )
                        {
                            var descendantIds = await hierarchyService.GetDescendantIdsAsync(
                                effectiveTenantId,
                                cancellationToken
                            );
                            foreach (var childId in descendantIds)
                            {
                                await _cache.RemoveByPrefixAsync(
                                    TenantCacheScope.BuildScopedPrefix(childId, prefix),
                                    cancellationToken
                                );
                            }
                        }
                    }
                }
                else
                {
                    var effectivePrefix = TenantCacheScope.BuildScopedPrefix(
                        _currentUser.EffectiveTenantId,
                        prefix
                    );
                    await _cache.RemoveByPrefixAsync(effectivePrefix, cancellationToken);
                }

                if (prefix.StartsWith("Workspaces:", StringComparison.OrdinalIgnoreCase))
                    staticCatalogInvalidator?.InvalidateWorkspaces();
                else if (prefix.StartsWith("MenuItems:", StringComparison.OrdinalIgnoreCase))
                    staticCatalogInvalidator?.InvalidateMenuItems();
                else if (prefix.StartsWith("Tenant:", StringComparison.OrdinalIgnoreCase))
                    staticCatalogInvalidator?.InvalidateTenantActivity();

                if (
                    prefix.StartsWith("Features:", StringComparison.OrdinalIgnoreCase)
                    && _serviceProvider?.GetService<ITenantFeatureCacheInvalidator>()
                        is { } featureCacheInvalidator
                )
                {
                    featureCacheInvalidator.InvalidateAll();
                    if (!navBumped)
                    {
                        await ResolveNavStampService().BumpGlobalAsync(cancellationToken);
                        navBumped = true;
                    }
                }

                _logger.LogDebug("Invalidated cache prefix: {Prefix}*", prefix);
            }
        }
    }

    private async Task BumpNavigationStampForInvalidatorAsync(
        IInvalidatesCache invalidator,
        CancellationToken cancellationToken
    )
    {
        var stampService = ResolveNavStampService();
        if (
            _currentUser.EffectiveTenantId is Guid effectiveTenantId
            && !_currentUser.IncludeChildTenants
            && !IsGlobalNavigationInvalidator(invalidator)
        )
        {
            await stampService.BumpTenantAsync(effectiveTenantId, cancellationToken);
            return;
        }

        await stampService.BumpGlobalAsync(cancellationToken);
    }

    private static bool IsGlobalNavigationInvalidator(IInvalidatesCache invalidator)
    {
        foreach (var prefix in invalidator.CachePrefixesToInvalidate)
        {
            if (
                prefix.StartsWith("Workspaces:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("MenuItems:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Editions:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("EditionVersions:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Features:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Tenant:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("UserGroup:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Admin:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Subscriptions:", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }
}
