using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.AvailabilityCalendar;

/// <summary>AvailabilityCalendar repository implementation.</summary>
public class AvailabilityCalendarRepository
    : Repository<Entity, Guid>,
        IAvailabilityCalendarRepository
{
    /// <summary>Initializes a new instance of the <see cref="AvailabilityCalendarRepository"/> class.</summary>
    public AvailabilityCalendarRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<bool> HasOverlappingActiveCalendarAsync(
        Guid resourceId,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .AnyAsync(
                e =>
                    e.ResourceId == resourceId
                    && e.Status == AvailabilityCalendarStatus.Active
                    && (e.EffectiveTo == null || e.EffectiveTo > effectiveFrom)
                    && (effectiveTo == null || e.EffectiveFrom < effectiveTo.Value),
                ct
            );

    /// <inheritdoc />
    public async Task<bool> HasOverlappingActiveCalendarAsync(
        Guid resourceId,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        Guid excludeCalendarId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .AnyAsync(
                e =>
                    e.Id != excludeCalendarId
                    && e.ResourceId == resourceId
                    && e.Status == AvailabilityCalendarStatus.Active
                    && (e.EffectiveTo == null || e.EffectiveTo > effectiveFrom)
                    && (effectiveTo == null || e.EffectiveFrom < effectiveTo.Value),
                ct
            );

    /// <inheritdoc />
    public async Task<bool> HasAnyUsableActiveCalendarAsync(
        Guid resourceId,
        DateTime instantUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .AnyAsync(
                e =>
                    e.ResourceId == resourceId
                    && e.Status == AvailabilityCalendarStatus.Active
                    && e.EffectiveFrom <= instantUtc
                    && (e.EffectiveTo == null || e.EffectiveTo > instantUtc)
                    && e.Windows.Any(),
                ct
            );

    /// <inheritdoc />
    public async Task<Entity?> GetActiveForResourceAsync(
        Guid resourceId,
        DateTime instantUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e =>
                e.ResourceId == resourceId
                && e.Status == AvailabilityCalendarStatus.Active
                && e.EffectiveFrom <= instantUtc
                && (e.EffectiveTo == null || e.EffectiveTo > instantUtc)
            )
            .OrderByDescending(e => e.EffectiveFrom)
            .FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<Entity?> GetByIdWithWindowsAsync(Guid id, CancellationToken ct = default) =>
        await AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new Entity
            {
                Id = e.Id,
                TenantId = e.TenantId,
                ResourceId = e.ResourceId,
                TimeZoneId = e.TimeZoneId,
                EffectiveFrom = e.EffectiveFrom,
                EffectiveTo = e.EffectiveTo,
                Status = e.Status,
                Version = e.Version,
                RowVersion = e.RowVersion,
                CreatedAt = e.CreatedAt,
                CreatedBy = e.CreatedBy,
                ModifiedAt = e.ModifiedAt,
                ModifiedBy = e.ModifiedBy,
                IsDeleted = e.IsDeleted,
                IsActive = e.IsActive,
                Windows = e
                    .Windows.Select(w => new AvailabilityWindow
                    {
                        Id = w.Id,
                        TenantId = w.TenantId,
                        ResourceId = w.ResourceId,
                        AvailabilityCalendarId = w.AvailabilityCalendarId,
                        DayOfWeek = w.DayOfWeek,
                        StartLocal = w.StartLocal,
                        EndLocal = w.EndLocal,
                        CapacityOverride = w.CapacityOverride,
                        RowVersion = w.RowVersion,
                        CreatedAt = w.CreatedAt,
                        IsDeleted = w.IsDeleted,
                        IsActive = w.IsActive,
                    })
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public async Task<Entity?> GetByIdWithWindowsForUpdateAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        var calendar = await DbSet.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (calendar is not null)
        {
            await Context.Entry(calendar).Collection(e => e.Windows).LoadAsync(ct);
        }

        return calendar;
    }

    /// <inheritdoc />
    public Task<int> TryAdvanceVersionAsync(
        Guid id,
        long expectedVersion,
        CancellationToken ct = default
    ) =>
        DbSet
            .Where(e => e.Id == id && e.Version == expectedVersion)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.Version, expectedVersion + 1),
                ct
            );

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take — an unclamped page<=0 (negative OFFSET) or pageSize<=0
        // (invalid Take) is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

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

    /// <inheritdoc />
    public async Task<IReadOnlyList<AvailabilityCalendar>> GetActiveForResourcesAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime instantUtc,
        CancellationToken ct = default
    )
    {
        if (resourceIds.Count == 0)
            return Array.Empty<AvailabilityCalendar>();
        return await AsNoTracking()
            .Where(c =>
                resourceIds.Contains(c.ResourceId)
                && c.Status == AvailabilityCalendarStatus.Active
                && c.EffectiveFrom <= instantUtc
                && (c.EffectiveTo == null || c.EffectiveTo > instantUtc)
            )
            .Select(c => new AvailabilityCalendar
            {
                Id = c.Id,
                TenantId = c.TenantId,
                ResourceId = c.ResourceId,
                TimeZoneId = c.TimeZoneId,
                EffectiveFrom = c.EffectiveFrom,
                EffectiveTo = c.EffectiveTo,
                Status = c.Status,
                Version = c.Version,
                RowVersion = c.RowVersion,
                CreatedAt = c.CreatedAt,
                IsDeleted = c.IsDeleted,
                IsActive = c.IsActive,
                Windows = c
                    .Windows.Select(w => new AvailabilityWindow
                    {
                        Id = w.Id,
                        TenantId = w.TenantId,
                        ResourceId = w.ResourceId,
                        AvailabilityCalendarId = w.AvailabilityCalendarId,
                        DayOfWeek = w.DayOfWeek,
                        StartLocal = w.StartLocal,
                        EndLocal = w.EndLocal,
                        CapacityOverride = w.CapacityOverride,
                        RowVersion = w.RowVersion,
                        IsDeleted = w.IsDeleted,
                        IsActive = w.IsActive,
                    })
                    .ToList(),
            })
            .ToListAsync(ct);
    }
}
