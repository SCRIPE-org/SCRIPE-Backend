using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.BookingHold;

/// <summary>BookingHold repository implementation.</summary>
public class BookingHoldRepository : Repository<Entity, Guid>, IBookingHoldRepository
{
    /// <summary>Initializes a new instance of the <see cref="BookingHoldRepository"/> class.</summary>
    public BookingHoldRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<Entity?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) => await AsNoTracking().FirstOrDefaultAsync(e => e.IdempotencyKey == idempotencyKey, ct);

    // IgnoreQueryFilters below: the hold-expiry background job runs with no ambient tenant
    // (ICurrentUser.TenantId is null outside an HTTP request), so the ordinary ambient-filtered
    // accessors would silently collapse to "TenantId == null" and never see a real tenant's holds
    // — R-04 / SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4 (WebhookRetryJob precedent).

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDistinctTenantIdsWithExpiredActiveHoldsAsync(
        DateTime nowUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .Where(h =>
                h.TenantId != null
                && h.Status == BookingHoldStatus.Active
                && h.ExpiresAtUtc <= nowUtc
            )
            .Select(h => h.TenantId!.Value)
            .Distinct()
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetExpiredActiveHoldsForTenantAsync(
        Guid tenantId,
        DateTime nowUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .Where(h =>
                h.TenantId == tenantId
                && h.Status == BookingHoldStatus.Active
                && h.ExpiresAtUtc <= nowUtc
            )
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<int> TryExpireAsync(
        Guid tenantId,
        Guid holdId,
        CancellationToken ct = default
    ) =>
        await AsQueryableIgnoreFilters()
            .Where(h =>
                h.Id == holdId && h.TenantId == tenantId && h.Status == BookingHoldStatus.Active
            )
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(h => h.Status, BookingHoldStatus.Expired),
                ct
            );

    // Bypasses the ambient filter and re-asserts TenantId for exactly the reason TryExpireAsync
    // does: the two are the same CAS shape and must stay symmetrical. Status is the concurrency
    // interlock, while the strict expiry predicate prevents T06 from converting an expired active
    // row that the sweep has not processed yet. Keeping both in this UPDATE avoids a check/CAS race.
    /// <inheritdoc />
    public async Task<int> TryConvertAsync(
        Guid tenantId,
        Guid holdId,
        DateTime nowUtc,
        CancellationToken ct = default
    ) =>
        await AsQueryableIgnoreFilters()
            .Where(h =>
                h.Id == holdId
                && h.TenantId == tenantId
                && h.Status == BookingHoldStatus.Active
                && h.ExpiresAtUtc > nowUtc
            )
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(h => h.Status, BookingHoldStatus.Converted),
                ct
            );

    /// <inheritdoc />
    public async Task<int> TryReleaseAsync(
        Guid tenantId,
        Guid holdId,
        CancellationToken ct = default
    ) =>
        await AsQueryableIgnoreFilters()
            .Where(h =>
                h.Id == holdId && h.TenantId == tenantId && h.Status == BookingHoldStatus.Active
            )
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(h => h.Status, BookingHoldStatus.Released),
                ct
            );

    // Filter-bypassing, explicit tenant — the reconciliation sweep has no ambient tenant (R-04).
    // Counts Active holds regardless of ExpiresAtUtc: an expired-but-unswept hold still consumes
    // bucket capacity, so its quota slot must stay reserved until the expiry job releases both.
    /// <inheritdoc />
    public async Task<int> CountActiveForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .CountAsync(h => h.TenantId == tenantId && h.Status == BookingHoldStatus.Active, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDistinctTenantIdsWithActivityAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .Where(h => h.TenantId != null)
            .Select(h => h.TenantId!.Value)
            .Distinct()
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<Entity?> GetActiveByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                h => h.ReservationId == reservationId && h.Status == BookingHoldStatus.Active,
                ct
            );

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (reservationId.HasValue)
        {
            query = query.Where(e => e.ReservationId == reservationId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
