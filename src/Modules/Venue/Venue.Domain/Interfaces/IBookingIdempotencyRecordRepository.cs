using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.BookingIdempotencyRecord;

/// <summary>BookingIdempotencyRecord repository interface.</summary>
/// <summary>
/// Represents the IBookingIdempotencyRecordRepository type.
/// </summary>
public interface IBookingIdempotencyRecordRepository : IRepository<Entity, Guid>
{
    /// <summary>The stored record for <c>(TenantId, OperationName, Key)</c>, if a prior call already completed (ambient query filter scopes TenantId). Unique per D-09/§5.4.</summary>
    Task<Entity?> GetAsync(string operationName, string key, CancellationToken ct = default);
}
