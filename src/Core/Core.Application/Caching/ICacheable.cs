namespace Core.Application.Caching;

/// <summary>
/// Marker interface for queries that should be cached.
/// The response will be stored in memory cache using the generated CacheKey.
/// </summary>
public interface ICacheable
{
    /// <summary>
    /// Unique cache key for this request.
    /// Example: "Site:1" or "Roles:all"
    /// </summary>
    string CacheKey { get; }

    /// <summary>
    /// Cache expiration time. Default is 5 minutes if null.
    /// </summary>
    TimeSpan? Expiration => null;
}

/// <summary>
/// Marker interface for commands that should invalidate cache entries.
/// After the command executes, the specified cache key(s) will be removed.
/// </summary>
public interface IInvalidatesCache
{
    /// <summary>
    /// Cache key(s) to invalidate after this command succeeds.
    /// Example: "Site:1" or ["Site:1", "Sites:all"]
    /// </summary>
    string[] CacheKeysToInvalidate { get; }
}
