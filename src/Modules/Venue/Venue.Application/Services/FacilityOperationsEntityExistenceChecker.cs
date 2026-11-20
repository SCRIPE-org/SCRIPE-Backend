using Core.Application.Abstractions;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>
/// Tenant scoping is handled by each repository's underlying DbContext
/// (automatic EF query filter on the entity's own TenantId column) -- the
/// explicit tenantId parameter is accepted for interface consistency but the
/// ambient filter already does the real enforcement.
/// </summary>
public sealed class FacilityOperationsEntityExistenceChecker(
    IVenueProfileRepository venueProfiles,
    IFacilityRepository facilities,
    IFacilityResourceProfileRepository facilityResourceProfiles
) : IEntityExistenceChecker
{
    /// <inheritdoc />
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "venue.venue-profile",
        "venue.facility",
        "venue.facility-resource-profile",
        "facilityoperations.venue-profile",
        "facilityoperations.facility",
        "facilityoperations.facility-resource-profile",
    ];

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "venue.venue-profile" => await venueProfiles.GetByIdAsync(entityId, ct) is not null,
            "venue.facility" => await facilities.GetByIdAsync(entityId, ct) is not null,
            "venue.facility-resource-profile" => await facilityResourceProfiles.GetByIdAsync(
                entityId,
                ct
            )
                is not null,
            "facilityoperations.venue-profile" => await venueProfiles.GetByIdAsync(entityId, ct)
                is not null,
            "facilityoperations.facility" => await facilities.GetByIdAsync(entityId, ct)
                is not null,
            "facilityoperations.facility-resource-profile" =>
                await facilityResourceProfiles.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "venue.venue-profile" => (
                await venueProfiles.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "venue.facility" => (await facilities.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "venue.facility-resource-profile" => (
                await facilityResourceProfiles.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "facilityoperations.venue-profile" => (
                await venueProfiles.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "facilityoperations.facility" => (
                await facilities.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "facilityoperations.facility-resource-profile" => (
                await facilityResourceProfiles.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
