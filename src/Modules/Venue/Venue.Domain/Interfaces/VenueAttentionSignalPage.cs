namespace Venue.Domain.Interfaces;

/// <summary>
/// Paged collection of operational venue attention signal projections.
/// </summary>
/// <param name="Items">Attention signal items for the requested page.</param>
/// <param name="TotalCount">Total number of matching attention signals across all pages.</param>
public sealed record VenueAttentionSignalPage(
    IReadOnlyList<VenueAttentionSignalProjection> Items,
    int TotalCount
);
