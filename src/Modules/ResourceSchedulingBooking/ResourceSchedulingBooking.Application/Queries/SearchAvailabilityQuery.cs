using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using ResourceSchedulingBooking.Application.DTOs;

namespace ResourceSchedulingBooking.Application.Queries;

public sealed record SearchAvailabilityQuery(
    string ResourceId,
    string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    int Quantity = 1)
    : IQuery<Result<AvailabilitySearchResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}
