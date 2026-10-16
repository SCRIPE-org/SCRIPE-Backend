using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// Persistence backing for the module's <c>IIdempotencyStore</c> implementation (Decision
/// Register D-09) — the cross-process/cross-machine duplicate-call guard that
/// <c>Core.Application.Idempotency.InMemoryIdempotencyStore</c> explicitly cannot provide. Unique
/// per <c>(TenantId, OperationName, Key)</c> — the exact triple <c>IdempotencyKey.ToStorageKey()</c>
/// serializes, stored as three columns (not the pre-joined string) so the unique index/lookup can
/// use ordinary equality per column rather than parsing a composite string back apart.
///
/// The stored result is split into an explicit success/failure shape rather than one opaque blob:
/// <see cref="IsSuccess"/> plus either <see cref="ValueJson"/> (success) or
/// <see cref="ErrorCode"/>/<see cref="ErrorMessage"/>/<see cref="ErrorType"/> (failure), so a
/// replay can reconstruct a <c>Result&lt;TResult&gt;</c> without a polymorphic/untyped payload.
/// </summary>
public class BookingIdempotencyRecord : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Stable identity of the protected operation, e.g. "ResourceSchedulingBooking.CreateHold".</summary>
    public string OperationName { get; set; } = string.Empty;

    /// <summary>The caller-supplied idempotency token.</summary>
    public string Key { get; set; } = string.Empty;

    public bool IsSuccess { get; set; }

    /// <summary>JSON-serialized success value, present only when <see cref="IsSuccess"/> is true.</summary>
    public string? ValueJson { get; set; }

    /// <summary>.NET type name of the serialized success value — guards against replaying a stored result under the wrong generic type parameter.</summary>
    public string? ValueTypeName { get; set; }

    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }

    /// <summary>Serialized <c>Core.Application.Common.ErrorType</c>, present only when <see cref="IsSuccess"/> is false.</summary>
    public string? ErrorType { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
