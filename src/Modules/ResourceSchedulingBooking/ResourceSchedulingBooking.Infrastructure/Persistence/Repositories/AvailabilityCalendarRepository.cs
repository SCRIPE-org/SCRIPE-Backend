using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Repositories;

using Entity = ResourceSchedulingBooking.Domain.Entities.AvailabilityCalendar;

/// <summary>AvailabilityCalendar repository implementation.</summary>
public class AvailabilityCalendarRepository : Repository<Entity, Guid>, IAvailabilityCalendarRepository
{
    public AvailabilityCalendarRepository(ResourceSchedulingBookingDbContext context)
        : base(context) { }

    public async Task<bool> HasOverlappingActiveCalendarAsync(
        Guid resourceId, DateTime effectiveFrom, DateTime? effectiveTo, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e =>
            e.ResourceId == resourceId &&
            e.Status == AvailabilityCalendarStatus.Active &&
            (e.EffectiveTo == null || e.EffectiveTo > effectiveFrom) &&
            (effectiveTo == null || e.EffectiveFrom < effectiveTo.Value),
            ct);

    public async Task<bool> HasOverlappingActiveCalendarAsync(
        Guid resourceId, DateTime effectiveFrom, DateTime? effectiveTo, Guid excludeCalendarId,
        CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e =>
            e.Id != excludeCalendarId &&
            e.ResourceId == resourceId &&
            e.Status == AvailabilityCalendarStatus.Active &&
            (e.EffectiveTo == null || e.EffectiveTo > effectiveFrom) &&
            (effectiveTo == null || e.EffectiveFrom < effectiveTo.Value),
            ct);

    public async Task<bool> HasAnyUsableActiveCalendarAsync(
        Guid resourceId, DateTime instantUtc, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e =>
            e.ResourceId == resourceId &&
            e.Status == AvailabilityCalendarStatus.Active &&
            e.EffectiveFrom <= instantUtc &&
            (e.EffectiveTo == null || e.EffectiveTo > instantUtc) &&
            e.Windows.Any(),
            ct);

    public async Task<Entity?> GetActiveForResourceAsync(
        Guid resourceId, DateTime instantUtc, CancellationToken ct = default) =>
        await AsNoTracking()
            .Where(e =>
                e.ResourceId == resourceId &&
                e.Status == AvailabilityCalendarStatus.Active &&
                e.EffectiveFrom <= instantUtc &&
                (e.EffectiveTo == null || e.EffectiveTo > instantUtc))
            .OrderByDescending(e => e.EffectiveFrom)
            .FirstOrDefaultAsync(ct);

    public async Task<Entity?> GetByIdWithWindowsAsync(Guid id, CancellationToken ct = default) =>
        await AsNoTracking()
            .Include(e => e.Windows)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<Entity?> GetByIdWithWindowsForUpdateAsync(Guid id, CancellationToken ct = default) =>
        await DbSet
            .Include(e => e.Windows)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<int> TryAdvanceVersionAsync(Guid id, long expectedVersion, CancellationToken ct = default) =>
        DbSet
            .Where(e => e.Id == id && e.Version == expectedVersion)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.Version, expectedVersion + 1),
                ct);

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, Guid? resourceId = null, CancellationToken ct = default)
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (resourceId.HasValue)
        {
            query = query.Where(e => e.ResourceId == resourceId.Value);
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
