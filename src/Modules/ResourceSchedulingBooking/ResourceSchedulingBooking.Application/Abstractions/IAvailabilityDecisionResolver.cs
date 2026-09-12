using Core.Application.Common;
using Core.Domain.Primitives;
using ResourceSchedulingBooking.Domain.Availability;

namespace ResourceSchedulingBooking.Application.Abstractions;

public interface IAvailabilityDecisionResolver
{
    Task<Result<AvailabilityResolution>> ResolveDecisionAsync(
        Guid resourceId, TimeInterval interval, CancellationToken ct = default);
}
