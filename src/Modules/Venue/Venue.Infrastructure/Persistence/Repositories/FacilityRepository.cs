using Venue.Infrastructure.Persistence;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Venue.Infrastructure.Persistence.Repositories;

/// <summary>Facility repository implementation.</summary>
public class FacilityRepository : Repository<Facility, Guid>, IFacilityRepository
{
    public FacilityRepository(VenueDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Facility> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, string? search = null, CancellationToken ct = default)
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking()
            .Include(e => e.VenueProfileNavigation)
            .Where(new NotDeletedSpec<Facility>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new FacilitySearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public override async Task<Facility?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await DbSet
            .Include(f => f.VenueProfileNavigation)
            .Where(e => !e.IsDeleted)
            .FirstOrDefaultAsync(e => e.Id == id, ct);


    // No !IsDeleted filter: the DB unique index on (VenueProfileId, Code) (FacilityConfiguration)
    // has no filter either, so it applies to soft-deleted rows too. The inherited AsNoTracking()
    // helper hard-excludes soft-deleted rows, so it is deliberately bypassed here in favor of the
    // raw DbSet (still tenant-filtered via the model's global query filter) — matching avoids a
    // DbUpdateException on insert when a code collides with a soft-deleted Facility.
    public async Task<bool> CodeExistsAsync(
        Guid venueProfileId, string code, Guid? excludeId = null, CancellationToken ct = default) =>
        await DbSet.AsNoTracking().AnyAsync(
            e => e.VenueProfileId == venueProfileId && e.Code == code && (!excludeId.HasValue || e.Id != excludeId.Value),
            ct);

    public async Task<int> CountForTenantAsync(CancellationToken ct = default) =>
        await CountAsync((System.Linq.Expressions.Expression<Func<Facility, bool>>?)null, ct);

    public async Task<bool> HasResourceProfilesAsync(Guid facilityId, CancellationToken ct = default) =>
        await ((VenueDbContext)Context).FacilityResourceProfiles
            .AsNoTracking()
            .Where(new NotDeletedSpec<FacilityResourceProfile>())
            .AnyAsync(p => p.FacilityId == facilityId, ct);
}
