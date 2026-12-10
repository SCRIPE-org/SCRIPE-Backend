using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Domain.Specifications;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

/// <summary>Facility repository implementation.</summary>
public class FacilityRepository : Repository<Facility, Guid>, IFacilityRepository
{
    /// <summary>Initializes a new instance of the <see cref="FacilityRepository"/> class.</summary>
    public FacilityRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public Task<(IReadOnlyList<Facility> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, allowedIds, sortBy: null, sortDirection: null, ct);

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Facility> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid>? allowedIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTracking().Where(new NotDeletedSpec<Facility>());

        if (allowedIds != null)
        {
            query = query.Where(x => allowedIds.Contains(x.Id));
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new FacilitySearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await ApplySort(query, sortBy, sortDirection)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new
            {
                e.Id,
                e.TenantId,
                e.VenueProfileId,
                e.Code,
                e.Name,
                e.Description,
                e.CreatedAt,
                e.CreatedBy,
                e.ModifiedAt,
                e.ModifiedBy,
                e.IsDeleted,
                e.IsActive,
                e.RowVersion,
                VenueProfileName = e.VenueProfile != null ? e.VenueProfile.Name : null,
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new Facility
            {
                Id = r.Id,
                TenantId = r.TenantId,
                VenueProfileId = r.VenueProfileId,
                Code = r.Code,
                Name = r.Name,
                Description = r.Description,
                CreatedAt = r.CreatedAt,
                CreatedBy = r.CreatedBy,
                ModifiedAt = r.ModifiedAt,
                ModifiedBy = r.ModifiedBy,
                IsDeleted = r.IsDeleted,
                IsActive = r.IsActive,
                RowVersion = r.RowVersion,
                VenueProfile = r.VenueProfileName is null
                    ? null!
                    : new VenueProfile { Id = r.VenueProfileId, Name = r.VenueProfileName },
            })
            .ToList();

        return (items, totalCount);
    }

    private static IOrderedQueryable<Facility> ApplySort(
        IQueryable<Facility> query,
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
            "code" => descending
                ? query.OrderByDescending(e => e.Code).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Code).ThenBy(e => e.Id),
            "name" => descending
                ? query.OrderByDescending(e => e.Name).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Name).ThenBy(e => e.Id),
            "venueprofilename" or "venueprofileid" => descending
                ? query
                    .OrderByDescending(e =>
                        e.VenueProfile != null ? e.VenueProfile.Name : string.Empty
                    )
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e => e.VenueProfile != null ? e.VenueProfile.Name : string.Empty)
                    .ThenBy(e => e.Id),
            "isactive" or "status" => descending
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
        return await DbSet
            .AsNoTracking()
            .Where(x =>
                x.TenantId == tenantId
                && !x.IsDeleted
                && x.VenueProfile != null
                && !x.VenueProfile.IsDeleted
            )
            .Select(x => new ValueTuple<Guid, Guid, Guid>(x.VenueProfile.SiteId, x.Id, Guid.Empty))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public override async Task<Facility?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await DbSet.Where(e => !e.IsDeleted).FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entity is not null)
        {
            await Context.Entry(entity).Reference(f => f.VenueProfile).LoadAsync(ct);
        }

        return entity;
    }

    // No !IsDeleted filter: the DB unique index on (VenueProfileId, Code) (FacilityConfiguration)
    // has no filter either, so it applies to soft-deleted rows too. The inherited AsNoTracking()
    // helper hard-excludes soft-deleted rows, so it is deliberately bypassed here in favor of the
    // raw DbSet (still tenant-filtered via the model's global query filter) — matching avoids a
    // DbUpdateException on insert when a code collides with a soft-deleted Facility.
    /// <inheritdoc />
    public async Task<bool> CodeExistsAsync(
        Guid venueProfileId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        await DbSet
            .AsNoTracking()
            .AnyAsync(
                e =>
                    e.VenueProfileId == venueProfileId
                    && e.Code == code
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );

    /// <inheritdoc />
    public async Task<int> CountForTenantAsync(CancellationToken ct = default) =>
        await CountAsync((System.Linq.Expressions.Expression<Func<Facility, bool>>?)null, ct);

    /// <inheritdoc />
    public async Task<bool> HasActiveSchedulableResourcesAsync(
        Guid facilityId,
        CancellationToken ct = default
    )
    {
        var context = (VenueDbContext)Context;
        var profileIds = context
            .FacilityResourceProfiles.AsNoTracking()
            .Where(new NotDeletedSpec<FacilityResourceProfile>())
            .Where(p => p.FacilityId == facilityId)
            .Select(p => p.Id);

        return await context
            .SchedulableResources.AsNoTracking()
            .Where(new NotDeletedSpec<SchedulableResource>())
            .AnyAsync(r => profileIds.Contains(r.FacilityResourceProfileId), ct);
    }

    /// <inheritdoc />
    public async Task ArchiveOrphanedResourceProfilesAsync(
        Guid facilityId,
        CancellationToken ct = default
    )
    {
        var context = (VenueDbContext)Context;
        var profiles = await context
            .FacilityResourceProfiles.Where(new NotDeletedSpec<FacilityResourceProfile>())
            .Where(p => p.FacilityId == facilityId)
            .ToListAsync(ct);

        context.FacilityResourceProfiles.RemoveRange(profiles);
    }
}
