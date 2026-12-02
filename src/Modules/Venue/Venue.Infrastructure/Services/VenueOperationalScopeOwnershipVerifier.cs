using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Services;

/// <summary>
/// Verifies that operational scope targets of kind <c>Facility</c> or <c>Resource</c> exist,
/// are not deleted, and belong to the specified tenant, returning their resolved hierarchy
/// coordinates for caller operational-scope ceiling enforcement.
/// </summary>
public sealed class VenueOperationalScopeOwnershipVerifier
    : IOperationalScopeTargetOwnershipVerifier
{
    private readonly VenueDbContext _db;

    /// <summary>
    /// Initializes a new instance of <see cref="VenueOperationalScopeOwnershipVerifier"/>.
    /// </summary>
    public VenueOperationalScopeOwnershipVerifier(VenueDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<OperationalScopeTargetOwnershipResult?> VerifyAsync(
        Guid tenantId,
        string targetKind,
        Guid targetId,
        CancellationToken ct = default
    )
    {
        if (string.Equals(targetKind, "Facility", StringComparison.OrdinalIgnoreCase))
        {
            var facility = await _db
                .Facilities.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(f =>
                    f.Id == targetId
                    && f.TenantId == tenantId
                    && !f.IsDeleted
                    && !f.VenueProfile.IsDeleted
                )
                .Select(f => new { f.Id, f.VenueProfile.SiteId })
                .FirstOrDefaultAsync(ct);

            return facility is not null
                ? new OperationalScopeTargetOwnershipResult(
                    true,
                    new OperationalScopeTarget(facility.SiteId, facility.Id, Guid.Empty)
                )
                : new OperationalScopeTargetOwnershipResult(false);
        }

        if (string.Equals(targetKind, "Resource", StringComparison.OrdinalIgnoreCase))
        {
            var resource = await (
                from r in _db.SchedulableResources.IgnoreQueryFilters().AsNoTracking()
                join p in _db.FacilityResourceProfiles.IgnoreQueryFilters().AsNoTracking()
                    on r.FacilityResourceProfileId equals p.Id
                join f in _db.Facilities.IgnoreQueryFilters().AsNoTracking()
                    on p.FacilityId equals f.Id
                join v in _db.VenueProfiles.IgnoreQueryFilters().AsNoTracking()
                    on f.VenueProfileId equals v.Id
                where
                    r.Id == targetId
                    && r.TenantId == tenantId
                    && !r.IsDeleted
                    && !p.IsDeleted
                    && !f.IsDeleted
                    && !v.IsDeleted
                select new
                {
                    r.Id,
                    FacilityId = f.Id,
                    v.SiteId,
                }
            ).FirstOrDefaultAsync(ct);

            return resource is not null
                ? new OperationalScopeTargetOwnershipResult(
                    true,
                    new OperationalScopeTarget(resource.SiteId, resource.FacilityId, resource.Id)
                )
                : new OperationalScopeTargetOwnershipResult(false);
        }

        return null;
    }
}
