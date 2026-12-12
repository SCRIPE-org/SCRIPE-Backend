using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Query for retrieving all active courts.
/// </summary>
public sealed record GetCourtsQuery : IQuery<Result<List<CourtDto>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
