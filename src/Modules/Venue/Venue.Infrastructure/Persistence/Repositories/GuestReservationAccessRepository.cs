using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Infrastructure.Persistence.Repositories;

/// <summary>
/// Persistence repository for managing <see cref="GuestReservationAccess"/> records.
/// </summary>
public class GuestReservationAccessRepository
    : Repository<GuestReservationAccess, Guid>,
        IGuestReservationAccessRepository
{
    /// <summary>Initializes a new instance of the <see cref="GuestReservationAccessRepository"/> class.</summary>
    public GuestReservationAccessRepository(VenueDbContext context)
        : base(context) { }

    /// <summary>
    /// Looks up a credential by its unique SHA-256 token hash ignoring the ambient tenant filter
    /// (the guest arrives unauthenticated without tenant ambient context).
    /// </summary>
    public async Task<GuestReservationAccess?> GetByTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            return null;

        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "GuestReservationAccessRepository.GetByTokenHash"
        );
        return await AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(x => x.TokenHash == tokenHash, ct);
    }

    /// <summary>
    /// Finds the current unrevoked, unexpired access credential for a reservation within a tenant.
    /// </summary>
    public async Task<GuestReservationAccess?> GetActiveByReservationIdAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    )
    {
        var nowUtc = DateTime.UtcNow;
        return await AsQueryable()
            .Where(x =>
                x.TenantId == tenantId
                && x.ReservationId == reservationId
                && !x.IsRevoked
                && x.ExpiresAtUtc > nowUtc
            )
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Retrieves all access grants for a reservation within a tenant.
    /// </summary>
    public async Task<IReadOnlyList<GuestReservationAccess>> GetAllByReservationIdAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ReservationId == reservationId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);
    }
}
