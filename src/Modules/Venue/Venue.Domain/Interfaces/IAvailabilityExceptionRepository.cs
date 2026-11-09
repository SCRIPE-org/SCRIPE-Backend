using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.AvailabilityException;

/// <summary>AvailabilityException repository interface.</summary>
/// <summary>
/// Represents the IAvailabilityExceptionRepository type.
/// </summary>
public interface IAvailabilityExceptionRepository : IRepository<Entity, Guid>
{
    /// <summary>Exceptions for the resource whose [StartUtc, EndUtc) overlaps [startUtc, endUtc).</summary>
    Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<Entity>> GetOverlappingForResourcesAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    /// <summary>Paged availabilityExceptions, optionally scoped to one resource (the natural filter — an exception always applies to one resource).</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        CancellationToken ct = default
    );
}
