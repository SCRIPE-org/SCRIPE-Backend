using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.BookingStatusHistory;

/// <summary>BookingStatusHistory repository implementation. Append-only.</summary>
/// <summary>
/// Represents the BookingStatusHistoryRepository type.
/// </summary>
public class BookingStatusHistoryRepository
    : Repository<Entity, Guid>,
        IBookingStatusHistoryRepository
{
    public BookingStatusHistoryRepository(VenueDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(h => h.ReservationId == reservationId)
            .OrderBy(h => h.CreatedAt)
            .ThenBy(h => h.Id)
            .ToListAsync(ct);

    // IgnoreQueryFilters with an explicit TenantId on both methods below: the reconciliation sweep
    // runs with no ambient tenant, so the ordinary filtered accessors would collapse to
    // "TenantId == null" and report zero usage for every real tenant — R-04, the same trap
    // BookingHoldExpiryJob documents.

    public async Task<int> CountTransitionsForTenantAsync(
        Guid tenantId,
        string transitionCode,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .CountAsync(
                h =>
                    h.TenantId == tenantId
                    && h.TransitionCode == transitionCode
                    && h.CreatedAt >= fromUtc
                    && h.CreatedAt < toUtc,
                ct
            );

    public async Task<IReadOnlyList<Guid>> GetDistinctTenantIdsWithActivityAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .Where(h => h.TenantId != null)
            .Select(h => h.TenantId!.Value)
            .Distinct()
            .ToListAsync(ct);
}
