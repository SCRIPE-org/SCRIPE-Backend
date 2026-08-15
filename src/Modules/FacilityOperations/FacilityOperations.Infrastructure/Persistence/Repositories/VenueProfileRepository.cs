using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using FacilityOperations.Domain.Entities;
using FacilityOperations.Domain.Interfaces;
using FacilityOperations.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace FacilityOperations.Infrastructure.Persistence.Repositories;

using Entity = FacilityOperations.Domain.Entities.VenueProfile;

/// <summary>VenueProfile repository implementation.</summary>
public class VenueProfileRepository : Repository<Entity, Guid>, IVenueProfileRepository
{
    public VenueProfileRepository(FacilityOperationsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, string? search = null, CancellationToken ct = default)
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new VenueProfileSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    // No !IsDeleted filter: the DB unique index on (TenantId, Name) (VenueProfileConfiguration)
    // has no filter either, so it applies to soft-deleted rows too. The inherited AsNoTracking()
    // helper hard-excludes soft-deleted rows, so it is deliberately bypassed here in favor of the
    // raw DbSet (still tenant-filtered via the model's global query filter) — matching avoids a
    // DbUpdateException on insert when a name collides with a soft-deleted VenueProfile.
    public async Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default) =>
        await DbSet.AsNoTracking().AnyAsync(e => e.Name == name && (!excludeId.HasValue || e.Id != excludeId.Value), ct);

    // Same reasoning as NameExistsAsync above, for the (TenantId, Code) unique index.
    public async Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default) =>
        await DbSet.AsNoTracking().AnyAsync(e => e.Code == code && (!excludeId.HasValue || e.Id != excludeId.Value), ct);

    public async Task<bool> HasFacilitiesAsync(Guid venueProfileId, CancellationToken ct = default) =>
        await ((FacilityOperationsDbContext)Context).Facilities
            .AsNoTracking()
            .Where(new NotDeletedSpec<Facility>())
            .AnyAsync(f => f.VenueProfileId == venueProfileId, ct);
}
