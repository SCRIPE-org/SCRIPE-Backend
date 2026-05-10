using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// NEXORA mediator pipeline behavior for automatic caching via ICacheService (Redis or InMemory).
/// - For ICacheable requests: Returns cached response or executes and caches.
/// - For IInvalidatesCache requests: Executes and then invalidates specified cache keys/prefixes.
/// </summary>
public sealed class CachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ICacheService _cache;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CachingBehavior<TRequest, TResponse>> _logger;
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(5);

    public CachingBehavior(
        ICacheService cache,
        ICurrentUser currentUser,
        ILogger<CachingBehavior<TRequest, TResponse>> logger
    )
    {
        _cache = cache;
        _currentUser = currentUser;
        _logger = logger;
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
            return await HandleCacheable(cacheable, next, cancellationToken);
        }

        // Execute the request
        var result = await next();

        // Handle cache invalidation (write operations)
        if (request is IInvalidatesCache invalidator)
        {
            await HandleInvalidation(invalidator, cancellationToken);
        }

        return result;
    }

    private async Task<TResponse> HandleCacheable(
        ICacheable cacheable,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        var cacheKey = BuildScopedCacheKey(cacheable.CacheKey);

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
                return cached.Value;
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

        var response = await next();

        var expiration = cacheable.Expiration ?? DefaultExpiration;
        var wrapper = new CacheWrapper<TResponse> { Value = response };
        await _cache.SetAsync(cacheKey, wrapper, expiration, cancellationToken);

        _logger.LogDebug(
            "Cached response for key: {CacheKey} with expiration: {Expiration}",
            cacheKey,
            expiration
        );

        return response;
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
                var scopedKey = BuildScopedCacheKey(key);
                await _cache.RemoveAsync(scopedKey, cancellationToken);
                _logger.LogDebug("Invalidated cache key: {CacheKey}", scopedKey);
            }
        }

        // Invalidate by prefix (e.g., "Roles:" clears all Roles:* entries)
        if (invalidator.CachePrefixesToInvalidate.Length > 0)
        {
            foreach (var prefix in invalidator.CachePrefixesToInvalidate)
            {
                // Cache keys keep the developer-provided prefix first and append security
                // scope after it, so prefix invalidation clears all tenant/user-scoped
                // variants affected by a mutation.
                await _cache.RemoveByPrefixAsync(prefix, cancellationToken);
                _logger.LogDebug("Invalidated cache prefix: {Prefix}*", prefix);
            }
        }
    }

    private string BuildScopedCacheKey(string cacheKey)
    {
        if (string.IsNullOrWhiteSpace(cacheKey))
        {
            throw new InvalidOperationException(
                $"Cache key for '{typeof(TRequest).FullName}' cannot be empty.");
        }

        var tenantScope = _currentUser.EffectiveTenantId?.ToString("N") ?? "platform";
        var userScope = _currentUser.Id?.ToString("N") ?? "anonymous";
        var actorScope = _currentUser.IsSystemProtectedAdmin
            ? "system-protected"
            : _currentUser.IsSuperAdmin
                ? "super-admin"
                : _currentUser.IsAdmin
                    ? "admin"
                    : "user";
        var hierarchyScope = _currentUser.IncludeChildTenants ? "hierarchy" : "own";

        return $"{cacheKey}::scope:t={tenantScope};u={userScope};a={actorScope};h={hierarchyScope}";
    }
}

/// <summary>
/// Wrapper to handle value types and null responses in cache serialization.
/// </summary>
internal sealed class CacheWrapper<T>
{
    public T Value { get; set; } = default!;
}
