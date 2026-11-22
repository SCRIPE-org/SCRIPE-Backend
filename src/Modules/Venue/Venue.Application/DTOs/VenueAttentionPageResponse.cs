namespace Venue.Application.DTOs;

/// <summary>Paginated collection of Venue operational attention signals.</summary>
public sealed record VenueAttentionPageResponse(
    IReadOnlyList<VenueAttentionSignalResponse> Items,
    int TotalCount,
    int Page,
    int PageSize,
    DateTime AsOfUtc
);
