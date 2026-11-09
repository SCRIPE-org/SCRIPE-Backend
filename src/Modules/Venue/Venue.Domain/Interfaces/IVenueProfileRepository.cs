using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.VenueProfile;

/// <summary>VenueProfile repository interface.</summary>
/// <summary>
/// Represents the IVenueProfileRepository type.
/// </summary>
public interface IVenueProfileRepository : IRepository<Entity, Guid>
{
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    );

    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Used to block deletion of a venue that still owns non-deleted facilities.</summary>
    Task<bool> HasFacilitiesAsync(Guid venueProfileId, CancellationToken ct = default);

    Task<IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)>> GetAllTargetsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );
}
