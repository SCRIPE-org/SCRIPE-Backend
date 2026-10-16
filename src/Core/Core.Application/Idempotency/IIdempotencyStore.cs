using Core.Application.Common;

namespace Core.Application.Idempotency;

/// <summary>
/// Idempotency-key based duplicate-call protection.
///
/// A store implementation coordinates calls that share its backing state. Implementations must state
/// the lifetime and concurrency boundary they actually provide: the in-memory implementation is
/// process-local, while durable module adapters must enlist both the business mutation and its receipt
/// in the owning module's transaction. This interface alone cannot make a callback's external effects
/// atomic with a separately persisted receipt.
///
/// This Core abstraction carries no persistence. A business exception thrown by
/// <c>operation</c> is not cached — a later, non-concurrent retry gets a fresh
/// attempt. A <see cref="Result{TValue}"/> failure returned by <c>operation</c> (a
/// deterministic business decision, not a transient fault) IS cached and replayed like
/// a success, since replaying it is exactly the idempotent behaviour a client retrying
/// after a dropped response expects.
///
/// A unique receipt constraint by itself does not guarantee a single committed business mutation:
/// the operation and receipt must share the same owning transaction, and a losing concurrent attempt
/// must roll back before resolving the committed winner. Core does not register a durable adapter;
/// each module owns its persistence and replay semantics.
/// </summary>
public interface IIdempotencyStore
{
    Task<Result<TResult>> ExecuteAsync<TResult>(
        IdempotencyKey key,
        Func<CancellationToken, Task<Result<TResult>>> operation,
        CancellationToken ct);
}
