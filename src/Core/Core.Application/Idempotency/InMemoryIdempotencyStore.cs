using System.Collections.Concurrent;
using Core.Application.Common;

namespace Core.Application.Idempotency;

/// <summary>
/// Single-process, non-persistent <see cref="IIdempotencyStore"/>. Correct for a single
/// process's lifetime and for the concurrency guarantees this Core abstraction can make
/// without a database — it does NOT protect against duplicate calls across separate
/// processes/machines or across a process restart. That cross-process guarantee is a
/// unique database constraint, owned by the module persisting the operation (see
/// `ResourceSchedulingBooking` in Slice B).
/// </summary>
public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly ConcurrentDictionary<string, Lazy<Task<object?>>> _entries = new();

    public async Task<Result<TResult>> ExecuteAsync<TResult>(
        IdempotencyKey key,
        Func<CancellationToken, Task<Result<TResult>>> operation,
        CancellationToken ct)
    {
        var storageKey = key.ToStorageKey();

        // Lazy<T> with ExecutionAndPublication guarantees the factory runs at most once
        // even when multiple threads race GetOrAdd for the same missing key: several
        // Lazy<T> wrapper instances may be constructed, but only one is ever stored, and
        // only that stored instance's .Value is ever awaited — so `operation` itself
        // still runs exactly once for genuinely concurrent callers.
        var lazy = _entries.GetOrAdd(
            storageKey,
            _ => new Lazy<Task<object?>>(
                () => RunAsync(storageKey, operation, ct),
                LazyThreadSafetyMode.ExecutionAndPublication));

        var boxed = await lazy.Value.ConfigureAwait(false);

        if (boxed is not Result<TResult> typed)
        {
            throw new InvalidOperationException(
                $"Idempotency key '{storageKey}' was already used with a different result type " +
                $"({boxed?.GetType().Name ?? "null"} vs {typeof(Result<TResult>).Name}). " +
                "An idempotency key must be unique per operation shape.");
        }

        return typed;
    }

    private async Task<object?> RunAsync<TResult>(
        string storageKey,
        Func<CancellationToken, Task<Result<TResult>>> operation,
        CancellationToken ct)
    {
        try
        {
            return await operation(ct).ConfigureAwait(false);
        }
        catch
        {
            // A thrown exception is a transient/unexpected fault, not a deterministic
            // business outcome — do not cache it. Evict so the next call retries cleanly.
            _entries.TryRemove(storageKey, out _);
            throw;
        }
    }
}
