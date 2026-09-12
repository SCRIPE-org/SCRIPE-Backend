using Core.Domain.Abstractions;
using FacilityOperations.Domain.Entities;

namespace FacilityOperations.Domain.Interfaces;

/// <summary>FacilityResourceProfile repository interface.</summary>
public interface IFacilityResourceProfileRepository : IRepository<FacilityResourceProfile, Guid>
{
    Task<(IReadOnlyList<FacilityResourceProfile> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, string? search = null, Guid? facilityId = null,
        CancellationToken ct = default);

    /// <summary>Code is unique within its owning facility, not tenant-wide.</summary>
    Task<bool> CodeExistsAsync(Guid facilityId, string code, Guid? excludeId = null, CancellationToken ct = default);
}
