using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.VenueProfile;

/// <summary>VenueProfile repository interface.</summary>
public interface IVenueProfileRepository : IRepository<Entity, Guid>
{
    /// <summary>Returns a paged list of non-deleted venue profiles matching optional search and site filters.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    );

    /// <summary>Checks whether another non-deleted venue profile already uses the given name.</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Checks whether another non-deleted venue profile already uses the given code.</summary>
    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Used to block deletion of a venue that still owns non-deleted facilities.</summary>
    Task<bool> HasFacilitiesAsync(Guid venueProfileId, CancellationToken ct = default);

    /// <summary>Returns site scope target tuples derived from active venue profiles within a tenant.</summary>
    Task<IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)>> GetAllTargetsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );
}
