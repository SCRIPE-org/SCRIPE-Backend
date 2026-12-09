using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.Offering;

/// <summary>Lightweight scope candidate coordinates for an Offering row.</summary>
public sealed record OfferingScopeCandidate(
    Guid Id,
    Guid? BranchId,
    Guid? SiteId,
    Guid? DepartmentId
);

/// <summary>Offering repository interface.</summary>
public interface IOfferingRepository : IRepository<Entity, Guid>
{
    /// <summary>Offerings configured under a given catalog item.</summary>
    Task<IReadOnlyList<Entity>> GetByCatalogItemIdAsync(
        Guid catalogItemId,
        CancellationToken ct = default
    );

    /// <summary>Lightweight scope coordinate candidates for authorization pre-resolution.</summary>
    Task<IReadOnlyList<OfferingScopeCandidate>> GetScopeCandidatesAsync(
        OfferingStatus? status,
        Guid? branchFilterId,
        CancellationToken ct = default
    );

    /// <summary>Returns a SQL-filtered, paged slice of non-deleted offerings within caller scope.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetScopedPagedAsync(
        OfferingStatus? status,
        Guid? branchFilterId,
        bool isTenantWide,
        IReadOnlyCollection<Guid> allowedBranchIds,
        IReadOnlyCollection<Guid> allowedDepartmentIds,
        IReadOnlyCollection<Guid> allowedSiteIds,
        IReadOnlyCollection<Guid> allowedOfferingIds,
        int page,
        int pageSize,
        IReadOnlyCollection<Guid>? disallowedOfferingIds = null,
        CancellationToken ct = default
    );
}
