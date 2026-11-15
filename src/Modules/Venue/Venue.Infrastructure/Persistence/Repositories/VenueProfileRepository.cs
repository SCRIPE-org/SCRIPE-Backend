using Core.Application.Abstractions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Domain.Specifications;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.VenueProfile;

/// <summary>VenueProfile repository implementation.</summary>
public class VenueProfileRepository : Repository<Entity, Guid>, IVenueProfileRepository
{
    /// <summary>Initializes a new instance of the <see cref="VenueProfileRepository"/> class.</summary>
    public VenueProfileRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (allowedIds != null)
        {
            query = query.Where(x => allowedIds.Contains(x.SiteId));
        }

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

    /// <inheritdoc />
    public async Task<
        IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)>
    > GetAllTargetsAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await DbSet
            .AsNoTracking()
            .Where(x => x.TenantId == tenantId && !x.IsDeleted)
            .Select(x => new ValueTuple<Guid, Guid, Guid>(x.SiteId, Guid.Empty, Guid.Empty))
            .ToListAsync(ct);
    }

    // No !IsDeleted filter: the DB unique index on (TenantId, Name) (VenueProfileConfiguration)
    // has no filter either, so it applies to soft-deleted rows too. The inherited AsNoTracking()
    // helper hard-excludes soft-deleted rows, so it is deliberately bypassed here in favor of the
    // raw DbSet (still tenant-filtered via the model's global query filter) — matching avoids a
    // DbUpdateException on insert when a name collides with a soft-deleted VenueProfile.
    /// <inheritdoc />
    public async Task<bool> NameExistsAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        await DbSet
            .AsNoTracking()
            .AnyAsync(e => e.Name == name && (!excludeId.HasValue || e.Id != excludeId.Value), ct);

    // Same reasoning as NameExistsAsync above, for the (TenantId, Code) unique index.
    /// <inheritdoc />
    public async Task<bool> CodeExistsAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        await DbSet
            .AsNoTracking()
            .AnyAsync(e => e.Code == code && (!excludeId.HasValue || e.Id != excludeId.Value), ct);

    /// <inheritdoc />
    public async Task<bool> HasFacilitiesAsync(
        Guid venueProfileId,
        CancellationToken ct = default
    ) =>
        await ((VenueDbContext)Context)
            .Facilities.AsNoTracking()
            .Where(new NotDeletedSpec<Facility>())
            .AnyAsync(f => f.VenueProfileId == venueProfileId, ct);
}
