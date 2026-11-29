using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// Module-owned receipt used by Venue's booking lifecycle handlers. The unique
/// <c>(TenantId, OperationName, Key)</c> constraint arbitrates receipt identity; the owning handler's
/// transaction is responsible for coupling that receipt to its booking effects. The fields remain
/// separate so the unique index and lookup use ordinary equality rather than parsing a composite key.
///
/// The stored result is split into an explicit success/failure shape rather than one opaque blob:
/// <see cref="IsSuccess"/> plus either <see cref="ValueJson"/> (success) or
/// <see cref="ErrorCode"/>/<see cref="ErrorMessage"/>/<see cref="ErrorType"/> (failure), so a
/// replay can reconstruct a <c>Result&lt;TResult&gt;</c> without a polymorphic/untyped payload.
/// </summary>
public class BookingIdempotencyRecord : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Stable identity of the protected operation, e.g. "ResourceSchedulingBooking.CreateHold".</summary>
    public string OperationName { get; set; } = string.Empty;

    /// <summary>The caller-supplied idempotency token.</summary>
    [AuditRedacted]
    public string Key { get; set; } = string.Empty;

    /// <summary>True when the recorded operation succeeded; false when it returned a failure result.</summary>
    public bool IsSuccess { get; set; }

    /// <summary>JSON-serialized success value, present only when <see cref="IsSuccess"/> is true.</summary>
    [AuditRedacted]
    public string? ValueJson { get; set; }

    /// <summary>.NET type name of the serialized success value — guards against replaying a stored result under the wrong generic type parameter.</summary>
    public string? ValueTypeName { get; set; }

    /// <summary>Domain error code captured when <see cref="IsSuccess"/> is false.</summary>
    public string? ErrorCode { get; set; }

    /// <summary>Human-readable error message captured when <see cref="IsSuccess"/> is false.</summary>
    [AuditRedacted]
    public string? ErrorMessage { get; set; }

    /// <summary>Serialized <c>Core.Application.Common.ErrorType</c>, present only when <see cref="IsSuccess"/> is false.</summary>
    public string? ErrorType { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
