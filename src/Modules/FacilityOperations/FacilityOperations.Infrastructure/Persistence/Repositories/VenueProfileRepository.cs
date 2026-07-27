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

    public async Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e => e.Name == name && (!excludeId.HasValue || e.Id != excludeId.Value), ct);

    public async Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e => e.Code == code && (!excludeId.HasValue || e.Id != excludeId.Value), ct);

    public async Task<bool> HasFacilitiesAsync(Guid venueProfileId, CancellationToken ct = default) =>
        await ((FacilityOperationsDbContext)Context).Facilities
            .AsNoTracking()
            .Where(new NotDeletedSpec<Facility>())
            .AnyAsync(f => f.VenueProfileId == venueProfileId, ct);
}
