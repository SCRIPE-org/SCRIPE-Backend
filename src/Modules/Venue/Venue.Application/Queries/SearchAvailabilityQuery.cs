using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Represents the SearchAvailabilityQuery type.
/// </summary>
public sealed record SearchAvailabilityQuery(
    string ResourceId,
    string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    int Quantity = 1
) : IQuery<Result<AvailabilitySearchResponse>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
