using Core.Application.Common;
using Core.Domain.Primitives;
using Venue.Domain.Availability;

namespace Venue.Application.Abstractions;

/// <summary>
/// Represents the IAvailabilityDecisionResolver type.
/// </summary>
public interface IAvailabilityDecisionResolver
{
    /// <summary>
    /// Resolves the availability decision for <paramref name="resourceId"/> over <paramref name="interval"/>.
    /// </summary>
    /// <param name="resourceId">Schedulable resource identifier.</param>
    /// <param name="interval">Half-open UTC interval to evaluate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The resolved availability decision or an error result.</returns>
    Task<Result<AvailabilityResolution>> ResolveDecisionAsync(
        Guid resourceId,
        TimeInterval interval,
        CancellationToken ct = default
    );
}
