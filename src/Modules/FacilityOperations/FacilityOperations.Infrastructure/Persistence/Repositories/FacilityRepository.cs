using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using FacilityOperations.Domain.Entities;
using FacilityOperations.Domain.Interfaces;
using FacilityOperations.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace FacilityOperations.Infrastructure.Persistence.Repositories;

/// <summary>Facility repository implementation.</summary>
public class FacilityRepository : Repository<Facility, Guid>, IFacilityRepository
{
    public FacilityRepository(FacilityOperationsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Facility> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, string? search = null, CancellationToken ct = default)
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<Facility>());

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

    public async Task<bool> CodeExistsAsync(
        Guid venueProfileId, string code, Guid? excludeId = null, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(
            e => e.VenueProfileId == venueProfileId && e.Code == code && (!excludeId.HasValue || e.Id != excludeId.Value),
            ct);

    public async Task<int> CountForTenantAsync(CancellationToken ct = default) =>
        await CountAsync((System.Linq.Expressions.Expression<Func<Facility, bool>>?)null, ct);

    public async Task<bool> HasResourceProfilesAsync(Guid facilityId, CancellationToken ct = default) =>
        await ((FacilityOperationsDbContext)Context).FacilityResourceProfiles
            .AsNoTracking()
            .Where(new NotDeletedSpec<FacilityResourceProfile>())
            .AnyAsync(p => p.FacilityId == facilityId, ct);
}
