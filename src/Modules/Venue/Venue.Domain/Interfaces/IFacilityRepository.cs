using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

/// <summary>Facility repository interface.</summary>
public interface IFacilityRepository : IRepository<Facility, Guid>
{
    /// <summary>Returns a paged list of facilities matching optional scope and search criteria.</summary>
    Task<(IReadOnlyList<Facility> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    );

    /// <summary>Returns a paged, server-sorted list of facilities using allowlisted column keys.</summary>
    Task<(IReadOnlyList<Facility> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid>? allowedIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, allowedIds, ct);

    /// <summary>Code is unique within its owning venue, not tenant-wide.</summary>
    Task<bool> CodeExistsAsync(
        Guid venueProfileId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Total non-deleted facilities for the tenant — the Venue.MaxFacilities quota boundary.</summary>
    Task<int> CountForTenantAsync(CancellationToken ct = default);

    /// <summary>Used to block deletion while the facility still owns non-deleted schedulable resources.</summary>
    Task<bool> HasActiveSchedulableResourcesAsync(
        Guid facilityId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Marks the facility's now-orphaned resource profiles deleted in the caller's unit of work.
    /// Historical soft-deleted resources and reservations remain intact.
    /// </summary>
    Task ArchiveOrphanedResourceProfilesAsync(
        Guid facilityId,
        CancellationToken ct = default
    );

    /// <summary>Returns site and facility scope target tuples for authorization indexing within a tenant.</summary>
    Task<IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)>> GetAllTargetsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );
}
