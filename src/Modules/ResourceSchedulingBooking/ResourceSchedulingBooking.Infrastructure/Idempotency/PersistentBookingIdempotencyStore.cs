using Core.Application.Common;
using Core.Application.Idempotency;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Application.Services;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Infrastructure.Idempotency;

/// <summary>
/// Persistence-backed <see cref="IIdempotencyStore"/> (Decision Register D-09) — the
/// cross-process/cross-machine duplicate-call guard <c>InMemoryIdempotencyStore</c> cannot
/// provide, backed by <see cref="Domain.Entities.BookingIdempotencyRecord"/>'s unique
/// <c>(TenantId, OperationName, Key)</c> constraint.
///
/// General-purpose registration for future Slice B+ commands (<c>ConfirmReservationCommand</c>,
/// <c>RescheduleReservationCommand</c>, etc. per D-09's list) that can safely cache every
/// <see cref="Result{TValue}"/> outcome — success or deterministic business failure — the way this
/// class's <see cref="ExecuteAsync{TResult}"/> does.
///
/// <c>CreateHoldCommandHandler</c> deliberately does NOT use this wrapper. Its CAS retry
/// exhaustion (`conflict.row-version`) is a transient, explicitly retry-safe outcome
/// (Decision Register D-24), not a deterministic business decision — caching it here would
/// permanently poison a client's idempotency key the first time it collided with contention, even
/// after the contention cleared. `CreateHoldCommandHandler` instead reads/writes
/// <see cref="IBookingIdempotencyRecordRepository"/> directly (via the same
/// <see cref="BookingIdempotencyRecordMapper"/> this class uses) so it can choose NOT to persist a
/// record for that one outcome while still persisting one for success and for genuine terminal
/// rejections (availability/conflict/quota). See the handler for the full rationale.
/// </summary>
public sealed class PersistentBookingIdempotencyStore : IIdempotencyStore
{
    private readonly IBookingIdempotencyRecordRepository _repository;
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork;

    public PersistentBookingIdempotencyStore(
        IBookingIdempotencyRecordRepository repository,
        IResourceSchedulingBookingUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<TResult>> ExecuteAsync<TResult>(
        IdempotencyKey key,
        Func<CancellationToken, Task<Result<TResult>>> operation,
        CancellationToken ct)
    {
        var existing = await _repository.GetAsync(key.OperationName, key.Key, ct);
        if (existing is not null)
        {
            return BookingIdempotencyRecordMapper.Deserialize<TResult>(existing);
        }

        // A thrown exception (transient/unexpected fault) intentionally propagates without being
        // persisted — only a deterministic Result is cached, matching InMemoryIdempotencyStore's
        // documented contract.
        var result = await operation(ct).ConfigureAwait(false);

        var record = BookingIdempotencyRecordMapper.ToRecord(key.TenantId, key.OperationName, key.Key, result);
        await _repository.AddAsync(record, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return result;
    }
}
