using System.Collections.Concurrent;

namespace API.Security;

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
/// Eliminates process-local global semaphores and non-atomic cache read-modify-write races.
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
    /// baseline via <paramref name="baselineFactory"/> under a per-key lock (never blocking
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
}

/// <summary>
/// Process-local thread-safe <see cref="IApiKeyCounterStore"/> for Development/Testing
/// (shareable across multiple simulated host instances to prove two-instance same-key contention).
/// Uses per-key locks so cold-cache DB loads for one tenant never stall unrelated tenants.
/// </summary>
public sealed class InMemoryApiKeyCounterStore : IApiKeyCounterStore
{
    private readonly ConcurrentDictionary<string, CounterEntry> _entries = new(
        StringComparer.Ordinal
    );
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _initLocks = new(
        StringComparer.Ordinal
    );
    private readonly TimeProvider _timeProvider;
    private int _ops;

    public InMemoryApiKeyCounterStore(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<long> IncrementFixedWindowAsync(
        string key,
        TimeSpan ttl,
        CancellationToken ct = default
    )
    {
        ct.ThrowIfCancellationRequested();
        var now = _timeProvider.GetUtcNow();
        var expiresAt = now.Add(ttl);

        var entry = _entries.GetOrAdd(key, _ => new CounterEntry());
        long value;
        lock (entry)
        {
            if (entry.ExpiresAt.HasValue && entry.ExpiresAt.Value <= now)
            {
                entry.Value = 0;
                entry.ExpiresAt = expiresAt;
            }
            else if (!entry.ExpiresAt.HasValue)
            {
                entry.ExpiresAt = expiresAt;
            }

            entry.Value = entry.Value == long.MaxValue ? long.MaxValue : entry.Value + 1;
            value = entry.Value;
        }

        PruneIfNeeded(now);
        return Task.FromResult(value);
    }

    public async Task<long> IncrementMonthlyQuotaAsync(
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<long>> baselineFactory,
        CancellationToken ct = default
    )
    {
        ct.ThrowIfCancellationRequested();
        var now = _timeProvider.GetUtcNow();

        if (TryIncrementExisting(key, now, ttl, out var fastValue))
        {
            return fastValue;
        }

        var keyLock = _initLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await keyLock.WaitAsync(ct);
        try
        {
            now = _timeProvider.GetUtcNow();
            if (TryIncrementExisting(key, now, ttl, out var recheckValue))
            {
                return recheckValue;
            }

            var baseline = Math.Max(0L, await baselineFactory(ct));
            ct.ThrowIfCancellationRequested();
            var nextValue = baseline == long.MaxValue ? long.MaxValue : baseline + 1;
            var entry = new CounterEntry
            {
                Value = nextValue,
                ExpiresAt = now.Add(ttl),
            };
            _entries[key] = entry;
            PruneIfNeeded(now);
            return nextValue;
        }
        finally
        {
            keyLock.Release();
        }
    }

    public Task<long> IncrementMetricCounterAsync(
        string key,
        long baseline,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    )
    {
        ct.ThrowIfCancellationRequested();
        var now = _timeProvider.GetUtcNow();
        var entry = _entries.GetOrAdd(key, _ => new CounterEntry
        {
            Value = Math.Max(0L, baseline),
            ExpiresAt = ttl.HasValue ? now.Add(ttl.Value) : null,
        });

        long value;
        lock (entry)
        {
            if (entry.ExpiresAt.HasValue && entry.ExpiresAt.Value <= now)
            {
                entry.Value = Math.Max(0L, baseline);
                entry.ExpiresAt = ttl.HasValue ? now.Add(ttl.Value) : null;
            }

            entry.Value = entry.Value == long.MaxValue ? long.MaxValue : entry.Value + 1;
            value = entry.Value;
        }

        return Task.FromResult(value);
    }

    public Task<long> IncrementMetricCounterAsync(
        string key,
        Func<CancellationToken, Task<long>> baselineFactory,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    ) =>
        IncrementMonthlyQuotaAsync(
            key,
            ttl ?? TimeSpan.FromDays(30),
            baselineFactory,
            ct
        );

    private bool TryIncrementExisting(
        string key,
        DateTimeOffset now,
        TimeSpan ttl,
        out long value
    )
    {
        if (_entries.TryGetValue(key, out var entry))
        {
            lock (entry)
            {
                if (!entry.ExpiresAt.HasValue || entry.ExpiresAt.Value > now)
                {
                    if (!entry.ExpiresAt.HasValue)
                    {
                        entry.ExpiresAt = now.Add(ttl);
                    }

                    entry.Value = entry.Value == long.MaxValue ? long.MaxValue : entry.Value + 1;
                    value = entry.Value;
                    return true;
                }
            }
        }

        value = 0;
        return false;
    }

    private void PruneIfNeeded(DateTimeOffset now)
    {
        if (Interlocked.Increment(ref _ops) % 512 != 0 && _entries.Count < 4096)
        {
            return;
        }

        foreach (var pair in _entries)
        {
            bool expired;
            lock (pair.Value)
            {
                expired = pair.Value.ExpiresAt.HasValue && pair.Value.ExpiresAt.Value <= now;
            }

            if (expired)
            {
                _entries.TryRemove(pair.Key, out _);
                _initLocks.TryRemove(pair.Key, out _);
            }
        }
    }

    private sealed class CounterEntry
    {
        public long Value { get; set; }
        public DateTimeOffset? ExpiresAt { get; set; }
    }
}
