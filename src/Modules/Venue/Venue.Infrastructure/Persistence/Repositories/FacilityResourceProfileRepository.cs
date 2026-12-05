using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Domain.Specifications;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

/// <summary>
/// FacilityResourceProfile repository implementation
/// </summary>
public class FacilityResourceProfileRepository
    : Repository<FacilityResourceProfile, Guid>,
        IFacilityResourceProfileRepository
{
    /// <summary>Initializes a new instance of the <see cref="FacilityResourceProfileRepository"/> class.</summary>
    public FacilityResourceProfileRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public Task<(IReadOnlyList<FacilityResourceProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? facilityId = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            search,
            facilityId,
            allowedIds,
            sortBy: null,
            sortDirection: null,
            ct
        );

    /// <inheritdoc />
    public async Task<(IReadOnlyList<FacilityResourceProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? facilityId,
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

        var query = AsNoTracking().Where(new NotDeletedSpec<FacilityResourceProfile>());

        if (allowedIds != null)
        {
            query = query.Where(x => allowedIds.Contains(x.Id));
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new FacilityResourceProfileSearchSpec(search));
        }

        if (facilityId.HasValue)
        {
            query = query.Where(e => e.FacilityId == facilityId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await ApplySort(query, sortBy, sortDirection)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    private static IOrderedQueryable<FacilityResourceProfile> ApplySort(
        IQueryable<FacilityResourceProfile> query,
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
            "resourcekindcode" => descending
                ? query.OrderByDescending(e => e.ResourceKindCode).ThenBy(e => e.Id)
                : query.OrderBy(e => e.ResourceKindCode).ThenBy(e => e.Id),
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
                && x.Facility != null
                && !x.Facility.IsDeleted
                && x.Facility.VenueProfile != null
                && !x.Facility.VenueProfile.IsDeleted
            )
            .Select(x => new ValueTuple<Guid, Guid, Guid>(
                x.Facility.VenueProfile.SiteId,
                x.FacilityId,
                x.Id
            ))
            .ToListAsync(ct);
    }

    // No !IsDeleted filter: the DB unique index on (FacilityId, Code)
    // (FacilityResourceProfileConfiguration) has no filter either, so it applies to soft-deleted
    // rows too. The inherited AsNoTracking() helper hard-excludes soft-deleted rows, so it is
    // deliberately bypassed here in favor of the raw DbSet (still tenant-filtered via the model's
    // global query filter) — matching avoids a DbUpdateException on insert when a code collides
    // with a soft-deleted FacilityResourceProfile.
    /// <inheritdoc />
    public async Task<bool> CodeExistsAsync(
        Guid facilityId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        await DbSet
            .AsNoTracking()
            .AnyAsync(
                e =>
                    e.FacilityId == facilityId
                    && e.Code == code
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );
}
