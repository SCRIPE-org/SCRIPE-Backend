using Core.Application.Abstractions;
using Core.Application.Caching;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior for automatic caching via ICacheService (Redis or InMemory).
/// - For ICacheable requests: Returns cached response or executes and caches.
/// - For IInvalidatesCache requests: Executes and then invalidates specified cache keys/prefixes.
/// </summary>
public sealed class CachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ICacheService _cache;
    private readonly ILogger<CachingBehavior<TRequest, TResponse>> _logger;
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(5);

    public CachingBehavior(
        ICacheService cache,
        ILogger<CachingBehavior<TRequest, TResponse>> logger
    )
    {
        _cache = cache;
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
        var cacheKey = cacheable.CacheKey;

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
            catch (Exception removeEx)
            { /* best-effort removal */
                _logger.LogDebug(
                    removeEx,
                    "Best-effort cache removal failed for key: {CacheKey}",
                    cacheKey
                );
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
                await _cache.RemoveAsync(key, cancellationToken);
                _logger.LogDebug("Invalidated cache key: {CacheKey}", key);
            }
        }

        // Invalidate by prefix (e.g., "Roles:" clears all Roles:* entries)
        if (invalidator.CachePrefixesToInvalidate.Length > 0)
        {
            foreach (var prefix in invalidator.CachePrefixesToInvalidate)
            {
                await _cache.RemoveByPrefixAsync(prefix, cancellationToken);
                _logger.LogDebug("Invalidated cache prefix: {Prefix}*", prefix);
            }
        }
    }
}

/// <summary>
/// Wrapper to handle value types and null responses in cache serialization.
/// </summary>
internal sealed class CacheWrapper<T>
{
    public T Value { get; set; } = default!;
}
