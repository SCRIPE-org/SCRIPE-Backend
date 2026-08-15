using Core.Domain.Abstractions;
using FacilityOperations.Domain.Entities;

namespace FacilityOperations.Domain.Interfaces;

using Entity = Entities.VenueProfile;

/// <summary>VenueProfile repository interface.</summary>
public interface IVenueProfileRepository : IRepository<Entity, Guid>
{
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, string? search = null, CancellationToken ct = default);

    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Used to block deletion of a venue that still owns non-deleted facilities.</summary>
    Task<bool> HasFacilitiesAsync(Guid venueProfileId, CancellationToken ct = default);
}
