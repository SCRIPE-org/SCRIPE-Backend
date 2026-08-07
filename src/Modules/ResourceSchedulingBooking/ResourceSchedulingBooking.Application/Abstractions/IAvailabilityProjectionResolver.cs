using Core.Application.Common;
using Core.Domain.Primitives;
using ResourceSchedulingBooking.Domain.ConflictEngine;

namespace ResourceSchedulingBooking.Application.Abstractions;

/// <summary>
/// Bridges the sibling availability work package's pure
/// <c>Domain.Availability.AvailabilityPrecedenceResolver</c> (calendar → exception → blackout →
/// maintenance) into the pure conflict engine's <see cref="AvailabilityProjection"/> input shape —
/// "is this resource open during this interval", loading whatever rows the resolver needs and
/// answering for exactly the requested interval. Not a general calendar/availability query API.
/// </summary>
public interface IAvailabilityProjectionResolver
{
    Task<Result<AvailabilityProjection>> ResolveAsync(Guid resourceId, TimeInterval interval, CancellationToken ct = default);
}
