namespace Venue.Domain.Interfaces;

/// <summary>
/// RSB-only attention read projection. Its caller supplies resource-profile ids already allowed
/// by the Identity-owned operational-scope decision, before count, ordering, and paging are evaluated.
/// </summary>
public interface IVenueAttentionRepository
{
    /// <summary>
    /// Returns a filtered, ordered page of active venue attention signals across accessible resource profiles.
    /// </summary>
    /// <param name="accessibleFacilityResourceProfileIds">Resource-profile identifiers authorized for the caller.</param>
    /// <param name="allowedKinds">Signal categories to include in the query.</param>
    /// <param name="asOfUtc">UTC evaluation reference timestamp.</param>
    /// <param name="page">One-based page index.</param>
    /// <param name="pageSize">Maximum items per page (clamped to 1..100).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Paged attention signal results and total matching count.</returns>
    Task<VenueAttentionSignalPage> GetPagedAsync(
        IReadOnlyCollection<Guid> accessibleFacilityResourceProfileIds,
        IReadOnlyCollection<VenueAttentionSignalKind> allowedKinds,
        DateTime asOfUtc,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}
