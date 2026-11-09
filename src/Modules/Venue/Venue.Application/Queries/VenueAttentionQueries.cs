using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Server-scoped read; caller supplied resource/tenant filters are deliberately absent.</summary>
/// <summary>
/// Represents the GetVenueAttentionSignalsQuery type.
/// </summary>
public sealed record GetVenueAttentionSignalsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Kind = null
) : IQuery<Result<VenueAttentionPageResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}
