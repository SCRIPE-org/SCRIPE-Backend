using Core.Application.Common;
using Core.Domain.Primitives;
using Venue.Domain.Availability;

namespace Venue.Application.Abstractions;

public interface IAvailabilityDecisionResolver
{
    Task<Result<AvailabilityResolution>> ResolveDecisionAsync(
        Guid resourceId, TimeInterval interval, CancellationToken ct = default);
}
