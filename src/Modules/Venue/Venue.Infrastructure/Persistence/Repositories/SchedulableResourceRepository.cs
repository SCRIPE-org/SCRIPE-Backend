using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Domain.Specifications;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.SchedulableResource;

/// <summary>SchedulableResource repository implementation.</summary>
public class SchedulableResourceRepository
    : Repository<Entity, Guid>,
        ISchedulableResourceRepository
{
    /// <summary>Initializes a new instance of the <see cref="SchedulableResourceRepository"/> class.</summary>
    public SchedulableResourceRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyCollection<Guid>? facilityResourceProfileIds = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            search,
            facilityResourceProfileIds,
            allowedIds,
            sortBy: null,
            sortDirection: null,
            ct
        );

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid>? facilityResourceProfileIds,
        IReadOnlyCollection<Guid>? allowedIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new SchedulableResourceSearchSpec(search));
        }

        if (facilityResourceProfileIds is { Count: > 0 })
        {
            query = query.Where(e =>
                facilityResourceProfileIds.Contains(e.FacilityResourceProfileId)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await ApplySort(query, sortBy, sortDirection)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    private static IOrderedQueryable<Entity> ApplySort(
        IQueryable<Entity> query,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        return (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "name" => descending
                ? query.OrderByDescending(e => e.Name).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Name).ThenBy(e => e.Id),
            "description" => descending
                ? query.OrderByDescending(e => e.Description).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Description).ThenBy(e => e.Id),
            "iscomposite" => descending
                ? query.OrderByDescending(e => e.IsComposite).ThenBy(e => e.Id)
                : query.OrderBy(e => e.IsComposite).ThenBy(e => e.Id),
            "unitcount" => descending
                ? query.OrderByDescending(e => e.UnitCount).ThenBy(e => e.Id)
                : query.OrderBy(e => e.UnitCount).ThenBy(e => e.Id),
            "publicationstatus" or "status" => descending
                ? query.OrderByDescending(e => e.PublicationStatus).ThenBy(e => e.Id)
                : query.OrderBy(e => e.PublicationStatus).ThenBy(e => e.Id),
            "publishedat" or "publishedatutc" => descending
                ? query.OrderByDescending(e => e.PublishedAtUtc).ThenBy(e => e.Id)
                : query.OrderBy(e => e.PublishedAtUtc).ThenBy(e => e.Id),
            "isactive" => descending
                ? query.OrderByDescending(e => e.IsActive).ThenBy(e => e.Id)
                : query.OrderBy(e => e.IsActive).ThenBy(e => e.Id),
            "createdat" => descending
                ? query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id)
                : query.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id),
            _ => query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id),
        };
    }

    /// <inheritdoc />
    public async Task<
        IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)>
    > GetAllTargetsAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await (
            from sr in Context.Set<Entity>().AsNoTracking()
            join frp in Context.Set<Venue.Domain.Entities.FacilityResourceProfile>().AsNoTracking()
                on sr.FacilityResourceProfileId equals frp.Id
            where !sr.IsDeleted && sr.TenantId == tenantId && !frp.IsDeleted
            select new ValueTuple<Guid, Guid, Guid>(
                frp.Facility.VenueProfile.SiteId,
                frp.FacilityId,
                sr.Id
            )
        ).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> NameExistsAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .AnyAsync(e => e.Name == name && (!excludeId.HasValue || e.Id != excludeId.Value), ct);

    /// <inheritdoc />
    public async Task<int> CountForTenantAsync(CancellationToken ct = default) =>
        await CountAsync((System.Linq.Expressions.Expression<Func<Entity, bool>>?)null, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetFacilityResourceProfileIdsAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => !e.IsDeleted)
            .Select(e => e.FacilityResourceProfileId)
            .Distinct()
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetAncestorIdsAsync(
        Guid startId,
        CancellationToken ct = default
    )
    {
        var ancestors = new List<Guid>();
        var currentId = (Guid?)startId;
        // Bounded by a generous depth cap rather than an unconditional loop: a corrupt/cyclic
        // chain already in the store must never hang this walk.
        for (var depth = 0; depth < 1000; depth++)
        {
            var parentId = await AsNoTracking()
                .Where(e => e.Id == currentId!.Value)
                .Select(e => e.ParentSchedulableResourceId)
                .FirstOrDefaultAsync(ct);

            if (!parentId.HasValue)
            {
                break;
            }

            ancestors.Add(parentId.Value);
            currentId = parentId;
        }

        return ancestors;
    }

    /// <inheritdoc />
    public async Task<bool> HasChildrenAsync(
        Guid schedulableResourceId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .AnyAsync(e => e.ParentSchedulableResourceId == schedulableResourceId, ct);

    /// <inheritdoc />
    public async Task<bool> HasReservationsAsync(
        Guid schedulableResourceId,
        CancellationToken ct = default
    ) =>
        await Context
            .Set<Reservation>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(r => r.ResourceId == schedulableResourceId, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<SchedulableResource>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
            return Array.Empty<SchedulableResource>();
        return await DbSet.Where(r => ids.Contains(r.Id) && !r.IsDeleted).ToListAsync(ct);
    }
}
