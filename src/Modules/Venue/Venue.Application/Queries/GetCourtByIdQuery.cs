using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Query for retrieving a single court by its unique identifier.
/// </summary>
/// <param name="Id">The unique court identifier.</param>
public sealed record GetCourtByIdQuery(Guid Id) : IQuery<Result<CourtDto>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
