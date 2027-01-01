namespace Core.Application.Abstractions;

/// <summary>
/// Thrown when a distributed API key counter store is unavailable and fail-closed policy is active.
/// </summary>
public sealed class ApiKeyCounterUnavailableException : Exception
{
    public ApiKeyCounterUnavailableException(string message, Exception? innerException = null)
        : base(message, innerException) { }
}

/// <summary>
/// Atomic distributed (or dev/test in-memory) counter store for API key protective per-minute
/// budgets, rolling monthly quotas, and telemetry hit counters.
/// Serves as the single source of truth shared across API middleware, stats queries, and
/// background jobs — preventing Redis <c>WRONGTYPE</c>/JSON mismatches and in-memory split-brain.
/// </summary>
public interface IApiKeyCounterStore
{
    /// <summary>Atomically increments a fixed-window counter and sets TTL if newly created.</summary>
    Task<long> IncrementFixedWindowAsync(
        string key,
        TimeSpan ttl,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically increments a monthly quota counter. On cold cache miss, loads the authoritative
    /// baseline via <paramref name="baselineFactory"/> under a bounded striped lock (never blocking
    /// unrelated keys/tenants) and initializes the key once before incrementing.
    /// </summary>
    Task<long> IncrementMonthlyQuotaAsync(
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<long>> baselineFactory,
        CancellationToken ct = default
    );

    /// <summary>Atomically increments a monotonic hit counter seeded from <paramref name="baseline"/> on miss.</summary>
    Task<long> IncrementMetricCounterAsync(
        string key,
        long baseline,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    );

    /// <summary>Atomically increments a monotonic hit counter seeded lazily on miss.</summary>
    Task<long> IncrementMetricCounterAsync(
        string key,
        Func<CancellationToken, Task<long>> baselineFactory,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reads the non-negative counter value for <paramref name="key"/>, returning <c>null</c>
    /// when missing, expired, negative, or corrupted (never throwing parse/format exceptions).
    /// </summary>
    Task<long?> GetAsync(string key, CancellationToken ct = default);

    /// <summary>Removes <paramref name="key"/> from the counter store if present.</summary>
    Task RemoveAsync(string key, CancellationToken ct = default);
}
