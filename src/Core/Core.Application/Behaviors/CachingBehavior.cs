using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior for automatic caching via ICacheService (Redis or InMemory).
/// - For ICacheable requests: Returns cached response or executes and caches.
/// - For mutating commands: Coordinates with <see cref="IdempotencyBehavior{TRequest,TResponse}"/>
///   for universal command deduplication and replay signaling.
/// - For IInvalidatesCache requests: Executes and then invalidates specified cache keys/prefixes
///   on fresh mutations (skipping redundant invalidation on idempotent replay).
/// </summary>
public sealed class CachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const string AuthorizedNavigationPrefix = "AuthorizedNavigation:";

    private readonly ICacheService _cache;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CachingBehavior<TRequest, TResponse>> _logger;
    private readonly IServiceProvider? _serviceProvider;
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(5);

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

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        // Handle cacheable queries (read operations)
        if (request is ICacheable cacheable)
        {
            return await HandleCacheable(request, cacheable, next, cancellationToken);
        }

        // Execute the request (delegating through IdempotencyBehavior for mutating commands when registered)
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

        // Handle cache invalidation (write operations — skip on idempotent replay)
        if (
            request is IInvalidatesCache invalidator
            && (result is not Result res || !res.IsReplay())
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

        // Try to get from cache (works with both Redis and InMemory)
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
            // Deserialization may fail for types without parameterless constructors
            // (e.g. Result<T>). Treat as cache miss and remove the stale entry.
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

        var expiration = cacheable.Expiration ?? DefaultExpiration;
        var wrapper = new CacheWrapper<TResponse> { Value = baseResponse };
        await _cache.SetAsync(cacheKey, wrapper, expiration, cancellationToken);

        _logger.LogDebug(
            "Cached response for key: {CacheKey} with expiration: {Expiration}",
            cacheKey,
            expiration
        );

        return postProcessor is not null
            ? postProcessor.ApplyPostCache(request, baseResponse)
            : baseResponse;
    }

    private async Task HandleInvalidation(
        IInvalidatesCache invalidator,
        CancellationToken cancellationToken
    )
    {
        // Invalidate by exact keys
        if (invalidator.CacheKeysToInvalidate.Length > 0)
        {
            foreach (var key in invalidator.CacheKeysToInvalidate)
            {
                var scopedKey = await BuildScopedCacheKeyAsync(key, cancellationToken);
                await _cache.RemoveAsync(scopedKey, cancellationToken);
                _logger.LogDebug("Invalidated cache key: {CacheKey}", scopedKey);
            }
        }

        // Invalidate by prefix (e.g., "Roles:" clears all Roles:* entries)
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

                // Cache keys keep the developer-provided prefix first and append security
                // scope after it, so prefix invalidation clears all tenant/user-scoped
                // variants affected by a mutation.
                await _cache.RemoveByPrefixAsync(prefix, cancellationToken);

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
                    // Runs after IdempotencyBehavior commits so FeatureChecker never re-caches
                    // pre-commit rows from concurrent or post-handler READ COMMITTED scopes.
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
            )
            {
                return true;
            }
        }

        return false;
    }

    private bool TryResolveDirectHandler(out Type handlerInterfaceType, out object directHandler)
    {
        if (
            _serviceProvider is not null
            && typeof(IRequest<TResponse>).IsAssignableFrom(typeof(TRequest))
        )
        {
            handlerInterfaceType = typeof(IRequestHandler<,>).MakeGenericType(
                typeof(TRequest),
                typeof(TResponse)
            );
            var resolved = _serviceProvider.GetService(handlerInterfaceType);
            if (resolved is not null)
            {
                directHandler = resolved;
                return true;
            }
        }

        handlerInterfaceType = null!;
        directHandler = null!;
        return false;
    }

    private static async Task<TResponse> InvokeDirectHandlerAsync(
        Type handlerInterfaceType,
        object directHandler,
        TRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var handleMethod =
                handlerInterfaceType.GetMethod("Handle")
                ?? throw new InvalidOperationException(
                    $"Could not locate Handle method on '{handlerInterfaceType.FullName}'."
                );
            var taskObj = handleMethod.Invoke(directHandler, [request, cancellationToken]);
            return taskObj is Task<TResponse> typedTask
                ? await typedTask
                : throw new InvalidOperationException(
                    $"Handler '{handlerInterfaceType.FullName}' did not return Task<{typeof(TResponse).Name}>."
                );
        }
        catch (TargetInvocationException tie) when (tie.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
            throw;
        }
    }

    private INavigationCacheStampService ResolveNavStampService() =>
        _serviceProvider?.GetService<INavigationCacheStampService>()
        ?? new NavigationCacheStampService(_cache);

    private async Task<string> BuildScopedCacheKeyAsync(
        string cacheKey,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(cacheKey))
        {
            throw new InvalidOperationException(
                $"Cache key for '{typeof(TRequest).FullName}' cannot be empty."
            );
        }

        var tenantScope = _currentUser.EffectiveTenantId?.ToString("N") ?? "platform";
        var userScope = _currentUser.Id?.ToString("N") ?? "anonymous";
        var actorScope =
            _currentUser.IsSystemProtectedAdmin ? "system-protected"
            : _currentUser.IsSuperAdmin ? "super-admin"
            : _currentUser.IsAdmin ? "admin"
            : "user";
        var hierarchyScope = _currentUser.IncludeChildTenants ? "hierarchy" : "own";
        var membershipScope = _currentUser.IsMembershipContext ? "1" : "0";
        var impScope = _currentUser.IsImpersonating
            ? (_currentUser.ImpersonatorAdminId?.ToString("N") ?? "1")
            : "0";
        var mcpScope =
            _currentUser.MustChangePassword
            || string.Equals(
                _currentUser.GetClaim("mcp"),
                "true",
                StringComparison.OrdinalIgnoreCase
            )
                ? "1"
                : "0";
        var patScope = ResolvePatScope();

        var scoped =
            $"{cacheKey}::scope:t={tenantScope};u={userScope};a={actorScope};h={hierarchyScope};m={membershipScope};imp={impScope};mcp={mcpScope};pat={patScope}";

        if (cacheKey.StartsWith(AuthorizedNavigationPrefix, StringComparison.Ordinal))
        {
            var navStamp = await ResolveNavStampService()
                .GetStampTokenAsync(
                    _currentUser.Id,
                    _currentUser.EffectiveTenantId,
                    cancellationToken
                );
            scoped = $"{scoped};navv={navStamp}";
        }

        return scoped;
    }

    private string ResolvePatScope()
    {
        var isPat =
            _currentUser.IsPersonalAccessToken
            || string.Equals(
                _currentUser.GetClaim("auth_method"),
                "pat",
                StringComparison.OrdinalIgnoreCase
            );
        if (!isPat)
            return "0";

        if (!string.IsNullOrWhiteSpace(_currentUser.PatScopeKey))
            return _currentUser.PatScopeKey!;

        var ordered = _currentUser
            .Permissions.Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();

        if (ordered.Length == 0)
            return "empty";

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', ordered)));
        return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
    }
}

/// <summary>
/// Wrapper to handle value types and null responses in cache serialization.
/// </summary>
internal sealed class CacheWrapper<T>
{
    public T Value { get; set; } = default!;
}
