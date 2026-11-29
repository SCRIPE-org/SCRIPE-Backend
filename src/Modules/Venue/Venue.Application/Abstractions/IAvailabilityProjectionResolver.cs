using Core.Application.Common;
using Core.Domain.Primitives;
using Venue.Domain.ConflictEngine;

namespace Venue.Application.Abstractions;

/// <summary>
/// Bridges the sibling availability work package's pure
/// <c>Domain.Availability.AvailabilityPrecedenceResolver</c> (calendar → exception → blackout →
/// maintenance) into the pure conflict engine's <see cref="AvailabilityProjection"/> input shape —
/// "is this resource open during this interval", loading whatever rows the resolver needs and
/// answering for exactly the requested interval. Not a general calendar/availability query API.
/// </summary>
public interface IAvailabilityProjectionResolver
{
    /// <summary>
    /// Resolves the availability projection for <paramref name="resourceId"/> over <paramref name="interval"/>.
    /// </summary>
    /// <param name="resourceId">Schedulable resource identifier.</param>
    /// <param name="interval">Half-open UTC interval to evaluate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The resolved availability projection or an error result.</returns>
    Task<Result<AvailabilityProjection>> ResolveAsync(
        Guid resourceId,
        TimeInterval interval,
        CancellationToken ct = default
    );
}
