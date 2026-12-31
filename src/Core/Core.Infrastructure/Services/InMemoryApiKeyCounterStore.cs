using System.Collections.Concurrent;
using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// Process-local thread-safe <see cref="IApiKeyCounterStore"/> for Development/Testing
/// (shareable across multiple simulated host instances to prove two-instance same-key contention).
/// Uses a bounded 256-stripe lock pool so cold-cache DB loads for one tenant never stall
/// unrelated tenants and lock memory stays strictly bounded.
/// </summary>
public sealed class InMemoryApiKeyCounterStore : IApiKeyCounterStore
{
    private const int LockStripeCount = 256;

    private static readonly SemaphoreSlim[] InitLockStripes = Enumerable
        .Range(0, LockStripeCount)
        .Select(static _ => new SemaphoreSlim(1, 1))
        .ToArray();

    private readonly ConcurrentDictionary<string, CounterEntry> _entries = new(
        StringComparer.Ordinal
    );
    private readonly TimeProvider _timeProvider;
    private int _ops;

    public InMemoryApiKeyCounterStore(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    private static SemaphoreSlim GetStripe(string key) =>
        InitLockStripes[(StringComparer.Ordinal.GetHashCode(key) & int.MaxValue) % LockStripeCount];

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

        var keyLock = GetStripe(key);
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
            var entry = new CounterEntry { Value = nextValue, ExpiresAt = now.Add(ttl) };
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
        var entry = _entries.GetOrAdd(
            key,
            _ => new CounterEntry
            {
                Value = Math.Max(0L, baseline),
                ExpiresAt = ttl.HasValue ? now.Add(ttl.Value) : null,
            }
        );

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
    ) => IncrementMonthlyQuotaAsync(key, ttl ?? TimeSpan.FromDays(30), baselineFactory, ct);

    public Task<long?> GetAsync(string key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var now = _timeProvider.GetUtcNow();
        if (!_entries.TryGetValue(key, out var entry))
        {
            return Task.FromResult<long?>(null);
        }

        lock (entry)
        {
            if (entry.ExpiresAt.HasValue && entry.ExpiresAt.Value <= now)
            {
                _entries.TryRemove(new KeyValuePair<string, CounterEntry>(key, entry));
                return Task.FromResult<long?>(null);
            }

            return Task.FromResult<long?>(entry.Value >= 0 ? entry.Value : null);
        }
    }

    public Task RemoveAsync(string key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _entries.TryRemove(key, out _);
        return Task.CompletedTask;
    }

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
                // KeyValuePair-targeted removal avoids evicting a fresh entry inserted concurrently.
                _entries.TryRemove(pair);
            }
        }
    }

    private sealed class CounterEntry
    {
        public long Value { get; set; }
        public DateTimeOffset? ExpiresAt { get; set; }
    }
}

/// <summary>
/// Production fail-closed <see cref="IApiKeyCounterStore"/> registered when Redis is absent
/// and <c>FailClosedWhenStoreUnavailable</c> is enabled, preventing unsafe local-memory fallback.
/// </summary>
public sealed class FailClosedApiKeyCounterStore : IApiKeyCounterStore
{
    private static ApiKeyCounterUnavailableException Unavailable() =>
        new("Distributed API key counter store is not configured in Production.");

    public Task<long> IncrementFixedWindowAsync(
        string key,
        TimeSpan ttl,
        CancellationToken ct = default
    ) => Task.FromException<long>(Unavailable());

    public Task<long> IncrementMonthlyQuotaAsync(
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<long>> baselineFactory,
        CancellationToken ct = default
    ) => Task.FromException<long>(Unavailable());

    public Task<long> IncrementMetricCounterAsync(
        string key,
        long baseline,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    ) => Task.FromException<long>(Unavailable());

    public Task<long> IncrementMetricCounterAsync(
        string key,
        Func<CancellationToken, Task<long>> baselineFactory,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    ) => Task.FromException<long>(Unavailable());

    public Task<long?> GetAsync(string key, CancellationToken ct = default) =>
        Task.FromResult<long?>(null);

    public Task RemoveAsync(string key, CancellationToken ct = default) =>
        Task.FromException(Unavailable());
}
