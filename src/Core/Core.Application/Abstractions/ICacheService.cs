namespace Core.Application.Abstractions;

/// <summary>
/// Cache service abstraction for distributed or in-memory caching.
/// </summary>
public interface ICacheService
{
    /// <summary>
    /// Get a cached value by key.
    /// </summary>
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
        where T : class;

    /// <summary>
    /// Set a value in cache with optional expiration.
    /// </summary>
    Task SetAsync<T>(
        string key,
        T value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class;

    /// <summary>
    /// Atomically adds a value only when the key is absent. Returns false when another caller
    /// already claimed the key. Implementations must preserve this guarantee within their scope.
    /// </summary>
    Task<bool> TryAddAsync<T>(
        string key,
        T value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class;

    /// <summary>Atomically stores and returns the maximum of the existing and supplied value.</summary>
    Task<long> SetMaxAsync(
        string key,
        long value,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    );

    /// <summary>Reads a numeric value written through <see cref="SetMaxAsync"/>.</summary>
    Task<long?> GetLongAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Remove a value from cache.
    /// </summary>
    Task RemoveAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Remove all values matching a pattern (prefix).
    /// </summary>
    Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default);

    /// <summary>
    /// Check if a key exists in cache.
    /// </summary>
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Get or create a cached value.
    /// </summary>
    Task<T> GetOrCreateAsync<T>(
        string key,
        Func<Task<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
        where T : class;
}
