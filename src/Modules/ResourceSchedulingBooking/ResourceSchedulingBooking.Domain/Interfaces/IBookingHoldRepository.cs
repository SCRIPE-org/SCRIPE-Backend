using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.BookingHold;

/// <summary>BookingHold repository interface.</summary>
public interface IBookingHoldRepository : IRepository<Entity, Guid>
{
    /// <summary>The hold created under this idempotency key for the tenant, if one exists (ambient query filter scopes this). Unique per (TenantId, IdempotencyKey) — Test/Security/Migration Matrix §5.4.</summary>
    Task<Entity?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);
}
