using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

/// <summary>FacilityResourceProfile repository interface.</summary>
/// <summary>
/// Represents the IFacilityResourceProfileRepository type.
/// </summary>
public interface IFacilityResourceProfileRepository : IRepository<FacilityResourceProfile, Guid>
{
    Task<(IReadOnlyList<FacilityResourceProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? facilityId = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    );

    /// <summary>Code is unique within its owning facility, not tenant-wide.</summary>
    Task<bool> CodeExistsAsync(
        Guid facilityId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)>> GetAllTargetsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );
}
