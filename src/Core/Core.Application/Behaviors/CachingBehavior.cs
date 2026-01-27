using Core.Application.Caching;
using MediatR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior for automatic caching.
/// - For ICacheable requests: Returns cached response or executes and caches.
/// - For IInvalidatesCache requests: Executes and then invalidates specified cache keys.
/// </summary>
/// <typeparam name="TRequest">The request type</typeparam>
/// <typeparam name="TResponse">The response type</typeparam>
public sealed class CachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<CachingBehavior<TRequest, TResponse>> _logger;
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(5);

    public CachingBehavior(IMemoryCache cache, ILogger<CachingBehavior<TRequest, TResponse>> logger)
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
            var cacheKey = cacheable.CacheKey;

            if (
                _cache.TryGetValue(cacheKey, out TResponse? cachedResponse)
                && cachedResponse is not null
            )
            {
                _logger.LogDebug("Cache HIT for key: {CacheKey}", cacheKey);
                return cachedResponse;
            }

            _logger.LogDebug("Cache MISS for key: {CacheKey}", cacheKey);

            var response = await next();

            var expiration = cacheable.Expiration ?? DefaultExpiration;
            _cache.Set(cacheKey, response, expiration);

            _logger.LogDebug(
                "Cached response for key: {CacheKey} with expiration: {Expiration}",
                cacheKey,
                expiration
            );

            return response;
        }

        // Execute the request
        var result = await next();

        // Handle cache invalidation (write operations)
        if (request is IInvalidatesCache invalidator)
        {
            foreach (var key in invalidator.CacheKeysToInvalidate)
            {
                _cache.Remove(key);
                _logger.LogDebug("Invalidated cache key: {CacheKey}", key);
            }
        }

        return result;
    }
}
