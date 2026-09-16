using Core.Application.Abstractions;
using Core.Application.Common;
using ResourceSchedulingBooking.Application.DTOs;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>Server-scoped read; caller supplied resource/tenant filters are deliberately absent.</summary>
public sealed record GetVenueAttentionSignalsQuery(int Page = 1, int PageSize = 20, string? Kind = null)
    : IQuery<Result<VenueAttentionPageResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}
