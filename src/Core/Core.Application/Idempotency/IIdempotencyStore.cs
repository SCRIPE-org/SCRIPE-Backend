using Core.Application.Common;

namespace Core.Application.Idempotency;

/// <summary>
/// Idempotency-key based duplicate-call protection.
///
/// A first call for a given <see cref="IdempotencyKey"/> executes <c>operation</c> and
/// stores its result; every subsequent call with the same key returns that stored
/// result without re-executing <c>operation</c>. Concurrent callers racing on the same
/// key must converge on a single execution and share its result — a caller must never
/// observe the operation run twice for one key.
///
/// This Core abstraction carries no persistence. A business exception thrown by
/// <c>operation</c> is not cached — a later, non-concurrent retry gets a fresh
/// attempt. A <see cref="Result{TValue}"/> failure returned by <c>operation</c> (a
/// deterministic business decision, not a transient fault) IS cached and replayed like
/// a success, since replaying it is exactly the idempotent behaviour a client retrying
/// after a dropped response expects.
///
/// Slice B's `ResourceSchedulingBooking` module owns the persistence-backed
/// implementation (a unique `(TenantId, OperationName, Key)` database constraint
/// resolves concurrent duplicates across process/machine boundaries — the in-memory
/// implementation here only resolves duplicates within one process).
/// </summary>
public interface IIdempotencyStore
{
    Task<Result<TResult>> ExecuteAsync<TResult>(
        IdempotencyKey key,
        Func<CancellationToken, Task<Result<TResult>>> operation,
        CancellationToken ct);
}
