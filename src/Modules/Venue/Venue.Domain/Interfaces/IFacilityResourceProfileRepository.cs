using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

/// <summary>FacilityResourceProfile repository interface.</summary>
public interface IFacilityResourceProfileRepository : IRepository<FacilityResourceProfile, Guid>
{
    /// <summary>Returns a paged list of facility resource profiles matching optional scope and filters.</summary>
    Task<(IReadOnlyList<FacilityResourceProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? facilityId = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    );

    /// <summary>Returns a paged, server-sorted list of facility resource profiles using allowlisted column keys.</summary>
    Task<(IReadOnlyList<FacilityResourceProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? facilityId,
        IReadOnlyCollection<Guid>? allowedIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, facilityId, allowedIds, ct);

    /// <summary>Code is unique within its owning facility, not tenant-wide.</summary>
    Task<bool> CodeExistsAsync(
        Guid facilityId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Returns site and facility scope target tuples derived from resource profiles within a tenant.</summary>
    Task<IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)>> GetAllTargetsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );
}
